using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// U.8.5: what an owner of a garden Tamagochi body gives the shared interaction layer. These are data of
// the body (its node, model, state, area and neighbours), never rules: every Tamagochi is the same Tamagochi.
internal interface ITamagochiLayerOwner
{
    CharacterBody3D Body { get; }
    Node3D Art { get; }
    PetState? State { get; }
    // An unhatched egg has no carry contract and does not act.
    bool Hatched { get; }
    string Id { get; }
    string Color { get; }
    ITamagochiAutonomyLocation? Location=>null;
    Node3D World { get; }
    GardenActivityAdapter? Adapter=>null;
    GardenActivityContext? ActivityContext=>null;
    bool WateringUsesBody=>false;
    GardenActivityAdapter? AdapterIfCreated { get; }
    GardenCourtship? Courtship { get; }
    AudioStreamPlayer3D? SwimSound=>null;
    // What the area offers (one function of the zone, U.8.3а).
    TamagochiAutonomyEnvironment Environment { get; }
    TamagochiFlightSurface FlightSurface=>new(Environment.HomeGarden);
    bool InWaterForOffer=>TamagochiBody.InPond(Body,Body.Position);
    bool CareBlocked=>false;
    void InterruptInteraction(string reason) {}
    // One physiology step of this Tamagochi in the current context (the garden loop's or its own).
    void StepPhysiology(float dt);
    // The world puts the body at a spot (the Tamagochi machine, a reset, a landing); the owner records it.
    void Place(Vector3 at);
    // The egg hatched: the owner builds the new body's model (its own node and data).
    void Hatch();
}

// U.8.5: the result of one step of the layer: what the owner must do with its body and save
// (Changed: save; Hatch: the egg hatched, the owner rebuilds its body; Landed: record where it is;
// Upset: a flight hit a rock hard enough to upset the Tamagochi).
internal readonly record struct TamagochiLayerStep(bool Changed,bool Hatch=false,bool Landed=false,bool Upset=false);
internal enum TamagochiPhysicalPriority { None, Held, Flight, Inactive }

// U.8.5б: the interaction layer of one garden Tamagochi, one instance per Tamagochi: the player's hands (hold,
// set down, throw), flight and landing, the egg, offers, petting, the call, voice and mood orb, and
// the autonomy loop behind them. Moved from GardenEgg without changing the resident's behaviour.
internal sealed class TamagochiInteractionLayer
{
    private readonly ITamagochiLayerOwner owner;
    // Construction order is the resident's old field order: only the executor draws GD.Randf.
    internal TamagochiImpact Impact { get; private set; }=new();
    internal readonly TamagochiAutonomyExecutor Autonomy;
    internal readonly TamagochiVocal Voice=new();
    internal readonly TamagochiMotion Motion=new();
    internal TamagochiDistress Distress { get; private set; }=new();

    internal readonly record struct SceneState(TamagochiImpact Impact,TamagochiDistress Distress,
        TamagochiVoicePolicy? Voice,float PetCooldown,float HeldTime);

    internal SceneState CaptureSceneState()=>new(Impact.BetweenScenes(),Distress.BetweenScenes(),
        (Art as ImportedTamagochi)?.VoiceAcrossScenes,PetCooldown,heldTime);

    internal void RestoreSceneState(SceneState state)
    {
        Impact=state.Impact;
        Distress=state.Distress;
        PetCooldown=state.PetCooldown;
        heldTime=state.HeldTime;
        if(Art is ImportedTamagochi model)model.VoiceAcrossScenes=state.Voice;
    }
    internal TamagochiInteractionLayer(ITamagochiLayerOwner owner,TamagochiAutonomyExecutor? autonomy=null)
    {
        this.owner=owner;
        Autonomy=autonomy ?? new TamagochiAutonomyExecutor();
    }

    internal ITamagochiLayerOwner Owner=>owner;
    internal CharacterBody3D Body=>owner.Body;
    internal Node3D Art=>owner.Art;
    internal PetState? State=>owner.State;
    internal bool Hatched=>owner.Hatched;
    internal bool InWaterForOffer=>owner.InWaterForOffer;

