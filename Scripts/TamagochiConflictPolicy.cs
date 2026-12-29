using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.8: why one Pet may be cross with another, how it shows and what it leaves behind.
// Pure rules: no nodes, no clock of its own and no saved data. Relationships stay in SocialLinks,
// unpleasant memories in TamagochiMemory, emotions in TamagochiMood.
public enum TamagochiConflictCause { SameToy, TakingItem, Bump, Pestering, BadMood, OldGrudge }
public enum TamagochiConflictReply { Retort, TurnAway, Retreat, Ignore }
public enum TamagochiConflictGesture { Notice, Reach, Grumble, Stomp, ShakePaw, Scold, Listen, Startled, Flustered, TurnedAway, Leave,
    // G.8A, making up:
    Hesitate, Offer, Hope, Welcome, Shy, Cheer, Relief, Downcast, Wave }

public readonly record struct TamagochiTemper(float Irritable,float Timid,float Calm);
public readonly record struct TamagochiConflictBeat(TamagochiConflictGesture Gesture,float Seconds);
public sealed record TamagochiConflictEffect(int Relationship,float Joy,float Frustration,float Fear)
{ public static readonly TamagochiConflictEffect None=new(0,0,0,0); }

// Everything about one conflict is drawn once, when it begins: the reply, every gesture and who walks away.
// The executor only plays these tracks, so nobody deliberates between two gestures.
public record TamagochiConflictPlan(TamagochiConflictCause Cause,TamagochiConflictReply Reply,
    IReadOnlyList<TamagochiConflictBeat> Offended,IReadOnlyList<TamagochiConflictBeat> Offender)
{
    public virtual bool Mutual=>Reply==TamagochiConflictReply.Retort;
    public float Seconds=>Math.Max(Offended.Sum(b=>b.Seconds),Offender.Sum(b=>b.Seconds));
    // The exchange itself is over when the first Pet starts to walk away (or when there is nothing left to show).
    public virtual float ExchangeSeconds=>Math.Min(UntilLeave(Offended),UntilLeave(Offender));
    private float UntilLeave(IReadOnlyList<TamagochiConflictBeat> track)
    {
        float t=0;
        foreach(var beat in track){if(beat.Gesture==TamagochiConflictGesture.Leave)return t;t+=beat.Seconds;}
        return track.Count==0 ? Seconds : Math.Max(t,TamagochiConflictPolicy.Notice+TamagochiConflictPolicy.Opening);
    }
}

public static class TamagochiConflictPolicy
{
    public const float Reach=2.4f, NoticeRange=1.25f, ApartRange=2f, MaxHeight=.35f, MinimumEnergy=25,
        Notice=.5f, Opening=1.6f, Beat=1.3f, Turn=1.2f, Leave=3.2f, LeaveDistance=2.2f,
        PerformancePeace=3.5f, WishRange=10, WishArrival=.95f, WishSeconds=24;
    // Recovery: the pair cannot quarrel again, and does not invite each other, until it has passed.
    public const double MutualRecovery=600, SpatRecovery=300, InterruptedRecovery=120, ActorRecovery=150,
        MutualCoolness=300, SpatCoolness=120, PesterWindow=300;
    public const int PesterRefusals=2;
    public const float CrowdingSeconds=5, CrowdingRange=1.1f;
    // An ordinary quarrel cools a friendship, it never makes enemies: below this value nothing more is taken.
    public const int RelationshipFloor=TamagochiSocialReactions.ReconciliationFloor;
    public const string QuarrelSource="quarrel", SpatSource="spat";

    private static float T(int? value)=>Math.Clamp((value ?? 0)/100f,-1,1);
    public static TamagochiTemper Temper(PetState p)
    {
        var c=p.Personality;float bold=T(p.Aggressiveness);
        return new(Math.Clamp(.35f-.35f*T(c?.Kindness)-.25f*T(c?.Carefree)+.10f*T(c?.Energetic)+.35f*bold,0,1),
            Math.Clamp(.22f-.35f*T(c?.Energetic)-.25f*bold-.15f*T(c?.Vitality)-.10f*T(c?.Charm),0,1),
            Math.Clamp(.35f+.35f*T(c?.Carefree)+.25f*T(c?.Kindness)-.20f*bold,0,1));
    }
    // Needs come first: a hungry, exhausted or sleeping Pet has other things to do.
    public static bool Ready(PetState p)=>p.CanAct && !p.Mood.Sleeping && p.Energy>=MinimumEnergy && !TamagochiCompanionWalkPolicy.Critical(p);
    // Would this Pet put a paw on somebody else's toy at all?
    public static float WantsItem(PetState p)=>p.Fun>=75 ? 0 :
        Math.Clamp(.32f+.45f*(1-p.Fun/100)-.30f*T(p.Personality?.Kindness)+.15f*T(p.Personality?.Curious)+.15f*T(p.Aggressiveness),0,.8f);
    // Not in need of company right now: a neighbour that stays at its side is too much attention.
    public static bool WantsPeace(PetState p)=>p.SocialNeed<25 || p.SocialNeed<50 && (p.Personality?.Solitude ?? 0)>=20 || InBadMood(p);
    public static bool InBadMood(PetState p)
    {var m=p.Mood.Snapshot;return m.DominantEmotion==TamagochiEmotion.Frustrated && m.EmotionIntensity>=.35f || m.Valence<=-.25f;}

