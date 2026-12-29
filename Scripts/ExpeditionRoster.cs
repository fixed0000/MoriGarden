using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// References live states. Names and list positions are never identities.
public sealed record ExpeditionPet(string Id, string Color, PetState State);
public static class ExpeditionRoster
{
    public static IReadOnlyList<ExpeditionPet> Available(PetState owner)
    {
        var result=new List<ExpeditionPet>();
        if(owner.CanAct) result.Add(new("main","Default",owner));
        var ids=new HashSet<string>(StringComparer.Ordinal) { "main" };
        foreach(var egg in owner.GardenEggs)
            if(egg.Hatched && egg.Tamagochi?.CanAct==true && !string.IsNullOrWhiteSpace(egg.Id) && ids.Add(egg.Id))
                result.Add(new(egg.Id,egg.Color,egg.Tamagochi));
        return result;
    }
    // G.3A: the Tamagochi free to leave the garden for an expedition or a competition: a pupil of the Tamagochi
    // Academy (learning, or waiting to be taken home) stays at school until the player collects it.
    public static IReadOnlyList<ExpeditionPet> Free(PetState owner)=>
        Available(owner).Where(p=>!TamagochiAcademy.AtSchool(owner,p.Id)).ToList();
    public static List<string> Resolve(PetState owner,IEnumerable<string>? ids) =>
        (ids ?? Array.Empty<string>()).Where(id=>Free(owner).Any(p=>p.Id==id)).Distinct(StringComparer.Ordinal).Take(3).ToList();
}

public enum ExpeditionIntent { Observe, Explore, Rest, Sleep, Social, Follow, Investigate }
public static class ExpeditionDecisions
{
    private static readonly ExpeditionIntent[] Actions=Enum.GetValues<ExpeditionIntent>();
    private const float WeightScale=1f/10;

    private static TamagochiDecisionFactors Factors(ExpeditionIntent action,PetState pet)
    {
        var traits=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        float curiosity=(pet.Curiosity+100)/200f,initiative=pet.Initiative/990f;
        return action switch
        {
            ExpeditionIntent.Explore=>new(.5f,0,curiosity*3+.45f*traits.Curious+.3f*traits.Energetic,Initiative:initiative*2),
            ExpeditionIntent.Observe=>new(1.2f,0,(1-curiosity)*2-.25f*traits.Energetic),
            ExpeditionIntent.Rest=>new(.35f,(100-pet.Energy)/22f,-.18f*traits.Energetic),
            ExpeditionIntent.Sleep=>new(0,TamagochiRestPolicy.SleepNeed(pet,TamagochiRestContext.Expedition),0),
            ExpeditionIntent.Social=>new(.1f,.15f*pet.SocialNeed/100,
                pet.Sociability/22f+(pet.Kindness+100)/160f-(pet.Aggressiveness+100)/300f
                +.45f*traits.Chatty-.6f*traits.Solitude),
            ExpeditionIntent.Follow=>new(.6f+Math.Clamp(pet.Bond,0,100)/35f,0,0,Initiative:1-initiative),
            _=>new(0,0,0)
        };
    }

    private static string? Blocked(ExpeditionIntent action,PetState pet,bool company,bool safeRest,bool allowFollow,bool critical) =>
        action switch
        {
            ExpeditionIntent.Investigate=>"Requires a concrete discovery target",
            ExpeditionIntent.Sleep when TamagochiRestPolicy.SleepReadiness(pet,TamagochiRestContext.Expedition) is {Allowed:false} not_ready=>not_ready.Reason,
            ExpeditionIntent.Rest or ExpeditionIntent.Sleep when !safeRest=>"No safe resting surface",
            ExpeditionIntent.Social when !company=>"No available mutual acquaintance",
            ExpeditionIntent.Follow when !allowFollow=>"Wait order limits activity to the anchor",
            ExpeditionIntent.Explore or ExpeditionIntent.Social when critical=>"Critical physiological need",
            _=>null
        };