    // Flight state (settable: checks stage flights through the main Tamagochi's compatibility views).
    internal bool InFlight { get; set; }
    internal bool Cracked { get; set; }
    internal float ShakeTime { get; set; }
    internal Vector3 Velocity;
    private bool tossed;
    private float flightSeconds;
    internal bool Tossed { get=>tossed; set=>tossed=value; }
    internal float PetCooldown;
    internal bool Reserved;
    // G.4: a member of staff (the doctor, the class desk) has this Tamagochi (TamagochiHandoff); the player's hands are free.
    internal TamagochiHandoff? Handoff;
    private bool eggHeld;
    private float heldTime;
    // U.6 FIX: a hatched Tamagochi's "held" is a view of the shared carry contract (carrier: the player).
    // Only an unhatched egg, which has no carry contract, keeps a flag; heldTime drives the held pose.
    internal bool Held=>owner.Hatched && State!=null ? State.Carry.HeldBy(ImportedTamagochi.PlayerCarry) : eggHeld;

    // U.6: sleep is a view of the shared rest cycle (owner: the Tamagochi's TamagochiRest executor).
    internal bool Asleep
    {
        get=>State?.RestCycle.IsSleeping()==true;
        set=>Autonomy.SetAsleep(State,value);
    }

    internal float Upset { get=>Impact.ShowSeconds; set=>Impact.SetShown(value); }
    internal void ShowUpset(float duration=5)=>Impact.Show(duration);

    internal bool CanReceive=>Handoff==null && !owner.CareBlocked && !Autonomy.Rising.Active && !Autonomy.Touch.Active && !Motion.IsSwimmingAt(Body) &&
        owner.Courtship?.IsBlooming(Body)!=true && !Asleep && !Autonomy.IslandNap.IsNapping && !InFlight && !Distress.Busy && !Reserved;
    internal bool CanPet=>Handoff==null && !owner.CareBlocked && !Autonomy.Rising.Active && !Motion.IsSwimmingAt(Body) && !Asleep && !Autonomy.IslandNap.IsNapping &&
        !InFlight && !Held && !Reserved && !Distress.Busy && State?.CanAct==true && (PetCooldown<=0 || Autonomy.Interests.HasMeal);
    // A shared session takes this Tamagochi: what it was doing on its own stops (every Tamagochi).
    internal void PauseForSocial()
    {
        Autonomy.Interests.Cancel(Body,Art); Autonomy.Leisure.Cancel(Art); ImportedTamagochi.ClearActionPause(Art);
    }
    internal bool SocialReady(bool forPlay)
    {
        var a=Autonomy;
        return State is {CanAct:true,Carry.Recovering:false} && CanReceive && !Held && !a.IslandNap.IsVisiting &&
            !Motion.Airborne && !Motion.Recovering && !Motion.LeavingPond && !Motion.OnCliffRoute &&
            !a.Rest.Requested && (!a.Interests.Busy || forPlay && a.Interests.CanPauseForSocial) &&
            (!a.Leisure.Active || forPlay && a.Leisure.CanPauseForSocial) && !a.Perch.Active && !a.FruitReaction.Busy &&
            !a.Called && !TamagochiBody.InPond(Body,Body.Position);
    }

    // The coordinator's frame of this Tamagochi: what holds it, and which places own its movement.
    internal void PrepareActivityFrame(float dt)
    {
        var a=Autonomy;
        if(!owner.Environment.Coordinated)return; // U.8.5в: the area's coordinator (suspended by the navigation fixture)
        if(owner.Adapter is not {} adapter)return;
        if(State is {} state && owner.ActivityContext is {} context)
            adapter.Begin(dt,state,context,Asleep,Held || state.Carry.Recovering || Reserved || a.Called || a.Touch.Active || InFlight,
                owner.Location?.SocialOwns(Body)==true,a.IslandNap.IsVisiting || a.Perch.Active || a.Perch.RouteRequested || Motion.OnCliffRoute || a.SwimOuting.Active || a.SwimRequested || owner.WateringUsesBody,
                owner.Courtship is {} courtship && (courtship.IsBlooming(Body) || courtship.IsPaired(Body)));
        if(State!=null && (a.Rising.Active || Distress.Busy || Motion.Recovering || Motion.Airborne || Motion.WallClimbing || ImportedTamagochi.Pausing(Art)))
            adapter.Coordinator.ProtectTransition("protected physical transition");
    }

    private WateringCan? Can=>owner.World.GetNodeOrNull<WateringCan>(NodeNames.WateringCan);

