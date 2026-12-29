using System;
using System.Collections.Generic;

namespace Mori;

public enum TamagochiFeasibility { Unavailable, Routine, Attemptable }

public sealed record TamagochiOption(
    string ActionId, string? TargetId, TamagochiFeasibility Feasibility, string AvailabilityReason,
    float DurationSeconds, float? Difficulty=null, float? Effort=null, float? Risk=null,
    float? Novelty=null, float? NeedSatisfaction=null, float? SocialValue=null,
    string? ExpectedOutcome=null, float? EstimatedSuccess=null, float? PhysicalDanger=null);

public sealed record TamagochiDecisionFactors(float Baseline, float Need, float Personality,
    float Habit=0, float Preference=0, float Experience=0, float Rhythm=0, float Initiative=0);

public sealed record TamagochiAssessment(float? Difficulty, float? Risk, float? Success,
    float Confidence, float MaximumError);
public sealed record TamagochiAssessmentWeights(float Success, float Risk, float Difficulty, float Confidence);

public sealed record TamagochiOptionScore(TamagochiOption Option, TamagochiDecisionFactors Factors,
    TamagochiAssessment? Assessment, float BeforeRepeat, float RepeatPenalty, float FinalScore);

public sealed record TamagochiDecision(TamagochiOption? Selected, string Reason);
public sealed record TamagochiDecisionSnapshot(string Context, TamagochiDecision Decision,
    IReadOnlyList<TamagochiOptionScore> Options, TamagochiDeliberationProfile? Thought=null,
    IReadOnlyDictionary<string,float>? Variation=null,string? Measure=null,float? Probability=null,IReadOnlyDictionary<string,float>? UsedWeights=null,string Status="Committed",string Outcome="");
internal enum GardenDecisionStage { Leisure, Observation, PerchStart, Perch, Summit, Swim, Item, Ball, Social }

public sealed record TamagochiDeliberationContext(string Action, string Reason, float Novelty,
    float Familiarity, float Experience, float Difficulty, float PerceivedRisk, int Alternatives,
    bool Changed=false);

public sealed record TamagochiDeliberationProfile(TamagochiDeliberationContext Context, float Seconds,
    float InitiativeAdjustment, float PersonalityAdjustment, float ReadinessAdjustment, string DirectReason);

public sealed record TamagochiDeliberationSnapshot(TamagochiDeliberationProfile Profile, double Remaining,
    string State, string EndReason);

/// <summary>Pure scoring and sampling. Callers own availability, leases and decision lifetime.</summary>
public static class TamagochiDecisionEngine
{
    public static TamagochiDeliberationProfile Deliberate(PetState pet, TamagochiDeliberationContext context)
    {
        var traits = TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        float initiative = -.9f * Math.Clamp(pet.Initiative / 990f, 0, 1);
        float personality = -.32f * traits.Energetic
            - context.PerceivedRisk * (.55f * traits.Carefree - .3f * traits.Naive)
            + .25f * context.Novelty * traits.Curious - .24f * traits.Skillful;
        float readiness = .65f * (1 - Math.Clamp(pet.Energy / 100f, 0, 1));
        if (!context.Changed && context.Familiarity >= .65f && context.Novelty <= .25f
            && context.PerceivedRisk <= .2f && context.Difficulty <= .25f && context.Alternatives <= 1)
            return new(context, 0, 0, 0, 0, "Familiar, low-risk action with no competing option");
        float seconds = .65f + 1.45f * context.Novelty + 1.85f * context.Difficulty
            + 1.35f * context.PerceivedRisk + .38f * Math.Clamp(context.Alternatives - 1, 0, 4)
            + (context.Changed ? .45f : 0) - .75f * context.Familiarity - .45f * context.Experience
            + initiative + personality + readiness;
        return new(context, Math.Clamp(seconds, .35f, 7), initiative, personality, readiness, "");
    }

    internal static bool CriticalNeed(PetState pet)
    {
        foreach(var priority in pet.Needs.Evaluate().Priorities)
            if(priority.Level==NeedUrgency.Critical && priority.Need is TamagochiNeed.Hunger or TamagochiNeed.Fatigue)
                return true;
        return false;
    }

    internal static bool OwnsThought(PetState pet,object owner) =>
        pet.Deliberation is { State:"Thinking" } && ReferenceEquals(pet.ThoughtOwner,owner);

    internal static bool ForeignThought(PetState pet,object owner) =>
        pet.Deliberation is { State:"Thinking" } && !ReferenceEquals(pet.ThoughtOwner,owner);

    internal static bool BeginThought(PetState pet,object owner,TamagochiDeliberationProfile profile)
    {
        if(ForeignThought(pet,owner))return false;
        if(OwnsThought(pet,owner))return true; // Idempotent within a committed decision.
        pet.ThoughtOwner=profile.Seconds>0 ? owner : null;
        pet.Deliberation=new(profile,profile.Seconds,profile.Seconds>0 ? "Thinking" : "Direct","");
        return true;
    }