    public static double Weight(ExpeditionIntent action,PetState pet,bool hasCompany)
    {
        var factors=Factors(action,pet);
        return Blocked(action,pet,hasCompany,true,true,false)==null
            ? Math.Max(0,factors.Baseline+factors.Need+factors.Personality+factors.Initiative) : 0;
    }

    public static ExpeditionIntent Choose(PetState pet,bool company,Random random) =>
        Choose(pet,company,random,true,true,false,out _);

    internal static ExpeditionIntent Choose(PetState pet,bool company,Random random,
        bool safeRest,bool allowFollow,bool forcedFollow,out TamagochiDecisionSnapshot snapshot)
    {
        var priorities=pet.Needs.Evaluate().Priorities;
        bool tired=priorities.Any(p=>p.Need==TamagochiNeed.Fatigue && p.Level==NeedUrgency.Critical);
        bool starving=priorities.Any(p=>p.Need==TamagochiNeed.Hunger && p.Level==NeedUrgency.Critical);
        bool critical=tired || starving;
        var rows=Actions.Select(action=>
        {
            string? blocked=Blocked(action,pet,company,safeRest,allowFollow,critical);
            float seconds=action switch
            {
                ExpeditionIntent.Sleep=>30,ExpeditionIntent.Rest=>22,ExpeditionIntent.Social=>25,
                ExpeditionIntent.Investigate=>0,_=>15.5f
            };
            bool explore=action==ExpeditionIntent.Explore;
            return TamagochiDecisionEngine.Evaluate(new(action.ToString(),null,
                blocked==null ? TamagochiFeasibility.Routine : TamagochiFeasibility.Unavailable,blocked ?? "Available",
                seconds,explore ? .25f : null,Risk:explore ? .12f : null,Novelty:explore ? .45f : null,
                NeedSatisfaction:action is ExpeditionIntent.Sleep or ExpeditionIntent.Rest ? pet.Needs.Fatigue/100 : null,
                SocialValue:action==ExpeditionIntent.Social ? pet.Needs.SocialNeed/100 : null),
                TamagochiDecisionEngine.Scale(Factors(action,pet),WeightScale));
        }).ToArray();
        TamagochiOptionScore Row(ExpeditionIntent intent)=>rows[(int)intent];
        var selected=forcedFollow && Row(ExpeditionIntent.Follow).FinalScore>0 ? Row(ExpeditionIntent.Follow) :
            tired && Row(ExpeditionIntent.Sleep).FinalScore>0 ? Row(ExpeditionIntent.Sleep) :
            tired && Row(ExpeditionIntent.Rest).FinalScore>0 ? Row(ExpeditionIntent.Rest) :
            // U.6 FIX: there is no food on an expedition; a critically hungry companion keeps to the
            // player (the way home) instead of idling in place. Under a Wait order Follow stays blocked.
            starving && Row(ExpeditionIntent.Follow).FinalScore>0 ? Row(ExpeditionIntent.Follow) :
            TamagochiDecisionEngine.PickWeighted(rows,random);
        string reason=selected==null ? "No positive available option" :
            forcedFollow && selected==Row(ExpeditionIntent.Follow) ? "Follow order while player is moving" :
            tired && (selected==Row(ExpeditionIntent.Sleep) || selected==Row(ExpeditionIntent.Rest)) ? "Critical fatigue on a safe surface" :
            starving && selected==Row(ExpeditionIntent.Follow) ? "Critical hunger: keeps to the player, no food here" :
            "Weighted companion intent";
        snapshot=new(allowFollow ? "Expedition / Follow" : "Expedition / Wait",new(selected?.Option,reason),Array.AsReadOnly(rows));
        return selected==null ? ExpeditionIntent.Observe : Enum.Parse<ExpeditionIntent>(selected.Option.ActionId);
    }
}
