using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.8A: an unfinished conflict between two Pets. It is a part of their ordinary relationship and is saved with it;
// null means there is nothing to make up for (every save made before G.8A).
public sealed class TamagochiGrievance
{
    public TamagochiConflictCause Cause { get; set; }
    public bool Mutual { get; set; }
    public double At { get; set; }
    // How many conflicts have piled up, and what they took from each direction of the relationship.
    public int Times { get; set; }
    public int LostFirst { get; set; }
    public int LostSecond { get; set; }
    public int Attempts { get; set; }
    public double RetryAt { get; set; }
    internal int Lost(TamagochiRelationship link,string id)=>id==link.Second ? LostSecond : LostFirst;
    internal static TamagochiGrievance? Checked(TamagochiGrievance? g,double now)
    {
        if(g==null || !Enum.IsDefined(g.Cause) || !double.IsFinite(g.At) || !double.IsFinite(g.RetryAt) || g.At<0)return null;
        g.At=Math.Min(g.At,now);g.RetryAt=Math.Clamp(g.RetryAt,0,now+TamagochiReconciliationPolicy.LongestRetry);
        g.Times=Math.Clamp(g.Times,1,20);g.Attempts=Math.Clamp(g.Attempts,0,TamagochiReconciliationPolicy.MaxAttempts);
        g.LostFirst=Math.Clamp(g.LostFirst,0,TamagochiReconciliationPolicy.MostLost);g.LostSecond=Math.Clamp(g.LostSecond,0,TamagochiReconciliationPolicy.MostLost);
        return g;
    }
}

public enum TamagochiReconciliationReply { Accept, Flustered, Refuse, Ignore }
// The way over: how fast, and after which parts of the way the Pet stops because it does not quite dare.
public sealed record TamagochiApproachPlan(float Pace,IReadOnlyList<float> Stops);

// The whole meeting is drawn once, at the moment of consent; the executor of G.8 plays it like any other exchange.
// Offended is the Pet that came to make up, Offender the one that is asked.
public sealed record TamagochiReconciliationPlan(TamagochiConflictCause Cause,TamagochiReconciliationReply Answer,
    IReadOnlyList<TamagochiConflictBeat> Offended,IReadOnlyList<TamagochiConflictBeat> Offender,float SettleAt,bool Together)
    : TamagochiConflictPlan(Cause,TamagochiConflictReply.Ignore,Offended,Offender)
{
    public bool Accepted=>Answer is TamagochiReconciliationReply.Accept or TamagochiReconciliationReply.Flustered;
    public override bool Mutual=>Accepted;
    public override float ExchangeSeconds=>SettleAt;
}

// Pure rules: whether a Pet wants to make up, how the other answers, and how much it heals.
public static class TamagochiReconciliationPolicy
{
    public const float Range=9, Arrival=.74f, CallOut=1.15f, ApproachSeconds=90, StopSeconds=1.3f;
    public const double MutualCoolOff=200, SpatCoolOff=100, Retry=240, LongestRetry=1500, Unfinished=60, JudgeEvery=40, WaitSeconds=40,
        MutualFade=5400, SpatFade=2700, PeaceRest=300;
    public const int MaxAttempts=3, MostLost=30;
    public const string Source="reconciliation";

    private static float T(int? value)=>Math.Clamp((value ?? 0)/100f,-1,1);
    private static float Relation(PetState root,string id,string peer)=>(root.SocialLink(id,peer,false)?.ScoreFrom(id) ?? 0)/100f;
    // An old conflict nobody spoke about again simply fades.
    public static double Fade(TamagochiGrievance g)=>g.Mutual ? MutualFade : SpatFade;
    // How long this Pet keeps away before it can think of making up at all.
    public static double CoolOff(PetState self,float relation,TamagochiGrievance g)=>Math.Clamp(
        (g.Mutual ? MutualCoolOff : SpatCoolOff)*(.6+.8*TamagochiConflictPolicy.Severity(g.Cause)/3)*(.5+1.6*TamagochiConflictPolicy.Temper(self).Irritable)*
        (1-.5*Math.Max(relation,0)+.6*Math.Max(-relation,0))*(1+.3*(g.Times-1)),45,1500);
    // Wish to go over, for one look at the other; 0 while it is too early. Pure: probing draws nothing.
    public static float Desire(PetState root,string id,PetState self,string peer)
    {
        if(root.SocialLink(id,peer,false) is not {Met:true,Introduced:true,Grievance:{} g} || !TamagochiConflictPolicy.Ready(self) || g.Attempts>=MaxAttempts)return 0;
        float relation=Relation(root,id,peer);double age=root.GardenSeconds-g.At;
        if(age<CoolOff(self,relation,g) || root.GardenSeconds<g.RetryAt)return 0;
        var t=TamagochiConflictPolicy.Temper(self);var mood=self.Mood.Snapshot;
        float wish=.34f+.40f*relation+.22f*t.Calm-.42f*t.Irritable+.16f*T(self.Personality?.Kindness)-.10f*T(self.Personality?.Solitude)
            +.10f*(self.SocialNeed-50)/50+.15f*mood.Valence+.12f*(float)Math.Min(1,age/900)
            -(g.Mutual ? .05f : 0)-.03f*(TamagochiConflictPolicy.Severity(g.Cause)-1)-.05f*(g.Times-1)-.05f*g.Attempts;
        // Even the most resentful Pet softens a little in the end, only not while it is cross.
        return TamagochiConflictPolicy.InBadMood(self) ? Math.Clamp(wish*.3f,0,.65f) : Math.Clamp(wish,.05f*(float)Math.Min(1,age/2400),.65f);
    }
    public static TamagochiApproachPlan Approach(PetState self,Random random)
    {
        var t=TamagochiConflictPolicy.Temper(self);var stops=new List<float>();
        if(random.NextDouble()<.25+.9*t.Timid){stops.Add(.45f+.15f*random.NextSingle());if(random.NextDouble()<t.Timid)stops.Add(.82f);}
        return new(Math.Clamp(.95f-.45f*t.Timid+.10f*T(self.Personality?.Energetic),.5f,1),stops.AsReadOnly());
    }

