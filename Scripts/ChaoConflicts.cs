using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pet=Mori.ChaoIntroductions.Candidate;

namespace Mori;

// What the editor shows about one Pet's last or current conflict. Read-only and never saved.
internal sealed record ChaoConflictDiagnostic(bool Active,string Cause,string Role,string Partner,string Reply,string Reaction,
    string PartnerReaction,string Emotion,string PartnerEmotion,
    bool Shared,float Elapsed,int RelationshipChange,double RecoverySeconds,string LastResult,string LastOccasion);

// G.8: plays one conflict from its plan. When both Pets engage it is one ChaoSharedAction; displeasure that the
// other does not answer in kind is an ordinary individual action of each Pet that reacts, and a Pet that ignores
// it is never touched. It owns no needs, relationships or decisions: afterwards the usual autonomy goes on.
internal sealed class ChaoConflicts
{
    private sealed class Side(Pet pet,ChaoMotion motion,IReadOnlyList<ChaoConflictBeat> track,bool offended)
    {
        internal Pet Pet=pet;
        internal readonly ChaoMotion Motion=motion;
        internal readonly IReadOnlyList<ChaoConflictBeat> Track=track;
        internal readonly bool Offended=offended;
        internal readonly ChaoWander Route=new();
        internal ChaoIndividualAction? Slot;
        internal ChaoAction? Action;
        internal Vector3? Goal;
        internal Vector3 Away;
        internal bool Done=track.Count==0,Bystander,Turned;
        internal int Shown=-1;
        internal float Gait;
        // Holds the body: a bystander (it ignores the whole thing, or goes on playing) keeps its own activity.
        internal bool Acts=>!Done && !Bystander;
        internal (ChaoConflictBeat Beat,int Index,float At) Now(float age)
        {
            for(int i=0;i<Track.Count;i++){if(age<Track[i].Seconds)return (Track[i],i,age);age-=Track[i].Seconds;}
            return (default,-1,0);
        }
    }
    private sealed class Conflict(Side offended,Side offender,ChaoConflictPlan plan)
    {
        internal readonly Side Offended=offended,Offender=offender;
        internal readonly ChaoConflictPlan Plan=plan;
        internal readonly Guid Id=Guid.NewGuid();
        internal ChaoSharedAction? Session;
        internal float Age;
        internal bool Settled,Ending;
        internal IEnumerable<Side> Sides{get{yield return Offended;yield return Offender;}}
        internal Side Other(Side s)=>ReferenceEquals(s,Offended) ? Offender : Offended;
    }
    // A Pet saw a toy it wants with somebody else and walks over: one individual action, no decision on the way.
    private sealed class Wish(Side who,Pet other,Func<bool> still,Action<Pet,Pet> arrived)
    {
        internal readonly Side Who=who;internal Pet Other=other;
        internal readonly Func<bool> Still=still;internal readonly Action<Pet,Pet> Arrived=arrived;
        internal float Age;internal bool Ending;
    }
    private readonly List<Wish> wishes=new();
    private readonly List<Conflict> active=new();
    private readonly Dictionary<string,ChaoConflictDiagnostic> last=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> occasions=new(StringComparer.Ordinal);
    internal readonly ChaoConflictMemory Memory=new();
    internal bool Active=>active.Count>0;
    internal bool Moving=>active.Count>0 || wishes.Count>0;
    internal int Wishes {get;private set;}
    internal bool Wishing(CharacterBody3D actor)=>wishes.Exists(w=>w.Who.Pet.Actor==actor);
    internal int Started {get;private set;}
    internal int Quarrels {get;private set;}
    internal int Settled {get;private set;}
    internal int Interrupted {get;private set;}
    internal readonly SortedDictionary<string,int> ByCause=new(StringComparer.Ordinal),ByReply=new(StringComparer.Ordinal);
    // The body is held only while the Pet itself is reacting.
    internal bool Uses(CharacterBody3D actor)=>Wishing(actor) || active.Exists(c=>c.Sides.Any(s=>s.Pet.Actor==actor && s.Acts));
    internal bool Involves(CharacterBody3D actor)=>Wishing(actor) || active.Exists(c=>c.Sides.Any(s=>s.Pet.Actor==actor && !s.Done));
    internal static bool Valid(Pet c)=>GodotObject.IsInstanceValid(c.Actor) && c.Actor.IsInsideTree() && !c.Actor.IsQueuedForDeletion()
        && GodotObject.IsInstanceValid(c.Art) && c.Art.IsInsideTree() && !c.Art.IsQueuedForDeletion();
    internal void Occasion(string id,string text)
    {if(occasions.Count>=64 && !occasions.ContainsKey(id))occasions.Remove(occasions.Keys.First());occasions[id]=text;}

