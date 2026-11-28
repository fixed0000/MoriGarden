using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

internal enum ChaoSocialActivityKind { Greeting, Walk, Rest }
internal sealed record ChaoSocialActivityWeight(ChaoSocialActivityKind Kind,float Weight);

// Choose a subtype only after the existing coordinator chooses Socialize.
internal static class ChaoSocialActivityChoice
{
    internal static IReadOnlyList<ChaoSocialActivityWeight> Evaluate(PetState state,IEnumerable<ChaoSocialActivityKind> available)
    {
        var p=state.Personality;float energetic=(p?.Energetic ?? 0)/100f,chatty=(p?.Chatty ?? 0)/100f,
            solitude=(p?.Solitude ?? 0)/100f,curious=(p?.Curious ?? 0)/100f,carefree=(p?.Carefree ?? 0)/100f,fickle=Math.Max(0,(p?.Fickle ?? 0)/100f);
        var mood=state.Mood.Snapshot;
        return available.Distinct().Select(kind=>
        {
            float w=kind switch
            {
                ChaoSocialActivityKind.Greeting=>1+.45f*chatty-.15f*solitude+.15f*mood.Valence,
                ChaoSocialActivityKind.Walk=>1+.55f*energetic+.25f*curious+.15f*mood.Arousal,
                _=>1-.55f*energetic+.25f*carefree+.20f*(1-state.Energy/100)+.20f*(1-mood.Arousal)
            };
            bool recent=state.SocialSelection.LastInteraction==(kind switch{ChaoSocialActivityKind.Greeting=>"CasualGreeting",ChaoSocialActivityKind.Walk=>"CompanionWalk",_=>"SharedRest"});
            return new ChaoSocialActivityWeight(kind,Math.Clamp(w,.25f,2.5f)*(recent ? 1-.25f*fickle : 1));
        }).ToArray();
    }
    internal static IReadOnlyList<ChaoSocialActivityKind> Order(PetState state,IEnumerable<ChaoSocialActivityKind> available,Random random)
    {
        var options=Evaluate(state,available).ToList();var result=new List<ChaoSocialActivityKind>();
        while(options.Count>0)
        {
            double draw=random.NextDouble()*options.Sum(s=>s.Weight);int index=options.Count-1;
            for(int i=0;i<options.Count;i++){draw-=options[i].Weight;if(draw<0){index=i;break;}}
            result.Add(options[index].Kind);options.RemoveAt(index);
        }
        return result;
    }
}