    private static float Base(TamagochiConflictCause cause)=>cause switch
    {
        TamagochiConflictCause.TakingItem=>.60f,TamagochiConflictCause.SameToy=>.45f,TamagochiConflictCause.Pestering=>.45f,
        TamagochiConflictCause.BadMood=>.30f,TamagochiConflictCause.OldGrudge=>.28f,_=>.14f
    };
    // How likely this Pet is to show its displeasure about this one occasion. Pure: probing draws nothing.
    public static float Chance(PetState root,TamagochiConflictCause cause,string id,PetState self,string peer)
    {
        if(!Ready(self) || !TamagochiSocialReactions.KnownPair(root,id,peer))return 0;
        float relation=root.SocialLink(id,peer,false)!.ScoreFrom(id)/100f;
        if(cause==TamagochiConflictCause.BadMood && !InBadMood(self) || cause==TamagochiConflictCause.OldGrudge && relation>-.10f)return 0;
        var mood=self.Mood.Snapshot;var temper=Temper(self);
        float feeling=1+.6f*Math.Max(-mood.Valence,0)-.35f*Math.Max(mood.Valence,0)+(mood.DominantEmotion==TamagochiEmotion.Frustrated ? .25f : 0);
        float bond=1-.75f*Math.Max(relation,0)+1.2f*Math.Max(-relation,0)-self.History.QuarrelBias(peer);
        return Math.Clamp(Base(cause)*(.45f+1.5f*temper.Irritable-.35f*temper.Timid)*feeling*bond,0,.75f);
    }

