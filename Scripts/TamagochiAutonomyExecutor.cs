using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// U.8.1: the autonomy loop of one Tamagochi, one instance per Tamagochi. It owns the autonomous executors and
// their timers; the owner passes everything else in TamagochiAutonomyContext each frame. There is no
// "Mori" or "resident" branch in here: differences come from the context.
// U.8.2: Mori runs on it too (GardenGame.moriAutonomy). U.8.4: the rules are the same for every Tamagochi;
// the owner's remaining hooks (touch end, meal save, wake, splash) are context callbacks (U.8.5).
//
// The order of steps is EXACTLY the resident's order before U.8.1 (GardenEgg.AdvanceTamagochi), line for
// line; the canonical order of the U.8.0 audit (§7) comes only in U.8.2–U.8.3. Places where Mori's loop
// still differs are marked "// U.8.3" with the row of the U.8.0 table.
internal sealed class TamagochiAutonomyExecutor
{
    // Construction order matters: TamagochiPillarVisit and TamagochiLeisure draw GD.Randf in their field
    // initializers (perch rest and decideIn, leisure delay); the others draw nothing. GardenEgg created
    // the perch first; since U.8.3г Mori's executor does the same (see the constructor).
    internal readonly TamagochiInterests Interests=new();
    internal readonly TamagochiPillarVisit Perch;
    internal readonly TamagochiWander Wander=new();
    internal readonly TamagochiSwimOuting SwimOuting=new();
    internal readonly TamagochiWanderPause WanderPause=new();
    internal readonly TamagochiLeisure Leisure;
    internal readonly TamagochiRest Rest=new();
    internal readonly IslandNap IslandNap=new();
    // U.8.5д: the wake ring and splashes of this Tamagochi (presentation; draws no random numbers).
    internal readonly TamagochiWaterEffects Water=new();
    internal readonly FruitReaction FruitReaction=new();
    internal readonly TamagochiRising Rising=new();
    internal readonly TamagochiTouch Touch=new();
    // G.3B: the symptom gesture of an illness (presentation only; the timing is in TamagochiHealth).
    internal readonly TamagochiSymptomPlayer Symptom=new();
    // G.4: how this Tamagochi takes a song it hears (a glance, a moment of listening, or nothing).
    internal readonly TamagochiSongListener SongListener=new();
    // G.5: how this Tamagochi takes another Tamagochi drawing nearby (a glance, coming over to watch, or nothing).
    internal readonly TamagochiDrawingWatcher DrawingWatcher=new();
    // G.6: how this Pet takes another Pet dancing nearby (a glance, coming over to watch, or nothing).
    internal readonly TamagochiDanceWatcher DanceWatcher=new();
    // How it takes the person the player is when they come close.
    internal readonly TamagochiCharacterReaction People=new();
    internal readonly TamagochiShoreCompany Shore=new();

    // U.8.3г: one construction order for every Tamagochi (the resident's): the perch draws, then the leisure.
    internal TamagochiAutonomyExecutor(bool gardenPlaces=true)
    {
        Perch=new(gardenPlaces);Leisure=new(initialDelay:gardenPlaces ? null : 4);Leisure.DanceWatcher=DanceWatcher;
    }

    // U.8.4а (decision 5): the gait rate of the walk to the bed, the same for every Tamagochi.
    internal const float RestGait=6;

    // Loop state. Roam: time to the next wander decision (also the wobble clock of a flight);
    // Gait: walk-cycle phase; CallRemaining: an answered player call (Following: still on the way to the
    // player). The swim is the SwimOuting executor for every Tamagochi (U.8.4е). SwimTime and
    // Decisions only keep the storage of Mori's old swimTime/activity, which checks still write and
    // nothing reads (U.8.2е). The resident owner changes them only through the narrow commands below;
    // GardenGame keeps Mori's old field names as views of them (checks and probes read them by name).
    internal float Roam, Gait, CallRemaining, NapRemaining, SwimBeat, SwimTime;
    internal Vector3 WanderTarget;
    internal bool LeapAfterRising, Following;
    // U.8.4е: a swim requested from outside (a check, the twin probe) gets its plan at the next step.
    internal bool SwimRequested;
    internal void RequestSwim()=>SwimRequested=true;
    // A swim requested or under way; false cancels both (a zone change, a cocoon).
    internal bool SwimPlanned
    {
        get=>SwimOuting.Active || SwimRequested;
        set{ if(value) RequestSwim(); else { SwimRequested=false; SwimOuting.End("interrupted"); } }
    }
    internal int Decisions;

