using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

internal sealed class GardenActivityClaims
{
    private readonly TamagochiReservations registry;
    private readonly Func<string> area;
    internal GardenActivityClaims(TamagochiReservations registry,Func<string> area){this.registry=registry;this.area=area;}
    internal static string ActorId(CharacterBody3D actor)=>actor is GardenEgg egg ? egg.Data.Id :
        actor.IsInsideTree() && actor.GetTree().CurrentScene is GardenGame game && game.IsMoriActor(actor) ? "main" : "actor-"+actor.GetInstanceId();
    internal static ResourceKey Key(TamagochiReservations registry,string area,Node3D target)=>
        registry.Key(area,target is ToyCar ? "Toy" : "Fruit",target.GetInstanceId().ToString());
    internal bool Free(Node3D target,CharacterBody3D actor)
    {
        var lease=registry.Find(Key(registry,area(),target));
        return lease==null || lease.Owner.TamagochiId==ActorId(actor);
    }
    internal ResourceReservation? Acquire(Node3D target,CharacterBody3D actor)=>
        registry.Acquire(new(Key(registry,area(),target),Valid:()=>Live(target) && Live(actor)),
            registry.Begin(ActorId(actor),"TamagochiInterests"));
    internal ResourceReservation? Acquire(Node3D target,CharacterBody3D actor,TamagochiActionLifecycle lifecycle,TamagochiAction action)=>
        registry.AcquireForAction(new(Key(registry,area(),target),Valid:()=>Live(target) && Live(actor)),lifecycle,action);
    private static bool Live(Node node)=>GodotObject.IsInstanceValid(node) && node.IsInsideTree() && !node.IsQueuedForDeletion();
    private ResourceRequest Rest(CharacterBody3D actor)=>new(registry.Key(area(),"Ground rest",actor.GetInstanceId().ToString()),
        actor.Position,()=>Live(actor),other=>other.Request.Key.Kind=="Ground rest" &&
            other.Request.Data is Vector3 point && point.DistanceTo(actor.Position)<.72f);
    internal bool RestFree(CharacterBody3D actor)=>registry.IsAvailable(Rest(actor),registry.Find(Rest(actor).Key)?.Owner);
    internal ResourceReservation? ReserveRest(CharacterBody3D actor)=>registry.Acquire(Rest(actor),registry.Begin(ActorId(actor),"TamagochiRest"));
    internal ResourceReservation? ReserveRest(CharacterBody3D actor,TamagochiActionLifecycle lifecycle,TamagochiAction action)=>
        registry.AcquireForAction(Rest(actor),lifecycle,action);
    internal void Release(ResourceReservation? lease){if(lease!=null)registry.Release(lease);}
    internal bool IsTarget(ResourceReservation lease,Node3D target)=>registry.Owns(lease) &&
        lease.Request.Key==Key(registry,area(),target);
    internal void AssignGroundRest(TamagochiRest rest,ResourceReservation lease)=>rest.AdoptGroundReservation(registry,lease);

}
internal sealed record GardenActivityContext(Node3D World,bool MainGarden,string AreaId,IEnumerable<FruitTree> Fruits,IEnumerable<ToyCar> Toys,
    GardenActivityClaims Claims,Func<CharacterBody3D,int> SocialTargets,Func<CharacterBody3D,bool> StartSocial,double GardenSeconds=0,bool UseGardenTime=false);

// Connects the pure selector to the same executors used by both old update paths.
// Step/physics/animation remain in the Tamagochi's interaction layer (GardenGame.StepTamagochi) and its components.
internal sealed class GardenActivityAdapter : ITamagochiAutonomyActivities
{
    TamagochiIndividualAction ITamagochiAutonomyActivities.Individual=>Individual;
    bool ITamagochiAutonomyActivities.Allows(TamagochiActivity activity)=>Allows(activity);
    void ITamagochiAutonomyActivities.PauseWander()=>PauseWander();
    void ITamagochiAutonomyActivities.ObserveWander(Vector3? goal,WanderStatus status,int replans)=>ObserveWander(goal,status,replans);