    public static IReadOnlyDictionary<TamagochiConflictReply,float> ReplyWeights(PetState root,string id,PetState self,string peer)
    {
        var t=Temper(self);var mood=self.Mood.Snapshot;
        float relation=(root.SocialLink(id,peer,false)?.ScoreFrom(id) ?? 0)/100f;
        bool angry=mood.DominantEmotion==TamagochiEmotion.Frustrated, scared=mood.DominantEmotion==TamagochiEmotion.Afraid;
        return new Dictionary<TamagochiConflictReply,float>
        {
            [TamagochiConflictReply.Retort]=Math.Max(.03f,1.7f*t.Irritable*t.Irritable+.35f*Math.Max(-relation,0)+(angry ? .25f : 0)-.35f*t.Timid-(self.Energy<40 ? .1f : 0)),
            [TamagochiConflictReply.TurnAway]=Math.Max(.05f,.18f+.75f*t.Calm),
            [TamagochiConflictReply.Retreat]=Math.Max(.03f,.04f+1.3f*t.Timid+(scared ? .4f : 0)),
            [TamagochiConflictReply.Ignore]=Math.Max(.03f,.10f+.18f*t.Calm+.18f*Math.Max(0,T(self.Personality?.Carefree))+.10f*T(self.Personality?.Solitude))
        };
    }
    public static TamagochiConflictPlan Plan(PetState root,TamagochiConflictCause cause,string offendedId,PetState offended,string offenderId,PetState offender,Random random)
    {
        var weights=ReplyWeights(root,offenderId,offender,offendedId);
        double draw=random.NextDouble()*weights.Values.Sum(v=>(double)v);var reply=TamagochiConflictReply.Ignore;
        foreach(var (kind,weight) in weights){draw-=weight;if(draw<0){reply=kind;break;}}
        return Plan(cause,reply,offended,offender,random);
    }
    // The tracks of one conflict. Both start at the same moment; Listen is "still here, looking at the other".
    public static TamagochiConflictPlan Plan(TamagochiConflictCause cause,TamagochiConflictReply reply,PetState offended,PetState offender,Random random)
    {
        var a=new List<TamagochiConflictBeat>();var b=new List<TamagochiConflictBeat>();
        var angry=Temper(offended);var other=Temper(offender);
        TamagochiConflictGesture Loud(TamagochiTemper t)=>random.NextDouble()<.35+.4*t.Irritable
            ? random.NextDouble()<.5 ? TamagochiConflictGesture.Stomp : TamagochiConflictGesture.ShakePaw : TamagochiConflictGesture.Scold;
        var opening=random.NextDouble()<.25+.7*angry.Irritable ? Loud(angry) : TamagochiConflictGesture.Grumble;
        a.Add(new(TamagochiConflictGesture.Notice,Notice));a.Add(new(opening,Opening));
        b.Add(new(cause==TamagochiConflictCause.TakingItem ? TamagochiConflictGesture.Reach : TamagochiConflictGesture.Notice,Notice+(cause==TamagochiConflictCause.TakingItem ? .5f : 0)));
        float heard=Notice+Opening-b[0].Seconds;
        switch(reply)
        {
            case TamagochiConflictReply.Retort:
                b.Add(new(TamagochiConflictGesture.Listen,heard));
                // Reply, answer, reply … : short, and longer only for two hot heads.
                int beats=1+(random.NextDouble()<.4+.5*other.Irritable ? 1 : 0)+(random.NextDouble()<.8*angry.Irritable*other.Irritable+.1 ? 1 : 0);
                for(int i=0;i<beats;i++)
                {
                    bool offenderSpeaks=i%2==0;
                    (offenderSpeaks ? b : a).Add(new(Loud(offenderSpeaks ? other : angry),Beat));
                    (offenderSpeaks ? a : b).Add(new(TamagochiConflictGesture.Listen,Beat));
                }
                // Whoever is calmer gives it up first; sometimes both turn their backs.
                bool offenderLeaves=random.NextDouble()<.5+.4*(other.Calm-angry.Calm)+.3*(other.Timid-angry.Timid);
                bool both=random.NextDouble()<.35;
                Finish(a,!offenderLeaves || both);Finish(b,offenderLeaves || both);
                break;
            case TamagochiConflictReply.TurnAway:
                b.Add(new(TamagochiConflictGesture.Listen,Math.Max(.1f,heard-.4f)));
                b.Add(new(TamagochiConflictGesture.TurnedAway,Turn));b.Add(new(TamagochiConflictGesture.Leave,Leave));
                a.Add(new(TamagochiConflictGesture.Listen,1.4f));
                break;
            case TamagochiConflictReply.Retreat:
                b.Add(new(TamagochiConflictGesture.Startled,.8f));
                // A timid Pet does not know at once where to go.
                if(random.NextDouble()<.3+.6*other.Timid)b.Add(new(TamagochiConflictGesture.Flustered,1.5f));
                b.Add(new(TamagochiConflictGesture.Leave,Leave));
                a.Add(new(TamagochiConflictGesture.Listen,1.6f));
                break;
            default:
                b.Clear(); // it simply goes on with what it was doing
                a.Add(new(TamagochiConflictGesture.TurnedAway,Turn));
                break;
        }
        return new(cause,reply,a.AsReadOnly(),b.AsReadOnly());
        static void Finish(List<TamagochiConflictBeat> track,bool leaves)
        {
            if(leaves){track.Add(new(TamagochiConflictGesture.TurnedAway,Turn*.75f));track.Add(new(TamagochiConflictGesture.Leave,Leave));}
            else track.Add(new(TamagochiConflictGesture.Listen,Turn));
        }
    }