    // ---- Commands and views for the owner's player-interaction layer (logic unchanged, U.8.1). ----
    internal bool Called=>CallRemaining>0;
    internal Vector3 WanderGoal=>WanderTarget;
    internal float GaitPhase=>Gait;
    internal void SetWanderGoal(Vector3 goal,float seconds){WanderTarget=goal;Roam=seconds;}
    // Makes room for somebody it does not trust: the next few steps of its walk lead away from them.
    internal void StepAside(in TamagochiAutonomyContext c,Vector3 to){if(!Leisure.Active && !Interests.Busy && !Rest.Requested && !SwimOuting.Active)SetWanderGoal(Keep(c,to,false),3);}
    // Decide the next wander step at once (after petting, an offer or parking).
    internal void RestartWander()=>Roam=0;
    // U.8.4б (decision 4): set down by the player (put down, thrown, dropped from the hands): stay where
    // it is and wait SetDownWait before the next wander decision. The same for every Tamagochi.
    internal const float SetDownWait=TamagochiCarryState.SetDownRecoverySeconds;
    // U.8.4в (decision 11): on a rock route the wander clock is held this long, so no wander decision
    // (Wander.Pick) is taken on the way: a pick every few seconds broke the wall steering of a blocked
    // route (mountain-check "mori-blocked"), for any Tamagochi. The same for every Tamagochi.
    internal const float CliffHold=3;
    // U.8.4г (decision 1): the wander pick radius and the hold after a found goal (base + 2r).
    internal const float WanderRadius=5.4f, WanderHold=4.5f;
    // U.8.4г (decision 1): the area's ground filter of a point (GardenGame.KeepInZone); no garden scene
    // (a standalone fixture): no filter.
    private static Vector3 Keep(in TamagochiAutonomyContext c,Vector3 point,bool allowWater)=>
        c.Location is {} location ? location.ConstrainGoal(c.Place.Zone,point,allowWater) : point;
    internal void SetDown(Vector3 at){WanderTarget=at;Roam=SetDownWait;}
    // Flight wobble clock of a thrown or dropped body (reuses the wander timer, as before).
    internal float FlightWobble(float dt){float clock=Roam;Roam+=dt;return clock;}
    // ---- U.8.4д (decisions 2, 3): the player's call, one mechanic for every Tamagochi. ----
    // The Tamagochi follows the player's live position (context Leader) for CallSeconds and the call ends
    // on arrival (flat distance CallArrival); a Tamagochi farther than CallRange does not hear it. A meal
    // does not refuse the call: answering interrupts it (the owner cancels the interests).
    internal const float CallSeconds=12, CallRange=16, CallArrival=1.25f;
    internal static bool InCallRange(Vector3 tamagochi,Vector3 player)=>tamagochi.DistanceTo(player)<=CallRange;
    // Who called: the answer belongs to that person, whoever the player is when the Pet arrives.
    internal string Caller { get; private set; }=GameCharacters.Hero;
    internal void BeginCall(Vector3 at,float seconds=CallSeconds){Caller=GameContext.ActiveCharacter;CallRemaining=seconds;Following=true;WanderTarget=at;Roam=2;}
    internal void KeepCall(float seconds)=>CallRemaining=Mathf.Max(CallRemaining,seconds);
    internal void ClearCall(){CallRemaining=0;Following=false;}
    // Petting ends the call (not a planned swim); picking up ends the call and the swim.
    internal void Petted(Vector3 at){WanderTarget=at;Roam=0;ClearCall();}
    internal void PickedUp(){SwimRequested=false;SwimOuting.End("picked up");ClearCall();Shore.Cancel(null);Symptom.Cancel(null,"picked up");SongListener.Cancel(null);DrawingWatcher.Cancel(null);DanceWatcher.Cancel(null);}
    internal void SetLeapAfterRising(bool leap)=>LeapAfterRising=leap;
    // The night in a camp: the sleep goes on until the morning comes.
    internal void SleepOn(PetState state){if(!IsAsleep(state))FallAsleep(state);NapRemaining=Mathf.Max(NapRemaining,3);}
    internal void ClearCallAndNap(){NapRemaining=0;ClearCall();}
    // Lie down now (arrival at the rest spot; sleep fixtures of the checks).
    internal void FallAsleep(PetState? state){SetAsleep(state,true);NapRemaining=TamagochiRest.MinimumSleep;}

