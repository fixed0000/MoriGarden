using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mori;

// U.7: the one social contract for the garden, expeditions and the stadium. Executors (introductions,
// greetings, walks, rests, ball, music, discovery study, reconciliation, courtship) only report a fact:
// "this shared event happened between these Tamagochi". Who may be a partner, how the partner is scored and
// what an event writes into memory and relationships is decided here, identically for Mori, a garden
// resident and an expedition companion.
public enum TamagochiSocialActivity { Introduction, Greeting, CompanionWalk, SharedRest, RestBreak, Ball, Music, SharedStudy, Help, Reconciliation, Courtship, Invitation, Tag, Quarrel, Together, Care }

// What the context knows about one candidate. The context measures (distance, line of sight via
// TamagochiPerception, navigation reachability, safe ground, executor gates); TamagochiSocial decides.
public sealed record SocialCandidateFacts(string Id,float Distance,bool Free=true,bool Visible=true,bool Reachable=true,
    bool Safe=true,string? Blocked=null);

// Context parameters only: the eligibility rules are the same everywhere, a context only sets their values.
public sealed record SocialContextRules(string Context,float Radius=float.PositiveInfinity,bool RequireMet=false,bool RequireNonNegative=false)
{
    // Garden executors keep their own physical gates (stage, timing, leases, line of sight) and pass
    // them in as Blocked; acquaintance is part of each activity (introductions are for strangers).
    public static readonly SocialContextRules Garden=new("garden");
    // Expedition: within 9 m, acquainted, neither direction negative (the published U.2 values).
    public static readonly SocialContextRules Expedition=new("expedition",9,true,true);
}

public sealed record SocialEligibility(string Id,bool Eligible,string Reason,float Distance);

// One line of the social journal shown in the editor (read-only, not saved).
public sealed record TamagochiSocialEntry(double Clock,string Kind,string Activity,string Partner,string Source,string Area,string Detail,bool Counted);

public static class TamagochiSocial
{
    public const int LedgerCapacity=512, JournalCapacity=16;

    // ---- Partner choice: eligibility first (a filter with reasons), then the shared scorer. ----
    public static SocialEligibility Eligibility(PetState root,string seekerId,SocialCandidateFacts c,SocialContextRules rules)
    {
        string reason="";
        if(c.Id==seekerId || !DiscoveryMemory.ValidId(c.Id))reason="Self or invalid";
        else if(c.Blocked is {Length:>0} blocked)reason=blocked;
        else if(!c.Free)reason="Busy or already paired";
        else if(!float.IsFinite(c.Distance) || c.Distance<0 || c.Distance>=rules.Radius)reason="Out of range";
        else if(!c.Visible)reason="Not visible";
        else if(!c.Reachable)reason="Not reachable";
        else if(!c.Safe)reason="Unsafe ground";
        else
        {
            var link=root.SocialLink(seekerId,c.Id,create:false);
            if(rules.RequireMet && link?.Met!=true)reason="Not acquainted";
            else if(rules.RequireNonNegative && link!=null && (link.ScoreFrom(seekerId)<0 || link.ScoreFrom(c.Id)<0))reason="Negative relationship";
        }
        return new(c.Id,reason.Length==0,reason.Length==0 ? "Eligible" : reason,c.Distance);
    }

    public static IReadOnlyList<SocialEligibility> Eligible(PetState root,string seekerId,IEnumerable<SocialCandidateFacts> candidates,SocialContextRules rules)
        =>candidates.Select(c=>Eligibility(root,seekerId,c,rules)).ToArray();

    // The single partner choice of every mode: filter, then TamagochiSocialPartnerScorer through the
    // per-Tamagochi seeded SocialPartnerSelection. Ineligible candidates never reach the scorer.
    public static string? ChoosePartner(PetState root,string seekerId,PetState seeker,IEnumerable<SocialCandidateFacts> candidates,
        SocialContextRules rules,string interaction,bool repeatable=true)
    {
        var facts=candidates.ToArray();
        var eligibility=facts.Select(c=>Eligibility(root,seekerId,c,rules)).ToArray();
        seeker.SocialSelection.Filtered(rules.Context,eligibility);
        var eligible=facts.Where((c,i)=>eligibility[i].Eligible).Select(c=>new SocialPartnerCandidate(c.Id,c.Distance));
        return seeker.SocialSelection.Select(root,seekerId,seeker,eligible,interaction,repeatable);
    }

