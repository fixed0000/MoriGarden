using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public sealed record CompanionWalkDiagnostic(bool Active,string? LeaderId,string? CompanionId,string Target,float Distance,
    string Phase,float Elapsed,string LastCancellationReason) { public string? Tag {get;init;} }

// Runtime policy only; this does not add a saved relationship, habit or need.
internal sealed class ChaoCompanionWalkPolicy
{
    internal const float MinimumDuration=15,MaximumDuration=35,MaximumLag=7;
    // Expedition companions approach their own targets at walking pace.
    internal static float ExpeditionTravelSeconds(PetState first,float firstDistance,PetState second,float secondDistance)
    {
        float firstPace=ChaoWalkingPace.Evaluate(first.Run,first.RunAbility,false);
        float secondPace=ChaoWalkingPace.Evaluate(second.Run,second.RunAbility,false);
        return Math.Min(55,Math.Max(firstDistance/firstPace,secondDistance/secondPace));
    }

    private readonly Dictionary<string,double> pairs=new(StringComparer.Ordinal),actors=new(StringComparer.Ordinal);
    internal double Now {get;private set;}
    internal void Clock(double seconds)
    {
        if(!double.IsFinite(seconds) || seconds<0)return;
        if(seconds<Now){pairs.Clear();actors.Clear();}Now=seconds;
        foreach(var key in pairs.Where(p=>p.Value<=Now).Select(p=>p.Key).ToArray())pairs.Remove(key);
        foreach(var key in actors.Where(p=>p.Value<=Now).Select(p=>p.Key).ToArray())actors.Remove(key);
    }
    internal bool Available(PetState root,string a,PetState x,string b,PetState y,float distance)
    {
        if(!DiscoveryMemory.ValidId(a) || !DiscoveryMemory.ValidId(b) || a==b || !x.CanAct || !y.CanAct ||
            !float.IsFinite(distance) || distance is <.8f or >3.5f || x.Energy<ChaoRestPolicy.CompanionWalkMinimum || y.Energy<ChaoRestPolicy.CompanionWalkMinimum || x.SocialNeed<25 || y.SocialNeed<15)return false;
        var link=root.SocialLink(a,b,create:false);
        return link is {Met:true,Introduced:true} && link.ScoreFrom(a)>=0 && link.ScoreFrom(b)>=0 && !Critical(x) && !Critical(y) &&
            !pairs.ContainsKey(ChaoCasualSocialRuntime.PairKey(a,b)) && !actors.ContainsKey(a) && !actors.ContainsKey(b);
    }
    internal static bool Critical(PetState pet)=>pet.Needs.Evaluate().Priorities.Any(n=>n.Need is ChaoNeed.Hunger or ChaoNeed.Fatigue && n.Level==NeedUrgency.Critical);
    internal void End(string a,string b,bool success,PetState? x=null,PetState? y=null,PetState? root=null,
        ChaoSocialActivity activity=ChaoSocialActivity.CompanionWalk,string? eventId=null)
    {
        pairs[ChaoCasualSocialRuntime.PairKey(a,b)]=Now+(success ? 240 : 20);
        actors[a]=actors[b]=Now+(success ? 75 : 20);
        while(pairs.Count>128)pairs.Remove(pairs.MinBy(p=>p.Value).Key);
        while(actors.Count>64)actors.Remove(actors.MinBy(p=>p.Value).Key);
        if(success && x!=null && y!=null)
        {
            x.Needs.PositiveContact(4);y.Needs.PositiveContact(4);
            // U.7: the social trace of a finished walk or rest is the shared semantic event.
            if(root!=null)ChaoSocial.SpentTimeTogether(root,activity,new[]{(a,x),(b,y)},activity==ChaoSocialActivity.RestBreak ? "rest-garden" : "walk-garden","garden",eventId);
            else {x.SocialSelection.LastCompletedPartner=b;y.SocialSelection.LastCompletedPartner=a;}
        }
    }
    // The choice belongs to the existing per-Chao social RNG, not to a new global planner.
    internal static bool PreferWalk(Random random,bool greetingAvailable)=>!greetingAvailable || random.NextDouble()<.40;
}