    // ---- U.9.2: the one frame of every Tamagochi (Mori, resident, expedition companion). ----
    // The executor owns the order of the phases; an environment (the garden's GardenFrame below, the
    // expedition's ExpeditionCompanion.FieldFrame, a test fixture) only answers the phase it is asked:
    //  1 support · 2 physiology · 3 clocks · 4 development · 5 voice/emotion · 6 physical recovery ·
    //  7 player call and priority actions · 8 player care · 9 current action · 10 admission, choice
    //  and start · 11 thinking · 12 the action's executor and movement · 13 result and presentation.
    // Returns the owner's "changed" result (a meal finished, a landing); usingGroundRoute tells the owner
    // whether the ground route still owns movement this frame.
    private GardenFrame? gardenFrame;
    internal bool Step(in TamagochiAutonomyContext c,float dt,ref bool usingGroundRoute)
    {
        var env=c.FrameEnvironment ?? (gardenFrame??=new(this)).Bind(c);
        Symptom.BeginFrame(c.Visual);
        SongListener.BeginFrame(c.Visual);
        DrawingWatcher.BeginFrame(c.Visual);
        DanceWatcher.BeginFrame(c.Visual);
        Leisure.Dancing.BeginFrame(dt,c.State);
        Leisure.Drawing.BeginFrame(dt,c.State);
        Leisure.Singing.BeginFrame(dt);
        // 1. Support: a rest that lost its surface ends before rest recovery is credited.
        env.ValidateRestSupport();
        bool supported=!IsAsleep(c.State) || Rest.KeepSupport(c.Owner,c.Motion,c.State,c.Visual,dt,sleeping:true);
        // 2. Physiology (the layer steps it once per frame, whatever phase ends the frame).
        c.Interaction.StepPhysiology(dt);
        // 3. Clocks of the frame and of the current action.
        c.Interaction.PrepareActivityFrame(dt);
        c.Interaction.AdvanceClocks(dt);
        env.AdvanceActivityTime(dt);
        // 4. Development.
        ImportedTamagochi.ApplyDevelopment(c.Visual,c.State);
        // 5. Voice and emotion.
        bool reserved=c.Reserved || c.Courtship?.IsPaired(c.Owner)==true;
        c.Interaction.Voice.Step(c.Visual,c.State,IsAsleep(c.State) || IslandNap.IsNapping || c.State.RestCycle.Phase==TamagochiRestPhase.Sleeping,dt,reserved);
        if(!supported){LeapAfterRising=false;NapRemaining=0;return false;}
        if(reserved || !c.State.CanAct)return false;
        // 6. Physical recovery: distress, rising, touch, toys, stumble, displaced rest.
        bool recovering=c.State.Carry.Recovering;
        if (StepFrame(c,env,dt,out bool inWater)) return false;
        // 7. The player's call (one clock for every Tamagochi) and the priority actions (a water crossing).
        bool wasCalled=Called;
        bool called=CountCall(c,dt);
        if(wasCalled && !Called){env.CallEnded();if(c.Place.LeisurePlaces && !inWater && !recovering && Flat(c.Owner.Position,Leader(c))<=CallArrival+.1f){Leisure.Pastime.Arrived(Leader(c),Caller);return false;}} // it answers before it chooses anything else
        if(inWater && env.TraverseWater(dt))return false;
        if(recovering)
        {
            c.Motion.Step(c.Owner,Vector3.Zero,c.State,false,inWater,dt,c.Place.HomeGarden,out bool hardLanding);
            return hardLanding && c.Impact.Landing(c.State,true,ExperienceSite(c,Perch));
        }
        if (StepSleep(c,dt)) return false;
        // 8. Care the player already started (a given meal).
        if(env.StepPlayerCare(dt,out bool careChanged))return careChanged;
        if(ImportedTamagochi.StepActionPause(c.Visual,dt))return false;
        bool mayChoose=!c.Motion.Airborne && !c.Motion.WallClimbing && !c.Motion.LeavingPond && !inWater && !Called && !env.Rehearsed;
        // 8a. Somebody comes close: a look, a smile, or a step aside; nothing is cancelled.
        if(c.FrameEnvironment!=null || c.Location!=null)People.Step(c,this,Leader(c),dt,mayChoose && !c.State.Carry.Recovering && c.State.Deliberation is not {State:"Thinking"});
        // 8a'. The player is in the pond: a called Pet waits on the bank, others may come and look.
        if(Shore.Step(c,this,Leader(c),dt,called,inWater,mayChoose && env.SymptomAllowed && c.State.Deliberation is not {State:"Thinking"}))return false;
        // 8b. A symptom of an illness: a short gesture in place while the body is free (G.3B).
        if(Symptom.Step(c,env,dt,mayChoose && !c.State.Carry.Recovering && c.State.Deliberation is not {State:"Thinking"}))return false;
        // 8c. A song nearby: maybe a short pause to listen (G.4); never cancels an action.
        if(SongListener.Step(c,env,dt,mayChoose && !c.State.Carry.Recovering && !Symptom.Active && c.State.Deliberation is not {State:"Thinking"}))return false;
        // 8d. Someone drawing nearby: maybe come over and watch for a while (G.5); never cancels an action.
        if(DrawingWatcher.Step(c,env,dt,mayChoose && !c.State.Carry.Recovering && !Symptom.Active && !SongListener.Listening && c.State.Deliberation is not {State:"Thinking"}))return false;
        // 8e. Someone dancing nearby: maybe come over and watch for a while (G.6); never cancels an action.
        if(DanceWatcher.Step(c,env,dt,mayChoose && !c.State.Carry.Recovering && !Symptom.Active && !SongListener.Listening && !DrawingWatcher.Watching && c.State.Deliberation is not {State:"Thinking"}))return false;
        // 9. The current action of the environment (courtship seat, a study session, a moving target).
        if(env.StepCurrentAction(dt,mayChoose))return false;
        // 10. Admission, choice and start of a new action.
        ChooseAndStart(c,env.Decisions,mayChoose);
        // 11. Thinking about the started action.
        if(StepThought(c,env,dt))return false;
        // 12–13. The action's executor, movement, result and presentation.
        return env.Execute(dt,inWater,called,ref usingGroundRoute);
    }

    // Diagnostics of the shared decision step (Tamagochi Editor, checks).
    internal int DecisionRounds { get; private set; }
    internal int DecisionStarts { get; private set; }
    internal int DecisionRetries { get; private set; }
    internal int DecisionsRefused { get; private set; }