    // The player's hands take this Tamagochi. Shared carry contract: this adapter cancels what the Tamagochi was
    // doing; the contract wakes the rest once (WakeDisturbed) and owns the Held state. An egg has no
    // contract: the hands only hold it.
    internal void PickUp()
    {
        AtPlayersFeet=false;
        var a=Autonomy;
        if (!owner.Hatched || State==null) { eggHeld=true; return; }
        bool started=State.Carry.PickUp(ImportedTamagochi.PlayerCarry,"Player",()=>
        {
            owner.InterruptInteraction("Picked up");
            owner.AdapterIfCreated?.CancelAction("Picked up by player");
            Can?.Cancel(Body);
            owner.Courtship?.Suspend(Body);
            a.Interests.Cancel(Body,Art);
            // U.8.4д (decision 3): picking up ends the swim and the call (every Tamagochi).
            a.Perch.Cancel();Motion.StopCliffRoute();a.PickedUp();
            a.Rising.Cancel(); a.Touch.Cancel(); ImportedTamagochi.ClearActionPause(Art);
            a.Wander.ClearRoute("picked up");
        },()=>GodotObject.IsInstanceValid(Body));
        if(started){State.LiftedBy(GameContext.ActiveCharacter);Distress.PickUp(Art,State.Carry.WokeOnPickup);}
    }

    // The player's hands hold this Tamagochi at a point this frame (shaking: an egg rocked with X).
    internal void Hold(Vector3 at,bool shaking,float dt)
    {
        var a=Autonomy;
        a.Water.Hide();
        if (owner.Hatched)
        {
            if (!Held) PickUp();
            else State!.Carry.Lifted(ImportedTamagochi.PlayerCarry);
            StepPhysiology(dt);
            Distress.Tick(dt);
            (Art.FindChild("MoodOrb",true,false) as EmotionOrb)?.SetDistressed(Distress.Upset,Distress.Why);
            a.Rest.Cancel(); a.Leisure.Cancel(Art);
            a.IslandNap.Cancel(Art);
            ImportedTamagochi.CloseEyes(Art,false);
            a.FruitReaction.Interrupt(Art);
            Asleep=false;
            a.SetLeapAfterRising(false);
        }
        else eggHeld=true;
        if (shaking) ShakeTime+=dt;
        Body.Position=at;
        if (owner.Hatched) { heldTime+=dt; ImportedTamagochi.HeldPose(Art,heldTime); }
        Art.Position=Vector3.Zero;
        Art.Rotation=new(0,0,shaking ? Mathf.Sin(ShakeTime*38)*.25f : 0);
    }

    // The hands let go without a flight (the Tamagochi machine takes the Tamagochi, a check resets the hands).
    internal void LeaveHands(string reason)
    {
        eggHeld=false;
        State?.Carry.Release(ImportedTamagochi.PlayerCarry,reason);
    }
    // Compatibility of checks: the hands hold this Tamagochi as they would after a pick-up.
    internal void TakeIntoHands()
    {
        if (owner.Hatched && State!=null) State.Carry.PickUp(ImportedTamagochi.PlayerCarry,"Player");
        else eggHeld=true;
    }

    // U.8.5в: the hands set the Tamagochi (or egg) down where it is: it rests there at once, without a
    // flight (a flight from the hands would be pushed off the player's body). A rocked egg hatches.
    internal TamagochiLayerStep SetDownHere()
    {
        eggHeld=false;
        AtPlayersFeet=true;
        State?.Carry.Release(ImportedTamagochi.PlayerCarry,"set down");
        Velocity=Vector3.Zero;
        Motion.Reset();
        tossed=false;
        Cracked=!owner.Hatched && ShakeTime>5;
        Art.Rotation=Vector3.Zero;
        ShakeTime=0;
        InFlight=false;
        if (owner.Hatched)
        {
            Distress.PutDown();
            owner.Courtship?.PutDown(Body);
        }
        bool hatch=Cracked && !owner.Hatched;
        Autonomy.SetWanderGoal(Body.Position,0);
        if(owner.Hatched)State?.Carry.Settled();
        return new(true,Hatch:hatch,Landed:true);
    }

    // Set down at the player's feet: the player does not shove it away until they have stepped apart.
    internal bool AtPlayersFeet { get; set; }

