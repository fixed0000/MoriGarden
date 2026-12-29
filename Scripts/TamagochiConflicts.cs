using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pet=Mori.TamagochiIntroductions.Candidate;

namespace Mori;

// What the editor shows about one Pet's last or current conflict. Read-only and never saved.
internal sealed record TamagochiConflictDiagnostic(bool Active,string Cause,string Role,string Partner,string Reply,string Reaction,
    string PartnerReaction,string Emotion,string PartnerEmotion,
    bool Shared,float Elapsed,int RelationshipChange,double RecoverySeconds,string LastResult,string LastOccasion);

// G.8A: what stands between one Pet and the others, and its last attempt to make up. Read-only as well.
internal sealed record TamagochiOpenConflict(string Partner,string Cause,bool Mutual,int Times,int Lost,int Attempts,int MaxAttempts,
    double CoolOffSeconds,double RetrySeconds,double FadesInSeconds,double Desire,double Avoidance);
internal sealed record TamagochiReconciliationDiagnostic(bool Active,string Phase,string Partner,string Role,string Reply,string Reaction,string PartnerReaction,
    bool Shared,int RelationshipChange,int Lost,string Result,double SecondsAgo,string LastOccasion,IReadOnlyList<TamagochiOpenConflict> Open);
// What the garden hands over when the Pet has arrived and the other one has given its answer.
internal sealed record TamagochiMeeting(PetState Root,TamagochiReconciliationPlan Plan,TamagochiMotion Motion,Func<bool> Agreed,Action Over);

// G.8: plays one conflict from its plan. When both Pets engage it is one TamagochiSharedAction; displeasure that the
// other does not answer in kind is an ordinary individual action of each Pet that reacts, and a Pet that ignores
// it is never touched. It owns no needs, relationships or decisions: afterwards the usual autonomy goes on.
// G.8A: making up is the same thing with a friendly plan. The way over is an individual action; with the other's consent
// that very action becomes a seat of the shared one, so the whole attempt is a single social action.
internal sealed class TamagochiConflicts
{
    private sealed class Side(Pet pet,TamagochiMotion motion,IReadOnlyList<TamagochiConflictBeat> track,bool offended)
    {
        internal Pet Pet=pet;
        internal readonly TamagochiMotion Motion=motion;
        internal readonly IReadOnlyList<TamagochiConflictBeat> Track=track;
        internal readonly bool Offended=offended;
        internal readonly TamagochiWander Route=new();
        internal TamagochiIndividualAction? Slot;
        internal TamagochiAction? Action;
        internal Vector3? Goal;
        internal Vector3 Away;
        internal bool Done=track.Count==0,Bystander,Turned;
        internal int Shown=-1;
        internal float Gait;
        // Holds the body: a bystander (it ignores the whole thing, or goes on playing) keeps its own activity.
        internal bool Acts=>!Done && !Bystander;
        internal (TamagochiConflictBeat Beat,int Index,float At) Now(float age)
        {
            for(int i=0;i<Track.Count;i++){if(age<Track[i].Seconds)return (Track[i],i,age);age-=Track[i].Seconds;}
            return (default,-1,0);
        }
    }
    private sealed class Conflict(Side offended,Side offender,TamagochiConflictPlan plan)
    {
        internal readonly Side Offended=offended,Offender=offender;
        internal readonly TamagochiConflictPlan Plan=plan;
        internal readonly Guid Id=Guid.NewGuid();
        internal TamagochiSharedAction? Session;
        internal float Age;
        internal bool Settled,Ending;
        internal TamagochiMeeting? Meeting;
        internal TamagochiReconciliationPlan? Peace=>Plan as TamagochiReconciliationPlan;
        internal IEnumerable<Side> Sides{get{yield return Offended;yield return Offender;}}
        internal Side Other(Side s)=>ReferenceEquals(s,Offended) ? Offender : Offended;
    }
    // A Pet saw a toy it wants with somebody else and walks over: one individual action, no decision on the way.
    private sealed class Wish(Side who,Pet other,Func<bool> still,Action<Pet,Pet> arrived)
    {
        internal readonly Side Who=who;internal Pet Other=other;
        internal readonly Func<bool> Still=still;internal readonly Action<Pet,Pet> Arrived=arrived;
        internal float Age;internal bool Ending;
        // G.8A: on the way to make up. Stops are the moments when it does not quite dare.
        internal TamagochiApproachPlan? Approach;internal Func<Pet,Pet,TamagochiMeeting?>? Meet;internal PetState? Root;
        internal Conflict? Met;internal float Way,Pause,Hesitated,Waited;internal int Stop;internal Func<bool> Free=()=>true;
    }
    private readonly List<Wish> wishes=new();
    private readonly List<Conflict> active=new();
    private readonly Dictionary<string,TamagochiConflictDiagnostic> last=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> occasions=new(StringComparer.Ordinal);
    private readonly Dictionary<string,(TamagochiReconciliationDiagnostic Row,double At)> peace=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> peaceOccasions=new(StringComparer.Ordinal);
    internal readonly TamagochiConflictMemory Memory=new();
    internal bool Active=>active.Count>0;
    internal bool Moving=>active.Count>0 || wishes.Count>0;
    internal int Wishes {get;private set;}
    internal bool Wishing(CharacterBody3D actor)=>wishes.Exists(w=>w.Who.Pet.Actor==actor);
    internal int Started {get;private set;}
    internal int Quarrels {get;private set;}
    internal int Settled {get;private set;}
    internal int Interrupted {get;private set;}
    // G.8A: attempts to make up, by how they ended.
    internal int PeaceWalks {get;private set;}
    internal int PeaceMeetings {get;private set;}
    internal int MadeUp {get;private set;}
    internal int PeaceDeclined {get;private set;}
    internal int PeaceInterrupted {get;private set;}
    internal readonly SortedDictionary<string,int> ByAnswer=new(StringComparer.Ordinal);
    internal readonly SortedDictionary<string,int> ByCause=new(StringComparer.Ordinal),ByReply=new(StringComparer.Ordinal);
    // The body is held only while the Pet itself is reacting.
    internal bool Uses(CharacterBody3D actor)=>Wishing(actor) || active.Exists(c=>c.Sides.Any(s=>s.Pet.Actor==actor && s.Acts));
    internal bool Involves(CharacterBody3D actor)=>Wishing(actor) || active.Exists(c=>c.Sides.Any(s=>s.Pet.Actor==actor && !s.Done));
    internal static bool Valid(Pet c)=>GodotObject.IsInstanceValid(c.Actor) && c.Actor.IsInsideTree() && !c.Actor.IsQueuedForDeletion()
        && GodotObject.IsInstanceValid(c.Art) && c.Art.IsInsideTree() && !c.Art.IsQueuedForDeletion();
    internal void Occasion(string id,string text)
    {if(occasions.Count>=64 && !occasions.ContainsKey(id))occasions.Remove(occasions.Keys.First());occasions[id]=text;}