    // U.9.2: one admission, choice and start for every Tamagochi. The shared gates come first: the body
    // can choose (not airborne, climbing, leaving water, swimming or answering a call), no set-down
    // recovery. The source then says whether its own action slot is free and its next-decision time
    // has come; no new action starts while a thought is in progress (a running action is never
    // re-thought). Its candidates
    // are scored and started by its decision engine, and a start that failed (a reservation lost,
    // a target gone) refreshes the candidates and is re-evaluated within the same frame.
    internal void ChooseAndStart(in TamagochiAutonomyContext c,ITamagochiDecisionSource? source,bool mayChoose)
    {
        if(!mayChoose || source==null || c.State.Carry.Recovering)return;
        // The source first settles its slot (a finished result, an urgent interrupt, the end of a
        // roaming period); only then may a new action be started, and never during a thought.
        if(!source.PrepareDecision() || c.State.Deliberation is {State:"Thinking"})return;
        DecisionRounds++;
        const int maximumAttempts=6;
        for(int attempt=0;attempt<maximumAttempts;attempt++)
        {
            switch(source.TryStartDecision())
            {
                case TamagochiStartAttempt.Started:DecisionStarts++;return;
                case TamagochiStartAttempt.NoCandidate:DecisionsRefused++;return;
                default:DecisionRetries++;break;
            }
        }
    }
    // A check drives one decision of a coordinator directly (no frame).
    internal static void ChooseAndStart(ITamagochiDecisionSource source)
    {
        if(!source.PrepareDecision())return;
        for(int attempt=0;attempt<6;attempt++)
            if(source.TryStartDecision()!=TamagochiStartAttempt.Retry)return;
    }

    // U.9.2: the thought of the started action, for every Tamagochi: a critical need cancels it, otherwise
    // the Tamagochi faces its target and thinks until the thought resolves. True: the frame ends here.
    private static bool StepThought(in TamagochiAutonomyContext c,ITamagochiFrameEnvironment env,float dt)
    {
        if(env.ThoughtOwner is not {} owner || !TamagochiDecisionEngine.OwnsThought(c.State,owner))return false;
        if(TamagochiDecisionEngine.CriticalNeed(c.State))
        {
            TamagochiDecisionEngine.CancelThought(c.State,owner,"Critical physiological need");
            env.ThoughtInterrupted();
            return true;
        }
        env.FaceThought(dt);
        return TamagochiThought.Continue(c.Visual,c.State,owner,dt);
    }

    // The garden's operations of a frame (Mori Garden, Coastal Cove, other garden zones). The phases
    // and their order belong to Step; this only answers them with the garden's executors.
    private sealed class GardenFrame(TamagochiAutonomyExecutor x) : ITamagochiFrameEnvironment
    {
        private TamagochiAutonomyContext c;
        private ITamagochiAutonomyActivities? coordinator;
        private bool coordinatorRead;
        internal GardenFrame Bind(in TamagochiAutonomyContext context){c=context;coordinator=null;coordinatorRead=false;return this;}
        private ITamagochiAutonomyActivities? Coordinator
        {
            get
            {
                if(!coordinatorRead){coordinator=c.Place.Coordinated ? c.Actor() : null;coordinatorRead=true;}
                return coordinator;
            }
        }
        public void ValidateRestSupport(){} // the bed and ground rest keep their support in phase 1 (TamagochiRest)
        public void AdvanceActivityTime(float dt){} // the coordinator's clock runs in the owner's Begin
        public bool PoseSupported=>true;
        public bool InWater=>c.Motion.IsSwimmingAt(c.Owner);
        public void RouteInterrupted(string reason){}
        public void CallEnded(){}
        public bool TraverseWater(float dt)=>false; // the pond: swimming is part of the walk
        public bool StepPlayerCare(float dt,out bool changed){changed=false;return false;} // a given meal is the interests' executor
        public bool StepCurrentAction(float dt,bool mayChoose)
        {
            // U.8.3 (row 25): courtship stays outside the U.4 cycle (designer decision 10).
            // G.2A: the courtship executor takes the body only when it is free; it first ends what the
            // Tamagochi did on its own through the shared cancel (items released into the world).
            var body=c.Owner;var motion=c.Motion;var courtship=c.Courtship;
            if (courtship==null) return false;
            // (a perch or a route on its way is an action of its own: the yield below ends it)
            if (!c.Place.HomeGarden || motion.Airborne || x.IslandNap.IsVisiting)
            {
                if (courtship.IsBlooming(body)) courtship.Suspend(body);
                return false;
            }
            var layer=c.Interaction;
            var step=courtship.Step(body,c.Visual,c.State,c.Color,c.World,dt,
                ()=>layer.FreeForCourtship,()=>layer.YieldBody("Courtship"),()=>layer.BodyYielded);
            if (step==CourtshipStep.Ended)
            {
                // The period ended without an egg: a smooth return to the ordinary pose, then autonomy.
                ImportedTamagochi.PauseAfterAction(c.Visual);
                return true;
            }
            if (step is CourtshipStep.Inactive) return false;
            x.Rest.Cancel(); x.Leisure.Cancel(c.Visual);
            return true;
        }
        public ITamagochiDecisionSource? Decisions=>Coordinator;
        public object? ThoughtOwner=>Coordinator;
        public void FaceThought(float dt){}
        public void ThoughtInterrupted(){}
        public Vector3 PlayerPosition=>c.Location?.PlayerPosition ?? default;
        // G.3B: only a walk (free roaming, a leisure route on its way) or a free moment between actions
        // makes room for a symptom: the walk pauses, as it does for a social greeting. A meal, play, a
        // social action, rest or sleep, sky or sea watching, a perch, an island visit, a swim or watering
        // finish first.
        public bool SymptomAllowed
        {
            get
            {
                if(x.Leisure.Active && !x.Leisure.CanPauseForSocial)return false;
                if(x.Rest.Requested || x.IslandNap.IsVisiting || x.Perch.Active || x.Interests.Busy ||
                   x.SwimOuting.Active || c.Courtship?.IsPaired(c.Owner)==true)return false;
                if(c.WateringCan?.IsUsing(c.Owner)==true)return false;
                return Coordinator?.Individual.Lifecycle.Current is null or {Type:"Wander" or "Leisure route",Outcome:null};
            }
        }
        public TamagochiAction? SymptomHost=>Coordinator?.Individual.Lifecycle.Current is {Type:"Wander" or "Leisure route",Outcome:null} walk ? walk : null;
        public bool Execute(float dt,bool inWater,bool called,ref bool usingGroundRoute)
        {
            if (x.StepChoice(c,dt,inWater,Coordinator,out bool coordinatedLeisure,out bool perchTime,out Vector3? cliff)) return false;
            if (x.StepSwimOuting(c,dt,cliff==null,coordinatedLeisure,ref inWater,out bool swimLanding)) return swimLanding;
            if (x.StepCareAndInterests(c,dt,cliff==null,coordinatedLeisure,out bool careResult)) return careResult;
            if (x.StepIslandNap(c,dt,cliff==null,coordinatedLeisure,called)) return false;
            if (x.StepPerchChoice(c,cliff==null,called,perchTime,inWater)) return false;
            if (x.StepRest(c,dt,cliff==null,inWater,called)) return false;
            if (x.StepLeisure(c,dt,cliff==null,inWater,coordinatedLeisure,called)) return false;
            called=x.PrepareWalk(c,dt,cliff,ref inWater,called);
            if (x.TryStartSwim(c,cliff==null,called,coordinatedLeisure,inWater)) return false;
            return x.StepWalk(c,dt,cliff,called,inWater,coordinatedLeisure,ref usingGroundRoute);
        }
    }

