using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// U.8.1: the autonomy loop of one Chao, one instance per Chao. It owns the autonomous executors and
// their timers; the owner passes everything else in ChaoAutonomyContext each frame. There is no
// "Mori" or "resident" branch in here: differences come from the context.
// U.8.2: Mori runs on it too (GardenGame.moriAutonomy). Its remaining differences are the switches of
// ChaoAutonomyVariant (defaults: the resident), set in one place (GardenGame.MoriRules).
//
// The order of steps is EXACTLY the resident's order before U.8.1 (GardenEgg.AdvanceChao), line for
// line; the canonical order of the U.8.0 audit (§7) comes only in U.8.2–U.8.3. Places where Mori's loop
// still differs are marked "// U.8.3" with the row of the U.8.0 table.
internal sealed class ChaoAutonomyExecutor
{
    // Construction order matters: ChaoPillarVisit and ChaoLeisure draw GD.Randf in their field
    // initializers (perch rest and decideIn, leisure delay); the others draw nothing. GardenEgg created
    // the perch first, GardenGame created Mori's leisure first (U.8.2: see the constructor).
    internal readonly ChaoInterests Interests=new();
    internal readonly ChaoPillarVisit Perch;
    internal readonly ChaoWander Wander=new();
    internal readonly ChaoSwimOuting SwimOuting=new();
    internal readonly ChaoWanderPause WanderPause=new();
    internal readonly ChaoLeisure Leisure;
    internal readonly ChaoRest Rest=new();
    internal readonly IslandNap IslandNap=new();
    internal readonly FruitReaction FruitReaction=new();
    internal readonly ChaoRising Rising=new();
    internal readonly ChaoTouch Touch=new();

    // U.8.3 (RNG order): the order of the two draws at construction. Resident: perch, then leisure
    // (GardenEgg); Mori: leisure, then perch (GardenGame field order). Goes away with the U.8.3 baseline.
    internal ChaoAutonomyExecutor(bool leisureDrawsFirst=false)
    {
        if(leisureDrawsFirst){Leisure=new();Perch=new();}
        else{Perch=new();Leisure=new();}
    }

    // Loop state. Roam: time to the next wander decision (also the wobble clock of a flight);
    // Gait: walk-cycle phase; CallRemaining/CallTarget: an answered player call (Following: Mori's
    // live-call view); SwimmingTrip/LeavingWater: Mori's swim trip (U.8.3 row 6). SwimTime and
    // Decisions only keep the storage of Mori's old swimTime/activity, which checks still write and
    // nothing reads (U.8.2е). The resident owner changes them only through the narrow commands below;
    // GardenGame keeps Mori's old field names as views of them (checks and probes read them by name).
    internal float Roam, Gait, CallRemaining, NapRemaining, SwimBeat, SwimTime;
    internal Vector3 CallTarget, WanderTarget;
    internal bool LeapAfterRising, Following, SwimmingTrip, LeavingWater;
    internal int Decisions;

    // ---- Commands and views for the owner's player-interaction layer (logic unchanged, U.8.1). ----
    internal bool Called=>CallRemaining>0;
    internal Vector3 WanderGoal=>WanderTarget;
    internal float GaitPhase=>Gait;
    internal void SetWanderGoal(Vector3 goal,float seconds){WanderTarget=goal;Roam=seconds;}
    // Decide the next wander step at once (after petting, an offer, a landing or parking).
    // U.8.3 (row 19): the wait after a set-down differs (Mori 3 s, resident 0, companion 1.2 s).
    internal void RestartWander()=>Roam=0;
    // Flight wobble clock of a thrown or dropped body (reuses the wander timer, as before).
    internal float FlightWobble(float dt){float clock=Roam;Roam+=dt;return clock;}
    // U.8.3 (row 15): the resident answers for 11 s and walks to the fixed call point.
    internal void BeginCall(Vector3 at,float seconds){CallTarget=at;CallRemaining=seconds;}
    internal void SetLeapAfterRising(bool leap)=>LeapAfterRising=leap;
    internal void ClearCallAndNap(){NapRemaining=CallRemaining=0;}
    // Lie down now (arrival at the rest spot; sleep fixtures of the checks).
    internal void FallAsleep(PetState? state){SetAsleep(state,true);NapRemaining=ChaoRest.MinimumSleep;}