    // ---- Semantic relationship and memory events. ----
    // eventId identifies one legal event (a session, a completion). The same callback repeated with the
    // same eventId is ignored; distinct events of one action carry distinct ids and all count.
    private static bool Claim(PetState root,TamagochiSocialActivity activity,string? eventId,IEnumerable<string> participants)
    {
        if(string.IsNullOrWhiteSpace(eventId))return true;
        string key=activity+"|"+eventId+"|"+string.Join(",",participants.OrderBy(p=>p,StringComparer.Ordinal));
        var ledger=root.SocialLedger;
        if(ledger.Contains(key)){root.SocialDuplicates++;return false;}
        ledger.Add(key);root.SocialLedgerOrder.Enqueue(key);
        while(root.SocialLedgerOrder.Count>LedgerCapacity)ledger.Remove(root.SocialLedgerOrder.Dequeue());
        return true;
    }

    private static void Journal(PetState state,TamagochiSocialActivity activity,string kind,string partner,string source,string area,string detail,bool counted)
        =>state.SocialSelection.Note(new(state.History.Seconds,kind,activity.ToString(),partner,source,area,detail,counted));

    // Two strangers became acquainted (garden introduction). Values unchanged from U.2.
    public static bool Introduce(PetState root,string a,PetState sa,string b,PetState sb,string? eventId,string area="garden")
    {
        var link=root.SocialLink(a,b,create:true)!;
        if(link.Introduced || !Claim(root,TamagochiSocialActivity.Introduction,eventId,new[]{a,b}))return false;
        link.Met=link.Introduced=true;
        link.Score=Math.Clamp(link.Score+4+(sa.Sociability+sb.Sociability)/38,-100,100);
        TamagochiExperience.Together(root,a,sa,b,sb,TamagochiMemoryKind.Introduction,"introduction",area,false);
        sa.SocialSelection.LastCompletedPartner=b;sb.SocialSelection.LastCompletedPartner=a;
        Journal(sa,TamagochiSocialActivity.Introduction,"Met",b,"introduction",area,"Introduced",true);
        Journal(sb,TamagochiSocialActivity.Introduction,"Met",a,"introduction",area,"Introduced",true);
        return true;
    }

    // A shared action reached its natural end together. What it leaves behind depends only on the
    // activity, never on the mode or the role of the participants.
    public static bool SpentTimeTogether(PetState root,TamagochiSocialActivity activity,IReadOnlyList<(string Id,PetState State)> participants,
        string source,string area,string? eventId,string? completionId=null)
    {
        if(participants.Count<2 || participants.Select(p=>p.Id).Distinct().Count()!=participants.Count ||
            participants.Any(p=>!DiscoveryMemory.ValidId(p.Id)))return false;
        if(!Claim(root,activity,eventId,participants.Select(p=>p.Id)))return false;
        switch(activity)
        {
            case TamagochiSocialActivity.Care:
                var adult=participants[0].Id;
                var child=participants[1].Id;
                var care=root.SocialLink(adult,child,create:true)!;
                care.Met=true;
                care.SetScoreFrom(adult,Math.Min(100,care.ScoreFrom(adult)+1));
                care.SetScoreFrom(child,Math.Min(100,care.ScoreFrom(child)+2));
                break;
            case TamagochiSocialActivity.Tag:
                var first=participants[0].Id;
                var second=participants[1].Id;
                if(root.SocialLink(first,second,false) is {} pair)
                {
                    pair.SetScoreFrom(first,Math.Min(100,pair.ScoreFrom(first)+1));
                    pair.SetScoreFrom(second,Math.Min(100,pair.ScoreFrom(second)+1));
                }
                break;
            // Everybody in the circle becomes a little fonder of everybody else.
            case TamagochiSocialActivity.Together:
                for(int i=0;i<participants.Count;i++)for(int j=i+1;j<participants.Count;j++)if(root.SocialLink(participants[i].Id,participants[j].Id,false) is {Met:true} between)
                    foreach(var id in new[]{participants[i].Id,participants[j].Id})between.SetScoreFrom(id,Math.Min(100,between.ScoreFrom(id)+1));
                break;
            case TamagochiSocialActivity.SharedRest:
                TamagochiExperience.Together(root,participants[0].Id,participants[0].State,participants[1].Id,participants[1].State,TamagochiMemoryKind.SharedRest,source,area);
                break;
            case TamagochiSocialActivity.Ball:
            case TamagochiSocialActivity.Music:
                TamagochiSocialPartnerScorer.CompleteShared(activity==TamagochiSocialActivity.Ball ? "shared-ball" : "music-ensemble",participants,completionId ?? eventId ?? source);
                break;
        }
        // Greeting, walk and the garden rest break (a short awake rest side by side, U.4: "joint rest changes
        // no memory, relationship, personality, preference or habit"): the needs relief stays with the
        // executor's physiology; socially only the recency of the partner changes.
        foreach(var member in participants)
        {
            var peer=participants.First(p=>p.Id!=member.Id).Id;
            if(activity is not (TamagochiSocialActivity.Ball or TamagochiSocialActivity.Music))member.State.SocialSelection.LastCompletedPartner=peer;
            Journal(member.State,activity,"Together",peer,source,area,"Completed",true);
        }
        return true;
    }