    // Phase 6 of the frame: distress, perch clock, rising, the player's touch, toys, recovery,
    // displaced rest. True: the frame ends here (the owner returns "no change").
    internal bool StepFrame(in TamagochiAutonomyContext c,ITamagochiFrameEnvironment env,float dt,out bool inWater)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;
        inWater=false;
        if (env.PoseSupported && c.Distress.HoldPose(visual,state,dt))
        {
            env.RouteInterrupted("throw reaction or sulking");
            return true;
        }
        Perch.Tick(body,motion,dt);
        inWater=env.InWater;
        if (Rising.Active)
        {
            if (LeapAfterRising && !Rest.KeepSupport(body, motion, state, visual, dt, sleeping:false))
            {
                LeapAfterRising=false;
                Rising.Cancel();
                Rest.Cancel(TamagochiActionOutcome.Interrupted,"Rising interrupted by loss of support");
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
        if (Rest.StepDisplaced(body, motion, state, visual, dt)) return true;
        return false;
    }

    // The sleep of this Tamagochi is a view of the shared rest cycle (owner: its TamagochiRest executor, U.6).
    internal bool IsAsleep(PetState? state)=>state?.RestCycle.IsSleeping(Rest)==true;
    internal void SetAsleep(PetState? state,bool value)
    {
        if(state is not {} s)return;
        if(value)s.RestCycle.Enter(Rest,TamagochiRestKind.Sleep,TamagochiRestPhase.Sleeping,Rest.GroundRest ? "ground" : "bed");
        else if(s.RestCycle.IsSleeping(Rest))s.RestCycle.Release(Rest);
    }

    // Sleep in place: keep the support, hold the pose, wake naturally. True: the frame ends here.
    internal bool StepSleep(in TamagochiAutonomyContext c,float dt)
    {
        var state=c.State;var visual=c.Visual;
        if (!IsAsleep(state)) return false;
        using(var pose=ImportedTamagochi.AuthorizeSleep(visual,Rest,()=>IsAsleep(state)))
            if(pose.Granted)ImportedTamagochi.SleepPose(visual,TamagochiRest.MinimumSleep-NapRemaining,state.Manners);
        NapRemaining-=dt;
        if (TamagochiRestPolicy.WakesNaturally(NapRemaining,state.Energy))
        {
            bool ground=Rest.GroundRest; Rest.Wake(state); Rising.Begin(visual); LeapAfterRising=!ground;
        }
        return true;
    }

    // Island nap (visit, nap, walk back). True: the frame ends here.
    internal bool StepIslandNap(in TamagochiAutonomyContext c,float dt,bool noCliff,bool coordinatedLeisure,bool called)=>
        c.Place.HomeGarden && noCliff && (IslandNap.IsVisiting || (coordinatedLeisure && !c.Motion.LeavingPond && !called && !Rest.Requested && !Leisure.Active)) &&
        IslandNap.Step(c.Owner,c.Visual,c.State,c.Motion,dt);

    // Walk to the bed or a ground spot and lie down (requests come from the coordinator).
    // True: the frame ends here.
    internal bool StepRest(in TamagochiAutonomyContext c,float dt,bool noCliff,bool inWater,bool called)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;
        Vector3 beforeRest=body.Position;
        if (!(noCliff && !motion.Airborne && !motion.LeavingPond && !inWater && !called && Rest.Step(body,state,dt,out bool arrived,visual)))
            return false;
        var travel=body.Position-beforeRest; travel.Y=0;
        bool walking=!arrived && travel.Length()>dt*.075f;
        // U.8.4а (decision 5): one gait rule for the walk to the bed: dt·6, only while the loop owns the pose.
        if (walking && !Rest.HandlesPose) Gait+=dt*RestGait;
        if (!Rest.HandlesPose && !arrived)
        {
            ImportedTamagochi.MovePose(visual,Gait,walking,false,false,false,false,false);
        }
        if (arrived)
        {
            FallAsleep(state);
            using var pose=ImportedTamagochi.AuthorizeSleep(visual,Rest,()=>IsAsleep(state));
            if(pose.Granted)ImportedTamagochi.SleepPose(visual,manners:state.Manners);
        }
        return true;
    }

