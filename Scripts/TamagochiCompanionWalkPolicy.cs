using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public sealed record CompanionWalkDiagnostic(bool Active,string? LeaderId,string? CompanionId,string Target,float Distance,
    string Phase,float Elapsed,string LastCancellationReason) { public string? Tag {get;init;} }

// Runtime policy only; this does not add a saved relationship, habit or need.
internal sealed class TamagochiCompanionWalkPolicy
{
    internal const float MinimumDuration=15,MaximumDuration=35,MaximumLag=7;
    // Expedition companions approach their own targets at walking pace.
    internal static float ExpeditionTravelSeconds(PetState first,float firstDistance,PetState second,float secondDistance)
    {
        float firstPace=TamagochiWalkingPace.Evaluate(first.Run,first.RunAbility,false);
        float secondPace=TamagochiWalkingPace.Evaluate(second.Run,second.RunAbility,false);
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
    internal bool Available(PetState root,string a,PetState x,string b,PetState y,float distance,bool care=false)
    {
        if(!DiscoveryMemory.ValidId(a) || !DiscoveryMemory.ValidId(b) || a==b || !x.CanAct || !y.CanAct ||
            !float.IsFinite(distance) || distance is <.8f or >3.5f || x.Energy<TamagochiRestPolicy.CompanionWalkMinimum || y.Energy<TamagochiRestPolicy.CompanionWalkMinimum || !care && (x.SocialNeed<25 || y.SocialNeed<15))return false;
        var link=root.SocialLink(a,b,create:false);
        return (care || link is {Met:true,Introduced:true} && link.ScoreFrom(a)>=0 && link.ScoreFrom(b)>=0) && !Critical(x) && !Critical(y) &&
            !pairs.ContainsKey(TamagochiCasualSocialRuntime.PairKey(a,b)) && !actors.ContainsKey(a) && !actors.ContainsKey(b);
    }
    internal static bool Critical(PetState pet)=>pet.Needs.Evaluate().Priorities.Any(n=>n.Need is TamagochiNeed.Hunger or TamagochiNeed.Fatigue && n.Level==NeedUrgency.Critical);
    internal void End(string a,string b,bool success,PetState? x=null,PetState? y=null,PetState? root=null,
        TamagochiSocialActivity activity=TamagochiSocialActivity.CompanionWalk,string? eventId=null)
    {
        pairs[TamagochiCasualSocialRuntime.PairKey(a,b)]=Now+(success ? 240 : 20);
        actors[a]=actors[b]=Now+(success ? 75 : 20);
        while(pairs.Count>128)pairs.Remove(pairs.MinBy(p=>p.Value).Key);
        while(actors.Count>64)actors.Remove(actors.MinBy(p=>p.Value).Key);
        if(success && x!=null && y!=null)
        {
            x.Needs.PositiveContact(4);y.Needs.PositiveContact(4);
            // U.7: the social trace of a finished walk or rest is the shared semantic event.
            if(root!=null)TamagochiSocial.SpentTimeTogether(root,activity,new[]{(a,x),(b,y)},activity==TamagochiSocialActivity.RestBreak ? "rest-garden" : "walk-garden","garden",eventId);
            else {x.SocialSelection.LastCompletedPartner=b;y.SocialSelection.LastCompletedPartner=a;}
        }
    }
    // The choice belongs to the existing per-Tamagochi social RNG, not to a new global planner.
    internal static bool PreferWalk(Random random,bool greetingAvailable)=>!greetingAvailable || random.NextDouble()<.40;
}