    internal void Release(Vector3 impulse,bool thrown)
    {
        eggHeld=false;
        AtPlayersFeet=false;
        State?.Carry.Release(ImportedTamagochi.PlayerCarry,thrown ? "thrown" : "set down");
        Velocity=impulse;
        flightSeconds=0;
        InFlight=true;
        Motion.Reset();
        tossed=thrown;
        if (thrown) TamagochiPlayerThrow.Begin(State,owner.Hatched && State!=null,owner.Hatched,Distress,Impact);
        else Impact.BeginFlight();
        Cracked=!owner.Hatched && !thrown && ShakeTime>5;
        Art.Rotation=Vector3.Zero;
        ShakeTime=0;
    }

    internal void AbortFlight()
    {
        if(!InFlight)return;
        InFlight=Tossed=false;
        flightSeconds=0;
        Velocity=Vector3.Zero;
        Distress.Reset();
        Motion.Reset();
    }

    internal bool Call(Vector3 at,float seconds=TamagochiAutonomyExecutor.CallSeconds)
    {
        var a=Autonomy;
        // U.8.4д (decision 2): a meal does not refuse the call (answering interrupts it); 16 m for every Tamagochi.
        // U.8.5г: a Tamagochi in the hands does not answer (it is with the player already).
        if (State is not { CanAct:true, RespondsToCall:true } || InFlight || Reserved || Held ||
            !TamagochiAutonomyExecutor.InCallRange(Body.Position,at)) return false;
        owner.AdapterIfCreated?.CancelAction("Called by player");
        Can?.Cancel(Body);
        a.Interests.Cancel(Body,Art);
        a.Perch.Cancel();
        Motion.StopCliffRoute();
        if (Asleep || a.Leisure.WatchingSky || a.IslandNap.IsNapping) a.Rising.Begin(Art);
        if (Asleep) a.SetLeapAfterRising(!a.Rest.GroundRest);
        State?.RestCycle.Interrupt(TamagochiWakeCause.Command);
        a.Rest.Cancel(); if (!a.Rising.Active) a.Leisure.Cancel(Art); a.IslandNap.Cancel(Art); ImportedTamagochi.CloseEyes(Art,false); Asleep=false;
        a.BeginCall(Body.Position,seconds); // U.8.4д: follows the player, ends on arrival
        return true;
    }

    internal void Pet(bool eatingGift=false)
    {
        var a=Autonomy;
        if ((!CanPet && !eatingGift) || State==null) return;
        bool eating=a.Interests.InterruptMeal(Body,Art) || eatingGift;
        owner.InterruptInteraction("Petted by player");
        if (a.Leisure.WatchingSky) a.Rising.Begin(Art);
        a.Leisure.Cancel(Art);
        a.Touch.Begin(State,Art,eating,GameContext.ActiveCharacter);
        a.Petted(Body.Position); // U.8.4д (decision 3): petting ends the call, not a planned swim
        PetCooldown=12;
    }

    internal FruitTree? TakeMeal()
    {
        var fruit=Autonomy.Interests.TakeMeal(Art,State!);
        if (fruit!=null) ShowUpset();
        return fruit;
    }