    internal static bool AdvanceThought(PetState pet,object owner,float dt)
    {
        if(pet.Deliberation is not { State:"Thinking" } thought)return true;
        if(!OwnsThought(pet,owner))return false;
        double left=Math.Max(0,thought.Remaining-dt);
        bool done=left<=.00001;
        pet.Deliberation=thought with { Remaining=done ? 0 : left,State=done ? "Resolved" : "Thinking" };
        if(done)pet.ThoughtOwner=null;
        return done;
    }

    internal static bool CancelThought(PetState pet,object owner,string reason)
    {
        if(!OwnsThought(pet,owner))return false;
        pet.Deliberation=pet.Deliberation! with { Remaining=0,State="Cancelled",EndReason=reason };
        pet.ThoughtOwner=null;
        return true;
    }
    public static TamagochiOptionScore Evaluate(TamagochiOption option, TamagochiDecisionFactors factors,
        float repeatPenalty=0, TamagochiAssessment? assessment=null,TamagochiAssessmentWeights? weights=null)
    {
        if(option.Feasibility==TamagochiFeasibility.Unavailable)
            return new(option,factors,null,0,0,0);
        float baseScore=factors.Baseline+factors.Need;
        float perceived=assessment==null ? 0 :
            (weights?.Success ?? .12f)*((assessment.Success ?? .5f)-.5f)
            -(weights?.Risk ?? .12f)*(assessment.Risk ?? 0)
            -(weights?.Difficulty ?? .08f)*(assessment.Difficulty ?? 0)
            +(weights?.Confidence ?? .06f)*assessment.Confidence;
        float beforeRepeat=Math.Clamp(baseScore+factors.Personality+factors.Habit+factors.Rhythm
            +factors.Preference+factors.Experience+factors.Initiative+perceived,0,1);
        return new(option,factors,assessment,beforeRepeat,repeatPenalty,Math.Max(0,beforeRepeat-repeatPenalty));
    }

    // Only uncertain, feasible attempts receive an assessment. Keep the result
    // for the decision's lifetime. The execution gate remains on the option.
    public static TamagochiAssessment? Assess(TamagochiOption option, int intelligenceAbility,
        NormalizedTamagochiPersonality traits, float confidence, Random assessmentRandom)
    {
        if(option.Feasibility!=TamagochiFeasibility.Attemptable ||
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
        if(options.Count==0 || !float.IsFinite(total) || total<=0)return default!;
        float draw=(float)random.NextDouble()*total;
        T last=default!;
        foreach(var option in options)
        {
            float value=weight(option);
            if(!float.IsFinite(value) || value<=0)continue;
            last=option;draw-=value;
            if(draw<=0)return option;
        }
        return last;
    }

    internal static TamagochiOptionScore? PickWeighted(IReadOnlyList<TamagochiOptionScore> options,Random random)
    {
        float total=0;
        foreach(var row in options)total+=EligibleWeight(row);
        return PickWeighted(options,EligibleWeight,total,random);
    }

    private static float EligibleWeight(TamagochiOptionScore row) =>
        row.Option.Feasibility==TamagochiFeasibility.Unavailable ? 0 : row.FinalScore;

    internal static TamagochiDecisionFactors Scale(TamagochiDecisionFactors factors,float scale) => new(
        factors.Baseline*scale,factors.Need*scale,factors.Personality*scale,
        factors.Habit*scale,factors.Preference*scale,factors.Experience*scale,
        factors.Rhythm*scale,factors.Initiative*scale);

    internal static float Probability(TamagochiOption option,float proposal,float minimum,float maximum) =>
        option.Feasibility==TamagochiFeasibility.Unavailable ? 0 : Math.Clamp(proposal,minimum,maximum);

    internal static double Probability(TamagochiOption option,double proposal,double minimum,double maximum) =>
        option.Feasibility==TamagochiFeasibility.Unavailable ? 0 : Math.Clamp(proposal,minimum,maximum);

    // Absolute chance is independent of the number of options in any other decision.
    internal static bool PassesProbability(double sample,double probability) => sample<probability;

    internal static TamagochiDecisionSnapshot ProbabilityDecision(string context,TamagochiOption option,
        TamagochiDecisionFactors factors,float probability,bool selected,string reason) =>
        new(context,new(selected ? option : null,reason),Array.AsReadOnly(new[]{Evaluate(option,factors)}),
            Measure:"Absolute probability",Probability:probability);

    internal static T? PickRelative<T>(IReadOnlyList<T> options,Func<T,double> weight,
        Func<double> random,double? total=null,bool inclusive=false) where T:class
    {
        double Eligible(T row)
        {
            var value=weight(row);
            return double.IsFinite(value) && value>0 ? value : 0;
        }
        double sum=total ?? System.Linq.Enumerable.Sum(options,Eligible);
        if(options.Count==0 || !double.IsFinite(sum) || sum<=0)return null;
        double draw=random()*sum;
        T? last=null;
        foreach(var option in options)
        {
            double value=Eligible(option);
            if(value<=0)continue;
            last=option;draw-=value;
            if(draw<0 || inclusive && draw==0)return option;
        }
        return last;
    }
}
