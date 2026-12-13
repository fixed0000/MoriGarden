using System;
using System.Collections.Generic;

namespace Mori;

public enum ChaoFeasibility { Unavailable, Routine, Attemptable }

public sealed record ChaoOption(
    string ActionId, string? TargetId, ChaoFeasibility Feasibility, string AvailabilityReason,
    float DurationSeconds, float? Difficulty=null, float? Effort=null, float? Risk=null,
    float? Novelty=null, float? NeedSatisfaction=null, float? SocialValue=null,
    string? ExpectedOutcome=null, float? EstimatedSuccess=null);

public sealed record ChaoDecisionFactors(float Baseline, float Need, float Personality,
    float Habit=0, float Preference=0, float Experience=0, float Rhythm=0, float Initiative=0);

public sealed record ChaoAssessment(float? Difficulty, float? Risk, float? Success,
    float Confidence, float MaximumError);

public sealed record ChaoOptionScore(ChaoOption Option, ChaoDecisionFactors Factors,
    ChaoAssessment? Assessment, float BeforeRepeat, float RepeatPenalty, float FinalScore);

public sealed record ChaoDecision(ChaoOption? Selected, string Reason);

/// <summary>Pure scoring and sampling. Callers own availability, leases and decision lifetime.</summary>
public static class ChaoDecisionEngine
{
    public static ChaoOptionScore Evaluate(ChaoOption option, ChaoDecisionFactors factors,
        float repeatPenalty=0, ChaoAssessment? assessment=null)
    {
        if(option.Feasibility==ChaoFeasibility.Unavailable)
            return new(option,factors,null,0,0,0);
        float baseScore=factors.Baseline+factors.Need;
        float perceived=assessment==null ? 0 :
            .12f*((assessment.Success ?? .5f)-.5f)-.12f*(assessment.Risk ?? 0)
            -.08f*(assessment.Difficulty ?? 0)+.06f*assessment.Confidence;
        float beforeRepeat=Math.Clamp(baseScore+factors.Personality+factors.Habit+factors.Rhythm
            +factors.Preference+factors.Experience+factors.Initiative+perceived,0,1);
        return new(option,factors,assessment,beforeRepeat,repeatPenalty,Math.Max(0,beforeRepeat-repeatPenalty));
    }

    // Only uncertain, feasible attempts receive an assessment. Keep the result
    // for the decision's lifetime. The execution gate remains on the option.
    public static ChaoAssessment? Assess(ChaoOption option, int intelligenceAbility,
        NormalizedChaoPersonality traits, float confidence, Random assessmentRandom)
    {
        if(option.Feasibility!=ChaoFeasibility.Attemptable ||
            !(option.Difficulty.HasValue || option.Risk.HasValue || option.EstimatedSuccess.HasValue))return null;
        float accuracy=Math.Clamp(intelligenceAbility/990f,0,1);
        float error=.02f+.33f*(1-accuracy);
        float? Perceive(float? value) => value is float known
            ? Math.Clamp(known+((float)assessmentRandom.NextDouble()*2-1)*error,0,1) : null;
        float? difficulty=Perceive(option.Difficulty);
        float? risk=Perceive(option.Risk);
        if(risk.HasValue)risk=Math.Clamp(risk.Value+.07f*traits.Naive-.10f*traits.Carefree,0,1);
        return new(difficulty,risk,Perceive(option.EstimatedSuccess),
            Math.Clamp(confidence+.08f*traits.Skillful,-1,1),error);
    }

    // Separate draws keep Fickle variation and the weighted lottery independent
    // of whether an option needed a subjective assessment.
    internal static float Variation(Random random,float amplitude) =>
        ((float)random.NextDouble()*2-1)*amplitude;

    internal static T PickWeighted<T>(IReadOnlyList<T> options,Func<T,float> weight,
        float total,Random random)
    {
        float draw=(float)random.NextDouble()*total;
        foreach(var option in options){draw-=weight(option);if(draw<=0)return option;}
        return options[^1];
    }
}