    internal void ReserveForOffer()
    {
        var a=Autonomy;
        owner.InterruptInteraction("Player offered an item");
        Can?.Cancel(Body);
        Reserved=true;
        a.IslandNap.Cancel(Art);
        a.Rest.Cancel(); a.Leisure.Cancel(Art);
        a.Interests.Cancel(Body,Art);
        a.FruitReaction.Interrupt(Art);
    }
    internal void FinishOffer() { Reserved=false; Autonomy.RestartWander(); }
    // G.2A: the body may sit among flowers now: nothing the player, a shared session, sleep or a
    // physical transition owns it, and no action of its own is in its atomic part (the shared
    // interruptibility: a meal, a played item, a tree shake finish through their own executor, which
    // puts the item back into the world). Every other action of its own is ended by YieldBody.
    internal bool FreeForCourtship
    {
        get
        {
            var a=Autonomy;
            return State is {CanAct:true,Carry.Recovering:false} && !Held && !Reserved && !InFlight && !a.Touch.Active &&
                !a.Called && !(a.Interests.Busy && a.Interests.Interruptibility==ActivityInterruptibility.Atomic) && !a.Rising.Active && !Distress.Busy && !Asleep && !Motion.Airborne && !Motion.Recovering &&
                !Motion.WallClimbing && !Motion.LeavingPond && !Motion.OnCliffRoute && !Motion.IsSwimmingAt(Body) &&
                owner.Location?.SocialOwns(Body)!=true && !ImportedTamagochi.Pausing(Art);
        }
    }
    // G.2A: the shared cancel of everything this Tamagochi does on its own (the same executors the
    // pick-up cancels): a meal or a played item is released into the world by its own executor
    // (TamagochiInterests.Cancel / ToyCar.CancelManagedPlay), reservations end with the action.
    internal void YieldBody(string reason)
    {
        var a=Autonomy;
        owner.InterruptInteraction(reason);
        owner.AdapterIfCreated?.CancelAction(reason);
        Can?.Cancel(Body);
        a.Interests.Cancel(Body,Art,TamagochiActionOutcome.Interrupted,reason);
        if(owner.ActivityContext is {} context)
            foreach(var toy in context.Toys.Where(t=>GodotObject.IsInstanceValid(t) && t.PlayedBy(Body)).ToArray())
                toy.CancelManagedPlay(Body,TamagochiActionOutcome.Interrupted,reason);
        a.Perch.Cancel();Motion.StopCliffRoute();
        a.SwimRequested=false;a.SwimOuting.End(reason);
        a.IslandNap.Cancel(Art);a.Rest.Cancel();a.Leisure.Cancel(Art);a.FruitReaction.Interrupt(Art);
        ImportedTamagochi.ClearActionPause(Art);
        a.Wander.ClearRoute(reason);
    }
    // G.2A: after the yield nothing may still hold the paws or the coordinator's action.
    internal bool BodyYielded=>!TamagochiGrip.Owned(Art) && owner.AdapterIfCreated?.Coordinator.Lifecycle?.Current is not {Outcome:null};

    internal bool PlayerCareActive=>Reserved || Autonomy.Touch.Active || Autonomy.Interests.HasMeal;

    // Drive only care that the player already started. The area still owns
    // autonomous decisions, item selection and movement.
    internal bool StepPlayerCare(float dt,out bool changed)
    {
        changed=false;
        // The touch runs in the frame's recovery phase for every Tamagochi (TamagochiAutonomyExecutor.StepFrame).
        if(Reserved)return true;
        return State is {} state && Autonomy.Interests.HasMeal &&
            Autonomy.Interests.Step(Body,Art,state,Motion,dt,false,System.Array.Empty<FruitTree>(),
                System.Array.Empty<ToyCar>(),out changed);
    }

    internal string Id=>owner.Id;
    // U.8.5г: a gift handoff, the petting session and the machine are the target Tamagochi's own state.
    internal bool AnticipatesFruit=>Autonomy.FruitReaction.AnticipatesFruit;
    internal bool CanAcceptFruit=>State!=null && Autonomy.FruitReaction.CanAcceptFruit(State);
    internal void ConfuseOverOffer()=>Autonomy.FruitReaction.Confuse();
    internal void ContinueGivenMeal(FruitTree fruit,FruitMeal progress)=>Autonomy.Interests.ContinueGivenMeal(fruit,progress);
    // Petted by the player: the session lasts while the touch does (the player's hands point here).
    internal bool PetSession;
    internal float PetHoldElapsed;
    // Frozen by an external owner (the Tamagochi machine): only its clocks and physiology go on.
    internal bool InMachine;
    internal void StepFrozen(float dt){ AdvanceClocks(dt); StepPhysiology(dt); }

    // U.8.5ж: physiology steps once per physics frame, whichever branch of the frame runs (a check or
    // probe may step it before the frame: the frame then does not step it again). The frame's end
    // steps a hatched Tamagochi no branch stepped (a race, a test fixture's held frames).
    private bool physiologyStepped;
    internal void StepPhysiology(float dt)
    {
        if (physiologyStepped) return;
        physiologyStepped=true;
        owner.StepPhysiology(dt);
    }
    // A check's or probe's own step (outside the frame): always steps, and the frame then does not.
    internal void StepPhysiologyForCheck(float dt)
    {
        physiologyStepped=true;
        owner.StepPhysiology(dt);
    }
    internal void EndPhysiologyFrame(float dt,bool stepIfMissing=true)
    {
        if (stepIfMissing && owner.Hatched) StepPhysiology(dt);
        physiologyStepped=false;
    }