    internal void PeaceOccasion(string id,string text)
    {if(peaceOccasions.Count>=64 && !peaceOccasions.ContainsKey(id))peaceOccasions.Remove(peaceOccasions.Keys.First());peaceOccasions[id]=text;}

    // Why this pair cannot have a conflict now ("" when it can). Pure.
    internal string Unavailable(PetState root,Pet a,Pet b)
    {
        if(a.Id==b.Id || !Valid(a) || !Valid(b))return "Missing participant";
        if(Involves(a.Actor) || Involves(b.Actor))return "Already in a conflict";
        if(!TamagochiSocialReactions.KnownPair(root,a.Id,b.Id))return "Not acquainted";
        if(!TamagochiConflictPolicy.Ready(a.Pet) || !TamagochiConflictPolicy.Ready(b.Pet))return "Needs food or rest";
        double wait=Memory.Recovery(a.Id,a.Pet,b.Id,b.Pet);
        if(wait>0)return $"Recovering from the last one ({wait:0}s)";
        var gap=b.Actor.Position-a.Actor.Position;
        if(Mathf.Abs(gap.Y)>TamagochiConflictPolicy.MaxHeight || new Vector2(gap.X,gap.Z).Length()>TamagochiConflictPolicy.Reach)return "Too far apart";
        return TamagochiPerception.SeesPeer(a.Actor,b.Actor) ? "" : "Not visible";
    }

