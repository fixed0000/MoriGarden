using System;
using System.Collections.Generic;

namespace Mori;

public sealed record PersonalityContribution(string Trait,float Normalized,float Contribution);
public sealed record PersonalityActivityScore(float BaseScore,float Adjustment,float FinalScore,
    IReadOnlyList<PersonalityContribution> Contributions);

// Immutable normalized snapshot, never owns or mutates PetState. Unused scales
// remain explicit extension points, not speculative behavioral multipliers.
public sealed record NormalizedTamagochiPersonality(float Curious,float Kindness,float Energetic,float Naive,
    float Solitude,float Vitality,float BigEater,float Regain,float Skillful,float Charm,float Chatty,float Carefree,float Fickle);

public sealed class TamagochiPersonalityActivityWeights
{
    public NormalizedTamagochiPersonality Traits { get; }
    private readonly Dictionary<TamagochiActivity,(float Adjustment,IReadOnlyList<PersonalityContribution> Terms)> weights=new();
    public TamagochiPersonalityActivityWeights(TamagochiPersonality? personality)
    {
        personality?.Validate();Traits=Normalize(personality);
        foreach(var activity in Enum.GetValues<TamagochiActivity>())weights[activity]=Build(activity);
    }
    internal static NormalizedTamagochiPersonality Normalize(TamagochiPersonality? personality)
    {
        var p=personality ?? new TamagochiPersonality();
        static float Unit(int value) => Math.Clamp(value/100f,-1,1);
        return new(Unit(p.Curious),Unit(p.Kindness),Unit(p.Energetic),Unit(p.Naive),
            Unit(p.Solitude),Unit(p.Vitality),Unit(p.BigEater),Unit(p.Regain),Unit(p.Skillful),
            Unit(p.Charm),Unit(p.Chatty),Unit(p.Carefree),Unit(p.Fickle));
    }
    public float MaximumVariation=>.03f*Math.Max(0,Traits.Fickle);
    public PersonalityActivityScore Evaluate(TamagochiActivity activity,float baseScore,NeedUrgency urgency=NeedUrgency.Low)
    {
        if(!float.IsFinite(baseScore))throw new ArgumentException("Invalid base score");
        var (total,terms)=weights[activity];
        if(activity is TamagochiActivity.Eat or TamagochiActivity.Sleep)
            total=Math.Max(total,urgency==NeedUrgency.Critical ? 0 : urgency==NeedUrgency.High ? -.05f : -.20f);
        return new(baseScore,total,Math.Clamp(baseScore+total,0,1),terms);
    }
    private (float,IReadOnlyList<PersonalityContribution>) Build(TamagochiActivity activity)
    {
        var terms=new List<PersonalityContribution>();float total=0;
        void Add(string trait,float value,float factor){terms.Add(new(trait,value,value*factor));total+=value*factor;}
        switch(activity)
        {
            case TamagochiActivity.Eat:Add("BigEater",Traits.BigEater,.06f);break;
            case TamagochiActivity.Play:
                Add("Energetic",Traits.Energetic,.08f);Add("Carefree",Traits.Carefree,.04f);Add("Vitality",Traits.Vitality,.03f);break;
            case TamagochiActivity.Socialize:Add("Solitude",Traits.Solitude,-.10f);Add("Chatty",Traits.Chatty,.08f);break;
            case TamagochiActivity.Leisure:
                Add("Curious",Traits.Curious,.12f);Add("Energetic",Traits.Energetic,.04f);
                Add("Carefree",Traits.Carefree,.06f);Add("Vitality",Traits.Vitality,.04f);break;
            case TamagochiActivity.Wander:Add("Curious",Traits.Curious,.05f);Add("Energetic",Traits.Energetic,.03f);break;
        }
        return (Math.Clamp(total,-.20f,.20f),terms.AsReadOnly());
    }
}