    // Why this pair cannot have a conflict now ("" when it can). Pure.
    internal string Unavailable(PetState root,Pet a,Pet b)
    {
        if(a.Id==b.Id || !Valid(a) || !Valid(b))return "Missing participant";
        if(Involves(a.Actor) || Involves(b.Actor))return "Already in a conflict";
        if(!ChaoSocialReactions.KnownPair(root,a.Id,b.Id))return "Not acquainted";
        if(!ChaoConflictPolicy.Ready(a.Pet) || !ChaoConflictPolicy.Ready(b.Pet))return "Needs food or rest";
        double wait=Memory.Recovery(a.Id,a.Pet,b.Id,b.Pet);
        if(wait>0)return $"Recovering from the last one ({wait:0}s)";
        var gap=b.Actor.Position-a.Actor.Position;
        if(Mathf.Abs(gap.Y)>ChaoConflictPolicy.MaxHeight || new Vector2(gap.X,gap.Z).Length()>ChaoConflictPolicy.Reach)return "Too far apart";
        return ChaoPerception.SeesPeer(a.Actor,b.Actor) ? "" : "Not visible";
    }

    // offendedPlays: the offended Pet is busy with its own toy. It complains without letting go; only when the
    // other answers back does it stop playing (through that toy's own executor) and both share one action.
    internal bool Start(PetState root,ChaoConflictPlan plan,Pet offended,Pet offender,ChaoMotion x,ChaoMotion y,
        bool offendedPlays,Func<Pet,bool> release,Action<ChaoAction>? keepToy=null)
    {
        Memory.Clock(root.GardenSeconds);
        if(Unavailable(root,offended,offender)!="")return false;
        var c=new Conflict(new(offended,x,plan.Offended,true),new(offender,y,plan.Offender,false),plan);
        if(plan.Mutual)
        {
            if(offendedPlays && !release(offended))return false;
            c.Session=ChaoSharedGarden.StartPair(offended,offender,"Quarrel",nameof(ChaoConflicts),
                (member,outcome,reason)=>End(c,outcome,reason,member.ChaoId));
            if(c.Session==null)return false;
            if(!c.Session.Confirm(ChaoActionPhase.Executing,"Quarrel")){c.Session=null;return false;}
            if(offendedPlays && c.Session.MemberFor(offended.Id)?.Action is {} owner)keepToy?.Invoke(owner);
        }
        else
        {
            c.Offended.Bystander=offendedPlays;
            c.Offender.Bystander=plan.Offender.Count==0;
            foreach(var side in c.Sides.Where(s=>s.Acts))
                if(!Hold(c,side,release)){foreach(var s in c.Sides)Release(s,ChaoActionOutcome.StartFailed,"The other Pet was not free");return false;}
        }
        active.Add(c);Started++;if(plan.Mutual)Quarrels++;
        ByCause[plan.Cause.ToString()]=ByCause.GetValueOrDefault(plan.Cause.ToString())+1;
        ByReply[plan.Reply.ToString()]=ByReply.GetValueOrDefault(plan.Reply.ToString())+1;
        Memory.Rest(offended.Id,offender.Id,ChaoConflictPolicy.InterruptedRecovery,ChaoConflictPolicy.InterruptedRecovery*.5);
        Report(root,c,"Under way",0,0);
        return true;
    }
    internal bool GoAfter(PetState root,ChaoConflictCause cause,Pet who,Pet other,ChaoMotion motion,Func<Pet,bool> release,Func<bool> still,Action<Pet,Pet> arrived)
    {
        if(Involves(who.Actor) || Involves(other.Actor) || !Valid(who) || !ChaoSocialReactions.KnownPair(root,who.Id,other.Id) || !ChaoConflictPolicy.Ready(who.Pet) ||
            Memory.Recovery(who.Id,who.Pet,other.Id,other.Pet)>0 || !ChaoPerception.SeesPeer(who.Actor,other.Actor) ||
            GardenGame.ActionSlotOf(who.Actor) is not {} slot || !release(who))return false;
        var wish=new Wish(new(who,motion,Array.Empty<ChaoConflictBeat>(),false),other,still,arrived);
        var action=slot.Plan(nameof(ChaoConflicts),"Social reaction",other.Id,ChaoActivity.Socialize,ActivityInterruptibility.Atomic,cause.ToString(),
            (outcome,reason)=>Drop(wish,outcome,reason),replaceWander:true);
        if(action==null)return false;
        wish.Who.Slot=slot;wish.Who.Action=action;
        // Walking over is the whole action, so its arrival is a success of its own.
        if(!slot.Confirm(action,ChaoActionPhase.Executing)){Release(wish.Who,ChaoActionOutcome.StartFailed,"Not confirmed");return false;}
        wishes.Add(wish);Wishes++;return true;
    }
    private void Drop(Wish w,ChaoActionOutcome outcome,string reason)
    {
        if(w.Ending || !wishes.Remove(w))return;
        w.Ending=true;w.Who.Route.ClearRoute();
        if(Valid(w.Who.Pet))
        {
            ImportedChao.ClearExpression(w.Who.Pet.Art,this);
            ImportedChao.MovePose(w.Who.Pet.Art,w.Who.Gait,false,false,false,false,false,false);
        }
        Release(w.Who,outcome,reason);
    }
    private void Step(Wish w,float dt,Func<Pet,bool> ready)
    {
        w.Age+=dt;var who=w.Who.Pet;
        if(!Valid(who) || !Valid(w.Other) || !ready(who)){Drop(w,ChaoActionOutcome.Interrupted,"Became unavailable");return;}
        if(!w.Still() || w.Age>ChaoConflictPolicy.WishSeconds){Drop(w,ChaoActionOutcome.PeriodElapsed,"The toy is no longer there to argue about");return;}
        var gap=w.Other.Actor.Position-who.Actor.Position;gap.Y=0;
        if(gap.Length()<=ChaoConflictPolicy.WishArrival)
        {
            Drop(w,ChaoActionOutcome.Success,"Came to the toy");
            w.Arrived(who,w.Other);return;
        }
        ImportedChao.Express(who.Art,this,ChaoExpression.Curious,.25f,.7f);
        if(!Walk(w.Who,w.Other.Actor.Position-gap.Normalized()*(ChaoConflictPolicy.WishArrival-.25f),w.Age,dt))
            Drop(w,ChaoActionOutcome.ExecutionFailed,"No way to the toy");
    }
    private bool Hold(Conflict c,Side side,Func<Pet,bool> release)
    {
        if(GardenGame.ActionSlotOf(side.Pet.Actor) is not {} slot || !release(side.Pet))return false;
        var action=slot.Plan(nameof(ChaoConflicts),"Social reaction",c.Other(side).Pet.Id,ChaoActivity.Socialize,ActivityInterruptibility.Atomic,
            c.Plan.Cause.ToString(),(outcome,reason)=>End(c,outcome,reason,side.Pet.Id),replaceWander:true);
        if(action==null)return false;
        side.Slot=slot;side.Action=action;
        return slot.Confirm(action,ChaoActionPhase.Executing);
    }