    // offendedPlays: the offended Pet is busy with its own toy. It complains without letting go; only when the
    // other answers back does it stop playing (through that toy's own executor) and both share one action.
    internal bool Start(PetState root,TamagochiConflictPlan plan,Pet offended,Pet offender,TamagochiMotion x,TamagochiMotion y,
        bool offendedPlays,Func<Pet,bool> release,Action<TamagochiAction>? keepToy=null)
    {
        Memory.Clock(root.GardenSeconds);
        if(Unavailable(root,offended,offender)!="")return false;
        var c=new Conflict(new(offended,x,plan.Offended,true),new(offender,y,plan.Offender,false),plan);
        if(plan.Mutual)
        {
            if(offendedPlays && !release(offended))return false;
            c.Session=TamagochiSharedGarden.StartPair(offended,offender,"Quarrel",nameof(TamagochiConflicts),
                (member,outcome,reason)=>End(c,outcome,reason,member.TamagochiId));
            if(c.Session==null)return false;
            if(!c.Session.Confirm(TamagochiActionPhase.Executing,"Quarrel")){c.Session=null;return false;}
            if(offendedPlays && c.Session.MemberFor(offended.Id)?.Action is {} owner)keepToy?.Invoke(owner);
        }
        else
        {
            c.Offended.Bystander=offendedPlays;
            c.Offender.Bystander=plan.Offender.Count==0;
            foreach(var side in c.Sides.Where(s=>s.Acts))
                if(!Hold(c,side,release)){foreach(var s in c.Sides)Release(s,TamagochiActionOutcome.StartFailed,"The other Pet was not free");return false;}
        }
        active.Add(c);Started++;if(plan.Mutual)Quarrels++;
        ByCause[plan.Cause.ToString()]=ByCause.GetValueOrDefault(plan.Cause.ToString())+1;
        ByReply[plan.Reply.ToString()]=ByReply.GetValueOrDefault(plan.Reply.ToString())+1;
        Memory.Rest(offended.Id,offender.Id,TamagochiConflictPolicy.InterruptedRecovery,TamagochiConflictPolicy.InterruptedRecovery*.5);
        Report(root,c,"Under way",0,0);
        return true;
    }
    internal bool GoAfter(PetState root,TamagochiConflictCause cause,Pet who,Pet other,TamagochiMotion motion,Func<Pet,bool> release,Func<bool> still,Action<Pet,Pet> arrived)
    {
        if(Involves(who.Actor) || Involves(other.Actor) || !Valid(who) || !TamagochiSocialReactions.KnownPair(root,who.Id,other.Id) || !TamagochiConflictPolicy.Ready(who.Pet) ||
            Memory.Recovery(who.Id,who.Pet,other.Id,other.Pet)>0 || !TamagochiPerception.SeesPeer(who.Actor,other.Actor) ||
            GardenGame.ActionSlotOf(who.Actor) is not {} slot || !release(who))return false;
        var wish=new Wish(new(who,motion,Array.Empty<TamagochiConflictBeat>(),false),other,still,arrived);
        var action=slot.Plan(nameof(TamagochiConflicts),"Social reaction",other.Id,TamagochiActivity.Socialize,ActivityInterruptibility.Atomic,cause.ToString(),
            (outcome,reason)=>Drop(wish,outcome,reason),replaceWander:true);
        if(action==null)return false;
        wish.Who.Slot=slot;wish.Who.Action=action;
        // Walking over is the whole action, so its arrival is a success of its own.
        if(!slot.Confirm(action,TamagochiActionPhase.Executing)){Release(wish.Who,TamagochiActionOutcome.StartFailed,"Not confirmed");return false;}
        wishes.Add(wish);Wishes++;return true;
    }
    // G.8A: one Pet sets out to make up. still: the other one is free and in the garden; meet: its answer on arrival.
    internal bool GoToMakeUp(PetState root,Pet who,Pet other,TamagochiMotion motion,TamagochiApproachPlan approach,Func<Pet,bool> release,Func<bool> still,Func<bool> free,Func<Pet,Pet,TamagochiMeeting?> meet)
    {
        if(who.Id==other.Id || !Valid(who) || !Valid(other) || Involves(who.Actor) || Involves(other.Actor) || root.SocialLink(who.Id,other.Id,false)?.Grievance==null ||
            !TamagochiConflictPolicy.Ready(who.Pet) || !TamagochiPerception.SeesPeer(who.Actor,other.Actor) || GardenGame.ActionSlotOf(who.Actor) is not {} slot || !release(who))return false;
        var gap=other.Actor.Position-who.Actor.Position;gap.Y=0;
        var wish=new Wish(new(who,motion,Array.Empty<TamagochiConflictBeat>(),true),other,still,(_,_)=>{}){Approach=approach,Meet=meet,Free=free,Root=root,Way=Math.Max(gap.Length(),.01f)};
        var action=slot.Plan(nameof(TamagochiConflicts),"Making up",other.Id,TamagochiActivity.Socialize,ActivityInterruptibility.Atomic,"Goes over to make up",
            (outcome,reason)=>{if(wish.Met is {} meeting)End(meeting,outcome,reason,who.Id);else Drop(wish,outcome,reason);},replaceWander:true);
        if(action==null)return false;
        wish.Who.Slot=slot;wish.Who.Action=action;
        if(!slot.Confirm(action,TamagochiActionPhase.Executing)){Release(wish.Who,TamagochiActionOutcome.StartFailed,"Not confirmed");return false;}
        wishes.Add(wish);PeaceWalks++;
        ReportPeace(root,wish.Who.Pet,other,"On the way","Initiator","",false,0,0,"On the way",true);
        ReportPeace(root,other,wish.Who.Pet,"Being approached","Asked","",false,0,0,"On the way",true);
        return true;
    }
    // Arrived. The other one answers once; its answer decides everything that follows.
    private void Meet(Wish w)
    {
        var root=w.Root!;var who=w.Who.Pet;
        w.Who.Route.ClearRoute();ImportedTamagochi.MovePose(who.Art,w.Who.Gait,false,false,false,false,false,false);
        if(!wishes.Remove(w))return;
        if(w.Meet!(who,w.Other) is not {} meeting){wishes.Add(w);Drop(w,TamagochiActionOutcome.PeriodElapsed,"The other Pet was busy");return;}
        var plan=meeting.Plan;
        var c=new Conflict(new(who,w.Who.Motion,plan.Offended,true){Slot=w.Who.Slot,Action=w.Who.Action},new(w.Other,meeting.Motion,plan.Offender,false){Bystander=plan.Offender.Count==0},plan){Meeting=meeting};
        bool begun;
        if(plan.Accepted)
        {
            w.Met=c;
            c.Session=TamagochiSharedGarden.StartPair(who,w.Other,"MakingUp",nameof(TamagochiConflicts),(member,outcome,reason)=>End(c,outcome,reason,member.TamagochiId),c.Offended.Action);
            begun=c.Session?.Confirm(TamagochiActionPhase.Executing,"Making up")==true;
            if(begun)c.Offended.Action=null; // it lives on as a seat of the session
        }
        else begun=c.Offender.Bystander || Hold(c,c.Offender,_=>ReleaseForPeace(w.Other));
        if(!begun){w.Met=null;Release(c.Offender,TamagochiActionOutcome.StartFailed,"Not begun");wishes.Add(w);Drop(w,TamagochiActionOutcome.StartFailed,"The other Pet was not free");return;}
        w.Met=c;w.Ending=true;w.Who.Action=null;active.Add(c);PeaceMeetings++;
        ByAnswer[plan.Answer.ToString()]=ByAnswer.GetValueOrDefault(plan.Answer.ToString())+1;
        ReportPeace(c,"Under way",0,0,true);
    }
    internal Func<Pet,bool> ReleaseForPeace {get;set;}=_=>false;
    private void Drop(Wish w,TamagochiActionOutcome outcome,string reason)
    {
        if(w.Ending || !wishes.Remove(w))return;
        w.Ending=true;w.Who.Route.ClearRoute();
        if(w.Approach!=null)Unfinished(w.Root!,w.Who.Pet,w.Other,reason);
        if(Valid(w.Who.Pet))
        {
            ImportedTamagochi.ClearExpression(w.Who.Pet.Art,this);
            ImportedTamagochi.MovePose(w.Who.Pet.Art,w.Who.Gait,false,false,false,false,false,false);
        }
        Release(w.Who,outcome,reason);
    }
    private void Step(Wish w,float dt,Func<Pet,bool> ready)
    {
        if(w.Approach!=null){StepApproach(w,dt,ready);return;}
        w.Age+=dt;var who=w.Who.Pet;
        if(!Valid(who) || !Valid(w.Other) || !ready(who)){Drop(w,TamagochiActionOutcome.Interrupted,"Became unavailable");return;}
        if(!w.Still() || w.Age>TamagochiConflictPolicy.WishSeconds){Drop(w,TamagochiActionOutcome.PeriodElapsed,"The toy is no longer there to argue about");return;}
        var gap=w.Other.Actor.Position-who.Actor.Position;gap.Y=0;
        if(gap.Length()<=TamagochiConflictPolicy.WishArrival)
        {
            Drop(w,TamagochiActionOutcome.Success,"Came to the toy");
            w.Arrived(who,w.Other);return;
        }
        ImportedTamagochi.Express(who.Art,this,TamagochiExpression.Curious,.25f,.7f);
        if(!Walk(w.Who,w.Other.Actor.Position-gap.Normalized()*(TamagochiConflictPolicy.WishArrival-.25f),w.Age,dt))
            Drop(w,TamagochiActionOutcome.ExecutionFailed,"No way to the toy");
    }
    private void StepApproach(Wish w,float dt,Func<Pet,bool> ready)
    {
        w.Age+=dt;var who=w.Who.Pet;
        if(!Valid(who) || !Valid(w.Other) || !ready(who)){Drop(w,TamagochiActionOutcome.Interrupted,"Became unavailable");return;}
        var gap=w.Other.Actor.Position-who.Actor.Position;gap.Y=0;float far=gap.Length();
        if(!w.Still() || w.Age>TamagochiReconciliationPolicy.ApproachSeconds || far>TamagochiReconciliationPolicy.Range*1.4f)
        {Drop(w,TamagochiActionOutcome.PeriodElapsed,"The other Pet was busy or went away");return;}
        ImportedTamagochi.Attend(who.Art,new TamagochiAttentionOwner(nameof(TamagochiConflicts),w.Who.Action!.Id),Vector3.Up*.25f,60,target:w.Other.Actor);
        if(w.Pause>0)
        {
            w.Pause-=dt;w.Hesitated+=dt;
            w.Who.Motion.Step(who.Actor,Vector3.Zero,who.Pet,false,false,dt,false,out _);
            Face(who.Actor,gap,8,dt);
            ImportedTamagochi.ConflictPose(who.Art,this,TamagochiConflictGesture.Hesitate,w.Hesitated,TamagochiReconciliationPolicy.StopSeconds,0);
            if(w.Pause<=0)ImportedTamagochi.EndConflictPose(who.Art,this);
            return;
        }
        // The other one may be busy with something short: the Pet stands by and waits for its moment.
        bool strolling=w.Other.Actor.Velocity is var pace && new Vector2(pace.X,pace.Z).LengthSquared()>.02f;
        if(far<=(strolling ? TamagochiReconciliationPolicy.CallOut : TamagochiReconciliationPolicy.Arrival) && w.Free()){Meet(w);return;}
        if(far<=TamagochiReconciliationPolicy.CallOut+(w.Waited>0 ? .5f : 0) && !w.Free())
        {
            w.Waited+=dt;
            if(w.Waited>TamagochiReconciliationPolicy.WaitSeconds){Drop(w,TamagochiActionOutcome.PeriodElapsed,"The other Pet stayed busy");return;}
            w.Who.Motion.Step(who.Actor,Vector3.Zero,who.Pet,false,false,dt,false,out _);
            Face(who.Actor,gap,8,dt);
            ImportedTamagochi.MovePose(who.Art,w.Who.Gait,false,false,false,false,false,false);
            ImportedTamagochi.Express(who.Art,this,TamagochiExpression.Curious,.25f,.6f);
            return;
        }
        if(w.Stop<w.Approach!.Stops.Count && 1-far/w.Way>=w.Approach.Stops[w.Stop] && far<w.Way){w.Stop++;w.Pause=TamagochiReconciliationPolicy.StopSeconds;w.Hesitated=0;return;}
        ImportedTamagochi.Express(who.Art,this,TamagochiExpression.Curious,.25f,.8f);
        if(!Walk(w.Who,w.Other.Actor.Position-gap.Normalized()*(TamagochiReconciliationPolicy.Arrival-.30f),w.Age,dt,strolling && far>2 ? 1 : w.Approach.Pace))
            Drop(w,TamagochiActionOutcome.ExecutionFailed,"No way to the other Pet");
    }
    private static void Face(CharacterBody3D body,Vector3 toward,float speed,float dt)
    {if(toward.LengthSquared()>.0001f)body.Rotation=new(0,Mathf.LerpAngle(body.Rotation.Y,Mathf.Atan2(toward.X,toward.Z),1-Mathf.Exp(-speed*dt)),0);}
    // Nobody has answered yet: nothing is counted against anybody, it only has to wait a little.
    internal readonly SortedDictionary<string,int> PeaceBroken=new(StringComparer.Ordinal);
    private void Unfinished(PetState root,Pet a,Pet b,string reason)
    {
        PeaceInterrupted++;
        PeaceBroken[reason]=PeaceBroken.GetValueOrDefault(reason)+1;
        if(root.SocialLink(a.Id,b.Id,false)?.Grievance is {} g)g.RetryAt=Math.Max(g.RetryAt,root.GardenSeconds+TamagochiReconciliationPolicy.Unfinished);
        ReportPeace(root,a,b,"Broken off","Initiator","",false,0,0,"Broken off: "+reason,false);
        ReportPeace(root,b,a,"Broken off","Asked","",false,0,0,"Broken off: "+reason,false);
    }
    private bool Hold(Conflict c,Side side,Func<Pet,bool> release)
    {
        if(GardenGame.ActionSlotOf(side.Pet.Actor) is not {} slot || !release(side.Pet))return false;
        var action=slot.Plan(nameof(TamagochiConflicts),"Social reaction",c.Other(side).Pet.Id,TamagochiActivity.Socialize,ActivityInterruptibility.Atomic,
            c.Peace==null ? c.Plan.Cause.ToString() : "Asked to make up",(outcome,reason)=>End(c,outcome,reason,side.Pet.Id),replaceWander:true);
        if(action==null)return false;
        side.Slot=slot;side.Action=action;
        return slot.Confirm(action,TamagochiActionPhase.Executing);
    }

