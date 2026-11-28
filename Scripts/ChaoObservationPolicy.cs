using System;

namespace Mori;

// MoriGarden coefficients; no new trait, clock or persisted preference.
internal static class ChaoObservationPolicy
{
    internal static float Probability(PetState state)
    {
        if(!state.CanAct || state.Energy<=40 || state.Fullness<=35 || state.Mood.Sleeping)return 0;
        var mood=state.Mood.Snapshot;
        if(mood.DominantEmotion is ChaoEmotion.Afraid or ChaoEmotion.Frustrated && mood.EmotionIntensity>.5f)return 0;
        float curious=(state.Personality?.Curious ?? 0)/100f;
        return Math.Clamp((.20f+.16f*curious)*(1-.20f*(state.Personality?.Energetic ?? 0)/100f)*Math.Clamp((state.Energy-30)/55,0,1)*Math.Clamp((state.Fullness-25)/50,0,1)*(1+.10f*mood.Valence),0,.40f);
    }
    internal static float Duration(PetState state,double variation)=>Math.Clamp(6-1.2f*(state.Personality?.Energetic ?? 0)/100f+
        .3f*(state.Personality?.Carefree ?? 0)/100f+(float)Math.Clamp(variation,0,1)-.5f,4,8);
}