    internal void Advance(float dt,PetState root,Func<Pet,bool> ready,Action<Pet,Pet,ChaoConflictPlan>? settled=null)
    {
        Memory.Clock(root.GardenSeconds);
        if(dt<=0)return;
        foreach(var w in wishes.ToArray())Step(w,dt,ready);
        foreach(var c in active.ToArray())Step(c,dt,root,ready,settled);
    }
    private void Step(Conflict c,float dt,PetState root,Func<Pet,bool> ready,Action<Pet,Pet,ChaoConflictPlan>? settled)
    {
        foreach(var side in c.Sides)
        {
            if(!Valid(side.Pet)){End(c,ChaoActionOutcome.Interrupted,"Participant disappeared",side.Pet.Id);return;}
            if(side.Acts && !ready(side.Pet)){End(c,ChaoActionOutcome.Interrupted,"Participant became unavailable",side.Pet.Id);return;}
        }
        if(!c.Settled && c.Offended.Pet.Actor.Position.DistanceTo(c.Offender.Pet.Actor.Position)>5)
        {End(c,ChaoActionOutcome.Interrupted,"The other Pet is gone",null);return;}
        c.Age+=dt;
        if(!c.Settled && c.Age>=c.Plan.ExchangeSeconds)Settle(c,root,settled);
        foreach(var side in c.Sides)
        {
            Show(c,side,dt);
            if(c.Ending)return;
        }
        if(c.Sides.All(s=>s.Done))End(c,ChaoActionOutcome.Success,"Conflict is over",null);
        else if(c.Session is {} session)session.Progress(ChaoActionPhase.Executing,Describe(c));
    }
    // The exchange has been played: what it leaves behind is written once, before anybody has walked off.
    private void Settle(Conflict c,PetState root,Action<Pet,Pet,ChaoConflictPlan>? settled)
    {
        c.Settled=true;Settled++;
        var a=c.Offended.Pet;var b=c.Offender.Pet;
        var change=ChaoSocial.Quarrelled(root,a.Id,a.Pet,b.Id,b.Pet,c.Plan.Cause,c.Plan.Reply,"garden","quarrel-"+c.Id);
        Memory.Rest(a.Id,b.Id,c.Plan.Mutual ? ChaoConflictPolicy.MutualRecovery : ChaoConflictPolicy.SpatRecovery,ChaoConflictPolicy.ActorRecovery);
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
        float feeling=ChaoConflictPolicy.Temper(side.Pet.Pet).Irritable;
        if(side.Bystander)
        {
            // Busy with its toy: only the face and the voice complain, the paws keep the toy.
            ImportedChao.Express(art,this,ImportedChao.ConflictFace(beat.Gesture,feeling),.25f,.85f);
            if(first)Voice(art,beat.Gesture);
            return;
        }
        if(beat.Gesture==ChaoConflictGesture.Leave)
        {
            if(first){ImportedChao.EndConflictPose(art,this);side.Goal=LeaveGoal(side,other.Pet.Actor);}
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
        bool turned=beat.Gesture==ChaoConflictGesture.TurnedAway;
        var facing=turned ? side.Away.Rotated(Vector3.Up,.45f) : -side.Away;
        body.Rotation=new(0,Mathf.LerpAngle(body.Rotation.Y,Mathf.Atan2(facing.X,facing.Z),1-Mathf.Exp(-(turned ? 6 : 8)*dt)),0);
        if(!turned)
            ImportedChao.Attend(art,new ChaoAttentionOwner(nameof(ChaoConflicts),c.Id),Vector3.Up*.25f,60,target:other.Pet.Actor);
        if(beat.Gesture==ChaoConflictGesture.Stomp && ImportedChao.StompLanded(at-dt,at,beat.Seconds))ChaoSounds.Play(art,"stomp");
        ImportedChao.ConflictPose(art,this,beat.Gesture,at,beat.Seconds,feeling);
    }
    private static void Voice(Node3D art,ChaoConflictGesture gesture)
    {
        string? cue=gesture switch
        {
            ChaoConflictGesture.Grumble=>"grumble",ChaoConflictGesture.Scold or ChaoConflictGesture.ShakePaw=>"scold",ChaoConflictGesture.Stomp=>"grumble",
            ChaoConflictGesture.Startled=>"yelp",ChaoConflictGesture.TurnedAway=>"huff",_=>null
        };
        if(cue!=null)ChaoSounds.Play(art,cue);
    }
    private static Vector3? LeaveGoal(Side side,CharacterBody3D other)
    {
        var body=side.Pet.Actor;var away=body.Position-other.Position;away.Y=0;
        away=away.LengthSquared()>.0001f ? away.Normalized() : body.Basis.Z;
        foreach(float length in new[]{ChaoConflictPolicy.LeaveDistance,ChaoConflictPolicy.LeaveDistance*.5f})
        foreach(float angle in new[]{.35f,-.35f,0f,.9f,-.9f,1.4f,-1.4f})
        {
            var floor=ChaoGroundNavigation.CheckPoint(body,body.Position+away.Rotated(Vector3.Up,angle)*length,NavigationContext.Garden,body.Position.Y);
            if(floor.Ok && ChaoCasualSocial.SafeSegment(body,floor.Floor,other))return floor.Floor;
        }
        return null; // nowhere to go: the turned back is all there is
    }
    private static bool Walk(Side side,Vector3 goal,float at,float dt)
    {
        var body=side.Pet.Actor;
        if(body.Position.DistanceTo(goal)<.25f)return false;
        var aim=side.Route.Next(body,goal,.15f,.22f);
        var direction=aim-body.Position;direction.Y=0;
        direction=ChaoMotion.AvoidNeighbors(body,side.Route.Steer(body,direction,dt));
        bool moved=side.Motion.Step(body,direction,side.Pet.Pet,false,false,dt,false,out _);
        side.Gait+=dt*side.Motion.GroundSpeed*9;
        ImportedChao.MovePose(side.Pet.Art,side.Gait,moved,false,false,false,false,false);
        return !GardenArt.IsPondWater(body.Position) &&
            side.Route.Track(body,aim,true,dt,ChaoWalkingPace.Evaluate(side.Pet.Pet.Run,side.Pet.Pet.RunAbility,false),.22f)!=WanderStatus.Failed;
    }
    // One side has shown everything. Alone it is free again at once; in a quarrel both are released together.
    private void Finish(Conflict c,Side side,string reason)
    {
        side.Done=true;side.Route.ClearRoute();
        if(!side.Bystander && Valid(side.Pet))ImportedChao.EndConflictPose(side.Pet.Art,this);
        else if(Valid(side.Pet))ImportedChao.ClearExpression(side.Pet.Art,this);
        if(c.Session==null)Release(side,ChaoActionOutcome.Success,reason);
    }
    private static void Release(Side side,ChaoActionOutcome outcome,string reason)
    {
        var action=side.Action;side.Action=null;
        if(action!=null){side.Slot!.End(action,outcome,reason);side.Slot.ObserveResult();}
    }
    private void End(Conflict c,ChaoActionOutcome outcome,string reason,string? requester)
    {
        if(c.Ending || !active.Remove(c))return;
        c.Ending=true;
        // Interrupted after the exchange (somebody was only walking away): it still happened.
        bool success=outcome==ChaoActionOutcome.Success;
        if(!success)Interrupted++;
        foreach(var side in c.Sides)
        {
            side.Route.ClearRoute();
            if(Valid(side.Pet))
            {
                ImportedChao.ReleaseAttention(side.Pet.Art,new ChaoAttentionOwner(nameof(ChaoConflicts),c.Id));
                if(side.Acts)ImportedChao.EndConflictPose(side.Pet.Art,this);else ImportedChao.ClearExpression(side.Pet.Art,this);
            }
            side.Done=true;
            Release(side,requester==null || requester==side.Pet.Id ? outcome : ChaoActionOutcome.Cancelled,reason);
        }
        if(!success)foreach(var side in c.Sides)
            if(last.TryGetValue(side.Pet.Id,out var row))last[side.Pet.Id]=row with{Active=false,Elapsed=c.Age,LastResult=(c.Settled ? "Settled, then " : "Interrupted: ")+reason};
        if(success)foreach(var side in c.Sides)
            if(last.TryGetValue(side.Pet.Id,out var row))last[side.Pet.Id]=row with{Active=false,Elapsed=c.Age,LastResult="Over: "+(c.Plan.Mutual ? "quarrel" : "one-sided")};
        c.Session?.FinishFor(requester,outcome,reason);
    }
    internal void Cancel(string reason="Scene change")
    {foreach(var w in wishes.ToArray())Drop(w,ChaoActionOutcome.Cancelled,reason);foreach(var c in active.ToArray())End(c,ChaoActionOutcome.Cancelled,reason,null);}
    internal void Rebind(CharacterBody3D body,PetState state,Node3D art)
    {
        foreach(var c in active)foreach(var side in c.Sides)if(side.Pet.Actor==body)side.Pet=side.Pet with{Pet=state,Art=art};
        foreach(var w in wishes)
        {
            if(w.Who.Pet.Actor==body)w.Who.Pet=w.Who.Pet with{Pet=state,Art=art};
            if(w.Other.Actor==body)w.Other=w.Other with{Pet=state,Art=art};
        }
    }

    private static string Describe(Conflict c)=>$"{c.Offended.Now(c.Age).Beat.Gesture} / {c.Offender.Now(c.Age).Beat.Gesture}";
    private void Report(PetState root,Conflict c,string result,int offended,int offender)
    {
        foreach(var side in c.Sides)
            last[side.Pet.Id]=new(true,c.Plan.Cause.ToString(),side.Offended ? "Offended" : "Offender",c.Other(side).Pet.Id,c.Plan.Reply.ToString(),"","","","",
                c.Plan.Mutual,c.Age,side.Offended ? offended : offender,0,result,"");
        while(last.Count>64)last.Remove(last.Keys.First());
    }
    internal ChaoConflictDiagnostic Diagnostic(PetState root,string id,PetState state)
    {
        var row=last.GetValueOrDefault(id) ?? new(false,"None","","","","","","","",false,0,0,0,"None yet","");
        string gesture="",answer="";float age=row.Elapsed;
        foreach(var c in active)foreach(var side in c.Sides)if(side.Pet.Id==id)
        {
            age=c.Age;
            gesture=Gesture(c,side);answer=Gesture(c,c.Other(side));
        }
        static string Gesture(Conflict c,Side side)=>side.Track.Count==0 ? "Ignores it" : side.Done ? "Calmed down" : side.Now(c.Age).Beat.Gesture.ToString();
        static string Feeling(PetState p){var m=p.Mood.Snapshot;return string.Create(System.Globalization.CultureInfo.InvariantCulture,$"{m.DominantEmotion} {m.EmotionIntensity:0.00}");}
        double wait=0;string theirs="";
        if(row.Partner!="" && (row.Partner=="main" ? root : root.GardenEggs.FirstOrDefault(e=>e.Id==row.Partner)?.Chao) is {} peer)
        {wait=Memory.Recovery(id,state,row.Partner,peer);theirs=Feeling(peer);}
        return row with{Reaction=gesture,PartnerReaction=answer,Emotion=Feeling(state),PartnerEmotion=theirs,Elapsed=age,RecoverySeconds=Math.Round(wait),LastOccasion=occasions.GetValueOrDefault(id,"None yet")};
    }
}