    internal void Advance(float dt,PetState root,Func<Pet,bool> ready,Action<Pet,Pet,TamagochiConflictPlan>? settled=null)
    {
        Memory.Clock(root.GardenSeconds);
        if(dt<=0)return;
        foreach(var w in wishes.ToArray())Step(w,dt,ready);
        foreach(var c in active.ToArray())Step(c,dt,root,ready,settled);
    }
    private void Step(Conflict c,float dt,PetState root,Func<Pet,bool> ready,Action<Pet,Pet,TamagochiConflictPlan>? settled)
    {
        foreach(var side in c.Sides)
        {
            if(!Valid(side.Pet)){End(c,TamagochiActionOutcome.Interrupted,"Participant disappeared",side.Pet.Id);return;}
            if(side.Acts && !ready(side.Pet)){End(c,TamagochiActionOutcome.Interrupted,"Participant became unavailable",side.Pet.Id);return;}
        }
        if(!c.Settled && c.Offended.Pet.Actor.Position.DistanceTo(c.Offender.Pet.Actor.Position)>5)
        {End(c,TamagochiActionOutcome.Interrupted,"The other Pet is gone",null);return;}
        c.Age+=dt;
        if(!c.Settled && c.Age>=c.Plan.ExchangeSeconds)Settle(c,root,settled);
        foreach(var side in c.Sides)
        {
            Show(c,side,dt);
            if(c.Ending)return;
        }
        if(c.Sides.All(s=>s.Done))End(c,TamagochiActionOutcome.Success,"Conflict is over",null);
        else if(c.Session is {} session)
        {
            session.Progress(TamagochiActionPhase.Executing,Describe(c));
            if(c.Peace!=null)session.Progress(session.MemberFor(c.Offended.Pet.Id),TamagochiActionPhase.Executing,Describe(c));
        }
    }
    // The exchange has been played: what it leaves behind is written once, before anybody has walked off.
    private void Settle(Conflict c,PetState root,Action<Pet,Pet,TamagochiConflictPlan>? settled)
    {
        c.Settled=true;
        var a=c.Offended.Pet;var b=c.Offender.Pet;
        if(c.Peace is {} made)
        {
            if(made.Accepted)
            {
                var link=root.SocialLink(a.Id,b.Id,false);int lost=link?.Grievance is {} g ? g.Lost(link,a.Id) : 0,theirs=link?.Grievance is {} h ? h.Lost(link,b.Id) : 0;
                var healed=c.Meeting!.Agreed() ? TamagochiSocial.MadeUp(root,a.Id,a.Pet,b.Id,b.Pet,made.Answer,"garden","peace-"+c.Id) : null;
                if(healed!=null)MadeUp++;
                ReportPeace(c,healed!=null ? "Made up" : "Nothing left to make up",healed?.Asking ?? 0,healed?.Asked ?? 0,true,lost,theirs);
            }
            else
            {
                TamagochiSocial.PeaceDeclined(root,a.Id,a.Pet,b.Id,b.Pet,made.Answer);PeaceDeclined++;
                ReportPeace(c,made.Answer==TamagochiReconciliationReply.Refuse ? "Refused" : "Ignored",0,0,true);
            }
            settled?.Invoke(a,b,made);return;
        }
        Settled++;
        var change=TamagochiSocial.Quarrelled(root,a.Id,a.Pet,b.Id,b.Pet,c.Plan.Cause,c.Plan.Reply,"garden","quarrel-"+c.Id);
        Memory.Rest(a.Id,b.Id,c.Plan.Mutual ? TamagochiConflictPolicy.MutualRecovery : TamagochiConflictPolicy.SpatRecovery,TamagochiConflictPolicy.ActorRecovery);
        Report(root,c,"Settled",change?.Offended ?? 0,change?.Offender ?? 0);
        settled?.Invoke(a,b,c.Plan);
    }
    private void Show(Conflict c,Side side,float dt)
    {
        if(side.Done)return;
        var other=c.Other(side);var body=side.Pet.Actor;var art=side.Pet.Art;
        var (beat,index,at)=side.Now(c.Age);
        if(index<0){Finish(c,side,"Reaction is over");return;}
        bool first=index!=side.Shown;side.Shown=index;
        float feeling=TamagochiConflictPolicy.Temper(side.Pet.Pet).Irritable;
        if(side.Bystander)
        {
            // Busy with its toy: only the face and the voice complain, the paws keep the toy.
            ImportedTamagochi.Express(art,this,ImportedTamagochi.ConflictFace(beat.Gesture,feeling),.25f,.85f);
            if(first)Voice(art,beat.Gesture);
            return;
        }
        if(beat.Gesture==TamagochiConflictGesture.Leave)
        {
            if(first){ImportedTamagochi.EndConflictPose(art,this);side.Goal=LeaveGoal(side,other.Pet.Actor);}
            if(side.Goal is not {} goal || !Walk(side,goal,at,dt)){Finish(c,side,"Walked away");return;}
            return;
        }
        if(first)
        {
            Voice(art,beat.Gesture);
            var gap=body.Position-other.Pet.Actor.Position;gap.Y=0;
            side.Away=gap.LengthSquared()>.0001f ? gap.Normalized() : body.Basis.Z;
        }
        side.Motion.Step(body,Vector3.Zero,side.Pet.Pet,false,false,dt,false,out _);
        // Everybody looks at the other; whoever turns its back shows it on purpose, a little to the side.
        bool turned=beat.Gesture==TamagochiConflictGesture.TurnedAway;
        var facing=turned ? side.Away.Rotated(Vector3.Up,.45f) : -side.Away;
        body.Rotation=new(0,Mathf.LerpAngle(body.Rotation.Y,Mathf.Atan2(facing.X,facing.Z),1-Mathf.Exp(-(turned ? 6 : 8)*dt)),0);
        if(!turned)
            ImportedTamagochi.Attend(art,new TamagochiAttentionOwner(nameof(TamagochiConflicts),c.Id),Vector3.Up*.25f,60,target:other.Pet.Actor);
        if(beat.Gesture==TamagochiConflictGesture.Stomp && ImportedTamagochi.StompLanded(at-dt,at,beat.Seconds))TamagochiSounds.Play(art,"stomp");
        ImportedTamagochi.ConflictPose(art,this,beat.Gesture,at,beat.Seconds,feeling);
    }
    private static void Voice(Node3D art,TamagochiConflictGesture gesture)
    {
        string? cue=gesture switch
        {
            TamagochiConflictGesture.Grumble=>"grumble",TamagochiConflictGesture.Scold or TamagochiConflictGesture.ShakePaw=>"scold",TamagochiConflictGesture.Stomp=>"grumble",
            TamagochiConflictGesture.Startled=>"yelp",TamagochiConflictGesture.TurnedAway=>"huff",
            TamagochiConflictGesture.Offer or TamagochiConflictGesture.Welcome=>"coo",TamagochiConflictGesture.Cheer=>"cheer",TamagochiConflictGesture.Downcast=>"sigh",_=>null
        };
        if(cue!=null)TamagochiSounds.Play(art,cue);
    }
    private static Vector3? LeaveGoal(Side side,CharacterBody3D other)
    {
        var body=side.Pet.Actor;var away=body.Position-other.Position;away.Y=0;
        away=away.LengthSquared()>.0001f ? away.Normalized() : body.Basis.Z;
        foreach(float length in new[]{TamagochiConflictPolicy.LeaveDistance,TamagochiConflictPolicy.LeaveDistance*.5f})
        foreach(float angle in new[]{.35f,-.35f,0f,.9f,-.9f,1.4f,-1.4f})
        {
            var floor=TamagochiGroundNavigation.CheckPoint(body,body.Position+away.Rotated(Vector3.Up,angle)*length,NavigationContext.Garden,body.Position.Y);
            if(floor.Ok && TamagochiCasualSocial.SafeSegment(body,floor.Floor,other))return floor.Floor;
        }
        return null; // nowhere to go: the turned back is all there is
    }
    private static bool Walk(Side side,Vector3 goal,float at,float dt,float pace=1)
    {
        var body=side.Pet.Actor;
        if(body.Position.DistanceTo(goal)<.25f)return false;
        var aim=side.Route.Next(body,goal,.15f,.22f);
        var direction=aim-body.Position;direction.Y=0;
        direction=TamagochiMotion.AvoidNeighbors(body,side.Route.Steer(body,direction,dt))*pace;
        bool moved=side.Motion.Step(body,direction,side.Pet.Pet,false,false,dt,false,out _);
        side.Gait+=dt*side.Motion.GroundSpeed*9;
        ImportedTamagochi.MovePose(side.Pet.Art,side.Gait,moved,false,false,false,false,false);
        return !GardenArt.IsPondWater(body.Position) &&
            side.Route.Track(body,aim,true,dt,TamagochiWalkingPace.Evaluate(side.Pet.Pet.Run,side.Pet.Pet.RunAbility,false)*pace,.22f)!=WanderStatus.Failed;
    }
    // One side has shown everything. Alone it is free again at once; in a quarrel both are released together.
    private void Finish(Conflict c,Side side,string reason)
    {
        side.Done=true;side.Route.ClearRoute();
        if(!side.Bystander && Valid(side.Pet))ImportedTamagochi.EndConflictPose(side.Pet.Art,this);
        else if(Valid(side.Pet))ImportedTamagochi.ClearExpression(side.Pet.Art,this);
        if(c.Session==null)Release(side,TamagochiActionOutcome.Success,reason);
    }
    private static void Release(Side side,TamagochiActionOutcome outcome,string reason)
    {
        var action=side.Action;side.Action=null;
        if(action!=null){side.Slot!.End(action,outcome,reason);side.Slot.ObserveResult();}
    }
    private void End(Conflict c,TamagochiActionOutcome outcome,string reason,string? requester)
    {
        if(c.Ending || !active.Remove(c))return;
        c.Ending=true;
        // Interrupted after the exchange (somebody was only walking away): it still happened.
        bool success=outcome==TamagochiActionOutcome.Success;
        if(!success && c.Peace==null)Interrupted++;
        foreach(var side in c.Sides)
        {
            side.Route.ClearRoute();
            if(Valid(side.Pet))
            {
                ImportedTamagochi.ReleaseAttention(side.Pet.Art,new TamagochiAttentionOwner(nameof(TamagochiConflicts),c.Id));
                if(side.Acts)ImportedTamagochi.EndConflictPose(side.Pet.Art,this);else ImportedTamagochi.ClearExpression(side.Pet.Art,this);
            }
            side.Done=true;
            Release(side,requester==null || requester==side.Pet.Id ? outcome : TamagochiActionOutcome.Cancelled,reason);
        }
        if(c.Peace!=null)ClosePeace(c,success,reason);
        else if(!success)foreach(var side in c.Sides)
            if(last.TryGetValue(side.Pet.Id,out var row))last[side.Pet.Id]=row with{Active=false,Elapsed=c.Age,LastResult=(c.Settled ? "Settled, then " : "Interrupted: ")+reason};
        if(success && c.Peace==null)foreach(var side in c.Sides)
            if(last.TryGetValue(side.Pet.Id,out var row))last[side.Pet.Id]=row with{Active=false,Elapsed=c.Age,LastResult="Over: "+(c.Plan.Mutual ? "quarrel" : "one-sided")};
        c.Session?.FinishFor(requester,outcome,reason);
        if(success && c.Settled)c.Meeting?.Over();
    }
    internal void Cancel(string reason="Scene change")
    {foreach(var w in wishes.ToArray())Drop(w,TamagochiActionOutcome.Cancelled,reason);foreach(var c in active.ToArray())End(c,TamagochiActionOutcome.Cancelled,reason,null);}
    internal void Rebind(CharacterBody3D body,PetState state,Node3D art)
    {
        foreach(var c in active)foreach(var side in c.Sides)if(side.Pet.Actor==body)side.Pet=side.Pet with{Pet=state,Art=art};
        foreach(var w in wishes)
        {
            if(w.Who.Pet.Actor==body)w.Who.Pet=w.Who.Pet with{Pet=state,Art=art};
            if(w.Other.Actor==body)w.Other=w.Other with{Pet=state,Art=art};
        }
    }