    public static IReadOnlyDictionary<TamagochiReconciliationReply,float> ReplyWeights(PetState root,string id,PetState self,string peer)
    {
        var g=root.SocialLink(id,peer,false)?.Grievance;float relation=Relation(root,id,peer);
        if(!TamagochiConflictPolicy.Ready(self))return new Dictionary<TamagochiReconciliationReply,float>{[TamagochiReconciliationReply.Ignore]=1};
        var t=TamagochiConflictPolicy.Temper(self);var mood=self.Mood.Snapshot;
        float hurt=g==null ? 0 : .06f*(TamagochiConflictPolicy.Severity(g.Cause)-1)+.05f*(g.Times-1)+(g.Mutual ? .05f : 0);
        float healed=g==null ? 1 : (float)Math.Min(1,(root.GardenSeconds-g.At)/900);
        return new Dictionary<TamagochiReconciliationReply,float>
        {
            [TamagochiReconciliationReply.Accept]=Math.Max(.05f,.44f+.55f*relation+.40f*t.Calm+.25f*T(self.Personality?.Kindness)-.35f*t.Irritable+.20f*mood.Valence+.12f*healed-hurt),
            [TamagochiReconciliationReply.Flustered]=Math.Max(.03f,.03f+1.1f*t.Timid*(1-.6f*t.Irritable)*(1+.4f*relation)),
            [TamagochiReconciliationReply.Refuse]=Math.Max(.03f,.04f+.80f*t.Irritable*t.Irritable+.55f*Math.Max(-relation,0)+hurt-.15f*t.Calm-.14f*healed+(TamagochiConflictPolicy.InBadMood(self) ? .22f : 0)),
            [TamagochiReconciliationReply.Ignore]=Math.Max(.02f,.03f+.16f*T(self.Personality?.Solitude)+.06f*T(self.Personality?.Carefree)+(self.Energy<40 ? .12f : 0)+(self.SocialNeed<20 ? .12f : 0))
        };
    }
    public static TamagochiReconciliationReply Reply(PetState root,string id,PetState self,string peer,Random random)
    {
        var weights=ReplyWeights(root,id,self,peer);double draw=random.NextDouble()*weights.Values.Sum(v=>(double)v);
        foreach(var (kind,weight) in weights){draw-=weight;if(draw<0)return kind;}
        return TamagochiReconciliationReply.Ignore;
    }

