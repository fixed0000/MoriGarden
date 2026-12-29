using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public enum DiscoveryChoice { Ignore, Observe, Approach }
public readonly record struct DiscoveryPlan(DiscoveryChoice Choice,TamagochiDeliberationProfile Thought,bool SharePlayer,bool InvitePeer)
{
    public float ThoughtSeconds => Thought.Seconds;
    public TamagochiDecisionSnapshot? Decision { get; init; }
    internal DiscoveryPlan(DiscoveryChoice choice,float fixtureSeconds,bool sharePlayer,bool invitePeer)
        : this(choice,new TamagochiDeliberationProfile(new("fixture","Scripted check",0,0,0,0,0,1),fixtureSeconds,0,0,0,""),sharePlayer,invitePeer) {}

}
public static class DiscoveryDecisions
{
    public static float Curiosity(PetState pet)=>(pet.Curiosity+100)/200f;
    public static float DetectionRadius(DiscoveryDefinition item,PetState pet)=>item.Radius*(.65f+.45f*Curiosity(pet)+.1f*pet.Initiative/990f)*(.7f+.3f*pet.Energy/100);
    public static float Appeal(DiscoveryDefinition item,PetState pet,DiscoveryMemory memory,double now)
    {
        if(!memory.CanConsider(item,now))return 0;
        var known=memory.Knowledge(item.Id,now);
        float novelty=known==DiscoveryKnowledge.Unknown ? 1 : known==DiscoveryKnowledge.Noticed ? .65f : known==DiscoveryKnowledge.Familiar ? .16f : .3f;
        return item.Appeal*novelty*(.35f+.65f*Curiosity(pet))*(.55f+.45f*pet.Initiative/990f)*(.2f+.8f*pet.Energy/100)
            *(1+pet.History.ObjectBias(item.Id,item.AreaId));
    }
    public static DiscoveryPlan Choose(DiscoveryDefinition item,PetState pet,DiscoveryMemory memory,double now,
        Random random,bool invited=false,bool safeApproach=true,Random? assessmentRandom=null,
        float difficulty=.35f,float risk=.12f,float? familiarityOverride=null,bool requested=false,bool ranked=false)
    {
        float c=Curiosity(pet),i=pet.Initiative/990f,e=pet.Energy/100,s=pet.Sociability/100f;
        var traits=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        var entry=memory.Find(item.Id);
        bool firstStudyInvitation=invited && entry?.Visits==0;
        bool changed=entry!=null && item.Revision>entry.ObservedRevision;
        float novelty=changed ? 1 : entry==null ? 1 : entry.Visits==0 ? .65f : .2f;
        float familiarity=familiarityOverride ?? 1-novelty;
        if(familiarityOverride.HasValue)novelty=1-familiarity;
        float experience=pet.History.ObjectBias(item.Id,item.AreaId);
        float appeal=(.1f+c*i*3+i*.4f+familiarity*.18f+Math.Max(0,pet.Aggressiveness)/100f*c*i*.2f)*e;
        bool consider=requested || pet.Energy>=20 && !TamagochiDecisionEngine.CriticalNeed(pet) &&
            (firstStudyInvitation || memory.CanConsider(item,now) && item.Appeal>0);
        const float scale=1f/6;
        var rows=new List<TamagochiOptionScore>(3);
        var estimates=assessmentRandom ?? new Random(391);
        void Add(DiscoveryChoice choice,TamagochiDecisionFactors factors,bool available,string reason)
        {
            bool approach=choice==DiscoveryChoice.Approach;
            var option=new TamagochiOption(choice.ToString(),item.Id,
                !available ? TamagochiFeasibility.Unavailable : approach ? TamagochiFeasibility.Attemptable : TamagochiFeasibility.Routine,
                reason,0,approach ? difficulty : null,Risk:approach ? risk : null,Novelty:novelty,
                EstimatedSuccess:approach ? 1-difficulty : null);
            var assessment=TamagochiDecisionEngine.Assess(option,pet.IntelligenceAbility,traits,pet.History.Confidence,
                estimates);
            rows.Add(TamagochiDecisionEngine.Evaluate(option,TamagochiDecisionEngine.Scale(factors,scale),
                assessment:assessment,weights:new(.08f*appeal*scale,.08f*appeal*scale,
                    .05f*appeal*scale,.02f*appeal*scale)));
        }
        Add(DiscoveryChoice.Ignore,new(.2f,(1-e)*1.5f,(1-c)*.8f),true,"Available");
        Add(DiscoveryChoice.Observe,new(.45f,0,(1-c)*.5f,Initiative:(1-i)*1.6f),consider,
            consider ? "Visible observation" : "Needs or discovery cooldown");
        Add(DiscoveryChoice.Approach,new(.1f*e,0,(c*i*3+Math.Max(0,pet.Aggressiveness)/100f*c*i*.2f+.23f*traits.Curious)*e,
            Preference:experience==0 ? appeal*.35f*memory.Affinity.GetValueOrDefault(item.Kind) : 0,
            Experience:(ranked ? 0 : appeal*Math.Clamp(experience,-.35f,.4f))+familiarity*.18f*e,Initiative:i*.4f*e),
            consider && safeApproach,!consider ? "Needs or discovery cooldown" : !safeApproach ? "No reachable study position" : "Reachable study position");
        var selected=requested ? rows[safeApproach ? 2 : 0] : TamagochiDecisionEngine.PickWeighted(rows,random);
        var choice=selected==null ? DiscoveryChoice.Ignore : Enum.Parse<DiscoveryChoice>(selected.Option.ActionId);
        bool novel=entry==null;
        bool share=!requested && novel && pet.Bond>=PetState.CallBondThreshold && (item.Reactions & DiscoveryReaction.Share)!=0 &&
            random.NextDouble()<Math.Clamp(pet.Bond/100f,0,1)*.7f+s*.12f;
        bool invite=requested || random.NextDouble()<s*(.25f+.55f*c)*(1-Math.Max(0,pet.Aggressiveness)/200f);
        var thought=TamagochiDecisionEngine.Deliberate(pet,new(item.Id,"Discovery",novelty,familiarity,experience,
            selected?.Assessment?.Difficulty ?? (choice==DiscoveryChoice.Observe ? .22f : difficulty),
            selected?.Assessment?.Risk ?? (choice==DiscoveryChoice.Observe ? .04f : risk),
            rows.Count(row=>row.FinalScore>0),changed));
        return new(choice,thought,share,invite) { Decision=new(requested ? "Discovery request" : invited ? "Discovery invitation" : "Discovery",
            new(selected?.Option,requested ? safeApproach ? "Player requested a reachable study" : "Requested study has no reachable position" : "Weighted choice of response"),
            rows.AsReadOnly(),choice==DiscoveryChoice.Ignore ? null : thought,
            Status:choice==DiscoveryChoice.Ignore ? "Completed" : "Committed",
            Outcome:choice==DiscoveryChoice.Ignore ? "Object ignored" : "") };
    }
}
