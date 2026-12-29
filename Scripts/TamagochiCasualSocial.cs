using System;
using System.Linq;
using Godot;

namespace Mori;

// One pair only. The existing garden adapter owns category selection and leases.
internal sealed class TamagochiCasualSocial
{
    internal readonly TamagochiCasualSocialRuntime Runtime=new();
    private TamagochiIntroductions.Candidate? a,b;
    private TamagochiSharedAction? session;
    private readonly TamagochiRising riseA=new(),riseB=new();
    private bool risePrepared;
    // What they do together this time, and what each pair did last.
    internal MeetingKind Kind {get;private set;}
    internal MeetingKind? Asked {get;set;} // checks and pictures
    private readonly System.Collections.Generic.Dictionary<string,MeetingKind> before=new(StringComparer.Ordinal);
    private bool sadA,strongA;
    private int sounds;
    private float gait;
    private Action<TamagochiIntroductions.Candidate,TamagochiIntroductions.Candidate>? completed;
    private string availability="Inactive";
    internal bool Active=>Runtime.Active;
    internal string LastAvailability=>availability;
    internal int AuthoredSignals=>sounds;
    internal bool Uses(CharacterBody3D actor)=>Active && (a?.Actor==actor || b?.Actor==actor);
    private static bool Valid(TamagochiIntroductions.Candidate c)=>GodotObject.IsInstanceValid(c.Actor) && c.Actor.IsInsideTree() && !c.Actor.IsQueuedForDeletion() && GodotObject.IsInstanceValid(c.Art) && c.Art.IsInsideTree() && !c.Art.IsQueuedForDeletion();
    private static float Flat(Vector3 x,Vector3 y)=>new Vector2(x.X-y.X,x.Z-y.Z).Length();
    internal static bool Visible(CharacterBody3D x,CharacterBody3D y)
        =>TamagochiPerception.SeesPeer(x,y);
    private static bool Floor(CharacterBody3D actor,Vector3 at,float height)
    {
        if(GardenArt.IsPondWater(at))return false;
        var hit=actor.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.45f,at-Vector3.Up*.25f,1));
        return hit.Count>0 && ((Vector3)hit["normal"]).Y>.7f && Mathf.Abs(((Vector3)hit["position"]).Y-height)<.08f;
    }
    internal static bool SafeSegment(CharacterBody3D actor,Vector3 goal,CharacterBody3D? partner=null)
    {
        if(!GardenActivityAdapter.SafeRestFloor(actor))return false;
        var delta=goal-actor.Position;delta.Y=0;
        foreach(var body in actor.GetTree().GetNodesInGroup("GardenTamagochi").OfType<CharacterBody3D>())
        {
            if(body==actor || body==partner || !body.IsInsideTree() || body.GetParent()!=actor.GetParent())continue;
            var offset=body.Position-actor.Position;offset.Y=0;
            float fraction=delta.LengthSquared()>.001f ? Mathf.Clamp(offset.Dot(delta)/delta.LengthSquared(),0,1) : 0;
            if(Flat(body.Position,actor.Position+delta*fraction)<.50f)return false;
        }
        for(int i=0;i<=8;i++)if(!Floor(actor,actor.Position.Lerp(goal,i/8f),actor.Position.Y))return false;
        return actor.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(actor.Position+Vector3.Up*.22f,goal+Vector3.Up*.22f,1)).Count==0;
    }
    internal bool CanStart(PetState root,TamagochiIntroductions.Candidate x,TamagochiIntroductions.Candidate y,bool readyA,bool readyB,bool allowReconciliation=false)
    {
        Runtime.Clock(root.GardenSeconds);
        if(!Valid(x) || !Valid(y)){availability="Missing participant";return false;}
        availability=Runtime.Eligibility(root,x.Id,x.Pet,readyA,y.Id,y.Pet,readyB,Flat(x.Actor.Position,y.Actor.Position),x.Actor.Position.Y-y.Actor.Position.Y,allowReconciliation);
        if(availability!="Available")return false;
        if(!Visible(x.Actor,y.Actor) || !SafeSegment(x.Actor,y.Actor.Position,y.Actor)){availability="Blocked, wet or unsupported direct approach";return false;}
        return true;
    }
    internal bool TryStart(PetState root,TamagochiIntroductions.Candidate x,TamagochiIntroductions.Candidate y,bool readyA,bool readyB,Action<TamagochiIntroductions.Candidate,TamagochiIntroductions.Candidate>? onCompleted=null,bool allowReconciliation=false)
    {
        if(!CanStart(root,x,y,readyA,readyB,allowReconciliation))return false;
        session=TamagochiSharedGarden.StartPair(x,y,allowReconciliation ? "Reconciliation" : "CasualGreeting",nameof(TamagochiCasualSocial),
            (member,outcome,reason)=>Cancel(reason:reason,outcome:outcome,requester:member.TamagochiId));
        if(session==null)return false;
        string pair=TamagochiCasualSocialRuntime.PairKey(x.Id,y.Id);var link=root.SocialLink(x.Id,y.Id,create:false);
        float fondness=link==null ? 0 : (link.ScoreFrom(x.Id)+link.ScoreFrom(y.Id))*.5f;if(link!=null && Math.Min(link.ScoreFrom(x.Id),link.ScoreFrom(y.Id))<0)fondness=-1;
        Kind=Asked ?? TamagochiMeetings.Choose(x.Id,x.Pet,y.Id,y.Pet,fondness,Runtime.Successful,before.TryGetValue(pair,out var last) ? last : null);
        if(before.Count>=TamagochiCasualSocialRuntime.PairCapacity)before.Clear();before[pair]=Kind;
        sadA=x.Pet.Mood.Snapshot.Valence<y.Pet.Mood.Snapshot.Valence;strongA=x.Pet.PowerAbility>=y.Pet.PowerAbility;
        if(!Runtime.Begin(root,x.Id,x.Pet,readyA,y.Id,y.Pet,readyB,Flat(x.Actor.Position,y.Actor.Position),x.Actor.Position.Y-y.Actor.Position.Y,allowReconciliation,TamagochiMeetings.Seconds(Kind)))
        {var failed=session;session=null;failed.Abort("Participant became unavailable");return false;}
        a=x;b=y;completed=onCompleted;sounds=0;gait=0;risePrepared=false;
        if(!session.Confirm(TamagochiActionPhase.Approaching,Runtime.Phase.ToString()))
        {session=null;Runtime.Cancel("Shared start was not confirmed");Cleanup();return false;}
        return true;
    }
    internal void Advance(float dt,PetState root,Func<TamagochiIntroductions.Candidate,bool> ready)
    {
        Runtime.Clock(root.GardenSeconds);
        if(!Active){if(session!=null){Cleanup();EndSession(TamagochiActionOutcome.Cancelled,Runtime.LastCancellationReason);}return;}
        if(a==null || b==null)return;
        session?.Progress(Runtime.Phase<CasualSocialPhase.Exchange ? TamagochiActionPhase.Approaching : TamagochiActionPhase.Executing,
            Runtime.Phase.ToString());
        if(!Valid(a) || !Valid(b)){Cancel(reason:"Participant disappeared");return;}
        float distance=Flat(a.Actor.Position,b.Actor.Position);
        if(!ready(a) || !ready(b) || !a.Pet.CanAct || !b.Pet.CanAct || a.Pet.Energy<25 || b.Pet.Energy<25 || a.Pet.Fullness<=25 || b.Pet.Fullness<=25 ||
            distance>3 || distance<.45f || Mathf.Abs(a.Actor.Position.Y-b.Actor.Position.Y)>.16f || !Visible(a.Actor,b.Actor) || !SafeSegment(a.Actor,b.Actor.Position,b.Actor))
        {Cancel(reason:"Participant or direct approach became unavailable",outcome:TamagochiActionOutcome.ExecutionFailed);return;}
        availability="Available; pair reserved";
        var direction=b.Actor.Position-a.Actor.Position;direction.Y=0;direction=direction.Normalized();
        Face(a,direction,dt);Face(b,-direction,dt);
        ImportedTamagochi.AttendPeer(a,b,session,.27f,65);ImportedTamagochi.AttendPeer(b,a,session,.27f,65);
        bool moving=Runtime.Phase==CasualSocialPhase.Approach && distance>.85f;
        if(moving)
        {
            var motion=direction*Mathf.Min(.80f*dt,distance-.80f);
            var result=a.Actor.MoveAndCollide(motion);
            if(result!=null){Cancel(reason:"Approach collision",outcome:TamagochiActionOutcome.ExecutionFailed);return;}
            gait+=dt*7;
        }
        if(Runtime.Phase==CasualSocialPhase.Face && !risePrepared)
        {
            risePrepared=true;
            if(ImportedTamagochi.IsCrawling(a.Art) || a.Art.Basis.Y.Normalized().Dot(Vector3.Up)<.8f)riseA.Begin(a.Art);
            if(ImportedTamagochi.IsCrawling(b.Art) || b.Art.Basis.Y.Normalized().Dot(Vector3.Up)<.8f)riseB.Begin(b.Art);
        }
        bool rising=riseA.Active || riseB.Active;
        if(rising)
        {
            riseA.Step(a.Art,dt);riseB.Step(b.Art,dt);
            if(!riseA.Active && !riseB.Active){ImportedTamagochi.ClearActionPause(a.Art);ImportedTamagochi.ClearActionPause(b.Art);}
        }
        else
        {
            ImportedTamagochi.MovePose(a.Art,gait,moving,false,false,false,false,false);ImportedTamagochi.MovePose(b.Art,0,false,false,false,false,false,false);
            if(Runtime.Phase==CasualSocialPhase.Exchange)
            {
                float t=Runtime.PhaseSeconds;
                TamagochiMeetingPose.Apply(a.Art,b.Art,this,Kind,true,sadA,strongA,t);TamagochiMeetingPose.Apply(b.Art,a.Art,this,Kind,false,!sadA,!strongA,t);
                if(TamagochiMeetingPose.Claps(Kind,t-dt,t))TamagochiSounds.Clap(a.Art);
                if(Kind==MeetingKind.NoseTouch && t>=1 && t-dt<1)foreach(var c in new[]{a,b})c.Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.Celebrate();
            }
            if(Runtime.Phase==CasualSocialPhase.React)
            {a.Art.Rotation+=new Vector3(.025f*Mathf.Sin(Runtime.PhaseSeconds*Mathf.Pi),0,0);b.Art.Rotation+=new Vector3(.025f*Mathf.Sin(Runtime.PhaseSeconds*Mathf.Pi),0,0);}
        }
        if(Runtime.Phase==CasualSocialPhase.Exchange)
        {
            if(sounds==0){TamagochiSounds.Play(a.Art,"voice");sounds++;}
            if(sounds==1 && Runtime.PhaseSeconds>=1){TamagochiSounds.Play(b.Art,"voice");sounds++;}
        }
        int successes=Runtime.Successful;
        Runtime.Advance(dt,Flat(a.Actor.Position,b.Actor.Position),!rising);
        if(Runtime.Successful>successes)
        {
            // U.7: a completed greeting is the shared semantic event (needs relief stays in the runtime).
            TamagochiSocial.SpentTimeTogether(root,TamagochiSocialActivity.Greeting,new[]{(a.Id,a.Pet),(b.Id,b.Pet)},"casual-greeting","garden","greeting-"+session?.Id);
            completed?.Invoke(a,b);
        }
        if(!Active)
        {
            Cleanup();
            bool success=Runtime.Successful>successes;
            EndSession(success ? TamagochiActionOutcome.Success : TamagochiActionOutcome.ExecutionFailed,
                success ? "Greeting completed" : Runtime.LastCancellationReason);
        }
    }
    internal void Cancel(CharacterBody3D? actor=null,string reason="Player interaction or world transition",
        TamagochiActionOutcome outcome=TamagochiActionOutcome.Cancelled,string? requester=null)
    {
        if(!Active || actor!=null && !Uses(actor))return;
        if(requester==null && actor!=null)requester=a?.Actor==actor ? a.Id : b?.Id;
        Runtime.Cancel(reason);Cleanup();EndSession(outcome,reason,requester);
    }
    private void EndSession(TamagochiActionOutcome outcome,string reason,string? requester=null)
    {var ending=session;session=null;ending?.FinishFor(requester,outcome,reason);}
    private void Cleanup()
    {
        riseA.Cancel();riseB.Cancel();
        foreach(var c in new[]{a,b})if(c!=null && Valid(c))
        {ImportedTamagochi.ClearActionPause(c.Art);ImportedTamagochi.MovePose(c.Art,0,false,false,false,false,false,false);c.Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetIdea(this,null,false);}
        a=b=null;completed=null;
        availability=Runtime.Phase==CasualSocialPhase.Finish ? "Inactive; completed" : "Inactive; "+Runtime.LastCancellationReason;
    }
    private static void Face(TamagochiIntroductions.Candidate c,Vector3 toward,float dt)
    {float yaw=Mathf.Atan2(toward.X,toward.Z);c.Actor.Rotation=new(0,Mathf.LerpAngle(c.Actor.Rotation.Y,yaw,1-Mathf.Exp(-7*dt)),0);}
    internal void RebindPlayer(CharacterBody3D actor,PetState state,Node3D art)
    {
        if(!Uses(actor))return;
        var old=a!.Actor==actor ? a : b!;
        var current=old with{Pet=state,Art=art};if(a.Actor==actor)a=current;else b=current;Runtime.Rebind(old.Id,state);
    }
    internal CasualSocialDiagnostic Diagnostic(string id)=>Runtime.Diagnostic(id,a!=null && b!=null && Valid(a) && Valid(b) ? Flat(a.Actor.Position,b.Actor.Position) : 0,availability);
}
