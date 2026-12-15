using System;
using Godot;

namespace Mori;

// Another executor of Socialize, sharing the existing readiness, partner scoring and locomotion.
internal sealed class ChaoSharedRest
{
    private sealed class Guest(ChaoIntroductions.Candidate chao,ChaoMotion motion,Vector3 goal)
    {
        internal ChaoIntroductions.Candidate Chao=chao;
        internal readonly ChaoMotion Motion=motion;
        internal readonly ChaoWander Route=new();
        internal readonly ChaoRising Rising=new();
        internal readonly Vector3 Goal=goal;
        internal float Gait;
    }
    private Action<ChaoIntroductions.Candidate,ChaoIntroductions.Candidate>? completed;
    private readonly ChaoCompanionWalkPolicy cooldown=new();
    private Guest? first,second;
    private ChaoSharedAction? session;
    private PetState? socialRoot;
    private float approach,rest,duration;
    private Vector3 facing;
    private bool voiced;
    internal bool Active=>first!=null && second!=null;
    internal int Completed {get;private set;}
    internal int Cancelled {get;private set;}
    internal string LastCancellationReason {get;private set;}="None";
    internal string Phase {get;private set;}="Inactive";
    private static bool Valid(ChaoIntroductions.Candidate c)=>GodotObject.IsInstanceValid(c.Actor) && c.Actor.IsInsideTree() && !c.Actor.IsQueuedForDeletion() && GodotObject.IsInstanceValid(c.Art) && c.Art.IsInsideTree() && !c.Art.IsQueuedForDeletion();
    private static float Flat(Vector3 p)=>new Vector2(p.X,p.Z).Length();
    internal bool Uses(CharacterBody3D actor)=>Active && (first!.Chao.Actor==actor || second!.Chao.Actor==actor);
    internal bool CanStart(PetState root,ChaoIntroductions.Candidate a,ChaoIntroductions.Candidate b,bool readyA,bool readyB)
    {
        cooldown.Clock(root.GardenSeconds);
        return !Active && readyA && readyB && Valid(a) && Valid(b) && Math.Abs(a.Actor.Position.Y-b.Actor.Position.Y)<.2f &&
            cooldown.Available(root,a.Id,a.Pet,b.Id,b.Pet,Flat(a.Actor.Position-b.Actor.Position));
    }
    internal bool TryStart(PetState root,ChaoIntroductions.Candidate a,ChaoIntroductions.Candidate b,ChaoMotion ma,ChaoMotion mb,bool readyA,bool readyB,Action<ChaoIntroductions.Candidate,ChaoIntroductions.Candidate>? onCompleted=null)
    {
        if(!CanStart(root,a,b,readyA,readyB))return false;
        var across=b.Actor.Position-a.Actor.Position;across.Y=0;across=across.Normalized();
        var center=(a.Actor.Position+b.Actor.Position)*.5f;
        // Fixed, distinct slots. Both routes and both resting footprints must be safe before reserving.
        foreach(float shift in new[]{.65f,-.65f,0})
        {
            var c=center+across.Cross(Vector3.Up)*shift;
            var pa=ChaoGroundNavigation.CheckPoint(a.Actor,c-across*.7f,NavigationContext.Garden,a.Actor.Position.Y);
            var pb=ChaoGroundNavigation.CheckPoint(b.Actor,c+across*.7f,NavigationContext.Garden,b.Actor.Position.Y);
            if(!pa.Ok || !pb.Ok || Math.Abs(pa.Floor.Y-pb.Floor.Y)>.15f || !Route(a,pa.Floor) || !Route(b,pb.Floor) || !Footprint(a,pa.Floor,across) || !Footprint(b,pb.Floor,across))continue;
            if((session=ChaoSharedGarden.StartPair(a,b,"SharedRest",nameof(ChaoSharedRest),
                    (member,outcome,reason)=>Cancel(reason:reason,outcome:outcome,requester:member.ChaoId)))==null)return false;
            first=new(a,ma,pa.Floor);second=new(b,mb,pb.Floor);completed=onCompleted;facing=across.Cross(Vector3.Up);approach=rest=0;voiced=false;
            duration=10+(float)a.Pet.SocialSelection.RandomFor(a.Id).NextDouble()*15;Phase="Approaching";Report(ChaoRestPhase.Approaching);
            if(!session.Confirm(ChaoActionPhase.Approaching,Phase)){session=null;Cleanup();return false;}
            return true;
        }
        return false;
    }
    private static bool Footprint(ChaoIntroductions.Candidate c,Vector3 at,Vector3 across)
    {
        foreach(var delta in new[]{across*.25f,-across*.25f,across.Cross(Vector3.Up)*.45f,-across.Cross(Vector3.Up)*.45f})
            if(!ChaoGroundNavigation.CheckPoint(c.Actor,at+delta,NavigationContext.Garden,at.Y).Ok)return false;
        return true;
    }
    private static bool Route(ChaoIntroductions.Candidate c,Vector3 goal)=>
        ChaoGroundNavigation.CheckSegment(c.Actor,c.Actor.Position,goal,NavigationContext.Garden)==GroundRejection.None || ChaoGroundNavigation.FindDetour(c.Actor,c.Actor.Position,goal,NavigationContext.Garden)!=null;
    internal void Advance(float dt,PetState root,Func<ChaoIntroductions.Candidate,bool> ready)
    {
        cooldown.Clock(root.GardenSeconds);socialRoot=root;if(!Active || dt<=0)return;
        foreach(var g in new[]{first!,second!})
            if(!Valid(g.Chao) || !ready(g.Chao) || ChaoCompanionWalkPolicy.Critical(g.Chao.Pet) || g.Chao.Pet.Energy<ChaoRestPolicy.SharedRestMinimum){Cancel(reason:"Participant unavailable",outcome:ChaoActionOutcome.Interrupted);return;}
        if(Phase=="Approaching")
        {
            approach+=dt;if(approach>25){Cancel(reason:"Approach timed out",outcome:ChaoActionOutcome.ExecutionFailed);return;}
            bool arrived=true;
            foreach(var g in new[]{first!,second!})
            {
                var c=g.Chao;bool at=Flat(g.Goal-c.Actor.Position)<.18f;arrived &= at;
                var aim=at ? c.Actor.Position : g.Route.Next(c.Actor,g.Goal);var toward=aim-c.Actor.Position;toward.Y=0;
                toward=g.Route.Steer(c.Actor,toward,dt);toward=ChaoMotion.AvoidNeighbors(c.Actor,toward);
                bool moved=g.Motion.Step(c.Actor,toward,c.Pet,false,false,dt,false,out _);
                g.Gait+=dt*Mathf.Clamp(g.Motion.GroundSpeed*9,4,19);ImportedChao.MovePose(c.Art,g.Gait,moved,false,false,false,false,false);
                if(!at && g.Route.Track(c.Actor,aim,true,dt,ChaoWalkingPace.Evaluate(c.Pet.Run,c.Pet.RunAbility,false),.18f)==WanderStatus.Failed){Cancel(reason:"Route failed",outcome:ChaoActionOutcome.ExecutionFailed);return;}
            }
            if(arrived){Phase="Resting";Report(ChaoRestPhase.Resting);session?.Progress(ChaoActionPhase.Executing,Phase);foreach(var g in new[]{first!,second!})g.Chao.Actor.Rotation=new(0,Mathf.Atan2(facing.X,facing.Z),0);}
            return;
        }
        if(Phase=="Rising")
        {
            first!.Rising.Step(first.Chao.Art,dt);second!.Rising.Step(second.Chao.Art,dt);
            if(!first.Rising.Active && !second.Rising.Active){cooldown.End(first.Chao.Id,second.Chao.Id,true,first.Chao.Pet,second.Chao.Pet,socialRoot,ChaoSocialActivity.SharedRest,"rest-"+session?.Id);Completed++;completed?.Invoke(first.Chao,second.Chao);Cleanup();EndSession(ChaoActionOutcome.Success,"Shared rest completed");}
            return;
        }
        rest+=dt;
        foreach(var g in new[]{first!,second!})
        {
            var other=g==first ? second! : first!;
            g.Motion.Step(g.Chao.Actor,Vector3.Zero,g.Chao.Pet,false,false,dt,false,out _);
            ImportedChao.CloudPose(g.Chao.Art,rest,Math.Min(rest,1));
            if(Mathf.PosMod(rest,7)>4)ImportedChao.AttendPeer(g.Chao,other.Chao,session,.25f,35);
        }
        if(!voiced && rest>=6){voiced=true;ChaoSounds.Play(first!.Chao.Art,"voice");}
        if(rest>=duration){Phase="Rising";foreach(var g in new[]{first!,second!})g.Chao.Pet.RestCycle.Wake(this,ChaoWakeCause.Natural);session?.Progress(ChaoActionPhase.Executing,Phase);first!.Rising.Begin(first.Chao.Art);second!.Rising.Begin(second.Chao.Art);}
    }
    internal void Cancel(CharacterBody3D? actor=null,string reason="Player interaction or zone transition",
        ChaoActionOutcome outcome=ChaoActionOutcome.Cancelled,string? requester=null)
    {
        if(!Active || actor!=null && !Uses(actor))return;
        if(requester==null && actor!=null)requester=first!.Chao.Actor==actor ? first.Chao.Id : second!.Chao.Id;
        cooldown.End(first!.Chao.Id,second!.Chao.Id,false);Cancelled++;LastCancellationReason=reason;Cleanup();EndSession(outcome,reason,requester);
    }
    private void EndSession(ChaoActionOutcome outcome,string reason,string? requester=null)
    {var ending=session;session=null;ending?.FinishFor(requester,outcome,reason);}
    // U.6: a shared rest is reported to each participant's rest cycle as SharedRest: lying near the
    // other Chao is awake rest (no sleep, no calm-rest recovery), exactly as before.
    private void Report(ChaoRestPhase phase){foreach(var g in new[]{first,second})g?.Chao.Pet.RestCycle.Enter(this,ChaoRestKind.SharedRest,phase,"shared rest");}
    private void Cleanup()
    {
        foreach(var g in new[]{first,second})g?.Chao.Pet.RestCycle.Release(this);
        foreach(var g in new[]{first,second})if(g!=null)
        {g.Route.ClearRoute();g.Rising.Cancel();if(Valid(g.Chao))ImportedChao.MovePose(g.Chao.Art,g.Gait,false,false,false,false,false,false);}
        first=second=null;completed=null;Phase="Inactive";
    }
    internal void RebindPlayer(CharacterBody3D actor,PetState state,Node3D art)
    {
        if(!Uses(actor))return;var g=first!.Chao.Actor==actor ? first : second!;
        g.Chao=g.Chao with{Pet=state,Art=art};
    }
}
