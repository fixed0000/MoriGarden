using System;

namespace Mori;

// MoriGarden coefficients; no new trait, clock or persisted preference.
internal static class TamagochiObservationPolicy
{
    internal static float Probability(PetState state)
    {
        if(!state.CanAct || state.Energy<=40 || state.Fullness<=35 || state.Mood.Sleeping)return 0;
        var mood=state.Mood.Snapshot;
        if(mood.DominantEmotion is TamagochiEmotion.Afraid or TamagochiEmotion.Frustrated && mood.EmotionIntensity>.5f)return 0;
        var traits=TamagochiPersonalityActivityWeights.Normalize(state.Personality);
        var option=new TamagochiOption("Observation",null,TamagochiFeasibility.Routine,"Ready to observe",0);
        return TamagochiDecisionEngine.Probability(option,(.20f+.16f*traits.Curious)*(1-.20f*traits.Energetic)*Math.Clamp((state.Energy-30)/55,0,1)*Math.Clamp((state.Fullness-25)/50,0,1)*(1+.10f*mood.Valence),0,.40f);
    }
    internal static float Duration(PetState state,double variation)=>Math.Clamp(6-1.2f*(state.Personality?.Energetic ?? 0)/100f+
        .3f*(state.Personality?.Carefree ?? 0)/100f+(float)Math.Clamp(variation,0,1)-.5f,4,8);
}
