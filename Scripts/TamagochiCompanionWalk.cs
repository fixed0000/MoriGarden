using System;
using Godot;

namespace Mori;

// A temporary Socialize owner. Routing and actual locomotion remain stage 3.1 TamagochiWander/TamagochiMotion.
internal sealed class TamagochiCompanionWalk
{
    private sealed class Walker
    {
        internal TamagochiIntroductions.Candidate Tamagochi;
        internal readonly TamagochiMotion Motion;
        internal readonly TamagochiWander Route=new();
        internal float Gait;
        internal Walker(TamagochiIntroductions.Candidate tamagochi,TamagochiMotion motion){Tamagochi=tamagochi;Motion=motion;}
    }
    private Walker? leader,companion;
    private TamagochiSharedAction? session;
    private PetState? socialRoot;
    private Action<TamagochiIntroductions.Candidate,TamagochiIntroductions.Candidate>? completed;
    private readonly TamagochiCompanionWalkPolicy policy=new();
    private Vector3 goal,followGoal,heading;
    private float elapsed,lag,followClock,pause,goalClock,side=1;
    private int legs;
    private bool carePace;
    private bool pausedOnce,atGoal;
    internal bool Active=>leader!=null && companion!=null;
    internal int Completed {get;private set;}
    internal int Cancelled {get;private set;}
    internal int Detours=> (leader?.Route.DetoursChosen ?? 0)+(companion?.Route.DetoursChosen ?? 0);
    internal string LastCancellationReason {get;private set;}="None";
    internal string Phase {get;private set;}="Inactive";
    internal float Elapsed=>elapsed;
    private static bool Valid(TamagochiIntroductions.Candidate c)=>GodotObject.IsInstanceValid(c.Actor) && c.Actor.IsInsideTree() && !c.Actor.IsQueuedForDeletion() &&
        GodotObject.IsInstanceValid(c.Art) && c.Art.IsInsideTree() && !c.Art.IsQueuedForDeletion();
    private static float Flat(Vector3 v)=>new Vector2(v.X,v.Z).Length();
    internal bool Uses(CharacterBody3D actor)=>Active && (leader!.Tamagochi.Actor==actor || companion!.Tamagochi.Actor==actor);
    internal bool CanStart(PetState root,TamagochiIntroductions.Candidate a,TamagochiIntroductions.Candidate b,bool readyA,bool readyB,bool care=false)
    {
        policy.Clock(root.GardenSeconds);
        return !Active && readyA && readyB && Valid(a) && Valid(b) && Mathf.Abs(a.Actor.Position.Y-b.Actor.Position.Y)<.2f &&
            policy.Available(root,a.Id,a.Pet,b.Id,b.Pet,Flat(a.Actor.Position-b.Actor.Position),care) &&
            TamagochiGroundNavigation.CheckPoint(a.Actor,a.Actor.Position,NavigationContext.Garden,a.Actor.Position.Y).Ok &&
            TamagochiGroundNavigation.CheckPoint(b.Actor,b.Actor.Position,NavigationContext.Garden,b.Actor.Position.Y).Ok;
    }
    internal bool TryStart(PetState root,TamagochiIntroductions.Candidate a,TamagochiIntroductions.Candidate b,TamagochiMotion motionA,TamagochiMotion motionB,bool readyA,bool readyB,Vector3? checkDestination=null,Action<TamagochiIntroductions.Candidate,TamagochiIntroductions.Candidate>? onCompleted=null,bool care=false)
    {
        if(!CanStart(root,a,b,readyA,readyB,care))return false;
        var first=new Walker(a,motionA);var second=new Walker(b,motionB);
        // Pick uses the existing safe candidate/detour checks, exactly once at acquisition.
        var pick=first.Route.Pick(a.Actor,a.Actor.Position,4.8f,random:()=> (float)a.Pet.SocialSelection.RandomFor(a.Id).NextDouble());
        if(checkDestination is Vector3 fixedGoal)
        {
            var probe=TamagochiGroundNavigation.CheckPoint(a.Actor,fixedGoal,NavigationContext.Garden,a.Actor.Position.Y);
            if(!probe.Ok || TamagochiGroundNavigation.CheckSegment(a.Actor,a.Actor.Position,probe.Floor,NavigationContext.Garden)!=GroundRejection.None &&
                TamagochiGroundNavigation.FindDetour(a.Actor,a.Actor.Position,probe.Floor,NavigationContext.Garden)==null)return false;
            first.Route.ClearRoute();pick=new(probe.Floor,true,"isolated checked destination");
        }
        if(!pick.Found)return false;
        leader=first;companion=second;completed=onCompleted;carePace=care;goal=pick.Goal;heading=goal-a.Actor.Position;heading.Y=0;heading=heading.Normalized();
        side=Mathf.Sign((b.Actor.Position-a.Actor.Position).Dot(heading.Cross(Vector3.Up)));if(side==0)side=1;
        elapsed=lag=followClock=pause=goalClock=0;legs=1;pausedOnce=atGoal=false;Phase="Walking";
        if(!UpdateFollowGoal()){Cancel(reason:"No safe companion position");return false;}
        if((session=TamagochiSharedGarden.StartPair(a,b,"CompanionWalk",nameof(TamagochiCompanionWalk),
                (member,outcome,reason)=>Cancel(reason:reason,outcome:outcome,requester:member.TamagochiId)))==null)
        {Cleanup();Phase="Inactive";return false;}
        // Re-planning the formation or the route later never creates another session.
        if(!session.Confirm(TamagochiActionPhase.Executing,Phase)){session=null;Cleanup();Phase="Inactive";return false;}
        return true;
    }
    // Formation goals are held for >=1 second. No path query for a moving target every frame.
    private bool UpdateFollowGoal()
    {
        var a=leader!.Tamagochi.Actor;var b=companion!.Tamagochi.Actor;
        var forward=heading.LengthSquared()>.1f ? heading : a.Basis.Z;
        var right=forward.Cross(Vector3.Up);
        foreach(float candidateSide in new[]{side,-side,0})
        {
            var point=a.Position+(candidateSide==0 ? -forward*1.3f : right*(candidateSide*1.25f)-forward*.3f);
            var probe=TamagochiGroundNavigation.CheckPoint(b,point,NavigationContext.Garden,b.Position.Y);
            if(!probe.Ok)continue;
            if(TamagochiGroundNavigation.CheckSegment(b,b.Position,probe.Floor,NavigationContext.Garden)!=GroundRejection.None &&
                TamagochiGroundNavigation.FindDetour(b,b.Position,probe.Floor,NavigationContext.Garden)==null)continue;
            followGoal=probe.Floor;if(candidateSide!=0)side=candidateSide;
            followClock=1;return true;
        }
        return false;
    }
    internal void Advance(float dt,PetState root,Func<TamagochiIntroductions.Candidate,bool> ready)
    {
        policy.Clock(root.GardenSeconds);socialRoot=root;if(!Active || dt<=0)return;
        var a=leader!;var b=companion!;elapsed+=dt;goalClock-=dt;
        if(!Valid(a.Tamagochi) || !Valid(b.Tamagochi)){Cancel(reason:"Participant disappeared");return;}
        if(!ready(a.Tamagochi) || !ready(b.Tamagochi) || TamagochiCompanionWalkPolicy.Critical(a.Tamagochi.Pet) || TamagochiCompanionWalkPolicy.Critical(b.Tamagochi.Pet) ||
            a.Tamagochi.Pet.Energy<30 || b.Tamagochi.Pet.Energy<30){Cancel(reason:"Participant unavailable or needs food/rest",outcome:TamagochiActionOutcome.Interrupted);return;}
        if(elapsed>TamagochiCompanionWalkPolicy.MaximumDuration){Cancel(reason:"Maximum duration",outcome:TamagochiActionOutcome.PeriodElapsed);return;}
        float distance=Flat(a.Tamagochi.Actor.Position-b.Tamagochi.Actor.Position);
        lag=distance>2.3f ? lag+dt : 0;
        if(distance>6 || lag>TamagochiCompanionWalkPolicy.MaximumLag){Cancel(reason:"Companion fell behind",outcome:TamagochiActionOutcome.ExecutionFailed);return;}
        if(!pausedOnce && elapsed>=8){pausedOnce=true;pause=1.4f;}
        if(pause>0)
        {
            pause-=dt;Phase="Pause";Stand(a,dt);Stand(b,dt);
            ImportedTamagochi.AttendPeer(a.Tamagochi,b.Tamagochi,session,.25f,55);
            ImportedTamagochi.AttendPeer(b.Tamagochi,a.Tamagochi,session,.25f,55);return;
        }
        Phase=distance>1.6f ? "Wait for companion" : "Walking";
        session?.Progress(TamagochiActionPhase.Executing,Phase);
        followClock-=dt;
        if(followClock<=0 && !UpdateFollowGoal()){Cancel(reason:"Companion route unavailable",outcome:TamagochiActionOutcome.ExecutionFailed);return;}
        // The generic Wander arrival radius (.5) is too loose for a formation slot:
        // stopping that early can leave the companion just beyond the leader's wait threshold.
        bool followerWaiting=Flat(followGoal-b.Tamagochi.Actor.Position)<.20f;
        if(!Walk(b,followGoal,dt,followerWaiting)){Cancel(reason:"Companion route failed",outcome:TamagochiActionOutcome.ExecutionFailed);return;}
        // A leader waits rather than increasing speed or dragging a slower partner.
        bool wait=distance>1.6f || distance<1.05f && (b.Tamagochi.Actor.Position-a.Tamagochi.Actor.Position).Dot(heading)>0;
        if(!Walk(a,goal,dt,wait || atGoal)){Cancel(reason:"Leader route failed",outcome:TamagochiActionOutcome.ExecutionFailed);return;}
        atGoal=Flat(goal-a.Tamagochi.Actor.Position)<TamagochiWander.ArrivalRadius;
        if(atGoal && elapsed>=TamagochiCompanionWalkPolicy.MinimumDuration && distance<=1.6f){Finish();return;}
        if(atGoal && elapsed<12 && legs<3 && goalClock<=0)
        {
            goalClock=1.5f;
            var next=a.Route.Pick(a.Tamagochi.Actor,a.Tamagochi.Actor.Position,3.4f,random:()=> (float)a.Tamagochi.Pet.SocialSelection.RandomFor(a.Tamagochi.Id).NextDouble());
            if(next.Found){legs++;goal=next.Goal;atGoal=false;heading=goal-a.Tamagochi.Actor.Position;heading.Y=0;heading=heading.Normalized();}
        }
    }
    private bool Walk(Walker walker,Vector3 target,float dt,bool waiting)
    {
        if(waiting){Stand(walker,dt);return true;}
        var c=walker.Tamagochi;var aim=walker.Route.Next(c.Actor,target);var toward=aim-c.Actor.Position;toward.Y=0;
        // Do not push the partner with either the upright or forward-offset crawling capsule.
        var other=walker==leader ? companion! : leader!;var gap=other.Tamagochi.Actor.Position-c.Actor.Position;
        if(Flat(gap)<1.0f && gap.Dot(toward)>0){Stand(walker,dt);return true;}
        toward=walker.Route.Steer(c.Actor,toward,dt);toward=TamagochiMotion.AvoidNeighbors(c.Actor,toward);
        float? cap=carePace && walker==leader ? TamagochiWalkingPace.Evaluate(other.Tamagochi.Pet.Run,other.Tamagochi.Pet.RunAbility,false) : null;
        bool moved=walker.Motion.Step(c.Actor,toward,c.Pet,false,false,dt,false,out _,paceLimit:cap);
        walker.Gait+=dt*Mathf.Clamp(walker.Motion.GroundSpeed*9,4,19);
        ImportedTamagochi.MovePose(c.Art,walker.Gait,moved,false,false,false,false,false);
        return walker.Route.Track(c.Actor,aim,true,dt,TamagochiWalkingPace.Evaluate(c.Pet.Run,c.Pet.RunAbility,false))!=WanderStatus.Failed && !GardenArt.IsPondWater(c.Actor.Position);
    }
    private static void Stand(Walker w,float dt)
    {w.Motion.Step(w.Tamagochi.Actor,Vector3.Zero,w.Tamagochi.Pet,false,false,dt,false,out _);ImportedTamagochi.MovePose(w.Tamagochi.Art,w.Gait,false,false,false,false,false,false);}
    private void Finish()
    {
        policy.End(leader!.Tamagochi.Id,companion!.Tamagochi.Id,true,leader.Tamagochi.Pet,companion.Tamagochi.Pet,socialRoot,TamagochiSocialActivity.CompanionWalk,"walk-"+session?.Id);
        Completed++;completed?.Invoke(leader.Tamagochi,companion.Tamagochi);Phase="Finished";
        Cleanup();EndSession(TamagochiActionOutcome.Success,"Walk completed");
    }
    internal void Cancel(CharacterBody3D? actor=null,string reason="Player interaction or zone transition",
        TamagochiActionOutcome outcome=TamagochiActionOutcome.Cancelled,string? requester=null)
    {
        if(!Active || actor!=null && !Uses(actor))return;
        if(requester==null && actor!=null)requester=leader!.Tamagochi.Actor==actor ? leader.Tamagochi.Id : companion!.Tamagochi.Id;
        policy.End(leader!.Tamagochi.Id,companion!.Tamagochi.Id,false);Cancelled++;LastCancellationReason=reason;Phase="Cancelled";
        Cleanup();EndSession(outcome,reason,requester);
    }
    private void EndSession(TamagochiActionOutcome outcome,string reason,string? requester=null)
    {var ending=session;session=null;ending?.FinishFor(requester,outcome,reason);}
    private void Cleanup()
    {
        foreach(var w in new[]{leader,companion})if(w!=null)
        {w.Route.ClearRoute();if(Valid(w.Tamagochi))ImportedTamagochi.MovePose(w.Tamagochi.Art,w.Gait,false,false,false,false,false,false);}
        leader=companion=null;completed=null;
    }
    internal void RebindPlayer(CharacterBody3D actor,PetState state,Node3D art)
    {
        if(!Uses(actor))return;var w=leader!.Tamagochi.Actor==actor ? leader : companion!;
        w.Tamagochi=w.Tamagochi with{Pet=state,Art=art};
    }
    internal CompanionWalkDiagnostic Diagnostic(string id)
    {
        bool own=Active && (leader!.Tamagochi.Id==id || companion!.Tamagochi.Id==id);
        return new(own,own ? leader!.Tamagochi.Id : null,own ? companion!.Tamagochi.Id : null,own ? $"{goal.X:F2}, {goal.Y:F2}, {goal.Z:F2}" : "None",
            own ? Flat(leader!.Tamagochi.Actor.Position-companion!.Tamagochi.Actor.Position) : 0,own ? Phase : "Inactive",own ? elapsed : 0,LastCancellationReason);
    }
}