    public static float Severity(TamagochiConflictCause cause)=>cause switch
    {TamagochiConflictCause.TakingItem=>3,TamagochiConflictCause.SameToy=>2,TamagochiConflictCause.Pestering=>2,TamagochiConflictCause.OldGrudge=>2,TamagochiConflictCause.BadMood=>1.6f,_=>1.2f};
    // What stays with one of the two. A quarrel hurts more than being grumbled at; a kind Pet forgives a part of it;
    // whoever ignored the whole thing takes nothing along.
    public static TamagochiConflictEffect Effect(TamagochiConflictCause cause,TamagochiConflictReply reply,PetState self,bool offended)
    {
        if(reply==TamagochiConflictReply.Ignore && !offended)return TamagochiConflictEffect.None;
        var t=Temper(self);
        float weight=reply switch{TamagochiConflictReply.Retort=>1.5f,TamagochiConflictReply.Ignore=>.8f,TamagochiConflictReply.TurnAway=>.7f,_=>.6f};
        if(!offended && reply!=TamagochiConflictReply.Retort)weight*=.8f;
        float hurt=Severity(cause)*weight*(.75f+.7f*t.Irritable-.3f*Math.Max(0,T(self.Personality?.Kindness)));
        bool frightened=reply==TamagochiConflictReply.Retreat && !offended;
        return new(-Math.Clamp((int)MathF.Round(hurt),reply==TamagochiConflictReply.Retort ? 1 : 0,6),-Math.Clamp(1+hurt,1,7),
            frightened ? 0 : Math.Clamp(.30f+.07f*hurt,.3f,.65f),frightened ? Math.Clamp(.35f+.4f*t.Timid,.35f,.75f) : 0);
    }
    public static string Phrase(TamagochiConflictCause cause)=>cause switch
    {
        TamagochiConflictCause.SameToy=>"over the same toy",TamagochiConflictCause.TakingItem=>"over a toy that was already taken",
        TamagochiConflictCause.Bump=>"after bumping into each other",TamagochiConflictCause.Pestering=>"after too much attention",
        TamagochiConflictCause.BadMood=>"on a bad day",_=>"because of an old grudge"
    };
}

// Which occasions were already judged, and who is still recovering. Runtime only; the last quarrel itself is
// read back from the saved memories, so a reload does not restart the same argument.
internal sealed class TamagochiConflictMemory
{
    private readonly Dictionary<string,double> pairs=new(StringComparer.Ordinal),actors=new(StringComparer.Ordinal),judged=new(StringComparer.Ordinal);
    private readonly Queue<(string Sender,string Receiver,double At)> refusals=new();
    internal double Now {get;private set;}
    internal void Clock(double now)
    {
        if(!double.IsFinite(now) || now<0)return;
        if(now<Now){pairs.Clear();actors.Clear();judged.Clear();refusals.Clear();}
        Now=now;
        foreach(var table in new[]{pairs,actors,judged})
            foreach(var key in table.Where(e=>e.Value<=now).Select(e=>e.Key).ToArray())table.Remove(key);
        while(refusals.Count>0 && refusals.Peek().At+TamagochiConflictPolicy.PesterWindow<=now)refusals.Dequeue();
    }
    internal static string Pair(string a,string b)=>TamagochiCasualSocialRuntime.PairKey(a,b);
    // One occasion is judged once: the same toy, the same closeness or the same contact is not asked again every frame.
    internal bool FirstTime(string occasion,double seconds)
    {
        bool first=!judged.ContainsKey(occasion);judged[occasion]=Now+seconds;
        while(judged.Count>512)judged.Remove(judged.MinBy(e=>e.Value).Key);
        return first;
    }
    // Like FirstTime, but asking again in between does not put the next look off.
    internal bool FirstTimeIn(string occasion,double seconds)=>!judged.ContainsKey(occasion) && FirstTime(occasion,seconds);
    internal void Rest(string a,string b,double pair,double actor)
    {
        pairs[Pair(a,b)]=Math.Max(pairs.GetValueOrDefault(Pair(a,b)),Now+pair);
        foreach(var id in new[]{a,b})actors[id]=Math.Max(actors.GetValueOrDefault(id),Now+actor);
        while(pairs.Count>128)pairs.Remove(pairs.MinBy(e=>e.Value).Key);
        while(actors.Count>64)actors.Remove(actors.MinBy(e=>e.Value).Key);
    }
    internal void Refused(string sender,string receiver)
    {refusals.Enqueue((sender,receiver,Now));while(refusals.Count>64)refusals.Dequeue();}
    internal int Refusals(string sender,string receiver)=>refusals.Count(r=>r.Sender==sender && r.Receiver==receiver);
    internal double Recovery(string a,PetState x,string b,PetState y)=>new[]{pairs.GetValueOrDefault(Pair(a,b))-Now,actors.GetValueOrDefault(a)-Now,
        actors.GetValueOrDefault(b)-Now,Remembered(x,b),Remembered(y,a),0}.Max();
    private static double Remembered(PetState p,string peer)=>p.History.Events.Where(e=>TamagochiMemory.IsQuarrel(e) && e.Participants.Contains(peer))
        .Select(e=>e.LastAt+(e.Source==TamagochiConflictPolicy.QuarrelSource ? TamagochiConflictPolicy.MutualRecovery : TamagochiConflictPolicy.SpatRecovery)-p.History.Seconds)
        .DefaultIfEmpty(0).Max();
}
