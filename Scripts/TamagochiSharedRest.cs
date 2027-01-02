using System;
using Godot;

namespace Mori;

// Another executor of Socialize, sharing the existing readiness, partner scoring and locomotion.
internal sealed class TamagochiSharedRest
{
    private sealed class Guest(TamagochiIntroductions.Candidate tamagochi,TamagochiMotion motion,Vector3 goal)
    {
        internal TamagochiIntroductions.Candidate Tamagochi=tamagochi;
        internal readonly TamagochiMotion Motion=motion;
        internal readonly TamagochiWander Route=new();
        internal readonly TamagochiRising Rising=new();
        internal readonly Vector3 Goal=goal;
        internal float Gait;
    }
    private Action<TamagochiIntroductions.Candidate,TamagochiIntroductions.Candidate>? completed;
    private readonly TamagochiCompanionWalkPolicy cooldown=new();
    private Guest? first,second;
    private TamagochiSharedAction? session;
    private PetState? socialRoot;
    private float approach,rest,duration;
    private Vector3 facing;
    private bool voiced;
    internal bool Active=>first!=null && second!=null;
    internal int Completed {get;private set;}
    internal int Cancelled {get;private set;}
    internal string LastCancellationReason {get;private set;}="None";
    internal string Phase {get;private set;}="Inactive";
    private static bool Valid(TamagochiIntroductions.Candidate c)=>GodotObject.IsInstanceValid(c.Actor) && c.Actor.IsInsideTree() && !c.Actor.IsQueuedForDeletion() && GodotObject.IsInstanceValid(c.Art) && c.Art.IsInsideTree() && !c.Art.IsQueuedForDeletion();
    private static float Flat(Vector3 p)=>new Vector2(p.X,p.Z).Length();
    internal bool Uses(CharacterBody3D actor)=>Active && (first!.Tamagochi.Actor==actor || second!.Tamagochi.Actor==actor);
    internal bool CanStart(PetState root,TamagochiIntroductions.Candidate a,TamagochiIntroductions.Candidate b,bool readyA,bool readyB,bool care=false)
    {
        cooldown.Clock(root.GardenSeconds);
        return !Active && readyA && readyB && Valid(a) && Valid(b) && Math.Abs(a.Actor.Position.Y-b.Actor.Position.Y)<.2f &&
            cooldown.Available(root,a.Id,a.Pet,b.Id,b.Pet,Flat(a.Actor.Position-b.Actor.Position),care);
    }
    internal bool TryStart(PetState root,TamagochiIntroductions.Candidate a,TamagochiIntroductions.Candidate b,TamagochiMotion ma,TamagochiMotion mb,bool readyA,bool readyB,Action<TamagochiIntroductions.Candidate,TamagochiIntroductions.Candidate>? onCompleted=null,bool care=false)
    {
        if(!CanStart(root,a,b,readyA,readyB,care))return false;
        var across=b.Actor.Position-a.Actor.Position;across.Y=0;across=across.Normalized();
        var center=(a.Actor.Position+b.Actor.Position)*.5f;
        // Fixed, distinct slots. Both routes and both resting footprints must be safe before reserving.
        foreach(float shift in new[]{.65f,-.65f,0})
        {
            var c=center+across.Cross(Vector3.Up)*shift;
            var pa=TamagochiGroundNavigation.CheckPoint(a.Actor,c-across*.7f,NavigationContext.Garden,a.Actor.Position.Y);
            var pb=TamagochiGroundNavigation.CheckPoint(b.Actor,c+across*.7f,NavigationContext.Garden,b.Actor.Position.Y);
            if(!pa.Ok || !pb.Ok || Math.Abs(pa.Floor.Y-pb.Floor.Y)>.15f || !Route(a,pa.Floor) || !Route(b,pb.Floor) || !Footprint(a,pa.Floor,across) || !Footprint(b,pb.Floor,across))continue;
            if((session=TamagochiSharedGarden.StartPair(a,b,"SharedRest",nameof(TamagochiSharedRest),
                    (member,outcome,reason)=>Cancel(reason:reason,outcome:outcome,requester:member.TamagochiId)))==null)return false;
            first=new(a,ma,pa.Floor);second=new(b,mb,pb.Floor);completed=onCompleted;facing=across.Cross(Vector3.Up);approach=rest=0;voiced=false;
            duration=10+(float)a.Pet.SocialSelection.RandomFor(a.Id).NextDouble()*15;Phase="Approaching";Report(TamagochiRestPhase.Approaching);
            if(!session.Confirm(TamagochiActionPhase.Approaching,Phase)){session=null;Cleanup();return false;}
            return true;
        }
        return false;
    }
    private static bool Footprint(TamagochiIntroductions.Candidate c,Vector3 at,Vector3 across)
    {
        foreach(var delta in new[]{across*.25f,-across*.25f,across.Cross(Vector3.Up)*.45f,-across.Cross(Vector3.Up)*.45f})
            if(!TamagochiGroundNavigation.CheckPoint(c.Actor,at+delta,NavigationContext.Garden,at.Y).Ok)return false;
        return true;
    }
    private static bool Route(TamagochiIntroductions.Candidate c,Vector3 goal)=>
        TamagochiGroundNavigation.CheckSegment(c.Actor,c.Actor.Position,goal,NavigationContext.Garden)==GroundRejection.None || TamagochiGroundNavigation.FindDetour(c.Actor,c.Actor.Position,goal,NavigationContext.Garden)!=null;
    internal void Advance(float dt,PetState root,Func<TamagochiIntroductions.Candidate,bool> ready)
    {
        cooldown.Clock(root.GardenSeconds);socialRoot=root;if(!Active || dt<=0)return;
        foreach(var g in new[]{first!,second!})
            if(!Valid(g.Tamagochi) || !ready(g.Tamagochi) || TamagochiCompanionWalkPolicy.Critical(g.Tamagochi.Pet) || g.Tamagochi.Pet.Energy<TamagochiRestPolicy.SharedRestMinimum){Cancel(reason:"Participant unavailable",outcome:TamagochiActionOutcome.Interrupted);return;}
        if(Phase=="Approaching")
        {
            approach+=dt;if(approach>25){Cancel(reason:"Approach timed out",outcome:TamagochiActionOutcome.ExecutionFailed);return;}
            bool arrived=true;
            foreach(var g in new[]{first!,second!})
            {
                var c=g.Tamagochi;bool at=Flat(g.Goal-c.Actor.Position)<.18f;arrived &= at;
                var aim=at ? c.Actor.Position : g.Route.Next(c.Actor,g.Goal);var toward=aim-c.Actor.Position;toward.Y=0;
                toward=g.Route.Steer(c.Actor,toward,dt);toward=TamagochiMotion.AvoidNeighbors(c.Actor,toward);
                bool moved=g.Motion.Step(c.Actor,toward,c.Pet,false,false,dt,false,out _);
                g.Gait+=dt*Mathf.Clamp(g.Motion.GroundSpeed*9,4,19);ImportedTamagochi.MovePose(c.Art,g.Gait,moved,false,false,false,false,false);
                if(!at && g.Route.Track(c.Actor,aim,true,dt,TamagochiWalkingPace.Evaluate(c.Pet.Run,c.Pet.RunAbility,false),.18f)==WanderStatus.Failed){Cancel(reason:"Route failed",outcome:TamagochiActionOutcome.ExecutionFailed);return;}
            }
            if(arrived){Phase="Resting";Report(TamagochiRestPhase.Resting);session?.Progress(TamagochiActionPhase.Executing,Phase);foreach(var g in new[]{first!,second!})g.Tamagochi.Actor.Rotation=new(0,Mathf.Atan2(facing.X,facing.Z),0);}
            return;
        }
        if(Phase=="Rising")
        {
            first!.Rising.Step(first.Tamagochi.Art,dt);second!.Rising.Step(second.Tamagochi.Art,dt);
            if(!first.Rising.Active && !second.Rising.Active){cooldown.End(first.Tamagochi.Id,second.Tamagochi.Id,true,first.Tamagochi.Pet,second.Tamagochi.Pet,socialRoot,TamagochiSocialActivity.RestBreak,"rest-"+session?.Id);Completed++;completed?.Invoke(first.Tamagochi,second.Tamagochi);Cleanup();EndSession(TamagochiActionOutcome.Success,"Shared rest completed");}
            return;
        }
        rest+=dt;
        foreach(var g in new[]{first!,second!})
        {
            var other=g==first ? second! : first!;
            g.Motion.Step(g.Tamagochi.Actor,Vector3.Zero,g.Tamagochi.Pet,false,false,dt,false,out _);
            ImportedTamagochi.CloudPose(g.Tamagochi.Art,rest,Math.Min(rest,1));
            if(Mathf.PosMod(rest,7)>4)ImportedTamagochi.AttendPeer(g.Tamagochi,other.Tamagochi,session,.25f,35);
        }
        if(!voiced && rest>=6){voiced=true;TamagochiSounds.Play(first!.Tamagochi.Art,"voice");}
        if(rest>=duration){Phase="Rising";foreach(var g in new[]{first!,second!})g.Tamagochi.Pet.RestCycle.Wake(this,TamagochiWakeCause.Natural);session?.Progress(TamagochiActionPhase.Executing,Phase);first!.Rising.Begin(first.Tamagochi.Art);second!.Rising.Begin(second.Tamagochi.Art);}
    }
    internal void Cancel(CharacterBody3D? actor=null,string reason="Player interaction or zone transition",
        TamagochiActionOutcome outcome=TamagochiActionOutcome.Cancelled,string? requester=null)
    {
        if(!Active || actor!=null && !Uses(actor))return;
        if(requester==null && actor!=null)requester=first!.Tamagochi.Actor==actor ? first.Tamagochi.Id : second!.Tamagochi.Id;
        cooldown.End(first!.Tamagochi.Id,second!.Tamagochi.Id,false);Cancelled++;LastCancellationReason=reason;Cleanup();EndSession(outcome,reason,requester);
    }
    private void EndSession(TamagochiActionOutcome outcome,string reason,string? requester=null)
    {var ending=session;session=null;ending?.FinishFor(requester,outcome,reason);}
    // U.6: a shared rest is reported to each participant's rest cycle as SharedRest: lying near the
    // other Tamagochi is awake rest (no sleep, no calm-rest recovery), exactly as before.
    private void Report(TamagochiRestPhase phase){foreach(var g in new[]{first,second})g?.Tamagochi.Pet.RestCycle.Enter(this,TamagochiRestKind.SharedRest,phase,"shared rest");}
    private void Cleanup()
    {
        foreach(var g in new[]{first,second})g?.Tamagochi.Pet.RestCycle.Release(this);
        foreach(var g in new[]{first,second})if(g!=null)
        {g.Route.ClearRoute();g.Rising.Cancel();if(Valid(g.Tamagochi))ImportedTamagochi.MovePose(g.Tamagochi.Art,g.Gait,false,false,false,false,false,false);}
        first=second=null;completed=null;Phase="Inactive";
    }
    internal void RebindPlayer(CharacterBody3D actor,PetState state,Node3D art)
    {
        if(!Uses(actor))return;var g=first!.Tamagochi.Actor==actor ? first : second!;
        g.Tamagochi=g.Tamagochi with{Pet=state,Art=art};
    }
}