    internal void AdvanceCarriedFrame(Vector3 at,bool shaking,float dt)
    {
        Hold(at,shaking,dt);
        EndPhysiologyFrame(dt,stepIfMissing:false);
    }

    internal void AdvanceUncontrolledFrame(float dt)
    {
        StepPhysiology(dt);
        EndPhysiologyFrame(dt,stepIfMissing:false);
        AdvanceClocks(dt);
    }

    internal TamagochiPhysicalPriority PhysicalPriority=>Held ? TamagochiPhysicalPriority.Held :
        InFlight ? TamagochiPhysicalPriority.Flight :
        State is {CanAct:false} ? TamagochiPhysicalPriority.Inactive : TamagochiPhysicalPriority.None;

    // The placement of a carried body and the response to a landing belong to
    // the caller. A priority frame consumes the ordinary action's whole step.
    internal bool TryAdvancePhysicalPriority(float dt,out TamagochiLayerStep result)
    {
        result=default;
        switch(PhysicalPriority)
        {
            case TamagochiPhysicalPriority.Held:
                AdvanceCarriedFrame(Body.Position,false,dt);
                return true;
            case TamagochiPhysicalPriority.Flight:
                AdvanceUncontrolledFrame(dt);
                result=StepFlight(dt);
                return true;
            case TamagochiPhysicalPriority.Inactive:
                AdvanceUncontrolledFrame(dt);
                return true;
            default:
                return false;
        }
    }

    // Used by a social session (ball, music, walk, shared rest…): it owns the body; this Tamagochi keeps its
    // physiology and its coordinator frame.
    internal void SocialFrame(float dt)
    {
        if (Autonomy.Wander.CurrentGoal.HasValue) Autonomy.Wander.ClearRoute("social action");
        StepPhysiology(dt);
        PrepareActivityFrame(dt);
    }
    internal void ParkAt(Vector3 at){ Park(); owner.Place(at); }

    // Placed somewhere by the world (the Tamagochi machine, a reset): everything in flight or under way stops.
    internal void Park()
    {
        var a=Autonomy;
        a.Interests.Cancel(Body,Art);
        a.Interests.Reconsider();
        a.Rest.Cancel(); a.Leisure.Cancel(Art);
        a.IslandNap.Cancel(Art);
        a.Perch.Cancel();
        Motion.Reset();
        Asleep=false;
        InFlight=false; Cracked=false; Velocity=Vector3.Zero; a.RestartWander();
    }

    // The garden's items of this frame for the autonomy loop.
    internal readonly record struct Items(IEnumerable<FruitTree>? FruitSlots,IEnumerable<ToyCar> Toys,Vector3? FruitCarrier,WateringCan? WateringCan);

    // One frame of a Tamagochi that is not held: the impact and distress clocks, the mood orb, then the
    // autonomy loop (on the ground) or the flight (thrown, dropped or set down).
    internal TamagochiLayerStep Advance(float dt,in Items items)
    {
        if (owner.Hatched && !InFlight)
        {
            bool usingGroundRoute=false;
            bool changed=StepAutonomy(dt,items,ref usingGroundRoute);
            if(!usingGroundRoute && Autonomy.Wander.CurrentGoal.HasValue)
                Autonomy.Wander.ClearRoute(Asleep ? "sleep" : "another action owns movement");
            return new(changed);
        }
        if(owner.Hatched)PrepareActivityFrame(dt);
        AdvanceClocks(dt);
        if(owner.Hatched)StepPhysiology(dt);
        return StepFlight(dt);
    }

    // The impact and distress clocks and the mood orb of this frame.
    internal void AdvanceClocks(float dt)
    {
        Autonomy.Water.Hide(); // U.8.5д: the step shows the water effects again where they belong
        Impact.Advance(dt);
        PetCooldown=Mathf.Max(0,PetCooldown-dt);
        Distress.Tick(dt);
        if (Art.FindChild("MoodOrb",true,false) is EmotionOrb orb)
        {
            orb.SetUpset(Upset>0);
            orb.SetDistressed(Distress.Upset,Distress.Why);
        }
    }