    // ---- The loop: one frame of one Chao, in the resident's order before U.8.1. ----
    // Returns the owner's "changed" result (a meal finished, a landing); usingGroundRoute tells the owner
    // whether the wander route still owns movement this frame.
    internal bool Step(in ChaoAutonomyContext c,float dt,ref bool usingGroundRoute)
    {
        if (StepFrame(c,dt,out bool inWater)) return false;
        if (StepSleep(c,dt)) return false;
        if (StepChoice(c,dt,inWater,out bool coordinatedLeisure,out bool perchTime,out Vector3? cliff)) return false;
        if (StepSwimOuting(c,dt,cliff==null,coordinatedLeisure,ref inWater,out bool swimLanding)) return swimLanding;
        if (StepCareAndInterests(c,dt,cliff==null,coordinatedLeisure,out bool careResult)) return careResult;
        bool called=CallBeforePlaces(c,dt);
        if (StepIslandNap(c,dt,cliff==null,coordinatedLeisure,called)) return false;
        if (StepPerchChoice(c,cliff==null,called,perchTime,inWater)) return false;
        if (StepRest(c,dt,cliff==null,inWater,called)) return false;
        if (StepLeisure(c,dt,cliff==null,inWater,coordinatedLeisure,called)) return false;
        called=PrepareWalk(c,dt,cliff,ref inWater,called);
        if (TryStartSwim(c,cliff==null,called,coordinatedLeisure,inWater)) return false;
        return StepWalk(c,dt,cliff,called,inWater,coordinatedLeisure,ref usingGroundRoute);
    }

