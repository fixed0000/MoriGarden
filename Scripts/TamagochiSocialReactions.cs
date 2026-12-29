using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

internal enum SocialResponse { Accept, Friendly, Refusal }
internal sealed record SocialReception(SocialResponse Response,float Probability,int Relationship,float MemoryBias,string Reason);
internal sealed class SocialContactPermission(bool reconciliation,int generation,string sender,string receiver)
{
    internal readonly string Sender=sender,Receiver=receiver;
    internal readonly bool Reconciliation=reconciliation;
    internal readonly int Generation=generation;
    internal bool Consumed;
}

// Runtime consent and bounded retry policy. SocialLinks remains the sole relationship model.
internal sealed class TamagochiSocialReactions
{
    internal const int ReconciliationFloor=-35;
    private readonly Dictionary<string,double> pairs=new(StringComparer.Ordinal),recipients=new(StringComparer.Ordinal);
    private int generation, reconciliations;
    internal double Now {get;private set;}
    internal bool RecipientResponded {get;private set;}
    internal bool CanReceive(string id)=>!recipients.ContainsKey(id);
    internal SocialReception? LastReception {get;private set;}
    internal void Clock(double now)
    {
        if(!double.IsFinite(now) || now<0 || now==Now)return;
        if(now<Now){pairs.Clear();recipients.Clear();generation++;}Now=now;
        foreach(var key in pairs.Where(x=>x.Value<=Now).Select(x=>x.Key).ToArray())pairs.Remove(key);
        foreach(var key in recipients.Where(x=>x.Value<=Now).Select(x=>x.Key).ToArray())recipients.Remove(key);
    }
    internal static bool KnownPair(PetState root,string a,string b)=>a!=b && root.SocialLink(a,b,false) is {Met:true,Introduced:true};
    internal static bool ReconciliationPair(PetState root,string a,string b)
    {
        var link=root.SocialLink(a,b,false);
        return KnownPair(root,a,b) && link!.ScoreFrom(a)>=ReconciliationFloor && link.ScoreFrom(b)>=ReconciliationFloor &&
            (link.ScoreFrom(a)<0 || link.ScoreFrom(b)<0);
    }
    internal bool CanInvite(PetState root,string a,string b)
    {
        var link=root.SocialLink(a,b,false);
        return KnownPair(root,a,b) && link!.ScoreFrom(a)>=ReconciliationFloor && link.ScoreFrom(b)>=ReconciliationFloor &&
            !pairs.ContainsKey(TamagochiCasualSocialRuntime.PairKey(a,b)) && !recipients.ContainsKey(b);
    }
    // Pure receiver-side willingness. Probing availability never draws randomness or changes relationships.
    internal static SocialReception Evaluate(PetState root,string sender,string receiver,PetState state,bool free,bool playInvitation=false)
    {
        var score=TamagochiSocialPartnerScorer.Evaluate(root,receiver,state,sender);
        SocialReception No(string reason)=>new(SocialResponse.Refusal,0,score.Relationship,score.PartnerBias,reason);
        if(!free || !state.CanAct || state.Mood.Sleeping)return No("Protected or unavailable");
        if(!KnownPair(root,sender,receiver))return No("Not acquainted");
        var link=root.SocialLink(sender,receiver,false)!;
        if(link.ScoreFrom(sender)<ReconciliationFloor || score.Relationship<ReconciliationFloor)return No("Strong negative relationship");
        if(state.Energy<50 || TamagochiCompanionWalkPolicy.Critical(state))return No("Needs food or rest");
        if(!playInvitation && (state.SocialNeed<20 || (state.Personality?.Solitude ?? 0)>=60 && state.SocialNeed<55) || playInvitation && state.Fun>=92)return No("Prefers time alone");
        var mood=state.Mood.Snapshot;
        if(mood.DominantEmotion is TamagochiEmotion.Afraid or TamagochiEmotion.Frustrated && mood.EmotionIntensity>=.5f)return No("Not in a social mood");
        float probability=Math.Clamp(.60f+.0018f*state.SocialNeed+.10f*(state.Energy-50)/50+
            .10f*mood.Valence-.16f*(state.Personality?.Solitude ?? 0)/100+.08f*(state.Personality?.Kindness ?? 0)/100+
            .0025f*score.Relationship+.30f*score.PartnerBias,.12f,.96f);
        bool friendly=score.Relationship>=30 || score.Relationship>=0 && score.PartnerBias>=.12f;
        return new(friendly ? SocialResponse.Friendly : SocialResponse.Accept,probability,score.Relationship,score.PartnerBias,friendly ? "Recognized a welcome companion" : "Willing to join");
    }
    internal SocialContactPermission? Invite(PetState root,string sender,PetState from,string receiver,PetState to,bool freeSender,bool freeReceiver,Random senderRandom,Random receiverRandom,float acceptanceMultiplier=1,bool playInvitation=false)
    {
        Clock(root.GardenSeconds);RecipientResponded=false;
        if(!CanInvite(root,sender,receiver)){LastReception=new(SocialResponse.Refusal,0,0,0,"Invitation cooldown or unsuitable pair");return null;}
        bool reconcile=ReconciliationPair(root,sender,receiver);
        pairs[TamagochiCasualSocialRuntime.PairKey(sender,receiver)]=Now+(reconcile ? 300 : 30);Trim();
        var initiator=Evaluate(root,receiver,sender,from,freeSender,playInvitation);
        if(initiator.Response==SocialResponse.Refusal){LastReception=initiator;return null;}
        if(reconcile && senderRandom.NextDouble()>=.15*initiator.Probability)
        {LastReception=new(SocialResponse.Refusal,0,0,0,"Cautious initiator chose not to ask");return null;}
        recipients[receiver]=Now+12;Trim();RecipientResponded=true;
        var answer=Evaluate(root,sender,receiver,to,freeReceiver,playInvitation);
        answer=answer with{Probability=answer.Probability*Math.Clamp(acceptanceMultiplier,.5f,1)};
        // U.7: a refusal by the invited Tamagochi is the same journal entry for both sides (values unchanged).
        if(answer.Response==SocialResponse.Refusal){LastReception=answer;TamagochiSocial.Refused(from,sender,to,receiver,TamagochiSocialActivity.Invitation,answer.Reason);return null;}
        if(receiverRandom.NextDouble()>=answer.Probability)
        {LastReception=answer with{Response=SocialResponse.Refusal,Reason="Recipient declined this invitation"};TamagochiSocial.Refused(from,sender,to,receiver,TamagochiSocialActivity.Invitation,LastReception.Reason);return null;}
        LastReception=answer;return new(reconcile,generation,sender,receiver);
    }
    internal bool Complete(SocialContactPermission permission,PetState root,string a,string b)
    {
        if(permission.Consumed || permission.Generation!=generation || !(permission.Sender==a && permission.Receiver==b || permission.Sender==b && permission.Receiver==a))return false;
        permission.Consumed=true;
        if(!permission.Reconciliation || !ReconciliationPair(root,a,b))return false;
        // Read each direction before writing either. A positive direction is not rewarded twice.
        // The permission object is the event: one consumed permission, one reconciliation.
        return TamagochiSocial.Reconciled(root,a,b,"reconcile-"+permission.Generation+"-"+(++reconciliations));
    }
    // G.8A: the same consent for making up. The receiver answers once, by its own character, mood and grudge; the
    // cool-down that G.8 sets for ordinary invitations does not stand in the way of an apology.
    internal SocialContactPermission? AskForPeace(PetState root,string sender,PetState from,string receiver,PetState to,Random random,out TamagochiReconciliationReply reply,TamagochiReconciliationReply? decided=null)
    {
        Clock(root.GardenSeconds);
        var weights=TamagochiReconciliationPolicy.ReplyWeights(root,receiver,to,sender);reply=decided ?? TamagochiReconciliationPolicy.Reply(root,receiver,to,sender,random);
        bool accepted=reply is TamagochiReconciliationReply.Accept or TamagochiReconciliationReply.Flustered;var score=TamagochiSocialPartnerScorer.Evaluate(root,receiver,to,sender);
        RecipientResponded=true;
        LastReception=new(accepted ? SocialResponse.Friendly : SocialResponse.Refusal,weights.GetValueOrDefault(reply)/weights.Values.Sum(),score.Relationship,score.PartnerBias,"Making up: "+reply);
        if(accepted)return new(true,generation,sender,receiver);
        recipients[receiver]=Now+12;Trim();return null;
    }
    internal bool MadePeace(SocialContactPermission permission)
    {
        if(permission.Consumed || permission.Generation!=generation)return false;
        permission.Consumed=true;pairs.Remove(TamagochiCasualSocialRuntime.PairKey(permission.Sender,permission.Receiver));return true;
    }
    internal static float AvoidanceProbability(PetState root,string id,PetState state,string peer)
    {
        var score=TamagochiSocialPartnerScorer.Evaluate(root,id,state,peer);
        // G.8: after a quarrel even friends keep apart for a while; G.8A: a touchy Pet does so longer, an easy-going one less.
        float quarrel=-state.History.QuarrelBias(peer)*(.7f+.85f*TamagochiConflictPolicy.Temper(state).Irritable);
        if(!KnownPair(root,id,peer) || quarrel<.04f && (score.Relationship>=0 || score.Relationship> -10 && score.PartnerBias>=-.1f))return 0;
        return Math.Clamp(.22f-.003f*score.Relationship+.12f*(state.Personality?.Solitude ?? 0)/100-
            .08f*(state.Personality?.Kindness ?? 0)/100-.15f*score.PartnerBias+1.5f*quarrel,.12f,.70f);
    }
    // G.8: two Pets that have just quarrelled do not invite each other until they have cooled down.
    internal void KeepApart(double now,string a,string b,double seconds)
    {
        Clock(now);string key=TamagochiCasualSocialRuntime.PairKey(a,b);
        pairs[key]=Math.Max(pairs.GetValueOrDefault(key),Now+seconds);Trim();
    }
    private void Trim()
    {
        while(pairs.Count>128)pairs.Remove(pairs.MinBy(x=>x.Value).Key);
        while(recipients.Count>64)recipients.Remove(recipients.MinBy(x=>x.Value).Key);
    }
}