    // The flight of a thrown, dropped or set-down Tamagochi (or egg) until it rests on the ground.
    internal TamagochiLayerStep StepFlight(float dt)
    {
        if (!InFlight) return new(false);
        var surface=owner.FlightSurface;
        if (tossed && State?.CanAct==true)
        {
            // U.8.5в: the garden pond is the area's (the environment's), not a flag of the Tamagochi.
            flightSeconds+=dt;
            if(surface.Nearest is {} nearest && surface.NeedsRescue(Body.Position,flightSeconds))
            {
                owner.Place(nearest(Body.Position)+Vector3.Up*surface.RescueLift);
                flightSeconds=0;
            }
            if (!Distress.ThrowStep(Body,Art,ref Velocity,dt,hasPond:surface.HasPond,state:State)) return new(false);
            tossed=InFlight=false;
            if(surface.Nearest is {} safe && surface.Safe?.Invoke(Body.Position)==false)
                owner.Place(safe(Body.Position));
            Autonomy.SetDown(Body.Position); // U.8.4б: landed after a throw
            return new(true,Landed:true);
        }
        bool landedChanged=false,upset=false;
        bool hatchImpact=false;Vector3 hatchNormal=Vector3.Up;
        bool settled=ThrowMotion.Step(Body,ref Velocity,dt,hit=>
        {
            var contactSurface=hit.GetCollider() is GodotObject body && body.HasMeta("stone") ? TamagochiImpactSurface.Stone : TamagochiImpactSurface.Ground;
            switch(Impact.Contact(State,owner.Hatched,tossed,-Velocity.Dot(hit.GetNormal()),contactSurface,ExperienceSite()))
            {
                case TamagochiImpactOutcome.Hatch:Cracked=hatchImpact=true;hatchNormal=hit.GetNormal();break;
                case TamagochiImpactOutcome.Crack:Cracked=true;break;
                case TamagochiImpactOutcome.Upset:landedChanged=upset=true;break;
            }
        });
        if(hatchImpact)
        {
            tossed=false;Impact.BeginFlight();Velocity=ThrowMotion.HatchImpulse(hatchNormal);InFlight=true;
            return new(true,Hatch:true,Landed:true);
        }
        if (!settled)
        {
            float wobble=Autonomy.FlightWobble(dt);
            if (owner.Hatched) Art.Rotation=new(.25f,0,Mathf.Sin(wobble*21)*.21f);
            return new(landedChanged,Upset:upset);
        }
        InFlight=false;Impact.FlightEnded();
        if (!tossed && owner.Hatched)
        {
            Distress.PutDown();
            owner.Courtship?.PutDown(Body);
        }
        tossed=false;
        bool hatch=Cracked && !owner.Hatched;
        Autonomy.SetDown(Body.Position); // U.8.4б: set down or landed
        return new(true,Hatch:hatch,Landed:true,Upset:upset);
    }

    private System.Func<ITamagochiAutonomyActivities?>? actorView;
    internal bool StepAutonomy(float dt,in Items items,ref bool usingGroundRoute,ITamagochiFrameEnvironment? field=null)
    {
        var state=State!;
        var frame=new TamagochiAutonomyContext(Body,Art,actorView ??=()=>owner.Adapter,state,owner.Id,
            owner.Location,owner.World,
            items.FruitSlots ?? Enumerable.Empty<FruitTree>(),items.Toys,items.FruitCarrier,items.WateringCan,owner.Courtship,owner.Color,
            Motion,Distress,Impact,owner.SwimSound,this,Reserved,GD.Randf,
            Environment:owner.Environment,FrameEnvironment:field);
        return Autonomy.Step(frame,dt,ref usingGroundRoute);
    }

    // U.7: where a physical event of this Tamagochi happened (a perch visit names its perch).
    internal TamagochiExperienceSite? ExperienceSite()=>State is {} tamagochi ? TamagochiExperience.SiteAt(tamagochi,Body.Position.X,Body.Position.Y,Body.Position.Z,Autonomy.Perch.ExperienceSource) : null;

    // The body changed what it is (egg, hatching, death): what it was doing ends.
    internal void Reset()
    {
        var a=Autonomy;
        a.Interests.Cancel(Body,Art);a.Leisure.Cancel(Art);a.Rest.Cancel();a.IslandNap.Cancel(Art);a.Perch.Cancel();a.Rising.Cancel();a.Touch.Cancel();
        a.FruitReaction.Interrupt(Art);Distress.Reset();Motion.Reset();Asleep=false;Reserved=false;a.ClearCallAndNap();
    }
}