    private readonly CharacterBody3D actor;
    private readonly Func<Node3D> art;
    private readonly TamagochiInterests interests;
    private readonly TamagochiRest rest;
    private readonly TamagochiLeisure leisure;
    private readonly TamagochiMotion motion;
    private readonly string stableId;
    private readonly double phaseOffset;
    internal GardenRhythmContext Rhythm { get; private set; }=new(0,"","",false);
    internal readonly TamagochiActivityCoordinator Coordinator;
    private GardenActivityContext context=null!;
    private PetState pet=null!;
    private ResourceReservation? claim;
    private void ReleaseClaim(){context?.Claims.Release(claim);claim=null;}
    private bool started,extra,asleep,social,socialBall;
    private double nextScan;
    private ActivityAvailability[] available=Array.Empty<ActivityAvailability>();
    private int lastLevels=-1;
    private double nextScoreRefresh;
    private Vector3? observedWanderGoal;
    private WanderStatus? observedWanderStatus;
    private TamagochiActionLifecycle Lifecycle=>Coordinator.Lifecycle!;
    internal TamagochiIndividualAction Individual { get; }
    internal GardenActivityAdapter(CharacterBody3D actor,Func<Node3D> art,TamagochiInterests interests,TamagochiRest rest,TamagochiLeisure leisure,TamagochiMotion motion,string id,Guid? session=null)
    {
        stableId=id;phaseOffset=GardenRhythmContext.OffsetFor(id);this.actor=actor;this.art=art;this.interests=interests;this.rest=rest;this.leisure=leisure;this.motion=motion;
        rest.Actor=actor;
        int seed=17;foreach(char c in id)seed=unchecked(seed*31+c);Coordinator=new(new Random(seed));
        Coordinator.Lifecycle=new(id,session ?? Guid.NewGuid());
        Individual=new(Coordinator,()=>context==null ? (LeisureDestinationCatalog.Area,Coordinator.Now) : (context.AreaId,context.GardenSeconds));
        leisure.BindLifecycle(Individual,art);
        interests.BindLifecycle(Individual);
        rest.BindLifecycle(Individual);
    }
    internal void RebindState(PetState updated)
    {
        pet=updated;
        interests.RebindState(updated);
        leisure.RebindState(updated);
    }