    // One Tamagochi guided another to a discovery: HelpReceived/HelpGiven (+ Kindness growth for the helper).
    public static bool Helped(PetState root,string helper,PetState helperState,string helped,PetState helpedState,string source,string area,string? eventId)
    {
        if(!Claim(root,TamagochiSocialActivity.Help,eventId,new[]{helper,helped}))return false;
        helpedState.History.Record(TamagochiMemoryKind.HelpReceived,source,area,$"{helperState.Name} showed the way to a discovery.",.7f,.65f,new[]{helper});
        if(helperState.History.Record(TamagochiMemoryKind.HelpGiven,source,area,$"Helped {helpedState.Name} explore a discovery.",.7f,.65f,new[]{helped}))
            helperState.History.Grow(helperState,source,"Kindness",.18f);
        Journal(helperState,TamagochiSocialActivity.Help,"Helped",helped,source,area,"Guided",true);
        Journal(helpedState,TamagochiSocialActivity.Help,"Helped",helper,source,area,"Was guided",true);
        return true;
    }

    // Two acquainted Tamagochi studied the same discovery: shared memory and the study-specific relationship credit.
    public static bool SharedStudy(PetState root,string a,PetState sa,int creditA,string b,PetState sb,int creditB,string source,string area,string? eventId)
    {
        var link=root.SocialLink(a,b,create:false);
        if(link==null || !Claim(root,TamagochiSocialActivity.SharedStudy,eventId,new[]{a,b}))return false;
        TamagochiExperience.Together(root,a,sa,b,sb,TamagochiMemoryKind.SharedStudy,source,area,false);
        link.SetScoreFrom(a,link.ScoreFrom(a)+creditA);
        link.SetScoreFrom(b,link.ScoreFrom(b)+creditB);
        Journal(sa,TamagochiSocialActivity.SharedStudy,"Together",b,source,area,"Studied together",true);
        Journal(sb,TamagochiSocialActivity.SharedStudy,"Together",a,source,area,"Studied together",true);
        return true;
    }

    // A friendly exchange softened a negative direction by one point (U.4 social reactions).
    public static bool Reconciled(PetState root,string a,string b,string? eventId)
    {
        var link=root.SocialLink(a,b,create:false);
        if(link==null || !Claim(root,TamagochiSocialActivity.Reconciliation,eventId,new[]{a,b}))return false;
        int x=link.ScoreFrom(a),y=link.ScoreFrom(b);
        if(x<0)link.SetScoreFrom(a,x+1);
        if(y<0)link.SetScoreFrom(b,y+1);
        return true;
    }