    private void ClosePeace(Conflict c,bool success,string reason)
    {
        if(!c.Settled){Unfinished(c.Meeting!.Root,c.Offended.Pet,c.Offender.Pet,reason);return;}
        foreach(var side in c.Sides)if(peace.TryGetValue(side.Pet.Id,out var row))
            peace[side.Pet.Id]=(row.Row with{Active=false,Phase="Over",Result=row.Row.Result+(success ? "" : ", then "+reason)},row.At);
    }
    private void ReportPeace(Conflict c,string result,int asking,int asked,bool active,int lost=0,int theirs=0)
    {
        var root=c.Meeting!.Root;var a=c.Offended.Pet;var b=c.Offender.Pet;string reply=c.Peace!.Answer.ToString();
        ReportPeace(root,a,b,active && !c.Settled ? "Meeting" : "Answered","Initiator",reply,c.Peace.Accepted,asking,lost,result,active);
        ReportPeace(root,b,a,active && !c.Settled ? "Meeting" : "Answered","Asked",reply,c.Peace.Accepted,asked,theirs,result,active);
    }
    private void ReportPeace(PetState root,Pet of,Pet with,string phase,string role,string reply,bool shared,int change,int lost,string result,bool active)
    {
        peace[of.Id]=(new(active,phase,with.Id,role,reply,"","",shared,change,lost,result,0,"",Array.Empty<TamagochiOpenConflict>()),root.GardenSeconds);
        while(peace.Count>64)peace.Remove(peace.Keys.First());
    }
    internal TamagochiReconciliationDiagnostic Reconciliation(PetState root,string id,PetState state)
    {
        var (row,at)=peace.TryGetValue(id,out var known) ? known : (new(false,"None","","","","","",false,0,0,"None yet",0,"",Array.Empty<TamagochiOpenConflict>()),root.GardenSeconds);
        string gesture="",answer="";
        foreach(var c in active)if(c.Peace!=null)foreach(var side in c.Sides)if(side.Pet.Id==id){gesture=Gesture(c,side);answer=Gesture(c,c.Other(side));}
        foreach(var w in wishes)if(w.Approach!=null && w.Who.Pet.Id==id)gesture=w.Pause>0 ? "Hesitates" : "Walks over";
        var open=new List<TamagochiOpenConflict>();
        foreach(var link in root.SocialLinks)if(link.Grievance is {} g && (link.First==id || link.Second==id))
        {
            string peer=link.First==id ? link.Second : link.First;double age=root.GardenSeconds-g.At;
            open.Add(new(peer,g.Cause.ToString(),g.Mutual,g.Times,g.Lost(link,id),g.Attempts,TamagochiReconciliationPolicy.MaxAttempts,
                Math.Round(Math.Max(0,TamagochiReconciliationPolicy.CoolOff(state,link.ScoreFrom(id)/100f,g)-age)),Math.Round(Math.Max(0,g.RetryAt-root.GardenSeconds)),
                Math.Round(Math.Max(0,TamagochiReconciliationPolicy.Fade(g)-age)),Math.Round(TamagochiReconciliationPolicy.Desire(root,id,state,peer),2),
                Math.Round(TamagochiSocialReactions.AvoidanceProbability(root,id,state,peer),2)));
        }
        return row with{Reaction=gesture,PartnerReaction=answer,SecondsAgo=Math.Round(Math.Max(0,root.GardenSeconds-at)),LastOccasion=peaceOccasions.GetValueOrDefault(id,"None yet"),Open=open};
    }
    private static string Gesture(Conflict c,Side side)=>side.Track.Count==0 ? "Ignores it" : side.Done ? "Calmed down" : side.Now(c.Age).Beat.Gesture.ToString();