    // Both tracks start when the Pet has arrived. Every gesture of the meeting comes from here.
    public static TamagochiReconciliationPlan Plan(TamagochiConflictCause cause,TamagochiReconciliationReply answer,PetState asking,PetState asked,Random random)
    {
        var a=new List<TamagochiConflictBeat>();var b=new List<TamagochiConflictBeat>();
        var shy=TamagochiConflictPolicy.Temper(asking);var other=TamagochiConflictPolicy.Temper(asked);
        if(random.NextDouble()<.20+.9*shy.Timid)a.Add(new(TamagochiConflictGesture.Hesitate,.9f+.8f*shy.Timid));
        a.Add(new(TamagochiConflictGesture.Offer,1.9f));
        float opening=a.Sum(x=>x.Seconds),settle;bool together=false;
        TamagochiConflictBeat Joy(PetState p)=>random.NextDouble()<.45+.45*T(p.Personality?.Energetic)-.25*TamagochiConflictPolicy.Temper(p).Timid
            ? new(TamagochiConflictGesture.Cheer,1.7f) : new(TamagochiConflictGesture.Relief,1.7f);
        switch(answer)
        {
            case TamagochiReconciliationReply.Accept:
            case TamagochiReconciliationReply.Flustered:
                b.Add(new(TamagochiConflictGesture.Notice,.5f));b.Add(new(TamagochiConflictGesture.Listen,opening-.5f));
                float lost=answer==TamagochiReconciliationReply.Flustered ? 1.7f : 0;
                if(lost>0)b.Add(new(TamagochiConflictGesture.Shy,lost));
                b.Add(new(TamagochiConflictGesture.Welcome,1.5f));a.Add(new(TamagochiConflictGesture.Hope,lost+1.5f));
                settle=opening+lost+1.5f;
                a.Add(Joy(asking));b.Add(lost>0 ? new(TamagochiConflictGesture.Relief,1.7f) : Joy(asked));
                together=random.NextDouble()<Math.Clamp(.40+.004*(asking.SocialNeed+asked.SocialNeed-100)-.20*(T(asking.Personality?.Solitude)+T(asked.Personality?.Solitude)),.1,.8);
                // Either they stay side by side, ready for something else to do, or one of them waves and goes its way.
                if(together){a.Add(new(TamagochiConflictGesture.Relief,.9f));b.Add(new(TamagochiConflictGesture.Relief,.9f));}
                else
                {
                    bool guest=random.NextDouble()<.65;var goes=guest ? a : b;var stays=guest ? b : a;
                    goes.Add(new(TamagochiConflictGesture.Wave,1.2f));goes.Add(new(TamagochiConflictGesture.Leave,TamagochiConflictPolicy.Leave));
                    stays.Add(new(TamagochiConflictGesture.Relief,.6f));stays.Add(new(TamagochiConflictGesture.Wave,1.2f));
                }
                break;
            case TamagochiReconciliationReply.Refuse:
                b.Add(new(TamagochiConflictGesture.Notice,.5f));b.Add(new(TamagochiConflictGesture.Listen,opening-.5f));
                b.Add(new(TamagochiConflictGesture.TurnedAway,1.3f+.5f*other.Irritable));b.Add(new(TamagochiConflictGesture.Leave,TamagochiConflictPolicy.Leave));
                a.Add(new(TamagochiConflictGesture.Hope,.7f));a.Add(new(TamagochiConflictGesture.Downcast,1.8f));settle=opening+1.1f;
                break;
            default: // the other one goes on with what it was doing
                a.Add(new(TamagochiConflictGesture.Hope,1.5f));a.Add(new(TamagochiConflictGesture.Downcast,1.4f));settle=opening+1.5f;
                break;
        }
        return new(cause,answer,a.AsReadOnly(),b.AsReadOnly(),settle,together);
    }

    // How much of what the conflict took comes back: a small matter heals fully, a serious or repeated one in part.
    // Never more than was lost, so quarrelling and making up can not raise a friendship.
    public static float Healing(PetState self,TamagochiGrievance g,TamagochiReconciliationReply answer)=>Math.Clamp(
        (g.Cause switch{TamagochiConflictCause.Bump=>1f,TamagochiConflictCause.BadMood=>.95f,TamagochiConflictCause.SameToy=>.85f,TamagochiConflictCause.Pestering=>.80f,TamagochiConflictCause.TakingItem=>.75f,_=>.65f}
            +.18f*T(self.Personality?.Kindness)-.25f*Math.Max(0,TamagochiConflictPolicy.Temper(self).Irritable-.35f)-(g.Mutual ? .08f : 0))
        *(answer==TamagochiReconciliationReply.Flustered ? .85f : 1)/(1+.2f*(g.Times-1)),.25f,1);
    public static int Restored(int lost,float healing)=>lost<=0 ? 0 : Math.Clamp((int)MathF.Round(lost*healing),1,lost);
    public static float Joy(int lost)=>Math.Clamp(.8f*(1+lost),1,5);
    public static double RetryAfter(PetState asked,int attempts)=>Math.Min(LongestRetry,Retry*(.7+.9*TamagochiConflictPolicy.Temper(asked).Irritable)*(1+.6*attempts));

    // A save of G.8 knows its quarrels only as memories: a recent one is taken up as an unfinished conflict of the
    // smallest size, because how much it took was not written down.
    public static TamagochiGrievance? FromMemories(PetState root,TamagochiRelationship link,PetState first,PetState second)
    {
        TamagochiGrievance? best=null;
        foreach(var (self,peer,isFirst) in new[]{(first,link.Second,true),(second,link.First,false)})
        foreach(var e in self.History.Events.Where(e=>TamagochiMemory.IsQuarrel(e) && e.Eased<=0 && e.Participants.Contains(peer)))
        {
            bool mutual=e.Source==TamagochiConflictPolicy.QuarrelSource;double age=self.History.Seconds-e.LastAt;
            if(age<0 || age>=(mutual ? MutualFade : SpatFade))continue;
            best ??=new(){Cause=TamagochiConflictCause.BadMood,At=Math.Max(0,root.GardenSeconds-age),Times=1};
            best.Mutual|=mutual;best.At=Math.Max(best.At,Math.Max(0,root.GardenSeconds-age));
            if(isFirst)best.LostFirst=1;else best.LostSecond=1;
        }
        return best;
    }
}
