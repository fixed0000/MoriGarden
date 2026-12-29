using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

internal enum TamagochiSocialActivityKind { Greeting, Walk, Rest, Tag }
internal sealed record TamagochiSocialActivityWeight(TamagochiSocialActivityKind Kind,float Weight);

// Choose a subtype only after the existing coordinator chooses Socialize.
internal static class TamagochiSocialActivityChoice
{
    internal static IReadOnlyList<TamagochiSocialActivityWeight> Evaluate(PetState state,IEnumerable<TamagochiSocialActivityKind> available)
    {
        return Scores(state,available).Where(row=>row.FinalScore>0)
            .Select(row=>new TamagochiSocialActivityWeight(Enum.Parse<TamagochiSocialActivityKind>(row.Option.ActionId),row.FinalScore*4)).ToArray();
    }

    private static IReadOnlyList<TamagochiOptionScore> Scores(PetState state,IEnumerable<TamagochiSocialActivityKind> available)
    {
        var valid=available.ToHashSet();
        var p=TamagochiPersonalityActivityWeights.Normalize(state.Personality);
        var mood=state.Mood.Snapshot;
        return Enum.GetValues<TamagochiSocialActivityKind>().Select(kind=>
        {
            float character=kind switch
            {
                TamagochiSocialActivityKind.Greeting=>.45f*p.Chatty-.15f*p.Solitude,
                TamagochiSocialActivityKind.Tag=>.40f*p.Energetic-.18f*p.Solitude,
                TamagochiSocialActivityKind.Walk=>.55f*p.Energetic+.25f*p.Curious,
                _=>-.55f*p.Energetic+.25f*p.Carefree
            };
            float stateBias=kind switch
            {
                TamagochiSocialActivityKind.Greeting=>.15f*mood.Valence,
                TamagochiSocialActivityKind.Tag=>TamagochiTagPolicy.Willingness(state)-1.22f+.12f*mood.Valence,
                TamagochiSocialActivityKind.Walk=>.15f*mood.Arousal,
                _=>.20f*(1-state.Energy/100)+.20f*(1-mood.Arousal)
            };
            float weight=Math.Clamp(1+character+stateBias,.25f,2.5f)*.25f;
            bool recent=state.SocialSelection.LastInteraction==(kind switch
            {
                TamagochiSocialActivityKind.Greeting=>"CasualGreeting",
                TamagochiSocialActivityKind.Walk=>"CompanionWalk",
                TamagochiSocialActivityKind.Tag=>"Tag",
                _=>"SharedRest"
            });
            var option=new TamagochiOption(kind.ToString(),null,valid.Contains(kind) ? TamagochiFeasibility.Routine : TamagochiFeasibility.Unavailable,
                valid.Contains(kind) ? "Eligible partner candidates" : "No eligible partners",0);
            return TamagochiDecisionEngine.Evaluate(option,new(weight-(character+stateBias)*.25f,stateBias*.25f,character*.25f),
                recent ? weight*.25f*Math.Max(0,p.Fickle) : 0);
        }).ToArray();
    }

    internal static IReadOnlyList<TamagochiSocialActivityKind> Order(PetState state,IEnumerable<TamagochiSocialActivityKind> available,Random random) =>
        Order(state,available,random,out _);

    internal static IReadOnlyList<TamagochiSocialActivityKind> Order(PetState state,IEnumerable<TamagochiSocialActivityKind> available,
        Random random,out IReadOnlyList<TamagochiOptionScore> scores)
    {
        scores=Scores(state,available);
        var options=scores.Where(row=>row.FinalScore>0).ToList();
        var result=new List<TamagochiSocialActivityKind>(options.Count);
        while(TamagochiDecisionEngine.PickRelative(options,row=>row.FinalScore,random.NextDouble,
            options.Sum(row=>row.FinalScore)) is {} selected)
        {
            result.Add(Enum.Parse<TamagochiSocialActivityKind>(selected.Option.ActionId));
            options.Remove(selected);
        }
        return result;
    }
}
