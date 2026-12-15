using System;
using Godot;

namespace Mori;

// A temporary Socialize owner. Routing and actual locomotion remain stage 3.1 ChaoWander/ChaoMotion.
internal sealed class ChaoCompanionWalk
{
    private sealed class Walker
    {
        internal ChaoIntroductions.Candidate Chao;
        internal readonly ChaoMotion Motion;
        internal readonly ChaoWander Route=new();
        internal float Gait;
        internal Walker(ChaoIntroductions.Candidate chao,ChaoMotion motion){Chao=chao;Motion=motion;}
    }
    private Walker? leader,companion;
    private ChaoSharedAction? session;
    private PetState? socialRoot;
    private Action<ChaoIntroductions.Candidate,ChaoIntroductions.Candidate>? completed;
    private readonly ChaoCompanionWalkPolicy policy=new();
    private Vector3 goal,followGoal,heading;
    private float elapsed,lag,followClock,pause,goalClock,side=1;
    private int legs;
    private bool pausedOnce,atGoal;
    internal bool Active=>leader!=null && companion!=null;
    internal int Completed {get;private set;}
    internal int Cancelled {get;private set;}
    internal int Detours=> (leader?.Route.DetoursChosen ?? 0)+(companion?.Route.DetoursChosen ?? 0);
    internal string LastCancellationReason {get;private set;}="None";
    internal string Phase {get;private set;}="Inactive";
    internal float Elapsed=>elapsed;
    private static bool Valid(ChaoIntroductions.Candidate c)=>GodotObject.IsInstanceValid(c.Actor) && c.Actor.IsInsideTree() && !c.Actor.IsQueuedForDeletion() &&
        GodotObject.IsInstanceValid(c.Art) && c.Art.IsInsideTree() && !c.Art.IsQueuedForDeletion();
    private static float Flat(Vector3 v)=>new Vector2(v.X,v.Z).Length();
    internal bool Uses(CharacterBody3D actor)=>Active && (leader!.Chao.Actor==actor || companion!.Chao.Actor==actor);
    internal bool CanStart(PetState root,ChaoIntroductions.Candidate a,ChaoIntroductions.Candidate b,bool readyA,bool readyB)
    {
        policy.Clock(root.GardenSeconds);
        return !Active && readyA && readyB && Valid(a) && Valid(b) && Mathf.Abs(a.Actor.Position.Y-b.Actor.Position.Y)<.2f &&
            policy.Available(root,a.Id,a.Pet,b.Id,b.Pet,Flat(a.Actor.Position-b.Actor.Position)) &&
            ChaoGroundNavigation.CheckPoint(a.Actor,a.Actor.Position,NavigationContext.Garden,a.Actor.Position.Y).Ok &&
            ChaoGroundNavigation.CheckPoint(b.Actor,b.Actor.Position,NavigationContext.Garden,b.Actor.Position.Y).Ok;
    }
    internal bool TryStart(PetState root,ChaoIntroductions.Candidate a,ChaoIntroductions.Candidate b,ChaoMotion motionA,ChaoMotion motionB,bool readyA,bool readyB,Vector3? checkDestination=null,Action<ChaoIntroductions.Candidate,ChaoIntroductions.Candidate>? onCompleted=null)
    {
        if(!CanStart(root,a,b,readyA,readyB))return false;
        var first=new Walker(a,motionA);var second=new Walker(b,motionB);
        // Pick uses the existing safe candidate/detour checks, exactly once at acquisition.
        var pick=first.Route.Pick(a.Actor,a.Actor.Position,4.8f,random:()=> (float)a.Pet.SocialSelection.RandomFor(a.Id).NextDouble());
        if(checkDestination is Vector3 fixedGoal)
        {
            var probe=ChaoGroundNavigation.CheckPoint(a.Actor,fixedGoal,NavigationContext.Garden,a.Actor.Position.Y);
            if(!probe.Ok || ChaoGroundNavigation.CheckSegment(a.Actor,a.Actor.Position,probe.Floor,NavigationContext.Garden)!=GroundRejection.None &&
                ChaoGroundNavigation.FindDetour(a.Actor,a.Actor.Position,probe.Floor,NavigationContext.Garden)==null)return false;
            first.Route.ClearRoute();pick=new(probe.Floor,true,"isolated checked destination");
        }
        if(!pick.Found)return false;
        leader=first;companion=second;completed=onCompleted;goal=pick.Goal;heading=goal-a.Actor.Position;heading.Y=0;heading=heading.Normalized();
        side=Mathf.Sign((b.Actor.Position-a.Actor.Position).Dot(heading.Cross(Vector3.Up)));if(side==0)side=1;
        elapsed=lag=followClock=pause=goalClock=0;legs=1;pausedOnce=atGoal=false;Phase="Walking";
        if(!UpdateFollowGoal()){Cancel(reason:"No safe companion position");return false;}
        if((session=ChaoSharedGarden.StartPair(a,b,"CompanionWalk",nameof(ChaoCompanionWalk),
                (member,outcome,reason)=>Cancel(reason:reason,outcome:outcome,requester:member.ChaoId)))==null)
        {Cleanup();Phase="Inactive";return false;}
        // Re-planning the formation or the route later never creates another session.
        if(!session.Confirm(ChaoActionPhase.Executing,Phase)){session=null;Cleanup();Phase="Inactive";return false;}
        return true;
    }
    // Formation goals are held for >=1 second. No path query for a moving target every frame.
    private bool UpdateFollowGoal()
    {
        var a=leader!.Chao.Actor;var b=companion!.Chao.Actor;
        var forward=heading.LengthSquared()>.1f ? heading : a.Basis.Z;
        var right=forward.Cross(Vector3.Up);
        foreach(float candidateSide in new[]{side,-side,0})
        {
            var point=a.Position+(candidateSide==0 ? -forward*1.3f : right*(candidateSide*1.25f)-forward*.3f);
            var probe=ChaoGroundNavigation.CheckPoint(b,point,NavigationContext.Garden,b.Position.Y);
            if(!probe.Ok)continue;
            if(ChaoGroundNavigation.CheckSegment(b,b.Position,probe.Floor,NavigationContext.Garden)!=GroundRejection.None &&
                ChaoGroundNavigation.FindDetour(b,b.Position,probe.Floor,NavigationContext.Garden)==null)continue;
            followGoal=probe.Floor;if(candidateSide!=0)side=candidateSide;
            followClock=1;return true;
        }
        return false;
    }
    internal void Advance(float dt,PetState root,Func<ChaoIntroductions.Candidate,bool> ready)
    {
        policy.Clock(root.GardenSeconds);socialRoot=root;if(!Active || dt<=0)return;
        var a=leader!;var b=companion!;elapsed+=dt;goalClock-=dt;
        if(!Valid(a.Chao) || !Valid(b.Chao)){Cancel(reason:"Participant disappeared");return;}
        if(!ready(a.Chao) || !ready(b.Chao) || ChaoCompanionWalkPolicy.Critical(a.Chao.Pet) || ChaoCompanionWalkPolicy.Critical(b.Chao.Pet) ||
            a.Chao.Pet.Energy<30 || b.Chao.Pet.Energy<30){Cancel(reason:"Participant unavailable or needs food/rest",outcome:ChaoActionOutcome.Interrupted);return;}
        if(elapsed>ChaoCompanionWalkPolicy.MaximumDuration){Cancel(reason:"Maximum duration",outcome:ChaoActionOutcome.PeriodElapsed);return;}
        float distance=Flat(a.Chao.Actor.Position-b.Chao.Actor.Position);
        lag=distance>2.3f ? lag+dt : 0;
        if(distance>6 || lag>ChaoCompanionWalkPolicy.MaximumLag){Cancel(reason:"Companion fell behind",outcome:ChaoActionOutcome.ExecutionFailed);return;}
        if(!pausedOnce && elapsed>=8){pausedOnce=true;pause=1.4f;}
        if(pause>0)
        {
            pause-=dt;Phase="Pause";Stand(a,dt);Stand(b,dt);
            ImportedChao.AttendPeer(a.Chao,b.Chao,session,.25f,55);
            ImportedChao.AttendPeer(b.Chao,a.Chao,session,.25f,55);return;
        }
        Phase=distance>1.6f ? "Wait for companion" : "Walking";
        session?.Progress(ChaoActionPhase.Executing,Phase);
        followClock-=dt;
        if(followClock<=0 && !UpdateFollowGoal()){Cancel(reason:"Companion route unavailable",outcome:ChaoActionOutcome.ExecutionFailed);return;}
        // The generic Wander arrival radius (.5) is too loose for a formation slot:
        // stopping that early can leave the companion just beyond the leader's wait threshold.
        bool followerWaiting=Flat(followGoal-b.Chao.Actor.Position)<.20f;
        if(!Walk(b,followGoal,dt,followerWaiting)){Cancel(reason:"Companion route failed",outcome:ChaoActionOutcome.ExecutionFailed);return;}
        // A leader waits rather than increasing speed or dragging a slower partner.
        bool wait=distance>1.6f || distance<1.05f && (b.Chao.Actor.Position-a.Chao.Actor.Position).Dot(heading)>0;
        if(!Walk(a,goal,dt,wait || atGoal)){Cancel(reason:"Leader route failed",outcome:ChaoActionOutcome.ExecutionFailed);return;}
        atGoal=Flat(goal-a.Chao.Actor.Position)<ChaoWander.ArrivalRadius;
        if(atGoal && elapsed>=ChaoCompanionWalkPolicy.MinimumDuration && distance<=1.6f){Finish();return;}
        if(atGoal && elapsed<12 && legs<3 && goalClock<=0)
        {
            goalClock=1.5f;
            var next=a.Route.Pick(a.Chao.Actor,a.Chao.Actor.Position,3.4f,random:()=> (float)a.Chao.Pet.SocialSelection.RandomFor(a.Chao.Id).NextDouble());
            if(next.Found){legs++;goal=next.Goal;atGoal=false;heading=goal-a.Chao.Actor.Position;heading.Y=0;heading=heading.Normalized();}
        }
    }
    private bool Walk(Walker walker,Vector3 target,float dt,bool waiting)
    {
        if(waiting){Stand(walker,dt);return true;}
        var c=walker.Chao;var aim=walker.Route.Next(c.Actor,target);var toward=aim-c.Actor.Position;toward.Y=0;
        // Do not push the partner with either the upright or forward-offset crawling capsule.
        var other=walker==leader ? companion! : leader!;var gap=other.Chao.Actor.Position-c.Actor.Position;
        if(Flat(gap)<1.0f && gap.Dot(toward)>0){Stand(walker,dt);return true;}
        toward=walker.Route.Steer(c.Actor,toward,dt);toward=ChaoMotion.AvoidNeighbors(c.Actor,toward);
        bool moved=walker.Motion.Step(c.Actor,toward,c.Pet,false,false,dt,false,out _);
        walker.Gait+=dt*Mathf.Clamp(walker.Motion.GroundSpeed*9,4,19);
        ImportedChao.MovePose(c.Art,walker.Gait,moved,false,false,false,false,false);
        return walker.Route.Track(c.Actor,aim,true,dt,ChaoWalkingPace.Evaluate(c.Pet.Run,c.Pet.RunAbility,false))!=WanderStatus.Failed && !GardenArt.IsPondWater(c.Actor.Position);
    }
    private static void Stand(Walker w,float dt)
    {w.Motion.Step(w.Chao.Actor,Vector3.Zero,w.Chao.Pet,false,false,dt,false,out _);ImportedChao.MovePose(w.Chao.Art,w.Gait,false,false,false,false,false,false);}
    private void Finish()
    {
        policy.End(leader!.Chao.Id,companion!.Chao.Id,true,leader.Chao.Pet,companion.Chao.Pet,socialRoot,ChaoSocialActivity.CompanionWalk,"walk-"+session?.Id);
        Completed++;completed?.Invoke(leader.Chao,companion.Chao);Phase="Finished";
        Cleanup();EndSession(ChaoActionOutcome.Success,"Walk completed");
    }
    internal void Cancel(CharacterBody3D? actor=null,string reason="Player interaction or zone transition",
        ChaoActionOutcome outcome=ChaoActionOutcome.Cancelled,string? requester=null)
    {
        if(!Active || actor!=null && !Uses(actor))return;
        if(requester==null && actor!=null)requester=leader!.Chao.Actor==actor ? leader.Chao.Id : companion!.Chao.Id;
        policy.End(leader!.Chao.Id,companion!.Chao.Id,false);Cancelled++;LastCancellationReason=reason;Phase="Cancelled";
        Cleanup();EndSession(outcome,reason,requester);
    }
    private void EndSession(ChaoActionOutcome outcome,string reason,string? requester=null)
    {var ending=session;session=null;ending?.FinishFor(requester,outcome,reason);}
    private void Cleanup()
    {
        foreach(var w in new[]{leader,companion})if(w!=null)
        {w.Route.ClearRoute();if(Valid(w.Chao))ImportedChao.MovePose(w.Chao.Art,w.Gait,false,false,false,false,false,false);}
        leader=companion=null;completed=null;
    }
    internal void RebindPlayer(CharacterBody3D actor,PetState state,Node3D art)
    {
        if(!Uses(actor))return;var w=leader!.Chao.Actor==actor ? leader : companion!;
        w.Chao=w.Chao with{Pet=state,Art=art};
    }
    internal CompanionWalkDiagnostic Diagnostic(string id)
    {
        bool own=Active && (leader!.Chao.Id==id || companion!.Chao.Id==id);
        return new(own,own ? leader!.Chao.Id : null,own ? companion!.Chao.Id : null,own ? $"{goal.X:F2}, {goal.Y:F2}, {goal.Z:F2}" : "None",
            own ? Flat(leader!.Chao.Actor.Position-companion!.Chao.Actor.Position) : 0,own ? Phase : "Inactive",own ? elapsed : 0,LastCancellationReason);
    }
}