    internal bool Allows(TamagochiActivity activity)=>Coordinator.SelectedActivity==activity;
    internal void CancelTarget(Node3D target)
    {
        if(claim==null || !context.Claims.IsTarget(claim,target) || interests.Target!=target)return;
        interests.Cancel(actor,art());ReleaseClaim();Coordinator.Fail("Player took the reserved item");started=socialBall=false;
    }
    private void StartWander()
    {
        var action=Lifecycle.TryPlan(context.AreaId,"Wander","Free roaming","TamagochiWander",Coordinator.LastDecision,
            ActivityInterruptibility.LongOptional,context.GardenSeconds,"Coordinator granted a roaming period");
        if(action!=null)
        {
            observedWanderGoal=null;observedWanderStatus=null;
            Lifecycle.Confirm(action,TamagochiActionPhase.Executing);
        }
    }
    internal void ObserveWander(Vector3? goal,WanderStatus status,int replans)
    {
        if(Lifecycle.Current is not {Type:"Wander",Outcome:null} action)return;
        if(goal!=observedWanderGoal)
        {
            observedWanderGoal=goal;
            if(goal is {} target)action.Target=$"{target.X:F2}, {target.Z:F2}";
        }
        if(status!=observedWanderStatus || action.Navigation=="Paused")
        {observedWanderStatus=status;action.Navigation=status.ToString();}
        action.NavigationReplans=replans;
    }
    internal void PauseWander()
    {if(Lifecycle.Current is {Type:"Wander",Outcome:null} action)action.Navigation="Paused";}
    private TamagochiAction? observedResult;
    private void ObserveResult()
    {
        if(Lifecycle.Current is {Outcome:not null} pending && !Lifecycle.RetryCleanup(pending))return;
        // A shared session may already have applied the participant's result; the adapter
        // still resets its own start state exactly once per result.
        if(Lifecycle.Last is {} result && (Coordinator.ApplyActionResult(result) || Coordinator.Applied(result)) && !ReferenceEquals(observedResult,result))
        {observedResult=result;started=socialBall=false;if(result.Type!="Wander")nextScan=0;}
    }
    internal void CancelAction(string reason,bool physiological=false)
    {
        if(Lifecycle.Current is {Outcome:null} action)
        {
            if(action.CancelExecutor is {} cancel)cancel(physiological ? TamagochiActionOutcome.Interrupted : TamagochiActionOutcome.Cancelled,reason);
            else if(action.Type=="Leisure route")leisure.Cancel(art(),reason,physiological);
            else Lifecycle.End(action,physiological ? TamagochiActionOutcome.Interrupted : TamagochiActionOutcome.Cancelled,reason);
        }
        ObserveResult();
        if(interests.Busy)interests.ForgetFinishedPlayback(art());
    }
    internal bool CanUseTarget(Node3D target)=>Usable(target);
    internal void Begin(float dt,PetState state,GardenActivityContext scene,bool sleeping,bool controlled,bool shared,bool extraLeisure,bool courtship=false)
    {
        pet=state;TamagochiToyAutonomy.For(pet).Bind(stableId);context=scene;
        Rhythm=new(scene.GardenSeconds,scene.AreaId,stableId,scene.UseGardenTime,phaseOffset);pet.DailyRhythm=Rhythm;
        leisure.BindContext(state,scene.AreaId,stableId,scene.World,scene.GardenSeconds);
        pet.GardenActivity=Coordinator;Coordinator.Advance(dt);asleep=sleeping;extra=extraLeisure;social=shared;
        ObserveResult();
        if(interests.Busy)interests.ForgetFinishedPlayback(art());
        if(Lifecycle.Current is {Outcome:not null})return;
        // A shared session action is owned by its executor: the social flag must not cancel it.
        // The same holds for an individual social reaction (G.8) and the way over to make up (G.8A): their executor ends them itself.
        bool sessionOwned=Lifecycle.Current is {Outcome:null,SharedSessionId:not null} or {Outcome:null,Type:"Social reaction" or "Making up"};
        if(controlled || shared && !sessionOwned || Lifecycle.Current is {CancelExecutor:null} && (interests.Busy || sleeping || rest.Requested || extraLeisure))
            CancelAction(controlled ? "Player interaction or call" : "Executor took over");
        if(leisure.Active && (controlled || shared || motion.Airborne || motion.Recovering || !LeisureDestinationCatalog.HasArea(scene.AreaId)))leisure.Cancel(art());
        ObserveResult();
        if(Lifecycle.Current is {Outcome:not null})return;
        if(controlled){ReleaseClaim();Coordinator.Suspend("Player interaction or call");started=false;return;}
        // G.2A: the courtship executor owns the body (flowers, pose, pair): no other action runs or starts.
        if(courtship)
        {
            if(Lifecycle.Current is {Outcome:null})CancelAction("Courtship");
            if(leisure.Active)leisure.Cancel(art());
            ObserveResult();ReleaseClaim();Coordinator.Suspend("Courtship");started=false;return;
        }
        // An idle visit to a perch or a stroll of its own waits when the weather turns.
        if(leisure.Weather.Calls && Lifecycle.Current is {Outcome:null,Type:"Perch visit",Phase:TamagochiActionPhase.Approaching} && !motion.Airborne && actor.Position.Y<.3f)
        {CancelAction("The weather turned");ObserveResult();if(Lifecycle.Current is {Outcome:not null})return;}
        if(Lifecycle.Current is {Outcome:null,CancelExecutor:not null,Category:{} category} owned)
        {Coordinator.AdoptManaged(owned,category);started=false;return;}
        if(Coordinator.SelectedActivity==null)Coordinator.Suspend("");
        if(shared)
        {LegacySharedFrames++;Coordinator.Adopt(Coordinator.SelectedActivity==TamagochiActivity.Play ? TamagochiActivity.Play : TamagochiActivity.Socialize,"shared social executor",ActivityInterruptibility.Atomic);started=true;return;}
        if(interests.Busy)
        {Coordinator.Adopt(socialBall ? TamagochiActivity.Socialize : interests.Category,"TamagochiInterests",interests.Interruptibility);started=true;return;}
        var ownToy=context.Toys.FirstOrDefault(t=>t.PlayedBy(actor));
        if(ownToy!=null){Coordinator.Adopt(socialBall || Coordinator.SelectedActivity==TamagochiActivity.Socialize ? TamagochiActivity.Socialize : TamagochiActivity.Play,"ToyCar / "+ownToy.ItemName,ActivityInterruptibility.Atomic);started=true;return;}
        if(sleeping || rest.Requested){Coordinator.Adopt(TamagochiActivity.Sleep,"TamagochiRest",ActivityInterruptibility.Atomic);started=true;return;}
        if(extraLeisure){Coordinator.Adopt(TamagochiActivity.Leisure,"existing garden excursion",ActivityInterruptibility.Atomic);started=true;return;}
        if(leisure.Active)
        {
            if(Lifecycle.Current is {Type:"Leisure route",Outcome:null} action)
            {action.Interruptibility=leisure.Interruptibility;Coordinator.AdoptManaged(action,TamagochiActivity.Leisure);}
            else Coordinator.Adopt(TamagochiActivity.Leisure,"TamagochiLeisure",leisure.Interruptibility);
            started=true;return;
        }
        // The weather has turned, or the player has called and it has just come: whoever only strolls about stops for it.
        if((leisure.Weather.Calls || leisure.Pastime.Calls) && Coordinator.SelectedActivity is null or TamagochiActivity.Wander or TamagochiActivity.Leisure && Lifecycle.Current is null or {Outcome:null,Type:"Wander"})
        {
            if(Lifecycle.Current!=null)CancelAction("The weather turned");
            if(Lifecycle.Current is null or {Outcome:not null}){Coordinator.Adopt(TamagochiActivity.Leisure,leisure.Pastime.Calls ? "TamagochiPastime" : "TamagochiWeatherPlay",ActivityInterruptibility.LongOptional);started=true;return;}
        }
        if(Coordinator.SelectedActivity==TamagochiActivity.Wander)
        {Coordinator.Adopt(TamagochiActivity.Wander,"TamagochiWander",ActivityInterruptibility.LongOptional);if(Lifecycle.Current==null)StartWander();}
        if(started && Coordinator.SelectedActivity is {} a && a!=TamagochiActivity.Wander)
        {
            // Rising/settling is already guarded by callers; do not complete it early.
            if(art() is ImportedTamagochi model && model.PoseKind==TamagochiPoseKind.Rise)return;
            string reason=a is TamagochiActivity.Eat or TamagochiActivity.Play ? interests.LastFailureReason : a==TamagochiActivity.Sleep ? rest.LastFailureReason : a==TamagochiActivity.Leisure ? leisure.LastFailureReason : "";
            ReleaseClaim();if(reason.Length>0)Coordinator.Fail(reason);else Coordinator.Complete();
            started=socialBall=false;nextScan=0;
        }
    }
    internal void Select(bool mayChoose){if(mayChoose)TamagochiAutonomyExecutor.ChooseAndStart(this);}