    // After the choice (phase 12, garden): social ownership, the coordinator's free time, rock route start.
    // True: the frame ends here.
    internal bool StepChoice(in TamagochiAutonomyContext c,float dt,bool inWater,ITamagochiAutonomyActivities? coordinator,out bool coordinatedLeisure,out bool perchTime,out Vector3? cliff)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;
        coordinatedLeisure=perchTime=false;cliff=null;
        if (c.Place.Coordinated && c.Location?.SocialOwns(body)==true) return true;
        coordinatedLeisure=coordinator?.Allows(TamagochiActivity.Leisure)==true;
        // A rock route chosen at the last stroll decision (TamagochiPillarVisit.TryChoose) starts here.
        perchTime=(coordinatedLeisure || coordinator?.Allows(TamagochiActivity.Wander)==true) && !Leisure.Pastime.Calls;
        bool startCliff=perchTime && Perch.RouteRequested && !motion.OnCliffRoute && CallRemaining<=0 && !inWater && !motion.Airborne &&
            !motion.LeavingPond && !IslandNap.IsVisiting && !Rest.Requested && !Leisure.Active && !Perch.Active && state.Energy>=TamagochiRestPolicy.CliffRouteMinimum;
        cliff=!c.Place.HomeGarden || CallRemaining>0 ? null : motion.CliffTarget(body.Position,dt,startCliff);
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
    internal bool StepCareAndInterests(in TamagochiAutonomyContext c,float dt,bool noCliff,bool coordinatedLeisure,out bool result)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;
        result=false;
        if (noCliff && c.WateringCan?.Step(body,visual,state,motion,dt,coordinatedLeisure && CallRemaining<=0 && !Rest.Requested && !IslandNap.IsVisiting && !Leisure.Active)==true)
            return true;
        if (Perch.Active && Perch.Step(body,visual,state,motion,dt)) return true;
        if (c.Place.Orchard && noCliff && Interests.Step(body,visual,state,motion,dt,false,c.FruitSlots,
            c.Toys,out bool fed))
        {result=fed;return true;}
        if (c.Place.Orchard && noCliff && !motion.LeavingPond && FruitReaction.Step(body,visual,state,motion,c.FruitCarrier,dt)) return true;
        return false;
    }

    // A Leisure swim owns the Tamagochi until it is back on the shore (see TamagochiSwimOuting).
    // True: the frame ends here with the landing result in "result".
    internal bool StepSwimOuting(in TamagochiAutonomyContext c,float dt,bool noCliff,bool coordinatedLeisure,ref bool inWater,out bool result)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;
        result=false;
        if (SwimRequested) { SwimRequested=false; if (!SwimOuting.Active) SwimOuting.TryStart(state,c.Random,force:true); }
        if (!(noCliff && SwimOuting.Active)) return false;
        // U.8.4е: a call ends the swim (every Tamagochi); petting does not, picking up does (PickedUp).
        if (CallRemaining>0) { SwimOuting.End("called by the player"); return false; }
        Water.Ring(body,inWater,true,c.Location?.PresentationTime ?? 0); // the wake ring follows the swim's water (every Tamagochi)
        // Another need wins: swim out calmly. U.8.4е: only where the coordinator chooses (a wander-only
        // fixture that suspends it has no competing need).
        if (c.Place.Coordinated && !coordinatedLeisure) SwimOuting.Leave(state);
        var aim=SwimOuting.Target(body.Position,inWater,state,dt);
        var toward=aim-body.Position; toward.Y=0;
        bool swimMoving=motion.Step(body,toward,state,false,inWater,dt,true,out bool swimLanding,allowIslandDrift:false);
        inWater=motion.IsSwimmingAt(body);
        Water.Ring(body,inWater,false,0);
        bool swimmer=TamagochiTraversalProfile.CanSwim(state);
        if (swimMoving || inWater) Gait+=dt*(inWater && !swimmer ? 5.2f : Mathf.Clamp(motion.GroundSpeed*9,4,19));
        ImportedTamagochi.MovePose(visual,Gait,swimMoving,inWater,swimmer,motion.Sprinting,motion.Airborne,motion.GuidedFlight);
        Water.Splash(body,inWater && (swimMoving || !swimmer));
        if(c.SwimSound is {} audio)SwimAudio.Paddle(audio,dt,inWater && (swimMoving || !swimmer),ref SwimBeat);
        if (SwimOuting.Finished(body.Position,inWater)) { SwimOuting.ArrivedOnShore(); Roam=0; }
        result=swimLanding;
        return true;
    }

    // U.8.4д: the answered call counts down once per frame, before the places (island nap, perch, rest,
    // leisure); "called" while the Tamagochi is still farther than CallArrival from the player. Arrival ends
    // the call at once, so the places of the same frame already see it free.
    internal bool CountCall(in TamagochiAutonomyContext c,float dt)=>CountCall(c.Owner.Position,Leader(c),dt);
    internal bool CountCall(Vector3 from,Vector3 leader,float dt)
    {
        CallRemaining=Mathf.Max(0,CallRemaining-dt);
        Following=CallRemaining>0 && Flat(from,leader)>CallArrival;
        if (!Following) CallRemaining=0;
        return Following;
    }
    // Between leisure and the walk: the rock-route hold, the wake ring and the wander clock (every frame
    // that reaches the walk, for every Tamagochi). Returns "called".
    internal bool PrepareWalk(in TamagochiAutonomyContext c,float dt,Vector3? cliff,ref bool inWater,bool called)
    {
        if (cliff!=null) Roam=CliffHold; // U.8.4в (decision 11): no wander decision on a rock route
        Water.Ring(c.Owner,inWater,true,c.Location?.PresentationTime ?? 0); // the wake ring follows the walk's water (every Tamagochi)
        Roam-=dt;
        return called;
    }
    private static float Flat(Vector3 a,Vector3 b){a.Y=0;b.Y=0;return a.DistanceTo(b);}
    // U.8.4д/U.8.5е: the live leader of a call is the garden's player (every Tamagochi).
    private static Vector3 Leader(in TamagochiAutonomyContext c)=>c.FrameEnvironment?.PlayerPosition ?? c.Location?.PlayerPosition ?? default;

    // A raised place to climb (and maybe fly from) competes with the other free-time choices:
    // character, needs and skills decide (TamagochiPerchChoice), one decision every few seconds.
    // A chosen rock route starts next frame (startCliff); nothing else begins in between.
    // True: the frame ends here.
    internal bool StepPerchChoice(in TamagochiAutonomyContext c,bool noCliff,bool called,bool perchTime,bool inWater)
    {
        var motion=c.Motion;
        bool perchFree=perchTime && !motion.Airborne && !motion.LeavingPond && !inWater && CallRemaining<=0 &&
            !Rest.Requested && !IslandNap.IsVisiting && !Leisure.Active && !Interests.Busy && !SwimOuting.Active;
        return c.Place.HomeGarden && noCliff && !called && perchFree && Perch.TryChoose(c.Owner,c.State,motion,c.Random)!=null;
    }

    // Leisure places (sky, view, route). Autonomous rest requests come only from the coordinator.
    // True: the frame ends here.
    internal bool StepLeisure(in TamagochiAutonomyContext c,float dt,bool noCliff,bool inWater,bool coordinatedLeisure,bool called)
    {
        var motion=c.Motion;Leisure.PlayerAt=Leader(c);
        return c.Place.LeisurePlaces && noCliff && !motion.Airborne && !motion.LeavingPond && !inWater &&
            Leisure.Step(c.Owner,c.Visual,c.State,motion,dt,coordinatedLeisure && !called && !Rest.Requested && !IslandNap.IsVisiting && !Perch.Active && !Interests.Busy);
    }

    // A Leisure swim (in the garden pond) may start when the wander timer runs out (U.8.4е: every Tamagochi).
    internal bool TryStartSwim(in TamagochiAutonomyContext c,bool noCliff,bool called,bool coordinatedLeisure,bool inWater)=>
        c.Place.HomeGarden && Roam<=0 && noCliff && !called && coordinatedLeisure && !inWater &&
        c.Actor() is {} coordinator && SwimOuting.TryStart(c.State,c.Random,binding:coordinator.Individual);

    // Wander goal, wander pause, the walk itself (ground route, rock route, call, water) and the pose.
    internal bool StepWalk(in TamagochiAutonomyContext c,float dt,Vector3? cliff,bool called,bool inWater,bool coordinatedLeisure,ref bool usingGroundRoute)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;
        // What leads the walk: a call (no rock route while a call runs); leaving the pond leads to its
        // exit; a rock route; else wander.
        bool toPondExit=!called && motion.LeavingPond;
        // U.8.3: the clock ran in PrepareWalk; a new wander decision whenever it runs out.
        if (Roam<=0) DecideWander(c);
        Vector3 goal;
        if (called) goal=Leader(c); // U.8.4д: the player's live position
        else if (toPondExit) goal=GardenArt.SwimExit; // U.8.4г (decision 1): out of the water to the bank
        else if (cliff is Vector3 rock) goal=rock;
        else goal=WanderTarget;
        bool ordinaryWalk=!called && cliff==null && !motion.LeavingPond && !motion.Airborne && !inWater;
        if(c.Place.Coordinated && ordinaryWalk && c.Actor() is {} coordinator && coordinator.Allows(TamagochiActivity.Wander) && c.Location is {} pauseLocation &&
            WanderPause.Step(state,c.Id,new Vector2(body.Position.X-goal.X,body.Position.Z-goal.Z).Length()<.35f,pauseLocation.ActivitySeconds))
        {coordinator.PauseWander();usingGroundRoute=true;motion.Step(body,Vector3.Zero,state,false,false,dt,false,out _);ImportedTamagochi.MovePose(visual,Gait,false,false,false,false,false,false);return false;}
        // U.8.4г (decision 1): the social wander goal passes the area's ground filter too.
        if (ordinaryWalk && c.Location is {} location)
        {
            goal=location.SocialWanderGoal(body,visual,state,c.Id,goal,Wander);
            goal=Keep(c,goal,false);
        }
        if (c.Place.CoveLand) goal=CoastalCove.LandPoint(goal);
        var exit=c.Place.HomeGarden ? motion.RouteOffUpperPlatform(body.Position,goal) : goal;
        usingGroundRoute=(ordinaryWalk || called && !inWater && !motion.LeavingPond && !motion.Airborne && cliff==null) && exit==goal;
        Wander.GardenLandmarks=c.Place.GardenLandmarks;Wander.ContextOverride=c.Place.Zone==GardenZone.Village ? VillagePlan.Ground : null; // U.8.3а: environment of the zone
        Vector3 target=usingGroundRoute ? Wander.Next(body,goal,called ? .55f : .05f,retryAfterCooldown:called) : exit;
        // The step target passes the area's filter (water allowed when swimming, in water, on a rock route or called).
        Vector3 offset=Keep(c,target,inWater || cliff!=null || called)-body.Position;
        offset.Y=0;
        bool wantsGround=usingGroundRoute && !offset.IsZeroApprox();
        bool swimming=TamagochiTraversalProfile.CanSwim(state);
        if (cliff==null && !inWater)
        {
            if(usingGroundRoute || exit!=goal)offset=Wander.Steer(body,offset,dt);
            offset=TamagochiMotion.AvoidNeighbors(body,offset);
        }
        // The walk across the lawn to the foot of the rocks is ordinary ground: same local obstacle
        // and neighbour avoidance (the trail marker post, the bed, trees), not a straight press.
        else if (motion.CliffApproach && !inWater){offset=Wander.Steer(body,offset,dt);offset=TamagochiMotion.AvoidNeighbors(body,offset);}
        bool moving=motion.Step(body,offset,state,TamagochiPlayerCall.Runs(TamagochiActionContext.Garden,called,false,offset.Length()),inWater,dt,c.Place.HomeGarden,out bool hardLanding,allowIslandDrift:!called);
        if(usingGroundRoute)
        {
            var routeStatus=Wander.Track(body,target,wantsGround,dt,TamagochiWalkingPace.Evaluate(state.Run,state.RunAbility,false));
            if(!called)
            {
                c.Actor()?.ObserveWander(Wander.CurrentGoal,routeStatus,Wander.Replans);
                if(routeStatus==WanderStatus.Failed)Roam=0;
            }
        }
        if(motion.Airborne || motion.WallClimbing || motion.IsSwimmingAt(body))usingGroundRoute=false;
        inWater=c.Place.WaterCounts && motion.IsSwimmingAt(body);
        Water.Ring(body,inWater,false,0);
        bool landed=false;
        if (moving || inWater) Gait+=dt*(inWater && !swimming ? 5.2f : Mathf.Clamp(motion.GroundSpeed*9,4,19));
        ImportedTamagochi.MovePose(visual,Gait,moving,inWater,swimming,motion.Sprinting,motion.Airborne,motion.GuidedFlight);
        motion.PoseClimb(visual);
        Water.Splash(body,inWater && (moving || !swimming));
        if(c.SwimSound is {} audio)SwimAudio.Paddle(audio,dt,inWater && (moving || !swimming),ref SwimBeat);
        landed=c.Impact.Landing(state,hardLanding,hardLanding ? ExperienceSite(c,Perch) : null);
        return landed;
    }

    // A new wander goal. No safe goal: stand briefly, then look again; never fake movement.
    private void DecideWander(in TamagochiAutonomyContext c)
    {
        var body=c.Owner;
        // U.8.4г (decision 1): every Tamagochi picks within WanderRadius through the area's ground filter
        // (pond, trees, kitchen), WanderHold+2r s; being blocked is not forgotten by a new pick.
        var location=c.Location;var area=c.Place.Zone;
        var pick=Wander.Pick(body,body.Position,WanderRadius,location==null ? null : p=>location.ConstrainGoal(area,p,false));
        WanderTarget=pick.Goal;
        Roam=pick.Found ? WanderHold+c.Random()*2 : 1.5f+c.Random();
    }


    // U.7: where a physical event of this Tamagochi happened (a perch visit names its perch).
    internal static TamagochiExperienceSite? ExperienceSite(in TamagochiAutonomyContext c,TamagochiPillarVisit perch)=>
        TamagochiExperience.SiteAt(c.State,c.Owner.Position.X,c.Owner.Position.Y,c.Owner.Position.Z,perch.ExperienceSource);
}