    // G.8: a conflict ran its course. Each side keeps its own mood, memory and one-directional relationship change;
    // the size comes from the cause, the reply and that Pet's character (TamagochiConflictPolicy.Effect).
    public static (int Offended,int Offender)? Quarrelled(PetState root,string a,PetState offended,string b,PetState offender,
        TamagochiConflictCause cause,TamagochiConflictReply reply,string area,string? eventId)
    {
        var link=root.SocialLink(a,b,create:false);
        if(link==null || !Claim(root,TamagochiSocialActivity.Quarrel,eventId,new[]{a,b}))return null;
        bool mutual=reply==TamagochiConflictReply.Retort;
        string source=mutual ? TamagochiConflictPolicy.QuarrelSource : TamagochiConflictPolicy.SpatSource,why=TamagochiConflictPolicy.Phrase(cause);
        int Apply(string id,PetState self,string peer,PetState other,bool wasOffended)
        {
            var effect=TamagochiConflictPolicy.Effect(cause,reply,self,wasOffended);
            if(effect==TamagochiConflictEffect.None)return 0;
            int before=link.ScoreFrom(id),after=before<=TamagochiConflictPolicy.RelationshipFloor ? before :
                Math.Max(TamagochiConflictPolicy.RelationshipFloor,before+effect.Relationship);
            if(after!=before)link.SetScoreFrom(id,after);
            self.Joy=Math.Max(0,self.Joy+effect.Joy);
            // Short on purpose: the face follows the feeling and is an ordinary one again soon after.
            if(effect.Fear>0)self.Mood.React(TamagochiEmotion.Afraid,effect.Fear,5,source+"-"+peer,72);
            else self.Mood.React(TamagochiEmotion.Frustrated,effect.Frustration,mutual ? 12 : 8,source+"-"+peer,72);
            string text=mutual ? $"Quarrelled with {other.Name} {why}." : wasOffended ? $"Was cross with {other.Name} {why}." :
                reply==TamagochiConflictReply.Retreat ? $"{other.Name} was cross and a little frightening {why}." : $"{other.Name} was cross {why}.";
            self.History.Record(TamagochiMemoryKind.Unpleasant,source,area,text,
                -Math.Clamp(.25f+.05f*-effect.Joy+(effect.Fear>0 ? .1f : 0),.25f,.6f),mutual ? .55f : .4f,new[]{peer});
            Journal(self,TamagochiSocialActivity.Quarrel,mutual ? "Quarrelled" : wasOffended ? "Was cross" : "Was scolded",peer,cause.ToString(),area,
                $"{reply}, relationship {after-before:+0;-0;0}",true);
            return after-before;
        }
        var change=(Apply(a,offended,b,offender,true),Apply(b,offender,a,offended,false));
        // G.8A: it stays between them until they make up or it fades. A new conflict adds to an old one.
        var g=link.Grievance ??=new();
        g.Cause=cause;g.Mutual|=mutual;g.At=root.GardenSeconds;g.Times=Math.Min(20,g.Times+1);g.Attempts=0;g.RetryAt=0;
        int lostFirst=a==link.First ? -change.Item1 : -change.Item2,lostSecond=a==link.First ? -change.Item2 : -change.Item1;
        g.LostFirst=Math.Min(TamagochiReconciliationPolicy.MostLost,g.LostFirst+Math.Max(0,lostFirst));
        g.LostSecond=Math.Min(TamagochiReconciliationPolicy.MostLost,g.LostSecond+Math.Max(0,lostSecond));
        return change;
    }

    // G.8A: they made up. Gives back at most what this conflict took, eases the memory of it without removing it,
    // and closes the unfinished conflict, so one conflict can be made up only once.
    public static (int Asking,int Asked)? MadeUp(PetState root,string a,PetState asking,string b,PetState asked,
        TamagochiReconciliationReply answer,string area,string? eventId)
    {
        var link=root.SocialLink(a,b,create:false);
        if(link?.Grievance is not {} g || answer is TamagochiReconciliationReply.Refuse or TamagochiReconciliationReply.Ignore ||
            !Claim(root,TamagochiSocialActivity.Reconciliation,eventId,new[]{a,b}))return null;
        int Apply(string id,PetState self,string peer,PetState other,bool asks)
        {
            int lost=g.Lost(link,id);float healing=TamagochiReconciliationPolicy.Healing(self,g,answer);
            int before=link.ScoreFrom(id),after=Math.Min(100,before+TamagochiReconciliationPolicy.Restored(lost,healing));
            if(after!=before)link.SetScoreFrom(id,after);
            self.Joy=Math.Min(100,self.Joy+TamagochiReconciliationPolicy.Joy(lost));
            self.Mood.React(TamagochiEmotion.Happy,g.Mutual ? .5f : .38f,8,TamagochiReconciliationPolicy.Source+"-"+peer,45);
            float hurt=self.History.EaseQuarrels(peer,.55f+.4f*healing);
            // The good memory is never stronger than the bad one it answers.
            self.History.Record(TamagochiMemoryKind.Pleasant,TamagochiReconciliationPolicy.Source,area,
                asks ? $"Went over and made up with {other.Name}." : $"{other.Name} came to make up.",Math.Clamp(hurt*.9f/.45f,.1f,.6f),.45f,new[]{peer});
            self.SocialSelection.LastCompletedPartner=peer;
            Journal(self,TamagochiSocialActivity.Reconciliation,"Made up",peer,g.Cause.ToString(),area,$"{answer}, relationship {after-before:+0;-0;0} of {lost} lost",true);
            return after-before;
        }
        var change=(Apply(a,asking,b,asked,true),Apply(b,asked,a,asking,false));
        link.Grievance=null;
        return change;
    }
    // The other one was not ready: nothing is lost, but the next attempt has to wait.
    public static void PeaceDeclined(PetState root,string a,PetState asking,string b,PetState asked,TamagochiReconciliationReply answer)
    {
        if(root.SocialLink(a,b,create:false)?.Grievance is not {} g)return;
        double wait=TamagochiReconciliationPolicy.RetryAfter(asked,g.Attempts);
        g.Attempts=Math.Min(TamagochiReconciliationPolicy.MaxAttempts,g.Attempts+1);g.RetryAt=root.GardenSeconds+wait;
        asking.Mood.React(TamagochiEmotion.Sad,answer==TamagochiReconciliationReply.Refuse ? .4f : .28f,6,"reconciliation-declined-"+b,45);
        Refused(asking,a,asked,b,TamagochiSocialActivity.Reconciliation,answer==TamagochiReconciliationReply.Refuse ? "Turned away" : "Paid no attention");
    }