    bool ITamagochiDecisionSource.PrepareDecision()
    {
        if(asleep || social || Lifecycle.Current is {Outcome:not null})return false;
        int levels=pet.Needs.UrgencySignature(out bool urgent);
        if(Coordinator.Now>=nextScan || available.Length==0 || Coordinator.SelectedActivity==null || levels!=lastLevels)
        {available=Probe();lastLevels=levels;nextScan=Coordinator.Now+1+phaseOffset/80;}
        bool refreshScore=Coordinator.Now>=nextScoreRefresh || urgent;
        if(refreshScore) nextScoreRefresh=Coordinator.Now+.25;
        if(refreshScore && Coordinator.ShouldInterrupt(pet,available,Rhythm))
        {
            bool migrated=Lifecycle.Current!=null;
            CancelAction("Urgent physiological need",physiological:true);
            interests.Cancel(actor,art());leisure.Cancel(art());ReleaseClaim();
            if(!migrated)Coordinator.Interrupt("Urgent physiological need");
            started=socialBall=false;
        }
        if(Coordinator.SelectedActivity==TamagochiActivity.Wander && Coordinator.MinimumRemaining<=0)
        {
            if(Lifecycle.Current is {Type:"Wander"} action)
            {Lifecycle.End(action,TamagochiActionOutcome.PeriodElapsed,"Roaming period elapsed");ObserveResult();}
            else Coordinator.Complete();
            started=false;
        }
        return Coordinator.SelectedActivity==null && Lifecycle.Current==null;
    }