    // Step 1–9 of the frame: physiology, distress, perch clock, rising, touch, toys, recovery,
    // displaced rest. True: the frame ends here (the owner returns "no change").
    internal bool StepFrame(in ChaoAutonomyContext c,float dt,out bool inWater)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;var rules=c.Rules;
        inWater=false;
        if (c.Reserved || c.Courtship?.IsPaired(body)==true) { c.StepPhysiology(dt); return true; }
        c.StepPhysiology(dt);
        if (rules.HoldFirst) // U.8.3 (rows 14, 27)
        {
            if (!state.CanAct || c.Distress.HoldPose(visual,state,dt)) return true;
            Perch.Tick(body,motion,dt);
        }
        inWater=motion.IsSwimmingAt(body.Position);
        if (Rising.Active && !c.Carried)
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
        if (Touch.Step(visual,dt)) { if (!Touch.Active) c.TouchEnded?.Invoke(); return true; }
        if (c.Hold?.Invoke(dt)==true) return true; // U.8.3 (row 18)
        if (!rules.HoldFirst && (!state.CanAct || c.Distress.HoldPose(visual,state,dt))) return true;
        if (c.Toys.Any(item=>item.PlayPose(body,visual))) return true;
        if (!Wet(c,inWater) && motion.Recover(visual,dt)) return true;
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
            if (c.Rules.SleepRestartsWander) Roam=0; // U.8.3 (row 10)
            return true;
        }
        using(var pose=ImportedChao.AuthorizeSleep(visual,Rest,()=>IsAsleep(state)))
            if(pose.Granted)ImportedChao.SleepPose(visual,ChaoRest.MinimumSleep-NapRemaining,state.Manners);
        NapRemaining-=dt;
        if (ChaoRestPolicy.WakesNaturally(NapRemaining,state.Energy))
        {
            bool ground=Rest.GroundRest; Rest.Wake(state); Rising.Begin(visual); LeapAfterRising=!ground;
            if (c.Rules.SleepRestartsWander) Roam=0; // U.8.3 (row 10)
        }
        return true;
    }

    // Island nap (visit, nap, walk back). True: the frame ends here.
    internal bool StepIslandNap(in ChaoAutonomyContext c,float dt,bool noCliff,bool coordinatedLeisure,bool called)=>
        c.Place.HomeGarden && noCliff && (IslandNap.IsVisiting || (coordinatedLeisure && !c.Motion.LeavingPond && !called && !Rest.Requested && !Leisure.Active)) &&
        IslandNap.Step(c.Owner,c.Visual,c.State,c.Motion,dt);

    // Walk to the bed or a ground spot and lie down (requests come from the coordinator).
    // True: the frame ends here.
    internal bool StepRest(in ChaoAutonomyContext c,float dt,bool noCliff,bool inWater,bool called)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;var rules=c.Rules;
        Vector3 beforeRest=body.Position;
        if (!(noCliff && !motion.Airborne && !motion.LeavingPond && !Wet(c,inWater) && (!rules.RestHeedsCall || !called) && Rest.Step(body,state,dt,out bool arrived,visual)))
            return false;
        var travel=body.Position-beforeRest; travel.Y=0;
        bool walking=!arrived && travel.Length()>dt*.075f;
        if (walking && (!rules.RestGaitWithPose || !Rest.HandlesPose)) Gait+=dt*rules.RestGait; // U.8.3 (row 9)
        if (!Rest.HandlesPose && !arrived)
        {
            ImportedChao.MovePose(visual,Gait,walking,false,false,false,false,false);
        }
        if (arrived)
        {
            FallAsleep(state);
            using var pose=ImportedChao.AuthorizeSleep(visual,Rest,()=>IsAsleep(state));
            if(pose.Granted)ImportedChao.SleepPose(visual,manners:state.Manners);
        }
        return true;
    }

    // Action pause, courtship seat, coordinator choice, social ownership, rock route start.
    // True: the frame ends here.
    internal bool StepChoice(in ChaoAutonomyContext c,float dt,bool inWater,out bool coordinatedLeisure,out bool perchTime,out Vector3? cliff)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;var rules=c.Rules;
        coordinatedLeisure=perchTime=false;cliff=null;
        if (ImportedChao.StepActionPause(visual,dt)) return true;
        // U.8.3 (row 25): courtship stays outside the U.4 cycle (designer decision 10).
        if (c.Place.HomeGarden && !motion.Airborne && !IslandNap.IsVisiting && !Perch.Active && c.Courtship?.Sit(body,visual,state,c.Color,c.World,dt)==true)
        {
            Rest.Cancel(); Leisure.Cancel(visual);
            return true;
        }
        // U.8.3 (row 22): the coordinator's free-time set differs (Mori: swim outing; resident: watering can).
        if (c.Place.Coordinated) c.Actor().Select(!motion.Airborne && !motion.LeavingPond && !Wet(c,inWater) && CallRemaining<=0);
        if (c.Place.Coordinated && c.Garden?.GardenSocialUses(body)==true) return true;
        coordinatedLeisure=c.Place.Coordinated && c.Actor().Allows(ChaoActivity.Leisure);
        // A rock route chosen at the last stroll decision (ChaoPillarVisit.TryChoose) starts here.
        perchTime=coordinatedLeisure || c.Place.Coordinated && c.Actor().Allows(ChaoActivity.Wander);
        bool startCliff=perchTime && Perch.RouteRequested && !motion.OnCliffRoute && CallRemaining<=0 && !SwimmingTrip && !Wet(c,inWater) && !motion.Airborne &&
            !motion.LeavingPond && !IslandNap.IsVisiting && !Rest.Requested && !Leisure.Active && !Perch.Active && state.Energy>=ChaoRestPolicy.CliffRouteMinimum;
        cliff=!c.Place.HomeGarden || CallRemaining>0 || SwimmingTrip ? null : motion.CliffTarget(body.Position,dt,startCliff);
        if (startCliff && cliff!=null)
        {
            Perch.RouteStarted();
            Interests.Cancel(body,visual);
            if (rules.CliffDropsLeisure) Leisure.Cancel(visual); // U.8.3 (new)
            c.WateringCan?.Cancel(body);
        }
        return false;
    }

    // Watering can, perch visit, interests (food and toys), reaction to the player's fruit.
    // True: the frame ends here with the owner's result in "result".
    internal bool StepCareAndInterests(in ChaoAutonomyContext c,float dt,bool noCliff,bool coordinatedLeisure,out bool result)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;var rules=c.Rules;
        result=false;
        if (noCliff && c.WateringCan?.Step(body,visual,state,motion,dt,coordinatedLeisure && CallRemaining<=0 && !Rest.Requested && !IslandNap.IsVisiting && !Leisure.Active && !SwimmingTrip)==true)
            return true;
        if (Perch.Active && Perch.Step(body,visual,state,motion,dt)) return true;
        if (c.Place.HomeGarden && noCliff && Interests.Step(body,visual,state,motion,dt,false,c.FruitSlots,
            c.Toys,out bool fed))
        {result=fed;if (fed) c.MealFinished?.Invoke();return true;}
        if (c.Place.HomeGarden && noCliff && !motion.LeavingPond && FruitReaction.Step(body,visual,state,motion,c.FruitCarrier,dt)) return true;
        return false;
    }

    // A Leisure swim owns the Chao until it is back on the shore (see ChaoSwimOuting).
    // True: the frame ends here with the landing result in "result".
    internal bool StepSwimOuting(in ChaoAutonomyContext c,float dt,bool noCliff,bool coordinatedLeisure,ref bool inWater,out bool result)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;
        result=false;
        if (c.Rules.TripSwim || !(noCliff && SwimOuting.Active)) return false; // U.8.3 (row 6)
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
        if (c.Rules.LiveCall) // U.8.3 (row 15)
        {
            Following=CallRemaining>0 && Flat(c.Owner.Position,c.Leader)>1.25f;
            if (!Following) CallRemaining=0;
            return Following;
        }
        return CallRemaining>0 && c.Owner.Position.DistanceTo(CallTarget)>1.2f;
    }
    // "Called" for the island nap, perch choice, rest and leisure. U.8.3 (row 16): with the call
    // counted after leisure it is only "the call timer runs".
    internal bool CallBeforePlaces(in ChaoAutonomyContext c,float dt)=>c.Rules.CallAfterLeisure ? CallRemaining>0 : CountCall(c,dt);
    // Between leisure and the walk: rock-route hold of the wander decision, the walk's water test and the
    // wake ring, the late call count, the wander clock (all U.8.3 rows 2, 6, 7, 16). Returns "called".
    internal bool PrepareWalk(in ChaoAutonomyContext c,float dt,Vector3? cliff,ref bool inWater,bool called)
    {
        var rules=c.Rules;
        if (cliff!=null && rules.CliffRoam is float hold) Roam=hold;
        if (rules.LiveWater) inWater=c.Place.WaterCounts && c.Motion.IsSwimmingAt(c.Owner.Position);
        c.Wake?.Invoke(inWater,true); // the owner's wake ring (Mori) follows the walk's water
        if (rules.CallAfterLeisure) called=CountCall(c,dt);
        if (rules.WanderClockAlways) Roam-=dt;
        return called;
    }
    private static float Flat(Vector3 a,Vector3 b){a.Y=0;b.Y=0;return a.DistanceTo(b);}

    // A raised place to climb (and maybe fly from) competes with the other free-time choices:
    // character, needs and skills decide (ChaoPerchChoice), one decision every few seconds.
    // A chosen rock route starts next frame (startCliff); nothing else begins in between.
    // True: the frame ends here.
    internal bool StepPerchChoice(in ChaoAutonomyContext c,bool noCliff,bool called,bool perchTime,bool inWater)
    {
        var motion=c.Motion;var rules=c.Rules;
        bool perchFree=perchTime && !motion.Airborne && !motion.LeavingPond && !Wet(c,inWater) && CallRemaining<=0 &&
            !Rest.Requested && !IslandNap.IsVisiting && !Leisure.Active && !Interests.Busy && !(rules.TripSwim ? SwimmingTrip : SwimOuting.Active);
        return c.Place.HomeGarden && noCliff && !called && perchFree && Perch.TryChoose(c.Owner,c.State,motion,c.Random)!=null;
    }

    // Leisure places (sky, view, route). Autonomous rest requests come only from the coordinator.
    // True: the frame ends here.
    internal bool StepLeisure(in ChaoAutonomyContext c,float dt,bool noCliff,bool inWater,bool coordinatedLeisure,bool called)
    {
        var motion=c.Motion;var rules=c.Rules;
        return c.Place.LeisurePlaces && noCliff && !motion.Airborne && !motion.LeavingPond && (!rules.LeisureNeedsDryLand || !Wet(c,inWater)) &&
            Leisure.Step(c.Owner,c.Visual,c.State,motion,dt,coordinatedLeisure && !called && !Rest.Requested && !IslandNap.IsVisiting && !Perch.Active && !Interests.Busy && !SwimmingTrip);
    }

    // A Leisure swim may start when the wander timer runs out.
    // U.8.3 (row 6): Mori starts its swim before picking the wander goal, from the garden zone only.
    internal bool TryStartSwim(in ChaoAutonomyContext c,bool noCliff,bool called,bool coordinatedLeisure,bool inWater)=>
        !c.Rules.TripSwim && Roam<=0 && noCliff && !called && coordinatedLeisure && !inWater && SwimOuting.TryStart(c.State,c.Random,binding:c.Actor().Individual);

    // Wander goal, wander pause, the walk itself (ground route, rock route, call, water) and the pose.
    internal bool StepWalk(in ChaoAutonomyContext c,float dt,Vector3? cliff,bool called,bool inWater,bool coordinatedLeisure,ref bool usingGroundRoute)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;var rules=c.Rules;
        // U.8.3 (row 6): a swim trip interrupted from outside (pickup, call, zone change) releases the outing.
        if (rules.TripSwim && !SwimmingTrip && SwimOuting.Active) SwimOuting.End("interrupted");
        // What leads the walk: a call (no rock route while a call runs); U.8.3 (row 5) Mori: leaving the
        // pond leads to its exit; a rock route; U.8.3 (row 6) Mori: a swim trip steers itself; else wander.
        bool toPondExit=!called && rules.PondExit!=null && motion.LeavingPond && !SwimmingTrip;
        bool wandering=!called && !toPondExit && cliff==null && !SwimmingTrip;
        // U.8.3 (rows 2, 6): the resident's clock already ran (PrepareWalk) and it decides whenever it
        // runs out; Mori's clock runs and decides only while it really wanders.
        if (!rules.WanderClockAlways && wandering) Roam-=dt;
        if (Roam<=0 && (rules.WanderClockAlways || wandering)) DecideWander(c,coordinatedLeisure,wandering);
        Vector3 goal;
        if (called) goal=rules.LiveCall ? c.Leader : CallTarget; // U.8.3 (row 15)
        else if (toPondExit) goal=rules.PondExit!.Value;
        else if (cliff is Vector3 rock) goal=rock;
        else if (!wandering) goal=SteerSwimTrip(c,dt,inWater);
        else goal=WanderTarget;
        bool ordinaryWalk=!called && !SwimmingTrip && cliff==null && !motion.LeavingPond && !motion.Airborne && !inWater;
        if(c.Place.Coordinated && ordinaryWalk && c.Actor().Allows(ChaoActivity.Wander) && c.Garden is {} pauseGame &&
            WanderPause.Step(state,c.Id,new Vector2(body.Position.X-goal.X,body.Position.Z-goal.Z).Length()<.35f,pauseGame.CurrentGardenSeconds))
        {c.Actor().PauseWander();usingGroundRoute=true;motion.Step(body,Vector3.Zero,state,false,false,dt,false,out _);ImportedChao.MovePose(visual,Gait,false,false,false,false,false,false);return false;}
        // U.8.3 (row 4): Mori's social wander goal also passes its ground filter.
        if (ordinaryWalk && c.Garden is {} game)
        {
            goal=game.SocialWanderGoal(body,visual,state,c.Id,goal,Wander);
            if (c.Keep is {} keepGoal) goal=keepGoal(goal,false);
        }
        if (c.Place.CoveLand) goal=CoastalCove.LandPoint(goal);
        var exit=c.Place.HomeGarden ? motion.RouteOffUpperPlatform(body.Position,goal) : goal;
        usingGroundRoute=(ordinaryWalk || called && !inWater && !motion.LeavingPond && !motion.Airborne && cliff==null) && exit==goal;
        Wander.GardenLandmarks=c.Place.GardenLandmarks; // U.8.3а: environment of the zone
        Vector3 target=usingGroundRoute ? Wander.Next(body,goal,called ? .55f : .05f,retryAfterCooldown:called) : exit;
        // U.8.3 (new): Mori stands within ArriveRadius and filters the step target (water allowed when
        // swimming, in water, on a rock route or called).
        Vector3 offset;
        if (rules.ArriveRadius>0 && Flat(target,body.Position)<rules.ArriveRadius) offset=Vector3.Zero;
        else offset=(c.Keep is {} keep ? keep(target,SwimmingTrip || inWater || cliff!=null || called) : target)-body.Position;
        offset.Y=0;
        bool wantsGround=usingGroundRoute && !offset.IsZeroApprox();
        bool swimming=ChaoTraversalProfile.CanSwim(state);
        if (cliff==null && !inWater)
        {
            if(usingGroundRoute || exit!=goal)offset=Wander.Steer(body,offset,dt);
            offset=ChaoMotion.AvoidNeighbors(body,offset);
        }
        // The walk across the lawn to the foot of the rocks is ordinary ground: same local obstacle
        // and neighbour avoidance (the trail marker post, the bed, trees), not a straight press.
        else if (motion.CliffApproach && !inWater){offset=Wander.Steer(body,offset,dt);offset=ChaoMotion.AvoidNeighbors(body,offset);}
        bool moving=motion.Step(body,offset,state,ChaoPlayerCall.Runs(ChaoActionContext.Garden,called,false,offset.Length()),inWater,dt,c.Place.HomeGarden,out bool hardLanding,allowIslandDrift:!called);
        if(usingGroundRoute)
        {
            var routeStatus=Wander.Track(body,target,wantsGround,dt,ChaoWalkingPace.Evaluate(state.Run,state.RunAbility,false));
            if(!called)
            {
                c.Actor().ObserveWander(Wander.CurrentGoal,routeStatus,Wander.Replans);
                if(routeStatus==WanderStatus.Failed)Roam=0;
            }
        }
        if(motion.Airborne || motion.WallClimbing || motion.IsSwimmingAt(body.Position))usingGroundRoute=false;
        if (!inWater && motion.BlockedTime>.7f && SwimmingTrip && !LeavingWater) LeavingWater=true; // U.8.3 (row 6)
        inWater=c.Place.WaterCounts && motion.IsSwimmingAt(body.Position);
        c.Wake?.Invoke(inWater,false);
        bool landed=false;
        if (rules.LandingFirst) landed=c.Impact.Landing(state,hardLanding,hardLanding ? ExperienceSite(c,Perch) : null); // U.8.3 (new)
        if (moving || inWater) Gait+=dt*(inWater && !swimming ? 5.2f : Mathf.Clamp(motion.GroundSpeed*9,4,19));
        ImportedChao.MovePose(visual,Gait,moving,inWater,swimming,motion.Sprinting,motion.Airborne,motion.GuidedFlight);
        motion.PoseClimb(visual);
        c.Splash?.Invoke(inWater && (moving || !swimming));
        SwimAudio.Paddle(c.SwimSound,dt,inWater && (moving || !swimming),ref SwimBeat);
        if (!rules.LandingFirst) landed=c.Impact.Landing(state,hardLanding,hardLanding ? ExperienceSite(c,Perch) : null);
        return landed;
    }

    // A new wander goal (and Mori's swim trip may start with it). No safe goal: stand briefly, then
    // look again; never fake movement.
    private void DecideWander(in ChaoAutonomyContext c,bool coordinatedLeisure,bool wandering)
    {
        var rules=c.Rules;var body=c.Owner;
        // U.8.4 (row 6; decisions 3, 6): Mori's swim trip starts with the wander decision (Mori Garden),
        // only while it really wanders (U.8.3в: the decision itself now runs on the resident's clock).
        if (wandering && rules.TripSwim && c.Place.HomeGarden && coordinatedLeisure && SwimOuting.TryStart(c.State,c.Random,binding:c.Actor().Individual))
        {
            SwimmingTrip=true;
            LeavingWater=false;
        }
        // U.8.3 (row 2): Mori picks within 5.4 m through KeepInGarden (pond, tree, kitchen), 4.5+2r s.
        var keep=c.Keep;
        var pick=Wander.Pick(body,body.Position,rules.WanderRadius,keep==null ? null : p=>keep(p,false));
        WanderTarget=pick.Goal;
        if (rules.ClearBlockedOnPick) c.Motion.ClearBlocked();
        Roam=pick.Found ? rules.WanderHold+c.Random()*2 : 1.5f+c.Random();
    }

    // U.8.3 (row 6; decisions 3, 6): Mori's swim trip (ChaoSwimOuting): waypoints in open water, then
    // the safe outlet. A swim requested from elsewhere gets its plan here; a non-swimmer heads out.
    private Vector3 SteerSwimTrip(in ChaoAutonomyContext c,float dt,bool inWater)
    {
        var state=c.State;var body=c.Owner;
        if (!SwimOuting.Active && !SwimOuting.TryStart(state,c.Random,force:true)) LeavingWater=true;
        if (LeavingWater) SwimOuting.Leave(state);
        var aim=SwimOuting.Active ? SwimOuting.Target(body.Position,inWater,state,dt) : GardenArt.SwimExit;
        LeavingWater=!SwimOuting.Active || SwimOuting.Leaving;
        if (SwimOuting.Active ? SwimOuting.Finished(body.Position,inWater) : !inWater && Flat(body.Position,GardenArt.SwimExit)<.6f)
        {
            SwimOuting.ArrivedOnShore();
            SwimmingTrip=false;
            WanderTarget=body.Position;
            Roam=4;
        }
        return aim;
    }

    // U.8.3 (new, decision 8): the water test of a check before the walk (see ChaoAutonomyVariant.LiveWater).
    private static bool Wet(in ChaoAutonomyContext c,bool once)=>c.Rules.LiveWater ? c.Motion.IsSwimmingAt(c.Owner.Position) : once;

    // U.7: where a physical event of this Chao happened (a perch visit names its perch).
    internal static ChaoExperienceSite? ExperienceSite(in ChaoAutonomyContext c,ChaoPillarVisit perch)=>
        ChaoExperience.SiteAt(c.State,c.Owner.Position.X,c.Owner.Position.Y,c.Owner.Position.Z,perch.ExperienceSource);
}
