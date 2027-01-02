using System;
using System.Linq;

namespace Mori;

internal enum TamagochiCareKind { Comfort, Food, Shelter, Rest, Walk, Play }

internal static class TamagochiCarePolicy
{
    internal const float Range=5.3f;
    internal const double AttemptInterval=18, AdultInterval=95, ChildInterval=58;
    internal static bool Parent(PetState root,string adult,string child)=>
        (root.GardenEggs.FirstOrDefault(egg=>egg.Id==child) ??
            root.VillageResidents?.FirstOrDefault(resident=>resident.Id==child))?.ParentIds?.Contains(adult,StringComparer.Ordinal)==true;

    internal static bool Ready(PetState state)=>state.CanAct && state.Energy>20 && state.Fullness>19 &&
        !TamagochiCompanionWalkPolicy.Critical(state);

    internal static float Initiative(PetState adult,bool parent,float regard)
    {
        var traits=TamagochiPersonalityActivityWeights.Normalize(adult.Personality);
        var mood=adult.Mood.Snapshot;
        return Math.Clamp(.39f+.24f*traits.Kindness-.19f*traits.Solitude-.15f*adult.Aggressiveness/100f+
            .17f*mood.Valence+.0019f*regard+(parent ? .24f : 0),.04f,.94f);
    }

    internal static float Consent(PetState child,bool parent,bool known,float trust,TamagochiCareKind kind)
    {
        var traits=TamagochiPersonalityActivityWeights.Normalize(child.Personality);
        var mood=child.Mood.Snapshot;
        if(trust<-42 && !parent)return 0;
        return Math.Clamp((known ? .57f : .27f)+.004f*trust+(parent ? .22f : 0)+.11f*traits.Kindness-
            .16f*traits.Solitude-.10f*child.Aggressiveness/100f+.12f*mood.Valence+
            (kind==TamagochiCareKind.Comfort ? .08f : 0),.05f,.97f);
    }

    internal static float Distress(PetState child)
    {
        var mood=child.Mood.Snapshot;
        return mood.DominantEmotion is TamagochiEmotion.Afraid or TamagochiEmotion.Sad ? mood.EmotionIntensity : 0;
    }

    internal static float Need(TamagochiCareKind kind,PetState adult,PetState child,float adultRain,float childRain)=>kind switch
    {
        TamagochiCareKind.Comfort=>Distress(child)*2.8f,
        TamagochiCareKind.Food=>child.Fullness<56 ? (56-child.Fullness)/21 : 0,
        TamagochiCareKind.Shelter=>childRain<-.16f ? 1.05f-childRain+Math.Min(0,-adultRain*.4f) : 0,
        TamagochiCareKind.Rest=>child.Energy<62 ? (65-child.Energy)/36 : 0,
        TamagochiCareKind.Walk=>child.SocialNeed>=20 ? .30f+child.SocialNeed*.009f : 0,
        _=>child.Fun<79 && adult.Fun<90 ? (85-child.Fun)*.014f : 0
    };
}