    // Courtship: a player-arranged pairing. Same values as before (Partner, score at least 55).
    public static bool BecamePartners(PetState root,string a,string b,string? eventId,PetState? sa=null,PetState? sb=null)
    {
        if(!Claim(root,TamagochiSocialActivity.Courtship,eventId,new[]{a,b}))return false;
        var link=root.SocialLink(a,b,create:true)!;
        link.Partner=true;
        link.Score=Math.Max(link.Score,55);
        if(sa!=null)Journal(sa,TamagochiSocialActivity.Courtship,"Partners",b,"courtship","garden","Paired",true);
        if(sb!=null)Journal(sb,TamagochiSocialActivity.Courtship,"Partners",a,"courtship","garden","Paired",true);
        return true;
    }

    // A partner declined an invitation: diagnostics only, the values of the refusal stay with the
    // existing social-reaction policy. Both sides see the same entry.
    public static void Refused(PetState seeker,string seekerId,PetState? partner,string partnerId,TamagochiSocialActivity activity,string reason)
    {
        seeker.SocialSelection.LastRefusal=$"{partnerId}: {reason}";
        Journal(seeker,activity,"Refused",partnerId,"invitation","",reason,false);
        if(partner!=null)Journal(partner,activity,"Refused",seekerId,"invitation","",reason,false);
    }

    // A shared action ended before its natural end (refusal mid-way, pickup, sleep, leaving the zone,
    // end of the trip). No memory or relationship value for anyone; every participant sees the same reason.
    public static void Interrupted(IReadOnlyList<(string Id,PetState State)> participants,TamagochiSocialActivity activity,string outcome,string reason)
    {
        foreach(var member in participants)
            Journal(member.State,activity,"Interrupted",string.Join(",",participants.Where(p=>p.Id!=member.Id).Select(p=>p.Id)),"","",outcome+": "+reason,false);
    }

    // Who ended a shared action early and why: the first participant that did not reach the natural end.
    internal static (string Outcome,string Reason) EarlyEnd(TamagochiSharedAction session)
    {
        var cut=session.Members.FirstOrDefault(m=>m.Outcome is not (TamagochiActionOutcome.Success or TamagochiActionOutcome.PeriodElapsed));
        return ((cut?.Outcome ?? session.Outcome ?? TamagochiActionOutcome.Cancelled).ToString(),cut?.Reason is {Length:>0} reason ? reason : session.EndReason);
    }

    // Maps a TamagochiSharedAction type to the activity it represents.
    public static TamagochiSocialActivity? ActivityOf(string sessionType)=>sessionType switch
    {
        "Introduction"=>TamagochiSocialActivity.Introduction,
        "CasualGreeting"=>TamagochiSocialActivity.Greeting,
        "CompanionWalk" or "ExpeditionSocial"=>TamagochiSocialActivity.CompanionWalk,
        "SharedRest"=>TamagochiSocialActivity.RestBreak,
        "ExpeditionSharedRest"=>TamagochiSocialActivity.SharedRest,
        "Tag"=>TamagochiSocialActivity.Tag,
        "Care"=>TamagochiSocialActivity.Care,
        "Together"=>TamagochiSocialActivity.Together,
        "Quarrel"=>TamagochiSocialActivity.Quarrel,
        "MakingUp"=>TamagochiSocialActivity.Reconciliation,
        "BallPlay"=>TamagochiSocialActivity.Ball,
        "MusicEnsemble"=>TamagochiSocialActivity.Music,
        "ExpeditionSharedStudy"=>TamagochiSocialActivity.SharedStudy,
        _=>null
    };

    public static string Clock(double seconds)=>seconds.ToString("0.0",CultureInfo.InvariantCulture);
}

public sealed partial class PetState
{
    // Anti-double-count ledger of social events (bounded, not saved: an event id never survives a session).
    [JsonIgnore] internal HashSet<string> SocialLedger { get; }=new();
    [JsonIgnore] internal Queue<string> SocialLedgerOrder { get; }=new();
    [JsonIgnore] public int SocialDuplicates { get; internal set; }
}