    private static string Describe(Conflict c)=>$"{c.Offended.Now(c.Age).Beat.Gesture} / {c.Offender.Now(c.Age).Beat.Gesture}";
    private void Report(PetState root,Conflict c,string result,int offended,int offender)
    {
        foreach(var side in c.Sides)
            last[side.Pet.Id]=new(true,c.Plan.Cause.ToString(),side.Offended ? "Offended" : "Offender",c.Other(side).Pet.Id,c.Plan.Reply.ToString(),"","","","",
                c.Plan.Mutual,c.Age,side.Offended ? offended : offender,0,result,"");
        while(last.Count>64)last.Remove(last.Keys.First());
    }
    internal TamagochiConflictDiagnostic Diagnostic(PetState root,string id,PetState state)
    {
        var row=last.GetValueOrDefault(id) ?? new(false,"None","","","","","","","",false,0,0,0,"None yet","");
        string gesture="",answer="";float age=row.Elapsed;
        foreach(var c in active)if(c.Peace==null)foreach(var side in c.Sides)if(side.Pet.Id==id)
        {
            age=c.Age;
            gesture=Gesture(c,side);answer=Gesture(c,c.Other(side));
        }
        static string Feeling(PetState p){var m=p.Mood.Snapshot;return string.Create(System.Globalization.CultureInfo.InvariantCulture,$"{m.DominantEmotion} {m.EmotionIntensity:0.00}");}
        double wait=0;string theirs="";
        if(row.Partner!="" && (row.Partner=="main" ? root : root.GardenEggs.FirstOrDefault(e=>e.Id==row.Partner)?.Tamagochi) is {} peer)
        {wait=Memory.Recovery(id,state,row.Partner,peer);theirs=Feeling(peer);}
        return row with{Reaction=gesture,PartnerReaction=answer,Emotion=Feeling(state),PartnerEmotion=theirs,Elapsed=age,RecoverySeconds=Math.Round(wait),LastOccasion=occasions.GetValueOrDefault(id,"None yet")};
    }
}
