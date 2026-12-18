using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

internal sealed partial class ExpeditionCompanion
{
    internal ExpeditionPet Pet { get; private set; }
    internal CharacterBody3D Body { get; }
    internal Node3D Art { get; private set; }
    internal ExpeditionIntent Intent { get; private set; }=ExpeditionIntent.Observe;
    internal ExpeditionCompanion? Partner { get; set; }
    internal float SocialContact { get; set; }
    internal float SocialApproach { get; set; }
    internal bool WalkedTogether { get; set; }
    internal float Remaining { get; private set; }
    internal Vector3 Goal { get; private set; }
    internal bool AtGoal=>route.Status==ChaoRouteStatus.Arrived;
    // Carried by the player (the garden's own carry): no autonomy, no discoveries, no water planning.
    // U.6 FIX: a view of the shared carry contract (carrier: the player), as for Mori and residents.
    internal bool Held=>Layer.Held;
    internal bool Busy=>Held || InFlight || Pet.State.Carry.Recovering || AnsweringCall || Layer.PlayerCareActive || distress.Busy || waterTrip!=null ||rising.Active || CompanionThinking || (Remaining>0 && Intent is ExpeditionIntent.Rest or ExpeditionIntent.Sleep or ExpeditionIntent.Social or ExpeditionIntent.Investigate);
    internal bool ReadyForDiscovery=>!Held && !InFlight && !distress.Busy && waterTrip==null &&!rising.Active && !lying && !CompanionThinking && !ImportedChao.Pausing(Art);
    internal bool FollowingOrder=>Intent==ExpeditionIntent.Follow && clock<followOrderUntil;
    internal void HonorFollowOrder(float seconds)=>followOrderUntil=clock+seconds;
    // FIX.U7B: answering the player's call (Q) walks, as in the garden (ChaoPlayerCall).
    internal bool AnsweringCall=>Layer.Autonomy.Called;
    internal bool Transitioning=>rising.Active || ImportedChao.Pausing(Art);
    internal float NavigationFailure=>route.Status==ChaoRouteStatus.Unreachable ? 9 : route.Progress.NoProgressTime;
    internal float TargetTolerance { get; set; }=.45f;
    // U.6: sleep and calm rest are views of the shared rest cycle this executor reports to.
    internal bool Sleeping=>Pet.State.RestCycle.IsSleeping(this);
    // The expedition team's context for the current step; a companion driven directly (a check)
    // takes a standalone step of its own.
    internal ChaoSimulationContext? PhysiologyContext { get; set; }
    private readonly ChaoSimulationContext standalonePhysiology=new("companion (direct)",ChaoRestContext.Expedition);
    private void StepMeters(float dt)
    {
        var context=PhysiologyContext;
        if(context==null){context=standalonePhysiology;context.BeginStep();}
        Pet.State.Physiology.Step(context,dt);
    }
    // FIX.U7B: the garden's pickup reaction, throw and landing (ChaoDistress, ChaoPlayerThrow).
    private ChaoDistress distress=>Layer.Distress;
    internal bool InFlight=>Layer.InFlight;
    internal bool Distressed=>distress.Busy;
    internal int Throws { get; private set; }
    internal int Landings { get; private set; }
    // Thrown from the player's arms: the carry ends as "thrown", the flight belongs to Distress.
    internal void Thrown(Vector3 impulse)
    {
        Layer.Release(impulse,true);
        Throws++;
        Intent=ExpeditionIntent.Observe;Remaining=0;
    }
    // In the air until the landing; a flight over nothing (off the area) comes down on the area's
    // nearest safe ground, and a landing in deep water or on unwalkable ground is moved there too.
    internal bool AdvancePhysicalPriority(float dt,ExpeditionNavigation nav)
    {
        if(InFlight)navigation=nav;
        if(!Layer.TryAdvancePhysicalPriority(dt,out var step))return false;
        if(step.Landed)
        {
            Landings++;
            motion.Reset();
            SetIntent(ExpeditionIntent.Observe,Body.Position,ChaoAutonomyExecutor.SetDownWait);
        }
        return true;
    }
    // A relocation of the team while a companion flies: it lands where it is put.
    internal void AbortFlight()=>Layer.AbortFlight();
    // U.6 FIX: a fall from a ledge or a failed flight lands through the same contract as Mori and
    // the residents: one HardLanding upset per landing, 9 s of display.
    internal ChaoImpact Impact=>Layer.Impact;
    private bool Move(Vector3 direction,PetState state,bool running,bool water,float dt,float? surface=null)
    {
        bool moving=motion.Step(Body,direction,state,running,water,dt,false,out bool hardLanding,expeditionSurface:surface);
        if(Impact.Landing(state,hardLanding,hardLanding ? ChaoExperience.SiteAt(state,Body.Position.X,Body.Position.Y,Body.Position.Z,null,ActionArea.Replace("expedition/","")) : null))Orb?.SetUpset(true);
        return moving;
    }
    internal bool RestingHere=>lying && Pet.State.RestCycle.Owns(this) &&
        Pet.State.RestCycle.PhaseSeconds>5 && Intent==ExpeditionIntent.Rest;
    internal int Recoveries { get; private set; }
    internal readonly Random Random, AssessmentRandom, ChoiceVariation;
    internal ChaoInteractionLayer Layer { get; }
    private ExpeditionNavigation? navigation;
    private ChaoMotion motion=>Layer.Motion;
    internal ChaoMotion MotionForCheck=>motion;
    private ChaoWander steering=>Layer.Autonomy.Wander;
    private ChaoRising rising=>Layer.Autonomy.Rising;
    private ChaoRoute<Vector3> route=>steering.GroundRoute;
    private readonly Dictionary<(long,long),float> blockedEdges=new();
    private bool CompanionThinking => ChaoDecisionEngine.OwnsThought(Pet.State,this);
    private float nextPlan, clock, elapsed, phase, followOrderUntil;
    private bool lying, sitRest;
    private EmotionOrb? Orb=>Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb);
    internal string RouteDebug=>$"goal {Goal}, {route.Status}, waypoint {route.Waypoint}, remaining {route.Remaining}, speed {motion.GroundSpeed}, no progress {route.Progress.NoProgressTime}, {route.Failure}";
    internal object NavigationDiagnostic=>NavigationView();
    internal object NavigationView(object? reservations=null,object? expedition=null)=>new { owner=ControllingWaterGoal ? "Water crossing" : "Expedition",reservations,expedition,
        visual=ImportedChao.VisualSnapshot(Art,Body,motion.AirPhase),
        activity=Intent.ToString(), decision=Pet.State.ExpeditionDecision, wander=new { target=Goal.ToString(), status=route.Status.ToString(),
            waypoint=route.Waypoint?.ToString() ?? "none", remainingWaypoints=route.Remaining,
            replans=route.Retries, replanReason=route.ReplanReason, cancelReason=route.CancelReason,
            noProgressTime=route.Progress.NoProgressTime, stallTime=route.Progress.StallTime, lastFailure=route.Failure } };

    internal ExpeditionCompanion(Node3D parent,ExpeditionPet pet,Vector3 at,int slot,Guid? session=null,ExpeditionNavigation? navigation=null)
    {
        Pet=pet;int seed=17;foreach(char letter in pet.Id)seed=unchecked(seed*31+letter);Random=new Random(seed);
        AssessmentRandom=new Random(seed^0x31A82D);ChoiceVariation=new Random(seed^0x427B91);
        InitLifecycle(seed,session ?? Guid.NewGuid());
        Body=new CharacterBody3D { Name="ExpeditionChao"+slot,Position=at,CollisionLayer=0,CollisionMask=1,FloorSnapLength=.18f };
        Body.AddChild(ChaoBodyShape.For(pet.State,Vector3.One).Collider());
        parent.AddChild(Body); Body.AddToGroup("GardenChao");
        Art=GardenEgg.BuildChaoArt(Body,pet.State,pet.Color); ImportedChao.ApplyDevelopment(Art,pet.State);
        this.navigation=navigation;
        Layer=new(new LayerOwner(this,parent),new ChaoAutonomyExecutor(gardenPlaces:false));
        steering.GardenLandmarks=false;
        motion.GardenPond=false;
        Goal=at; Remaining=2+slot*1.7f;
    }
    private sealed class LayerOwner(ExpeditionCompanion member,Node3D world) : IChaoLayerOwner
    {
        public CharacterBody3D Body=>member.Body;
        public Node3D Art=>member.Art;
        public PetState State=>member.Pet.State;
        public bool Hatched=>!State.IsEgg;
        public string Id=>member.Pet.Id;
        public string Color=>member.Pet.Color;
        public Node3D World=>world;
        public GardenActivityAdapter? AdapterIfCreated=>null;
        public GardenCourtship? Courtship=>null;
        public ChaoAutonomyEnvironment Environment=>ChaoAutonomyEnvironment.For(GardenZone.Expedition);
        public ChaoFlightSurface FlightSurface=>member.navigation?.FlightSurface ?? new(false);
        public bool InWaterForOffer
        {
            get
            {
                if(member.navigation is not {} nav)return false;
                var at=Body.Position;
                var point=new Vector2(at.X,at.Z);
                return ChaoTraversalProfile.InDeepWater(nav.Water.Depth(point),ChaoBody.FeetY(Body),nav.Water.LevelAt(point));
            }
        }
        public bool CareBlocked=>member.lying || member.rising.Active || member.motion.Airborne ||
            member.ControllingWaterGoal || member.Held || InWaterForOffer;
        public void StepPhysiology(float dt)=>member.StepMeters(dt);
        public void Place(Vector3 at){Body.Position=at;Body.ResetPhysicsInterpolation();}
        public void Hatch()=>throw new InvalidOperationException("Eggs cannot join an expedition.");
        public void InterruptInteraction(string reason)=>member.CancelForInteraction(reason);
    }
    // Editor rebind: only the view changes. The action (identity, target, phase, reservations,
    // shared session), the water phase, the route and every generator stay; thought ownership
    // moved with KeepCurrentRuntimeFrom. Later rewards go to the new state through Pet.
    internal int Rebinds { get; private set; }
    internal void Rebind(ExpeditionPet current)
    {
        bool changedGeometry=Pet.State.Form!=current.State.Form || Pet.State.CanAct!=current.State.CanAct;
        bool changed=changedGeometry || Pet.Color!=current.Color;
        Pet=current;Rebinds++;
        if(!changed)return;
        var previousArt=Art;
        Art=GardenEgg.BuildChaoArt(Body,current.State,current.Color);
        ImportedChao.ApplyDevelopment(Art,current.State);
        ImportedChao.RebindPresentation(previousArt,Art);
        ImportedChao.BindPresentation(Art,current.State,id:current.Id);
        Body.RemoveChild(previousArt);previousArt.QueueFree();
    }
    internal void SetIntent(ExpeditionIntent intent,Vector3 goal,float duration,bool idea=false,ChaoDeliberationProfile? thought=null,
        string owner=Executor,Action<ChaoActionOutcome,string>? cancel=null,bool keepCall=false)
    {
        // The previous action ends first: its period elapsed, or the new intent interrupted it.
        EndAction(Remaining<=0 ? ChaoActionOutcome.PeriodElapsed : ChaoActionOutcome.Interrupted,"Intent replaced: "+intent);
        Pet.State.RestCycle.Wake(this,Remaining<=0 ? ChaoWakeCause.Natural : ChaoWakeCause.Interrupted,rising:lying);
        if((lying || intent==ExpeditionIntent.Investigate && ImportedChao.IsCrawling(Art)) && !rising.Active) { rising.Begin(Art); lying=false; }
        ChaoThought.Clear(Art,Pet.State,this); Orb?.SetMealHappy(false);
        followOrderUntil=0;
        if(!keepCall)Layer.Autonomy.ClearCall();
        Intent=intent; Goal=goal; Remaining=duration; elapsed=0; nextPlan=0;
        ChaoDecisionEngine.CancelThought(Pet.State,this,"Intent replaced");
        if(idea)ChaoDecisionEngine.BeginThought(Pet.State,this,thought ?? ChaoDecisionEngine.Deliberate(Pet.State,
            new(intent.ToString(),"Choose expedition intent",.45f,.55f,0,.25f,.12f,2)));
        TargetTolerance=.45f;
        sitRest=intent==ExpeditionIntent.Rest && Random.NextDouble()<.6;
        SocialContact=SocialApproach=0;WalkedTogether=false;
        ResetGroundRoute("intent changed");
        BeginAction(intent,goal,owner,cancel,idea ? "Chose "+intent : "Intent "+intent);
    }
    // Follow replanning, discovery phases and shared walks move the goal of the same action.
    internal void UpdateGoal(Vector3 goal)
    {
        if(Goal.DistanceTo(goal)<=(TargetTolerance<.3f ? .05f : .65f))return;
        Goal=goal;GoalUpdates++;
        if(Action is {} action && Lifecycle.Owns(action)){action.Target=TargetOf(goal);action.NavigationReplans++;}
        nextPlan=Math.Max(nextPlan,clock+.12f);
        route.SetGoal(goal);
        steering.ResetSteering();
    }

    private void ResetGroundRoute(string reason)
    {
        if(!route.Goal.HasValue)return;
        steering.ClearRoute(reason);
    }
    internal void HoldSocial(float seconds=8) => Remaining=Mathf.Max(Remaining,seconds);
    // Picked up: whatever it was doing (a walk, a thought, a water crossing, resting) simply stops; no
    // result of an unfinished action is recorded. Needs and mood keep running while it is held.
    // Shared carry contract (the same as Mori and the residents): this adapter's cancellation runs
    // inside the contract, which wakes the rest once and owns the Held state. A companion carried
    // into the next area is already held by the player: no second reaction, the held time goes on.
    private void CancelForInteraction(string reason)
    {
        Cancel(ChaoActionOutcome.Interrupted,reason);
        ResetWaterTravel(); Partner=null; rising.Cancel(); lying=false;
        ChaoDecisionEngine.CancelThought(Pet.State,this,reason);
        ChaoThought.Clear(Art,Pet.State,this); Orb?.SetMealHappy(false);
        ImportedChao.ClearActionPause(Art); ImportedChao.StandForAction(Art);
        ResetGroundRoute(reason); blockedEdges.Clear();
        Intent=ExpeditionIntent.Observe; Remaining=0;
    }
    internal void BeginHeld()
    {
        if(Held)CancelForInteraction("Resumed carry");
        Layer.PickUp();
    }
    internal void StepHeld(float dt)=>Layer.AdvanceCarriedFrame(Body.Position,false,dt);
    // Set down: it looks around for a moment and then decides afresh from where it now is.
    internal void EndHeld(Vector3 at)
    {
        Layer.Owner.Place(at);
        Body.Rotation=new(0,Body.Rotation.Y,0);
        Layer.SetDownHere();
        ImportedChao.StandForAction(Art); ImportedChao.MovePose(Art,0,false,false,false,false,false,false);
        SetIntent(ExpeditionIntent.Observe,at,0);
    }
    private FieldFrame? fieldFrame;

    internal void Step(float dt,ExpeditionNavigation nav,Camera3D camera,Vector3 player)=>Advance(dt,nav,player,null);

    internal bool Advance(float dt,ExpeditionNavigation nav,Vector3 player,ExpeditionTeam? team)
    {
        if(AdvancePhysicalPriority(dt,nav))return false;
        fieldFrame ??= new(this);
        fieldFrame.Navigation=nav;
        fieldFrame.PlayerPosition=player;
        fieldFrame.Team=team;
        bool usingGroundRoute=false;
        Layer.StepAutonomy(dt,new(null,Array.Empty<ToyCar>(),null,null),ref usingGroundRoute,fieldFrame);
        Layer.EndPhysiologyFrame(dt,stepIfMissing:false);
        return true;
    }

    // The expedition's operations of a frame. The order of the phases is ChaoAutonomyExecutor.Step's;
    // this answers them with the team's targets, the study sessions, the water crossing and the walk.
    private sealed class FieldFrame(ExpeditionCompanion member) : IChaoFrameEnvironment, IChaoDecisionSource
    {
        internal ExpeditionNavigation Navigation=null!;
        internal ExpeditionTeam? Team;
        private bool commitmentElapsed;
        public Vector3 PlayerPosition { get; set; }
        public bool InWater=>member.IsImmersed(Navigation);
        public bool PoseSupported=>member.Body.TestMove(member.Body.GlobalTransform,Vector3.Down*.12f);
        public object? ThoughtOwner=>member;
        public IChaoDecisionSource? Decisions=>Team!=null ? this : null;
        public void ValidateRestSupport()=>member.ValidateRestSupport(Navigation);
        public void AdvanceActivityTime(float dt)
        {
            // The current action owns the entire last committed physics step.
            commitmentElapsed=member.Remaining<=0;
            member.AdvanceActivityTime(dt);
        }
        public void CallEnded()=>member.CallEnded();
        public void RouteInterrupted(string reason)=>member.ResetGroundRoute(reason);
        public bool TraverseWater(float dt)
        {
            if(!member.StepWater(dt,Navigation,PlayerPosition))return false;
            member.ResetGroundRoute("water or crossing preparation");
            return true;
        }
        public bool StepPlayerCare(float dt,out bool changed)
        {
            if(!member.Layer.StepPlayerCare(dt,out changed))return false;
            if(changed && member.Body.GetTree().CurrentScene is GardenGame game)game.SaveExpeditionCare();
            return true;
        }
        // A study session, a forced regroup and the team's moving goal (Follow, a call) of the
        // current action: the goal moves, the action and its thought stay.
        public bool StepCurrentAction(float dt,bool mayChoose)
        {
            if(Team==null)return false;
            Team.StepMemberDiscovery(member,PlayerPosition,dt,mayChoose);
            if(!member.Busy && Team.RegroupTarget(member,PlayerPosition) is {} goal)
            {
                member.Partner=null;
                member.SetIntent(ExpeditionIntent.Follow,goal,10);
            }
            Team.RefreshMemberTarget(member,PlayerPosition,dt);
            return false;
        }
        // The slot is free when the current intent's period has run out and nothing owns the body.
        public bool PrepareDecision()=>Team!=null && commitmentElapsed && member.Remaining<=0 && !member.Busy;
        public ChaoStartAttempt TryStartDecision()
        {
            if(Team==null)return ChaoStartAttempt.NoCandidate;
            member.ChooseIntent(Team,PlayerPosition);
            return member.Action!=null ? ChaoStartAttempt.Started : ChaoStartAttempt.NoCandidate;
        }
        public void FaceThought(float dt)=>member.Face(member.Goal,dt);
        public void ThoughtInterrupted()=>member.SetIntent(ExpeditionIntent.Observe,member.Body.Position,0);
        public bool Execute(float dt,bool inWater,bool called,ref bool usingGroundRoute)
        {
            if(!inWater && TraverseWater(dt))return false;
            if(!member.MoveToTarget(dt,Navigation,PlayerPosition))member.PresentAtTarget(dt,Navigation);
            usingGroundRoute=member.route.Goal.HasValue;
            return false;
        }
    }

    internal void ChooseIntent(ExpeditionTeam team,Vector3 player)
    {
        Partner=null;
        var (facts,anyFriend)=team.DecisionCompany(this);
        var intent=ExpeditionDecisions.Choose(Pet.State,anyFriend,Random,team.Navigation.Safe(Body.Position),
            team.Order==ExpeditionOrder.Follow,team.PlayerMovingWithFollowOrder,out var decision);
        Pet.State.ExpeditionDecision=decision;
        var plan=team.PlanIntentTarget(this,player,intent,decision,facts,anyFriend);
        SetIntent(plan.Intent,plan.Goal,plan.Seconds,plan.Intent==ExpeditionIntent.Explore || plan.Partner!=null,plan.Thought);
        if(plan.Partner is not {} peer)return;
        peer.SetIntent(plan.Intent,plan.PartnerGoal,plan.Seconds,true);
        Partner=peer;
        peer.Partner=this;
        team.StartPair(this,peer,plan.Intent==ExpeditionIntent.Rest ? "ExpeditionSharedRest" : "ExpeditionSocial");
        ChaoSounds.Play(Art,"voice");
    }

    private void ValidateRestSupport(ExpeditionNavigation nav)
    {
        var state=Pet.State;
        if(lying && state.RestCycle.Owns(this) && !CanRestOnSupport(nav))
        {
            state.RestCycle.Wake(this,ChaoWakeCause.LostSupport,rising:false);
            state.RestCycle.Release(this);
            lying=false;
            ImportedChao.CloseEyes(Art,false);
            SetIntent(ExpeditionIntent.Observe,Body.Position,0);
        }
    }

    private void AdvanceActivityTime(float dt)
    {
        Remaining-=dt; elapsed+=dt; clock+=dt;
        SyncActionPhase();
        var rest=Pet.State.RestCycle;
        if(!rising.Active && !ImportedChao.Pausing(Art) && rest.Owns(this) &&
            rest.Phase is ChaoRestPhase.Rising or ChaoRestPhase.Waking)
            rest.Finish(this);
    }

    private void CallEnded()
    {
        if(waterTrip==null)SetIntent(ExpeditionIntent.Observe,Body.Position,0);
        else Remaining=0;
    }

    private bool MoveToTarget(float dt,ExpeditionNavigation nav,Vector3 player)
    {
        var state=Pet.State;
        if(motion.Airborne || motion.WallClimbing)
        {
            ResetGroundRoute("special traversal");
            Move(Vector3.Zero,state,false,false,dt);
            ImportedChao.MovePose(Art,phase,false,false,false,false,motion.Airborne,motion.GuidedFlight);
            return true;
        }

        Vector3 delta=Goal-Body.Position;delta.Y=0;
        if(Intent!=ExpeditionIntent.Observe)
        {
            route.SetGoal(Goal);
            if(route.Status is not (ChaoRouteStatus.Arrived or ChaoRouteStatus.Moving) || !route.Complete(Body.Position,TargetTolerance))
            {
                WalkGround(dt,nav,player,state,delta);
                return true;
            }
            ArrivedAtGoal();
        }
        else ResetGroundRoute("observing");
        return false;
    }

    private void PresentAtTarget(float dt,ExpeditionNavigation nav)
    {
        var state=Pet.State;
        Move(Vector3.Zero,state,false,false,dt);
        if(Intent is ExpeditionIntent.Rest or ExpeditionIntent.Sleep)
        {
            if(!lying && !CanRestOnSupport(nav))
            {
                SetIntent(ExpeditionIntent.Observe,Body.Position,0);
                return;
            }
            var rest=state.RestCycle;
            bool sleep=Intent==ExpeditionIntent.Sleep;
            var kind=sleep ? ChaoRestKind.Sleep : ChaoRestKind.CalmRest;
            if(!rest.Owns(this) && !rest.Enter(this,kind,sleep ? ChaoRestPhase.Preparing : ChaoRestPhase.Resting,
                sleep ? "expedition ground" : sitRest ? "sitting" : "watching the clouds"))return;
            lying=true;
            if(sleep && rest.Phase==ChaoRestPhase.Preparing && rest.PhaseSeconds>=2)
                rest.Progress(this,ChaoRestPhase.Sleeping);
            float resting=(float)rest.PhaseSeconds;
            if(sitRest)
            {
                ImportedChao.StandForAction(Art);ImportedChao.CourtshipPose(Art,0,0);
                float blend=Mathf.SmoothStep(0,1,Mathf.Min(resting/1.5f,1));Art.Position*=blend;Art.Rotation*=blend;
            }
            else if(resting<2 || sleep)
            {
                using var pose=ImportedChao.AuthorizeSleep(Art,this,()=>lying);
                if(!pose.Granted){}
                else if(rest.Phase==ChaoRestPhase.Sleeping)ImportedChao.SleepPose(Art,resting,state.Manners);
                else ImportedChao.LieDown(Art,resting/2,state.Manners);
            }
            else ImportedChao.CloudPose(Art,resting-2);
        }
        else
        {
            ImportedChao.MovePose(Art,phase,false,false,false,false,false,false);
            if(Intent==ExpeditionIntent.Social && Partner!=null)
            {
                Face(Partner.Body.Position,dt); Orb?.SetMealHappy(true);
            }
            else if(Art.FindChild("HeadPivot",true,false) is Node3D head)
                head.Rotation=new(-.12f,Mathf.Sin(elapsed*.36f)*.35f,0);
        }
    }


    private bool CanRestOnSupport(ExpeditionNavigation nav)
    {
        var point=new Vector2(Body.Position.X,Body.Position.Z);
        return !motion.Airborne && nav.Water.Depth(point)<=.018f &&
            Body.MoveAndCollide(Vector3.Down*.12f,testOnly:true) is {} floor && floor.GetNormal().Y>.52f;
    }
    private void WalkGround(float dt,ExpeditionNavigation nav,Vector3 player,PetState state,Vector3 delta)
    {
        if(route.Status==ChaoRouteStatus.Arrived && route.Reopen("displaced from destination"))nextPlan=clock;
        if(route.Status==ChaoRouteStatus.Unreachable && Intent==ExpeditionIntent.Follow && !route.IsProblem(Goal))
        {
            ResetGroundRoute("temporary block expired");
            route.SetGoal(Goal);
        }
        if(route.Status==ChaoRouteStatus.Planning && clock>=nextPlan)
        {
            foreach(var expired in new List<(long,long)>(blockedEdges.Keys))
                if(blockedEdges[expired]<=clock)blockedEdges.Remove(expired);
            bool Excluded(long a,long b) => blockedEdges.TryGetValue((Math.Min(a,b),Math.Max(a,b)),out float until) && until>clock;
            var points=nav.Plan(Body,Goal,blockedEdges.Count>0 ? Excluded : null,out string reason);
            if(points.Length>0)route.SetPath(points);
            else
            {
                if(reason.StartsWith("unsafe goal",StringComparison.Ordinal) || reason.StartsWith("goal has no",StringComparison.Ordinal))route.Fail(reason);
                else route.Retry(reason);
                nextPlan=clock+.65f;
            }
        }
        const float waypointRadius=.42f;
        var aim=route.Aim(Body.Position,waypointRadius) ?? (route.Status==ChaoRouteStatus.Moving ? Goal : Body.Position);
        if(Flat(Body.Position,player)<1.15f && route.TryBypassWaypoint((current,next)=>
            Mathf.Abs(current.Y-player.Y)<.6f && Flat(current,player)<waypointRadius &&
            ChaoGroundNavigation.CheckSegment(Body,Body.Position,next,nav.Ground)==GroundRejection.None))
            aim=route.Aim(Body.Position,waypointRadius) ?? Goal;
        var toward=aim-Body.Position;toward.Y=0;
        steering.ContextOverride=nav.Ground;
        toward=steering.Steer(Body,toward,dt,player);
        var ahead=Body.Position+toward.Normalized()*.35f;ahead.Y=nav.Height(ahead.X,ahead.Z)+.02f;
        if(nav.Water.Depth(new(ahead.X,ahead.Z))>.015f)toward=Vector3.Zero;
        bool running=ChaoPlayerCall.Runs(ChaoActionContext.Expedition,AnsweringCall,Intent==ExpeditionIntent.Follow,delta.Length());
        bool moving=Move(toward,state,running,false,dt);
        phase+=motion.GroundSpeed*dt*5.4f;
        ImportedChao.MovePose(Art,phase,moving,false,false,motion.Sprinting,motion.Airborne,motion.GuidedFlight);
        bool intent=route.Status==ChaoRouteStatus.Moving;
        float pace=ChaoPlayerCall.Pace(state.Run,state.RunAbility,running);
        var progress=steering.TrackProgress(Body,aim,intent,dt,pace,out string? failure);
        if(!intent || failure==null && progress==NavigationProgressState.Moving)return;

        if(nav.EdgeAt(Body.Position,aim) is {} edge)blockedEdges[edge]=clock+6;
        route.Retry(failure ?? "no route progress");
        steering.ResetSteering();
        nextPlan=clock+.25f;
    }

    internal void Face(Vector3 target,float dt)
    {
        var d=target-Body.Position; if(d.LengthSquared()>.1f)Body.Rotation=new(0,Mathf.RotateToward(Body.Rotation.Y,Mathf.Atan2(d.X,d.Z),dt*1.65f),0);
    }
    internal static float Flat(Vector3 a,Vector3 b) { a.Y=b.Y=0;return a.DistanceTo(b); }
}