    TamagochiStartAttempt ITamagochiDecisionSource.TryStartDecision()
    {
        var choice=Coordinator.Choose(pet,available,Rhythm);if(choice==null)return TamagochiStartAttempt.NoCandidate;
        bool success=choice switch
        {
            TamagochiActivity.Eat or TamagochiActivity.Play=>BeginInterest(choice.Value),
            TamagochiActivity.Sleep=>BeginRest(),
            TamagochiActivity.Socialize=>context.StartSocial(actor) || BeginSocialBall(),
            TamagochiActivity.Leisure=>StartLeisure(),
            _=>true
        };
        if(success)
        {
            if(choice is TamagochiActivity.Wander or TamagochiActivity.Sleep)
                TamagochiDecisionEngine.BeginThought(pet,this,TamagochiDecisionEngine.Deliberate(pet,
                    new(choice.ToString()!,"Routine garden activity",0,1,0,0,0,1)));
            started=true;
            // A started shared session already reported its category through its own action.
            if(Lifecycle.Current is {Outcome:null,SharedSessionId:not null,Category:not null})return TamagochiStartAttempt.Started;
            Coordinator.Adopt(choice.Value,choice==TamagochiActivity.Wander ? "TamagochiWander" : choice==TamagochiActivity.Socialize ? "social executor" : choice.ToString()!,choice==TamagochiActivity.Wander || choice==TamagochiActivity.Leisure ? ActivityInterruptibility.LongOptional : choice==TamagochiActivity.Sleep || choice==TamagochiActivity.Socialize && !socialBall ? ActivityInterruptibility.Atomic : interests.Interruptibility);
            if(choice==TamagochiActivity.Wander)StartWander();
            return TamagochiStartAttempt.Started;
        }
        ReleaseClaim();ObserveResult();Coordinator.Fail("Target became unavailable before start");available=Probe();
        return TamagochiStartAttempt.Retry;
    }
    private bool StartLeisure()=>leisure.Reconsider(actor);
    private bool BeginInterest(TamagochiActivity activity)
    {
        if(!interests.BeginSelected(activity,actor,pet,context.Fruits,context.Toys,Usable))return false;
        if(interests.Target is {} individual && individual is not ToyCar {IsBeachBall:true})
            return interests.ConfirmSelected(actor,art(),context.Claims,pet.GardenDecisionAt(GardenDecisionStage.Item)?.Decision ?? Coordinator.LastDecision);
        if(interests.Target is {} target && (claim=context.Claims.Acquire(target,actor))!=null)
        {interests.ReservedTarget=claim;if(target is ToyCar {IsBeachBall:true} ball && ball.BeginReservedPlay(actor,pet,claim))interests.Cancel(actor,art());return true;}
        interests.Cancel(actor,art());return false;
    }
    internal bool TrySocialBall()=>BeginSocialBall();
    private bool BeginSocialBall()
    {
        if(context.SocialTargets(actor)<=0)return false;
        bool ok=interests.BeginSelected(TamagochiActivity.Play,actor,pet,Array.Empty<FruitTree>(),context.Toys.Where(t=>t.IsBeachBall),Usable);
        if(ok && interests.Target is {} target && (claim=context.Claims.Acquire(target,actor))!=null)
        {interests.ReservedTarget=claim;if(target is ToyCar ball && ball.BeginReservedPlay(actor,pet,claim))interests.Cancel(actor,art());socialBall=true;return true;}
        if(ok)interests.Cancel(actor,art());return false;
    }
    private bool BeginRest()
    {
        if(context.MainGarden && rest.FreeSlots>0 && actor.Position.DistanceTo(TamagochiRest.Bed)<10)
        {rest.Request(actor.Position,Coordinator.LastDecision);return rest.Requested;}
        if(LeisureAreas.OnGround(context.AreaId,actor.Position) && rest.RequestNest(actor,context.AreaId,Coordinator.LastDecision))return true;
        return SafeRestFloor(actor) && context.Claims.RestFree(actor) && rest.RequestGround(actor,context.Claims,Coordinator.LastDecision);
    }
    private ActivityAvailability[] Probe()
    {
        bool isle=context.AreaId==WorldCatalog.Isle,village=context.AreaId==WorldCatalog.Village;
        bool dry=isle || village || (context.MainGarden ? !motion.IsSwimmingAt(actor) : CoastalCove.Water.Depth(new(actor.Position.X,actor.Position.Z))<.02f);
        int food=dry && (context.MainGarden || isle || village) ? TamagochiInterests.CountTargets(TamagochiActivity.Eat,actor,pet,context.Fruits,context.Toys,Usable) : 0;
        int toys=dry && pet.WantsPlay(context.GardenSeconds) ? TamagochiInterests.CountTargets(TamagochiActivity.Play,actor,pet,context.Fruits,context.Toys,Usable) : 0;
        bool ground=dry && SafeRestFloor(actor) && context.Claims.RestFree(actor) && (!context.MainGarden || actor.Position.DistanceTo(TamagochiRest.Bed)>1.2f || actor.Position.Y<.15f);
        int beds=context.MainGarden && actor.Position.DistanceTo(TamagochiRest.Bed)<10 ? rest.FreeSlots : 0;
        var eligibility=TamagochiDailyRhythmScorer.RestEligibility(pet.Energy,Rhythm);
        int sleep=dry && eligibility.Allowed ? beds>0 ? beds : ground || village ? 1 : 0 : 0;
        pet.GardenSleepAvailability=!eligibility.Allowed ? eligibility.Reason : !dry ? "Swimming: no dry rest surface" : beds==0 && !ground && !village ? "No safe free rest place" : eligibility.Reason+"; safe free rest place available";
        int peers=dry && (context.MainGarden || isle || village) ? context.SocialTargets(actor) : 0;
        // Leisure places exist per area (Mori Garden, Coastal Cove); each area judges its own ground.
        int routes=dry && LeisureDestinationCatalog.HasArea(context.AreaId) && LeisureAreas.OnGround(context.AreaId,actor.Position) && (!context.MainGarden || actor.Position.Y<.15f) ? leisure.InspectTargets(actor) : 0;
        return new[]{A(TamagochiActivity.Eat,food,"No reachable usable food",35,ActivityInterruptibility.Atomic),A(TamagochiActivity.Sleep,sleep,pet.GardenSleepAvailability,35,ActivityInterruptibility.Atomic),
            A(TamagochiActivity.Play,toys,"No free reachable suitable toy",60,ActivityInterruptibility.Atomic),A(TamagochiActivity.Socialize,peers,"No eligible free social partner",22,ActivityInterruptibility.Atomic),
            A(TamagochiActivity.Leisure,routes,"No available leisure place on this surface",120,ActivityInterruptibility.LongOptional),A(TamagochiActivity.Wander,1,"",5,ActivityInterruptibility.LongOptional)};
    }
    private static ActivityAvailability A(TamagochiActivity activity,int count,string reason,float seconds,ActivityInterruptibility kind)=>new(activity,count>0,count>0 ? "Available" : reason,seconds,kind,count);
    private bool Usable(Node3D target)
    {
        if(!GodotObject.IsInstanceValid(target) || !context.Claims.Free(target,actor))return false;
        Vector3 point=target is FruitTree fruit && fruit.HasFruitOnGround ? fruit.FruitPosition : target.GlobalPosition;
        if(Mathf.Abs(point.Y-actor.Position.Y)>1 || GardenArt.IsPondWater(point))return false;
        for(int sample=1;sample<6;sample++)if(GardenArt.IsPondWater(actor.Position.Lerp(point,sample/6f)))return false;
        var hit=actor.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(actor.GlobalPosition+Vector3.Up*.24f,point+Vector3.Up*.24f,1));
        if(hit.Count==0)return true;
        return hit["collider"].AsGodotObject() is Node node && (node==target || target.IsAncestorOf(node) &&
            (target is not FruitTree f || !f.HasFruitOnGround || node is CharacterBody3D));
    }
    internal static bool SafeRestFloor(CharacterBody3D actor)
    {
        foreach(var offset in new[]{Vector3.Zero,Vector3.Left*.32f,Vector3.Right*.32f,Vector3.Forward*.32f,Vector3.Back*.32f})
        {
            var at=actor.GlobalPosition+offset;
            var hit=actor.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.5f,at-Vector3.Up*.3f,1));
            if(hit.Count==0 || ((Vector3)hit["normal"]).Y<.7f || Mathf.Abs(((Vector3)hit["position"]).Y-actor.Position.Y)>.13f)return false;
        }
        return true;
    }
    // Frames in which a social executor ran without a shared session action (expected 0 after U.4.4).
    internal int LegacySharedFrames { get; private set; }
    // Frees the previous optional activity for a confirmed shared start (no category adoption:
    // the shared action reports its own category when the executor confirms it).
    internal void YieldForShared(string reason)
    {CancelAction(reason);interests.Cancel(actor,art());leisure.Cancel(art());leisure.YieldToShared(art());ReleaseClaim();started=socialBall=false;}
    internal void CancelSharedAction(string reason,bool physiological=false)
    {if(Lifecycle.Current is {Outcome:null,SharedSessionId:not null})CancelAction(reason,physiological);}
    internal void ReserveSocial()
    {CancelAction("Shared activity took over");interests.Cancel(actor,art());leisure.Cancel(art());leisure.YieldToShared(art());ReleaseClaim();Coordinator.Adopt(TamagochiActivity.Socialize,"shared social executor",ActivityInterruptibility.Atomic);started=true;}
    internal void Reset(){CancelAction("Garden transition");if(pet!=null){pet.DailyRhythm=null;pet.GardenSleepAvailability="Not probed in an active garden";}ReleaseClaim();Coordinator.Suspend("Garden transition");started=socialBall=false;nextScan=nextScoreRefresh=0;lastLevels=-1;}
}
