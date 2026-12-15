using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenEgg : CharacterBody3D
{
    public static readonly string[] Colors = { "White","Red","Orange","Yellow","Green","Cyan","Blue","Purple","Pink","Brown","Gray","Black" };
    public GardenEggState Data { get; init; } = null!;
    public bool InFlight { get; private set; }
    public bool Cracked { get; private set; }
    public PetState? Chao => Data.Chao;
    public Node3D Art => visual;
    // U.6 FIX: the shared impact contract decides rock bumps, hard landings and throws; upset is its display timer only.
    private readonly ChaoImpact impact=new();
    internal ChaoImpact Impact=>impact;
    private float upset { get=>impact.ShowSeconds; set=>impact.SetShown(value); }
    public void ShowUpset(float duration=5) => impact.Show(duration);
    public float ShakeTime { get; private set; }
    private Vector3 velocity;
    private Node3D visual = null!;
    private Label3D? nameLabel;
    private float petCooldown;
    // U.8.1: the autonomy loop and its executors live in ChaoAutonomyExecutor; the names below are the
    // owner's views of them (player interaction and checks still use them as before).
    private readonly ChaoAutonomyExecutor autonomy=new();
    private float roam { get=>autonomy.Roam; set=>autonomy.Roam=value; }
    private float gait { get=>autonomy.Gait; set=>autonomy.Gait=value; }
    private float sleepDelay { get=>autonomy.SleepDelay; set=>autonomy.SleepDelay=value; }
    private float callRemaining { get=>autonomy.CallRemaining; set=>autonomy.CallRemaining=value; }
    private float petAnimation { get=>autonomy.PetAnimation; set=>autonomy.PetAnimation=value; }
    private Vector3 callTarget { get=>autonomy.CallTarget; set=>autonomy.CallTarget=value; }
    private ChaoInterests interests=>autonomy.Interests;
    private ChaoPillarVisit pillar=>autonomy.Perch;
    private ChaoWander wander=>autonomy.Wander;
    private ChaoSwimOuting swimOuting=>autonomy.SwimOuting;
    internal ChaoSwimOuting SwimOuting=>swimOuting;
    private ChaoWanderPause wanderPause=>autonomy.WanderPause;
    private ChaoLeisure leisure=>autonomy.Leisure;
    internal ChaoLeisure LeisureExecutor=>leisure;
    private Vector3 wanderTarget { get=>autonomy.WanderTarget; set=>autonomy.WanderTarget=value; }
    internal Vector3 WanderGoal=>wanderTarget;
    internal ChaoMotion Motion=>motion;
    internal Node3D Visual=>visual;
    internal bool CalledByPlayer=>callRemaining>0;
    // Test hook: hand ordinary Wander a specific goal, as the regular goal picker would.
    internal void SetWanderGoal(Vector3 goal,float seconds){wanderTarget=goal;roam=seconds;}
    internal ChaoWander Wander=>wander;
    private bool reserved;
    private ChaoRest rest=>autonomy.Rest;
    private IslandNap islandNap=>autonomy.IslandNap;
    private readonly ChaoVocal voice=new();
    private FruitReaction fruitReaction=>autonomy.FruitReaction;
    internal ChaoReservations BedSpaces { set=>rest.Spaces=value; }
    internal ChaoReservations IslandSpaces { set => islandNap.Spaces=value; }
    internal void ConfuseOverOffer() => fruitReaction.Confuse();
    internal bool CanAcceptFruit => Chao!=null && fruitReaction.CanAcceptFruit(Chao);
    internal bool AnticipatesFruit => fruitReaction.AnticipatesFruit;
    internal void ClearUpset() => impact.SetShown(0);
    private readonly ChaoMotion motion=new();
    private readonly ChaoDistress distress=new();
    internal bool Distressed=>distress.Busy;
    private GardenActivityAdapter? activityAdapter;
    internal GardenActivityAdapter ActivityAdapter=>activityAdapter ??=new(this,()=>visual,interests,rest,leisure,motion,Data.Id,
        IsInsideTree() ? (GetTree().CurrentScene as GardenGame)?.ActionSession : null);
    internal void EndGardenActions()
    {
        activityAdapter?.Reset();rest.Cancel();islandNap.Cancel(visual);pillar.Cancel();
    }
    internal void CancelItemApproach(Node3D item)=>activityAdapter?.CancelTarget(item);
    internal void PrepareActivityFrame(float dt)
    {
        if(Chao is {} state && GetTree().CurrentScene is GardenGame game)
            ActivityAdapter.Begin(dt,state,game.ActivityContext,Asleep,held || reserved || callRemaining>0 || touch.Active || InFlight,
                game.GardenSocialUses(this),islandNap.IsVisiting || pillar.Active || pillar.RouteRequested || motion.OnCliffRoute || game.GardenWateringUses(this));
        if(Chao!=null && (rising.Active || distress.Busy || motion.Recovering || motion.Airborne || motion.WallClimbing || ImportedChao.Pausing(visual)))
            ActivityAdapter.Coordinator.ProtectTransition("protected physical transition");
    }
    // U.6 FIX: a hatched resident's "held" is a view of the shared carry contract (carrier: the player),
    // like Mori's carrying. Only an unhatched egg, which has no carry contract, keeps an adapter flag;
    // heldTime only drives the held pose.
    private bool eggHeld;
    private bool held => Data.Hatched && Data.Chao!=null ? Data.Chao.Carry.HeldBy(ImportedChao.PlayerCarry) : eggHeld;
    private float heldTime;
    internal bool IsCarried => held;
    internal GardenCourtship? Courtship { get; set; }
    private bool tossed;
    internal ChaoPillarVisit Perch => pillar; // test hook: start a chosen perch directly
    private float napRemaining { get=>autonomy.NapRemaining; set=>autonomy.NapRemaining=value; }
    private ChaoRising rising=>autonomy.Rising;
    private ChaoTouch touch=>autonomy.Touch;
    private bool leapAfterRising { get=>autonomy.LeapAfterRising; set=>autonomy.LeapAfterRising=value; }
    internal bool BeingPetted=>touch.Active;
    internal void ContinuePetting(bool held) => touch.Held=held;
    private AudioStreamPlayer3D swimSound = null!;
    // U.6: the resident's sleep is a view of the shared rest cycle (owner: its ChaoRest executor).
    public bool Asleep
    {
        get=>Data.Chao?.RestCycle.IsSleeping(rest)==true;
        private set{if(Data.Chao is not {} s)return;if(value)s.RestCycle.Enter(rest,ChaoRestKind.Sleep,ChaoRestPhase.Sleeping,rest.GroundRest ? "ground" : "bed");else if(s.RestCycle.IsSleeping(rest))s.RestCycle.Release(rest);}
    }
    internal bool SleepingView => Asleep || islandNap.IsNapping;
    // The garden loop sets its context for the duration of one garden step; a direct call outside
    // that loop (a check driving one resident) is a standalone step of its own.
    internal ChaoSimulationContext? GardenPhysiology { get; set; }
    private readonly ChaoSimulationContext standalonePhysiology=new("resident (direct)",ChaoRestContext.Garden);
    private System.Func<GardenActivityAdapter>? actorView;
    private System.Action<float>? physiologyStep;
    private void StepPhysiology(float dt)
    {
        if(Data.Chao is not {} state)return;
        var context=GardenPhysiology;
        if(context==null){context=standalonePhysiology;context.BeginStep();}
        state.Physiology.Step(context,dt);
    }
    public bool CanReceive => !rising.Active && !touch.Active && !motion.IsSwimmingAt(Position) && Courtship?.IsBlooming(this)!=true && !Asleep && !islandNap.IsNapping && !InFlight && !distress.Busy && !reserved;
    internal bool CanSocialize => SocialReady(false);
    internal bool CanJoinPlay => SocialReady(true);
    internal void PauseForSocial() { interests.Cancel(this,visual); leisure.Cancel(visual); ImportedChao.ClearActionPause(visual); }
    private bool SocialReady(bool forPlay) => Chao?.CanAct==true && CanReceive && !held && !islandNap.IsVisiting &&
        !motion.Airborne && !motion.Recovering && !motion.LeavingPond && !motion.OnCliffRoute &&
        !rest.Requested && (!interests.Busy || forPlay && interests.CanPauseForSocial) &&
        (!leisure.Active || forPlay && leisure.CanPauseForSocial) && !pillar.Active && !fruitReaction.Busy &&
        callRemaining<=0 && petAnimation<=0 && !GardenArt.IsPondWater(Position);
    public bool CanPet => !rising.Active && !motion.IsSwimmingAt(Position) && !Asleep && !islandNap.IsNapping && !InFlight && !held && !reserved && !distress.Busy && Chao?.CanAct==true && (petCooldown<=0 || interests.HasMeal);

    public static Color Pigment(string name) => new(name switch
    {
        "Red"=>"dd605b", "Orange"=>"e99b52", "Yellow"=>"e6ce61", "Green"=>"79b475",
        "Cyan"=>"78cbd4", "Blue"=>"668ce2", "Purple"=>"a481c7", "Pink"=>"eaa6ba",
        "Brown"=>"a37b61", "Gray"=>"a9afb0", "Black"=>"090a0c", _=>"eee5d1"
    });

    public override void _Ready()
    {
        rest.Actor=this;
        rest.ChaoId=Data.Id;
        CollisionLayer=0;
        AddToGroup("GardenChao");
        AddChild(new CollisionShape3D { Position=new(0,.18f,0),Shape=new SphereShape3D { Radius=.17f } });
        swimSound=SwimAudio.Attach(this);
        if (Data.Hatched) MakeHatchling();
        else
        {
            visual=new Node3D(); AddChild(visual);
            DrawShell(visual,Pigment(Data.Color),new(.31f,.43f,.31f),.215f);
        }
    }

    public void Hold(Vector3 at,bool shaking,float dt)
    {
        if (Data.Hatched)
        {
            if (!held)
            {
                // Shared carry contract: this adapter cancels what the resident was doing; the
                // contract wakes the rest once (WakeDisturbed) and owns the Held state.
                Data.Chao!.Carry.PickUp(ImportedChao.PlayerCarry,"Player",()=>
                {
                    activityAdapter?.CancelAction("Picked up by player");
                    GetParent().GetNodeOrNull<WateringCan>("WateringCan")?.Cancel(this);
                    Courtship?.Suspend(this);
                    interests.Cancel(this,visual);
                    pillar.Cancel();motion.StopCliffRoute();swimOuting.End("picked up");
                    rising.Cancel(); touch.Cancel(); ImportedChao.ClearActionPause(visual);
                    wander.ClearRoute("picked up");
                },()=>IsInstanceValid(this));
                distress.PickUp(visual,Data.Chao.Carry.WokeOnPickup);
            }
            else Data.Chao!.Carry.Lifted(ImportedChao.PlayerCarry);
            StepPhysiology(dt);
            distress.Tick(dt);
            (visual.FindChild("MoodOrb",true,false) as EmotionOrb)?.SetDistressed(distress.Upset);
            rest.Cancel(); leisure.Cancel(visual);
            islandNap.Cancel(visual);
            ImportedChao.CloseEyes(visual,false);
            fruitReaction.Interrupt(visual);
            Asleep=false;
            leapAfterRising=false;
        }
        else eggHeld=true;
        if (shaking) ShakeTime+=dt;
        Position=at;
        if (Data.Hatched) { heldTime+=dt; ImportedChao.HeldPose(visual,heldTime); }
        visual.Position=Vector3.Zero;
        visual.Rotation=new(0,0,shaking ? Mathf.Sin(ShakeTime*38)*.25f : 0);
    }

    public void Release(Vector3 impulse,bool thrown)
    {
        eggHeld=false;
        Data.Chao?.Carry.Release(ImportedChao.PlayerCarry,thrown ? "thrown" : "set down");
        velocity=impulse;
        InFlight=true;
        motion.Reset();
        tossed=thrown;
        if (thrown) ChaoPlayerThrow.Begin(Data.Chao,Data.Hatched && Data.Chao!=null,Data.Hatched,distress,impact);
        else impact.BeginFlight();
        Cracked=!Data.Hatched && !thrown && ShakeTime>5;
        visual.Rotation=Vector3.Zero;
        ShakeTime=0;
    }

    public void Call(Vector3 at)
    {
        if (Chao is not { CanAct:true, RespondsToCall:true } || InFlight || reserved || interests.HasMeal ||
            Position.DistanceTo(at)>16) return;
        activityAdapter?.CancelAction("Called by player");
        GetParent().GetNodeOrNull<WateringCan>("WateringCan")?.Cancel(this);
        interests.Cancel(this,visual);
        pillar.Cancel();
        motion.StopCliffRoute();
        if (Asleep || leisure.WatchingSky || islandNap.IsNapping) rising.Begin(visual);
        if (Asleep) leapAfterRising=!rest.GroundRest;
        Data.Chao?.RestCycle.Interrupt(ChaoWakeCause.Command);
        rest.Cancel(); if (!rising.Active) leisure.Cancel(visual); islandNap.Cancel(visual); ImportedChao.CloseEyes(visual,false); Asleep=false;
        callTarget=at; callRemaining=11;
    }

    public void Pet(bool eatingGift=false)
    {
        if ((!CanPet && !eatingGift) || Chao==null) return;
        bool eating=interests.InterruptMeal(this,visual) || eatingGift;
        if (leisure.WatchingSky) rising.Begin(visual);
        leisure.Cancel(visual);
        touch.Begin(Chao,visual,eating);
        roam=0;
        petCooldown=12;
    }

    public bool HasMeal => interests.HasMeal;
    internal void ContinueGivenMeal(FruitTree fruit,FruitMeal progress) => interests.ContinueGivenMeal(fruit,progress);
    public FruitTree? TakeMeal()
    {
        var fruit=interests.TakeMeal(visual,Chao!);
        if (fruit!=null) ShowUpset();
        return fruit;
    }

    public void ReserveForOffer()
    {
        GetParent().GetNodeOrNull<WateringCan>("WateringCan")?.Cancel(this);
        reserved=true;
        islandNap.Cancel(visual);
        rest.Cancel(); leisure.Cancel(visual);
        interests.Cancel(this,visual);
        fruitReaction.Interrupt(visual);
    }
    public void FinishOffer() { reserved=false; roam=0; }
    public void EatPose(float remaining) => ImportedChao.EatPose(visual,remaining);

    public bool Advance(float dt,IEnumerable<FruitTree>? fruitSlots=null,ToyCar? toy=null,Vector3? fruitCarrier=null,
        ToyCar? rattle=null,ToyCar? flute=null,WateringCan? wateringCan=null,IEnumerable<ToyCar>? extraToys=null)
    {
        if(Data.Hatched)PrepareActivityFrame(dt);
        impact.Advance(dt);
        petCooldown=Mathf.Max(0,petCooldown-dt);
        distress.Tick(dt);
        if (visual.FindChild("MoodOrb",true,false) is EmotionOrb orb)
        {
            orb.SetUpset(upset>0);
            orb.SetDistressed(distress.Upset);
        }
        if(Data.Hatched && InFlight)StepPhysiology(dt);
        if (Data.Hatched && !InFlight)
        {
            bool usingGroundRoute=false;
            bool residentChanged=AdvanceChao(dt,fruitSlots,toy,fruitCarrier,rattle,flute,wateringCan,extraToys,ref usingGroundRoute);
            if(!usingGroundRoute && wander.CurrentGoal.HasValue)
                wander.ClearRoute(Asleep ? "sleep" : "another action owns movement");
            return residentChanged;
        }
        if (!InFlight) return false;
        if (tossed && Chao?.CanAct==true)
        {
            if (!distress.ThrowStep(this,visual,ref velocity,dt,hasPond:true,state:Chao)) return false;
            tossed=InFlight=false;
            Data.X=Position.X; Data.Y=Position.Y; Data.Z=Position.Z;
            roam=0;
            return true;
        }
        bool changed=false;
        bool hatchImpact=false;Vector3 hatchNormal=Vector3.Up;
        bool settled=ThrowMotion.Step(this,ref velocity,dt,hit=>
        {
            var surface=hit.GetCollider() is GodotObject body && body.HasMeta("stone") ? ChaoImpactSurface.Stone : ChaoImpactSurface.Ground;
            switch(impact.Contact(Data.Chao,Data.Hatched,tossed,-velocity.Dot(hit.GetNormal()),surface,ExperienceSite()))
            {
                case ChaoImpactOutcome.Hatch:Cracked=hatchImpact=true;hatchNormal=hit.GetNormal();break;
                case ChaoImpactOutcome.Crack:Cracked=true;break;
                case ChaoImpactOutcome.Upset:changed=true;break;
            }
        });
        if(hatchImpact)
        {
            Hatch();tossed=false;impact.BeginFlight();velocity=ThrowMotion.HatchImpulse(hatchNormal);InFlight=true;
            Data.X=Position.X;Data.Y=Position.Y;Data.Z=Position.Z;return true;
        }
        if (!settled)
        {
            if (Data.Hatched) visual.Rotation=new(.25f,0,Mathf.Sin(roam*21)*.21f);
            roam+=dt;
            return changed;
        }
        InFlight=false;impact.FlightEnded();
        if (!tossed && Data.Hatched)
        {
            distress.PutDown();
            Courtship?.PutDown(this);
        }
        tossed=false;
        Data.X=Position.X; Data.Y=Position.Y; Data.Z=Position.Z;
        if (Cracked && !Data.Hatched) Hatch();
        roam=0;
        return true;
    }

    public void AdvanceGrowth(float dt)
    {
        if(!Data.Hatched)
        {
            if(held || InFlight)return;
            Data.Chao ??= CreateNewborn(true);
            if(Data.Chao.AdvanceLife(dt))Hatch();
            return;
        }
        if(Data.Chao is not {} state)return;
        ImportedChao.ApplyDevelopment(visual,state);
        bool wasEgg=state.IsEgg,wasCocoon=state.InCocoon;string form=state.Form;
        if(!state.AdvanceLife(dt))return;
        if(!wasEgg && !wasCocoon && state.CanAct && state.Form!="seed" && form==state.Form){ImportedChao.ApplyDevelopment(visual,state);return;}
        if(wasEgg && !state.IsEgg && GetTree().CurrentScene is GardenGame game)game.LeaveEggShells(this,Data.Color,false);
        RefreshArt();
    }

    private bool AdvanceChao(float dt,IEnumerable<FruitTree>? fruitSlots,ToyCar? toy,Vector3? fruitCarrier,ToyCar? rattle,ToyCar? flute,WateringCan? wateringCan,IEnumerable<ToyCar>? extraToys,ref bool usingGroundRoute)
    {
        var state=Data.Chao!;
        ImportedChao.ApplyDevelopment(visual,state);
        if (nameLabel!=null) nameLabel.Text=state.Name;
        voice.Step(visual,state,Asleep || islandNap.IsNapping,dt,reserved || Courtship?.IsPaired(this)==true);
        var toys=extraToys ?? new[]{toy,rattle,flute}.OfType<ToyCar>();
        var frame=new ChaoAutonomyContext(this,visual,actorView ??=()=>ActivityAdapter,state,Data.Id,
            IsInsideTree() ? GetTree().CurrentScene as GardenGame : null,GetParent() as Node3D ?? this,
            fruitSlots ?? Enumerable.Empty<FruitTree>(),toys,fruitCarrier,wateringCan,Courtship,Data.Color,
            motion,distress,impact,swimSound,physiologyStep ??=StepPhysiology,reserved,GD.Randf);
        if (autonomy.StepFrame(frame,dt,out bool inWater)) return false;
        if (Asleep)
        {
            if (!rest.KeepSupport(this, motion, state, visual, dt, sleeping:true))
            {
                leapAfterRising=false;
                napRemaining=0;
                sleepDelay=18;
                return false;
            }
            using(var pose=ImportedChao.AuthorizeSleep(visual,rest,()=>Asleep))
                if(pose.Granted)ImportedChao.SleepPose(visual,ChaoRest.MinimumSleep-napRemaining,state.Manners);
            napRemaining-=dt;
            if (ChaoRestPolicy.WakesNaturally(napRemaining,state.Energy))
            {
                bool ground=rest.GroundRest; rest.Wake(state); rising.Begin(visual); leapAfterRising=!ground; sleepDelay=18;
            }
            return false;
        }
        if (ImportedChao.StepActionPause(visual,dt)) return false;
        if (!motion.Airborne && !islandNap.IsVisiting && !pillar.Active && Courtship?.Sit(this,visual,state,Data.Color,(Node3D)GetParent(),dt)==true)
        {
            rest.Cancel(); leisure.Cancel(visual);
            return false;
        }
        ActivityAdapter.Select(!motion.Airborne && !motion.LeavingPond && !inWater && callRemaining<=0);
        if(GetTree().CurrentScene is GardenGame ownerGame && ownerGame.GardenSocialUses(this))return false;
        bool coordinatedLeisure=ActivityAdapter.Allows(ChaoActivity.Leisure);
        // A rock route chosen at the last stroll decision (ChaoPillarVisit.TryChoose) starts here.
        bool perchTime=coordinatedLeisure || ActivityAdapter.Allows(ChaoActivity.Wander);
        bool startCliff=perchTime && pillar.RouteRequested && !motion.OnCliffRoute && callRemaining<=0 && !inWater && !motion.Airborne &&
            !motion.LeavingPond && !islandNap.IsVisiting && !rest.Requested && !leisure.Active && !pillar.Active && state.Energy>=ChaoRestPolicy.CliffRouteMinimum;
        Vector3? cliff=callRemaining>0 ? null : motion.CliffTarget(Position,dt,startCliff);
        if (startCliff && cliff!=null)
        {
            pillar.RouteStarted();
            interests.Cancel(this,visual);
            wateringCan?.Cancel(this);
        }
        // A Leisure swim owns the Chao until it is back on the shore (see ChaoSwimOuting).
        if (cliff==null && swimOuting.Active)
        {
            if (callRemaining>0) swimOuting.End("called by the player");
            else
            {
                if (!coordinatedLeisure) swimOuting.Leave(state); // another need wins: swim out calmly
                var aim=swimOuting.Target(Position,inWater,state,dt);
                var toward=aim-Position; toward.Y=0;
                bool swimMoving=motion.Step(this,toward,state,false,inWater,dt,true,out bool swimLanding,allowIslandDrift:false);
                inWater=motion.IsSwimmingAt(Position);
                bool swimmer=ChaoTraversalProfile.CanSwim(state);
                if (swimMoving || inWater) gait+=dt*(inWater && !swimmer ? 5.2f : Mathf.Clamp(motion.GroundSpeed*9,4,19));
                ImportedChao.MovePose(visual,gait,swimMoving,inWater,swimmer,motion.Sprinting,motion.Airborne,motion.GuidedFlight);
                SwimAudio.Paddle(swimSound,dt,inWater && (swimMoving || !swimmer),ref autonomy.SwimBeat);
                if (swimOuting.Finished(Position,inWater)) { swimOuting.ArrivedOnShore(); roam=0; }
                return swimLanding;
            }
        }
        if (cliff==null && wateringCan?.Step(this,visual,state,motion,dt,coordinatedLeisure && callRemaining<=0 && !rest.Requested && !islandNap.IsVisiting && !leisure.Active)==true)
            return false;
        if (pillar.Active && pillar.Step(this,visual,state,motion,dt)) return false;
        bool canChoose=coordinatedLeisure && !motion.Airborne && !motion.LeavingPond && !inWater && callRemaining<=0 &&
            !rest.Requested && !islandNap.IsVisiting && !leisure.Active;
        if (cliff==null && interests.Step(this,visual,state,motion,dt,false,fruitSlots ?? Enumerable.Empty<FruitTree>(),
            toys,out bool fed))
            return fed;
        if (cliff==null && !motion.LeavingPond && fruitReaction.Step(this,visual,state,motion,fruitCarrier,dt)) return false;
        callRemaining=Mathf.Max(0,callRemaining-dt);
        bool called=callRemaining>0 && Position.DistanceTo(callTarget)>1.2f;
        if (cliff==null && (islandNap.IsVisiting || (coordinatedLeisure && !motion.LeavingPond && !called && !rest.Requested && !leisure.Active)) && islandNap.Step(this,visual,state,motion,dt)) return false;
        // A raised place to climb (and maybe fly from) competes with the other free-time choices:
        // character, needs and skills decide (ChaoPerchChoice), one decision every few seconds.
        bool perchFree=perchTime && !motion.Airborne && !motion.LeavingPond && !inWater && callRemaining<=0 &&
            !rest.Requested && !islandNap.IsVisiting && !leisure.Active && !interests.Busy && !swimOuting.Active;
        // A chosen rock route starts next frame (startCliff); nothing else begins in between.
        if (cliff==null && !called && perchFree && pillar.TryChoose(this,state,motion,GD.Randf)!=null) return false;
        Vector3 beforeRest=Position;
        if (cliff==null && !motion.Airborne && !motion.LeavingPond && !inWater && !called && rest.Step(this,state,dt,out bool arrived,visual))
        {
            var travel=Position-beforeRest; travel.Y=0;
            bool walking=!arrived && travel.Length()>dt*.075f;
            if (walking) gait+=dt*12;
            if (!rest.HandlesPose && !arrived)
            {
                ImportedChao.MovePose(visual,gait,walking,false,false,false,false,false);
            }
            if (arrived)
            {
                Asleep=true; napRemaining=ChaoRest.MinimumSleep;
                using var pose=ImportedChao.AuthorizeSleep(visual,rest,()=>Asleep);
                if(pose.Granted)ImportedChao.SleepPose(visual,manners:state.Manners);
            }
            return false;
        }
        sleepDelay-=dt;
        // Autonomous rest requests now come exclusively from the coordinator.
        if (cliff==null && !motion.Airborne && !motion.LeavingPond && !inWater &&
            leisure.Step(this,visual,state,motion,dt,coordinatedLeisure && !called && !rest.Requested && !islandNap.IsVisiting && !pillar.Active && !interests.Busy))
            return false;
        roam-=dt;
        if (roam<=0 && cliff==null && !called && coordinatedLeisure && !inWater && swimOuting.TryStart(state,GD.Randf,binding:ActivityAdapter.Individual)) return false;
        if (roam<=0)
        {
            var pick=wander.Pick(this,Position,4.7f);
            wanderTarget=pick.Goal;
            motion.ClearBlocked();
            // No safe goal: stand briefly, then look again; never fake movement.
            roam=pick.Found ? 4.6f+GD.Randf()*2 : 1.5f+GD.Randf();
        }
        bool ordinaryWalk=!called && cliff==null && !inWater && !motion.LeavingPond && !motion.Airborne;
        if(ordinaryWalk && ActivityAdapter.Allows(ChaoActivity.Wander) && GetTree().CurrentScene is GardenGame pauseGame &&
            wanderPause.Step(state,Data.Id,new Vector2(Position.X-wanderTarget.X,Position.Z-wanderTarget.Z).Length()<.35f,pauseGame.CurrentGardenSeconds))
        {ActivityAdapter.PauseWander();usingGroundRoute=true;motion.Step(this,Vector3.Zero,state,false,false,dt,false,out _);ImportedChao.MovePose(visual,gait,false,false,false,false,false,false);return false;}
        var ordinaryGoal=ordinaryWalk && GetTree().CurrentScene is GardenGame game ? game.SocialWanderGoal(this,visual,state,Data.Id,wanderTarget,wander) : wanderTarget;
        Vector3 goal=cliff ?? (called ? callTarget : ordinaryGoal);
        var exit=motion.RouteOffUpperPlatform(Position,goal);
        usingGroundRoute=(ordinaryWalk || called && !inWater && !motion.LeavingPond && !motion.Airborne && cliff==null) && exit==goal;
        Vector3 target=usingGroundRoute ? wander.Next(this,goal,called ? .55f : .05f,retryAfterCooldown:called) : exit;
        Vector3 offset=target-Position; offset.Y=0;
        bool wantsGround=usingGroundRoute && !offset.IsZeroApprox();
        bool swimming=ChaoTraversalProfile.CanSwim(state);
        if (cliff==null && !inWater)
        {
            if(usingGroundRoute || exit!=goal)offset=wander.Steer(this,offset,dt);
            offset=ChaoMotion.AvoidNeighbors(this,offset);
        }
        // The walk across the lawn to the foot of the rocks is ordinary ground: same local obstacle
        // and neighbour avoidance (the trail marker post, the bed, trees), not a straight press.
        else if (motion.CliffApproach && !inWater){offset=wander.Steer(this,offset,dt);offset=ChaoMotion.AvoidNeighbors(this,offset);}
        bool moving=motion.Step(this,offset,state,ChaoPlayerCall.Runs(ChaoActionContext.Garden,called,false,offset.Length()),inWater,dt,true,out bool hardLanding,allowIslandDrift:!called);
        if(usingGroundRoute)
        {
            var routeStatus=wander.Track(this,target,wantsGround,dt,ChaoWalkingPace.Evaluate(state.Run,state.RunAbility,false));
            if(!called)
            {
                ActivityAdapter.ObserveWander(wander.CurrentGoal,routeStatus,wander.Replans);
                if(routeStatus==WanderStatus.Failed)roam=0;
            }
        }
        if(motion.Airborne || motion.WallClimbing || motion.IsSwimmingAt(Position))usingGroundRoute=false;
        inWater=motion.IsSwimmingAt(Position);
        if (moving || inWater) gait+=dt*(inWater && !swimming ? 5.2f : Mathf.Clamp(motion.GroundSpeed*9,4,19));
        ImportedChao.MovePose(visual,gait,moving,inWater,swimming,motion.Sprinting,motion.Airborne,motion.GuidedFlight);
        motion.PoseClimb(visual);
        SwimAudio.Paddle(swimSound,dt,inWater && (moving || !swimming),ref autonomy.SwimBeat);
        return impact.Landing(state,hardLanding,hardLanding ? ExperienceSite() : null);
    }
    // U.7: where a physical event of this resident happened (a perch visit names its perch).
    private ChaoExperienceSite? ExperienceSite()=>Data.Chao is {} chao ? ChaoExperience.SiteAt(chao,Position.X,Position.Y,Position.Z,pillar.ExperienceSource) : null;

    private void Hatch()
    {
        if(Data.Hatched)return;
        Data.Hatched=true;
        Data.Chao?.Hatch();
        if(GetTree().CurrentScene is GardenGame game)game.LeaveEggShells(this,Data.Color,false);
        visual.QueueFree();
        MakeHatchling();
    }

    public static void DrawShell(Node3D parent,Color color,Vector3 size,float height)
    {
        var shell=GardenArt.Ball(parent,new(0,height,0),size,Godot.Colors.White);
        shell.MaterialOverride=ShellMaterial(color);
    }

    internal static ShaderMaterial ShellMaterial(Color color)
    {
        var material=new ShaderMaterial { Shader=new Shader { Code="""
            shader_type spatial;
            uniform vec4 shell_color : source_color;
            void fragment() {
                vec2 cell=UV*vec2(7.0,4.0);
                cell.x+=mod(floor(cell.y),2.0)*.5;
                float spot=1.0-smoothstep(.165,.19,length(fract(cell)-.5));
                float band=smoothstep(.14,.21,UV.y)*(1.0-smoothstep(.75,.88,UV.y));
                ALBEDO=mix(shell_color.rgb,shell_color.rgb*.64,spot*band);
                ROUGHNESS=.88;
            }
            """ } };
        material.SetShaderParameter("shell_color",color);
        return material;
    }

    public void Park(Vector3 at)
    {
        interests.Cancel(this,visual);
        interests.Reconsider();
        rest.Cancel(); leisure.Cancel(visual);
        islandNap.Cancel(visual);
        pillar.Cancel();
        motion.Reset();
        Asleep=false;
        InFlight=false; Cracked=false; velocity=Vector3.Zero; roam=0;
        Position=at; Data.X=at.X; Data.Y=at.Y; Data.Z=at.Z;
    }

    public static void ShellBurst(Node3D parent,Color color,bool sparkles=false)
    {
        var shell=new CpuParticles3D
        {
            Position=Vector3.Up*.18f, OneShot=true, Emitting=false, Explosiveness=1,
            Amount=18, Lifetime=.72f, Direction=Vector3.Up, Spread=74, Gravity=new(0,-5.5f,0),
            InitialVelocityMin=.7f,InitialVelocityMax=2.25f,
            Mesh=new BoxMesh { Size=sparkles ? new(.028f,.028f,.028f) : new(.052f,.024f,.073f),
                Material=GardenArt.Material(color,sparkles) }
        };
        parent.AddChild(shell);
        shell.Finished += shell.QueueFree;
        shell.Emitting=true;
    }

    // preserve: an acting Chao stays an acting Chao (form or stage edited). Its executors, actions,
    // pose authority and paw contacts carry on with the new model; only a change of what the
    // body is (egg, hatching, death) ends what it was doing.
    public void RefreshArt(bool preserve=false)
    {
        if(!preserve)
        {
            activityAdapter?.CancelAction("Physical state changed");
            interests.Cancel(this,visual);leisure.Cancel(visual);rest.Cancel();islandNap.Cancel(visual);pillar.Cancel();rising.Cancel();touch.Cancel();
            fruitReaction.Interrupt(visual);distress.Reset();motion.Reset();Asleep=false;reserved=false;napRemaining=callRemaining=0;
            if(GetTree().CurrentScene is GardenGame game)game.CancelLifeActivities(this);
        }
        var previousArt=visual;
        RemoveChild(previousArt);
        if (nameLabel!=null)
        {
            var label=nameLabel.GetParent();
            RemoveChild(label);
            label.QueueFree();
        }
        MakeHatchling();
        ImportedChao.RebindPresentation(previousArt,visual,preserveInteraction:preserve);
        if(Data.Chao is {} state)ImportedChao.BindPresentation(visual,state,id:Data.Id);
        previousArt.QueueFree();
    }

    private PetState CreateNewborn(bool egg)
    {
        var state=new PetState { Name=Data.Color+" Chao",GardenEggs=new(),IsEgg=egg,EggSeconds=egg ? 28 : 0,
            LikesToyCars=Data.Color is "Red" or "Yellow" or "White" or "Black",
            Sociability=(int)GD.RandRange(15,90),ActivityPreference=(int)GD.RandRange(1,5),
            Clumsy=GD.Randf()<.2f,Dexterous=GD.Randf()<.2f };
        state.InitializeFreshStatistics();state.InitializeFreshPersonality();return state;
    }

    private void MakeHatchling()
    {
        Data.Chao ??= CreateNewborn(false);
        visual=BuildChaoArt(this,Data.Chao,Data.Color);
        nameLabel=GardenArt.Sign(this,Data.Chao.Name,new(0,.63f,0),GardenArt.Cream);
    }

    internal static Node3D BuildChaoArt(Node3D parent,PetState state,string color)
    {
        if(state.IsEgg)
        {var eggArt=new Node3D();parent.AddChild(eggArt);DrawShell(eggArt,Pigment(color),new(.31f,.43f,.31f),.215f);return eggArt;}
        var art=state.CanAct ? ImportedChao.Build(parent,state.Form) : GardenArt.LifeShell(parent,state.IsEgg);
        if(color=="Default"){ImportedChao.ApplyDevelopment(art,state);return art;}
        ImportedChao.ApplyDevelopment(art,state);
        var bodyPaint=GardenArt.Material(Pigment(color));
        if (color=="Black")
        {
            bodyPaint.EmissionEnabled=true;
            bodyPaint.Emission=new Color("343743");
            bodyPaint.EmissionEnergyMultiplier=.19f;
        }
        foreach (var mesh in art.FindChildren("*","MeshInstance3D",true,false))
        {
            if (mesh is not MeshInstance3D part || part.GetParent() is EmotionOrb) continue;
            string name=part.Name;
            if (name.Contains("Eye"))
            {
                if (color=="Black") AddEyeRim(part);
                continue;
            }
            if (!ImportedChao.IsWingMesh(name)) part.MaterialOverride=bodyPaint;
        }
        return art;
    }

    private static void AddEyeRim(MeshInstance3D eye)
    {
        var center=eye.GetAabb().GetCenter();
        var scale=new Vector3(1.16f,1.12f,1);
        var rim=new MeshInstance3D { Mesh=eye.Mesh, Scale=scale,
            Position=center-center*scale-Vector3.Back*.002f,
            MaterialOverride=GardenArt.Material(new Color("e0d7c6")) };
        eye.AddChild(rim);
    }
}
