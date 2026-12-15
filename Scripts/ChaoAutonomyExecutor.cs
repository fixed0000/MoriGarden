using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// U.8.1: the autonomy loop of one Chao, one instance per Chao. It owns the autonomous executors and
// their timers; the owner passes everything else in ChaoAutonomyContext each frame. There is no
// "Mori" or "resident" branch in here: differences come from the context.
//
// The order of steps is EXACTLY the resident's order before U.8.1 (GardenEgg.AdvanceChao), line for
// line; the canonical order of the U.8.0 audit (§7) comes only in U.8.2–U.8.3. Places where Mori's loop
// still differs are marked "// U.8.3" with the row of the U.8.0 table.
internal sealed class ChaoAutonomyExecutor
{
    // Construction order matters: ChaoPillarVisit and ChaoLeisure draw GD.Randf in their field
    // initializers (perch rest and decideIn, leisure delay). This is the order GardenEgg created them in.
    internal readonly ChaoInterests Interests=new();
    internal readonly ChaoPillarVisit Perch=new();
    internal readonly ChaoWander Wander=new();
    internal readonly ChaoSwimOuting SwimOuting=new();
    internal readonly ChaoWanderPause WanderPause=new();
    internal readonly ChaoLeisure Leisure=new();
    internal readonly ChaoRest Rest=new();
    internal readonly IslandNap IslandNap=new();
    internal readonly FruitReaction FruitReaction=new();
    internal readonly ChaoRising Rising=new();
    internal readonly ChaoTouch Touch=new();

    // Loop timers. roam: time to the next wander decision (also the wobble clock of a flight);
    // gait: walk-cycle phase; callRemaining/callTarget: an answered player call.
    internal float Roam, Gait, SleepDelay=14, CallRemaining, PetAnimation, NapRemaining, SwimBeat;
    internal Vector3 CallTarget, WanderTarget;
    internal bool LeapAfterRising;

