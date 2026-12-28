using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

internal enum ChaoSocialActivityKind { Greeting, Walk, Rest, Tag }
internal sealed record ChaoSocialActivityWeight(ChaoSocialActivityKind Kind,float Weight);

// Choose a subtype only after the existing coordinator chooses Socialize.
internal static class ChaoSocialActivityChoice
{
    internal static IReadOnlyList<ChaoSocialActivityWeight> Evaluate(PetState state,IEnumerable<ChaoSocialActivityKind> available)
    {
        return Scores(state,available).Where(row=>row.FinalScore>0)
            .Select(row=>new ChaoSocialActivityWeight(Enum.Parse<ChaoSocialActivityKind>(row.Option.ActionId),row.FinalScore*4)).ToArray();
    }

    private static IReadOnlyList<ChaoOptionScore> Scores(PetState state,IEnumerable<ChaoSocialActivityKind> available)
    {
        var valid=available.ToHashSet();
        var p=ChaoPersonalityActivityWeights.Normalize(state.Personality);
        var mood=state.Mood.Snapshot;
        return Enum.GetValues<ChaoSocialActivityKind>().Select(kind=>
        {
            float character=kind switch
            {
                ChaoSocialActivityKind.Greeting=>.45f*p.Chatty-.15f*p.Solitude,
                ChaoSocialActivityKind.Tag=>.40f*p.Energetic-.18f*p.Solitude,
                ChaoSocialActivityKind.Walk=>.55f*p.Energetic+.25f*p.Curious,
                _=>-.55f*p.Energetic+.25f*p.Carefree
            };
            float stateBias=kind switch
            {
                ChaoSocialActivityKind.Greeting=>.15f*mood.Valence,
                ChaoSocialActivityKind.Tag=>ChaoTagPolicy.Willingness(state)-1.22f+.12f*mood.Valence,
                ChaoSocialActivityKind.Walk=>.15f*mood.Arousal,
                _=>.20f*(1-state.Energy/100)+.20f*(1-mood.Arousal)
            };
            float weight=Math.Clamp(1+character+stateBias,.25f,2.5f)*.25f;
            bool recent=state.SocialSelection.LastInteraction==(kind switch
            {
                ChaoSocialActivityKind.Greeting=>"CasualGreeting",
                ChaoSocialActivityKind.Walk=>"CompanionWalk",
                ChaoSocialActivityKind.Tag=>"Tag",
                _=>"SharedRest"
            });
            var option=new ChaoOption(kind.ToString(),null,valid.Contains(kind) ? ChaoFeasibility.Routine : ChaoFeasibility.Unavailable,
                valid.Contains(kind) ? "Eligible partner candidates" : "No eligible partners",0);
            return ChaoDecisionEngine.Evaluate(option,new(weight-(character+stateBias)*.25f,stateBias*.25f,character*.25f),
                recent ? weight*.25f*Math.Max(0,p.Fickle) : 0);
        }).ToArray();
    }

    internal static IReadOnlyList<ChaoSocialActivityKind> Order(PetState state,IEnumerable<ChaoSocialActivityKind> available,Random random) =>
        Order(state,available,random,out _);

    internal static IReadOnlyList<ChaoSocialActivityKind> Order(PetState state,IEnumerable<ChaoSocialActivityKind> available,
        Random random,out IReadOnlyList<ChaoOptionScore> scores)
    {
        scores=Scores(state,available);
        var options=scores.Where(row=>row.FinalScore>0).ToList();
        var result=new List<ChaoSocialActivityKind>(options.Count);
        while(ChaoDecisionEngine.PickRelative(options,row=>row.FinalScore,random.NextDouble,
            options.Sum(row=>row.FinalScore)) is {} selected)
        {
            result.Add(Enum.Parse<ChaoSocialActivityKind>(selected.Option.ActionId));
            options.Remove(selected);
        }
        return result;
    }
}