    // Step 1–9 of the frame: physiology, distress, perch clock, rising, touch, toys, recovery,
    // displaced rest. True: the frame ends here (the owner returns "no change").
    internal bool StepFrame(in ChaoAutonomyContext c,float dt,out bool inWater)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;
        inWater=false;
        if (c.Reserved || c.Courtship?.IsPaired(body)==true) { c.StepPhysiology(dt); return true; }
        c.StepPhysiology(dt);
        if (!state.CanAct || c.Distress.HoldPose(visual,state,dt)) return true;
        Perch.Tick(body,motion,dt);
        inWater=motion.IsSwimmingAt(body.Position);
        if (Rising.Active)
        {
            if (LeapAfterRising && !Rest.KeepSupport(body, motion, state, visual, dt, sleeping:false))
            {
                LeapAfterRising=false;
                Rising.Cancel();
                Rest.Cancel(ChaoActionOutcome.Interrupted,"Rising interrupted by loss of support");
                return true;
            }
            Rising.Step(visual,dt);
            if(!Rising.Active)Rest.FinishWake();
            if (!Rising.Active && LeapAfterRising) { LeapAfterRising=false; motion.LeapFromBed(body,state); }
            return true;
        }
        if (Touch.Step(visual,dt)) return true;
        if (c.Toys.Any(item=>item.PlayPose(body,visual))) return true;
        if (!inWater && motion.Recover(visual,dt)) return true;
        if (PetAnimation>0)
        {
            PetAnimation=Mathf.Max(0,PetAnimation-dt);
            visual.Rotation=new(0,0,Mathf.Sin(PetAnimation*22)*.10f);
            return true;
        }
        if (Rest.StepDisplaced(body, motion, state, visual, dt)) return true;
        return false;
    }

    // The sleep of this Chao is a view of the shared rest cycle (owner: its ChaoRest executor, U.6).
    internal bool IsAsleep(PetState? state)=>state?.RestCycle.IsSleeping(Rest)==true;
    internal void SetAsleep(PetState? state,bool value)
    {
        if(state is not {} s)return;
        if(value)s.RestCycle.Enter(Rest,ChaoRestKind.Sleep,ChaoRestPhase.Sleeping,Rest.GroundRest ? "ground" : "bed");
        else if(s.RestCycle.IsSleeping(Rest))s.RestCycle.Release(Rest);
    }

    // Sleep in place: keep the support, hold the pose, wake naturally. True: the frame ends here.
    internal bool StepSleep(in ChaoAutonomyContext c,float dt)
    {
        var state=c.State;var visual=c.Visual;
        if (!IsAsleep(state)) return false;
        if (!Rest.KeepSupport(c.Owner, c.Motion, state, visual, dt, sleeping:true))
        {
            LeapAfterRising=false;
            NapRemaining=0;
            SleepDelay=18;
            return true;
        }
        using(var pose=ImportedChao.AuthorizeSleep(visual,Rest,()=>IsAsleep(state)))
            if(pose.Granted)ImportedChao.SleepPose(visual,ChaoRest.MinimumSleep-NapRemaining,state.Manners);
        NapRemaining-=dt;
        if (ChaoRestPolicy.WakesNaturally(NapRemaining,state.Energy))
        {
            bool ground=Rest.GroundRest; Rest.Wake(state); Rising.Begin(visual); LeapAfterRising=!ground; SleepDelay=18;
        }
        return true;
    }

    // Island nap (visit, nap, walk back). True: the frame ends here.
    internal bool StepIslandNap(in ChaoAutonomyContext c,float dt,bool noCliff,bool coordinatedLeisure,bool called)=>
        noCliff && (IslandNap.IsVisiting || (coordinatedLeisure && !c.Motion.LeavingPond && !called && !Rest.Requested && !Leisure.Active)) &&
        IslandNap.Step(c.Owner,c.Visual,c.State,c.Motion,dt);

    // Walk to the bed or a ground spot and lie down (requests come from the coordinator).
    // True: the frame ends here.
    internal bool StepRest(in ChaoAutonomyContext c,float dt,bool noCliff,bool inWater,bool called)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;
        Vector3 beforeRest=body.Position;
        if (!(noCliff && !motion.Airborne && !motion.LeavingPond && !inWater && !called && Rest.Step(body,state,dt,out bool arrived,visual)))
            return false;
        var travel=body.Position-beforeRest; travel.Y=0;
        bool walking=!arrived && travel.Length()>dt*.075f;
        if (walking) Gait+=dt*12; // U.8.3 (row 9): Mori's rest walk advances the gait by dt*6
        if (!Rest.HandlesPose && !arrived)
        {
            ImportedChao.MovePose(visual,Gait,walking,false,false,false,false,false);
        }
        if (arrived)
        {
            SetAsleep(state,true); NapRemaining=ChaoRest.MinimumSleep;
            using var pose=ImportedChao.AuthorizeSleep(visual,Rest,()=>IsAsleep(state));
            if(pose.Granted)ImportedChao.SleepPose(visual,manners:state.Manners);
        }
        return true;
    }

    // Action pause, courtship seat, coordinator choice, social ownership, rock route start.
    // True: the frame ends here.
    internal bool StepChoice(in ChaoAutonomyContext c,float dt,bool inWater,out bool coordinatedLeisure,out bool perchTime,out Vector3? cliff)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;
        coordinatedLeisure=perchTime=false;cliff=null;
        if (ImportedChao.StepActionPause(visual,dt)) return true;
        // U.8.3 (row 25): courtship stays outside the U.4 cycle (designer decision 10).
        if (!motion.Airborne && !IslandNap.IsVisiting && !Perch.Active && c.Courtship?.Sit(body,visual,state,c.Color,c.World,dt)==true)
        {
            Rest.Cancel(); Leisure.Cancel(visual);
            return true;
        }
        // U.8.3 (row 22): the coordinator's free-time set differs (Mori: swim outing; resident: watering can).
        c.Actor().Select(!motion.Airborne && !motion.LeavingPond && !inWater && CallRemaining<=0);
        if(c.Garden?.GardenSocialUses(body)==true)return true;
        coordinatedLeisure=c.Actor().Allows(ChaoActivity.Leisure);
        // A rock route chosen at the last stroll decision (ChaoPillarVisit.TryChoose) starts here.
        perchTime=coordinatedLeisure || c.Actor().Allows(ChaoActivity.Wander);
        bool startCliff=perchTime && Perch.RouteRequested && !motion.OnCliffRoute && CallRemaining<=0 && !inWater && !motion.Airborne &&
            !motion.LeavingPond && !IslandNap.IsVisiting && !Rest.Requested && !Leisure.Active && !Perch.Active && state.Energy>=ChaoRestPolicy.CliffRouteMinimum;
        cliff=CallRemaining>0 ? null : motion.CliffTarget(body.Position,dt,startCliff);
        if (startCliff && cliff!=null)
        {
            Perch.RouteStarted();
            Interests.Cancel(body,visual);
            c.WateringCan?.Cancel(body);
        }
        return false;
    }

    // Watering can, perch visit, interests (food and toys), reaction to the player's fruit.
    // True: the frame ends here with the owner's result in "result".
    internal bool StepCareAndInterests(in ChaoAutonomyContext c,float dt,bool noCliff,bool coordinatedLeisure,bool inWater,out bool result)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;
        result=false;
        if (noCliff && c.WateringCan?.Step(body,visual,state,motion,dt,coordinatedLeisure && CallRemaining<=0 && !Rest.Requested && !IslandNap.IsVisiting && !Leisure.Active)==true)
            return true;
        if (Perch.Active && Perch.Step(body,visual,state,motion,dt)) return true;
        bool canChoose=coordinatedLeisure && !motion.Airborne && !motion.LeavingPond && !inWater && CallRemaining<=0 &&
            !Rest.Requested && !IslandNap.IsVisiting && !Leisure.Active;
        if (noCliff && Interests.Step(body,visual,state,motion,dt,false,c.FruitSlots,
            c.Toys,out bool fed))
        {result=fed;return true;}
        if (noCliff && !motion.LeavingPond && FruitReaction.Step(body,visual,state,motion,c.FruitCarrier,dt)) return true;
        return false;
    }

    // A Leisure swim owns the Chao until it is back on the shore (see ChaoSwimOuting).
    // True: the frame ends here with the landing result in "result".
    internal bool StepSwimOuting(in ChaoAutonomyContext c,float dt,bool noCliff,bool coordinatedLeisure,ref bool inWater,out bool result)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;
        result=false;
        if (!(noCliff && SwimOuting.Active)) return false;
        // U.8.3 (rows 6, 15): a call ends the swim; Mori's swim (swimmingTrip) has its own end rule.
        if (CallRemaining>0) { SwimOuting.End("called by the player"); return false; }
        if (!coordinatedLeisure) SwimOuting.Leave(state); // another need wins: swim out calmly
        var aim=SwimOuting.Target(body.Position,inWater,state,dt);
        var toward=aim-body.Position; toward.Y=0;
        bool swimMoving=motion.Step(body,toward,state,false,inWater,dt,true,out bool swimLanding,allowIslandDrift:false);
        inWater=motion.IsSwimmingAt(body.Position);
        bool swimmer=ChaoTraversalProfile.CanSwim(state);
        if (swimMoving || inWater) Gait+=dt*(inWater && !swimmer ? 5.2f : Mathf.Clamp(motion.GroundSpeed*9,4,19));
        ImportedChao.MovePose(visual,Gait,swimMoving,inWater,swimmer,motion.Sprinting,motion.Airborne,motion.GuidedFlight);
        SwimAudio.Paddle(c.SwimSound,dt,inWater && (swimMoving || !swimmer),ref SwimBeat);
        if (SwimOuting.Finished(body.Position,inWater)) { SwimOuting.ArrivedOnShore(); Roam=0; }
        result=swimLanding;
        return true;
    }

    // The answered call counts down; "called" while the Chao is still away from the call point.
    // U.8.3 (rows 15, 16): Mori follows the live player for 12 s and counts down after leisure.
    internal bool CountCall(in ChaoAutonomyContext c,float dt)
    {
        CallRemaining=Mathf.Max(0,CallRemaining-dt);
        return CallRemaining>0 && c.Owner.Position.DistanceTo(CallTarget)>1.2f;
    }

    // A raised place to climb (and maybe fly from) competes with the other free-time choices:
    // character, needs and skills decide (ChaoPerchChoice), one decision every few seconds.
    // A chosen rock route starts next frame (startCliff); nothing else begins in between.
    // True: the frame ends here.
    internal bool StepPerchChoice(in ChaoAutonomyContext c,bool noCliff,bool called,bool perchTime,bool inWater)
    {
        var motion=c.Motion;
        bool perchFree=perchTime && !motion.Airborne && !motion.LeavingPond && !inWater && CallRemaining<=0 &&
            !Rest.Requested && !IslandNap.IsVisiting && !Leisure.Active && !Interests.Busy && !SwimOuting.Active;
        return noCliff && !called && perchFree && Perch.TryChoose(c.Owner,c.State,motion,c.Random)!=null;
    }

    // Leisure places (sky, view, route). Autonomous rest requests come only from the coordinator.
    // True: the frame ends here.
    internal bool StepLeisure(in ChaoAutonomyContext c,float dt,bool noCliff,bool inWater,bool coordinatedLeisure,bool called)
    {
        var motion=c.Motion;
        return noCliff && !motion.Airborne && !motion.LeavingPond && !inWater &&
            Leisure.Step(c.Owner,c.Visual,c.State,motion,dt,coordinatedLeisure && !called && !Rest.Requested && !IslandNap.IsVisiting && !Perch.Active && !Interests.Busy);
    }

    // A Leisure swim may start when the wander timer runs out.
    // U.8.3 (row 6): Mori starts its swim before picking the wander goal, from the garden zone only.
    internal bool TryStartSwim(in ChaoAutonomyContext c,bool noCliff,bool called,bool coordinatedLeisure,bool inWater)=>
        Roam<=0 && noCliff && !called && coordinatedLeisure && !inWater && SwimOuting.TryStart(c.State,c.Random,binding:c.Actor().Individual);
}
