using System;
using System.Linq;
using System.Text.Json;
using Mori;

internal static class TamagochiDecisionIntegrationChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var option=new TamagochiOption("Try",null,TamagochiFeasibility.Attemptable,"Clear route",4,
            Difficulty:.45f,Risk:.4f,EstimatedSuccess:.63f);
        var context=new TamagochiDeliberationContext("Try","Matrix",.8f,.2f,0,.45f,.4f,3);
        var cautious=new PetState{Intelligence=990,Initiative=30,Energy=85,Fullness=90,
            Personality=new TamagochiPersonality{Curious=85,Naive=85}};
        var bold=new PetState{Intelligence=0,Initiative=950,Energy=85,Fullness=90,
            Personality=cautious.Personality!.Copy()};
        float Duration(PetState pet)=>TamagochiDecisionEngine.Deliberate(pet,context).Seconds;
        var sameInitiative=new PetState{Intelligence=0,Initiative=30,Energy=85,Fullness=90,
            Personality=cautious.Personality.Copy()};
        check(Duration(cautious)==Duration(sameInitiative) && Duration(bold)<Duration(cautious),
            "Intelligence is independent of Initiative and fixed-context thought timing");
        double Error(PetState pet)=>Enumerable.Range(0,1024).Average(seed=>
        {
            var result=TamagochiDecisionEngine.Assess(option,pet.IntelligenceAbility,
                TamagochiPersonalityActivityWeights.Normalize(null),0,new Random(seed))!;
            return Math.Abs(result.Success!.Value-.63f)+Math.Abs(result.Risk!.Value-.4f)+
                Math.Abs(result.Difficulty!.Value-.45f);
        });
        double accurate=Error(cautious),uncertain=Error(bold);
        check(uncertain>accurate*4 && accurate>0,"High Intelligence reduces but never eliminates estimation error");
        var calm=cautious.Personality.Copy();
        calm.Naive=-85;
        check(TamagochiDecisionEngine.Assess(option,990,TamagochiPersonalityActivityWeights.Normalize(cautious.Personality),0,new Random(31))!.Risk>
            TamagochiDecisionEngine.Assess(option,990,TamagochiPersonalityActivityWeights.Normalize(calm),0,new Random(31))!.Risk,
            "High curiosity can coexist with positive Naive and a cautious assessment");

        var owner=new object();var foreign=new object();
        var profile=TamagochiDecisionEngine.Deliberate(cautious,context);
        check(TamagochiDecisionEngine.BeginThought(cautious,owner,profile),"The committed executor acquires its deliberation");
        TamagochiDecisionEngine.AdvanceThought(cautious,owner,.2f);
        var active=cautious.Deliberation;
        check(TamagochiDecisionEngine.BeginThought(cautious,owner,profile) &&
            !TamagochiDecisionEngine.BeginThought(cautious,foreign,profile) &&
            !TamagochiDecisionEngine.AdvanceThought(cautious,foreign,50) &&
            !TamagochiDecisionEngine.CancelThought(cautious,foreign,"Wrong executor") &&
            ReferenceEquals(active,cautious.Deliberation),"Repeated and foreign calls leave the active countdown untouched");
        var rebound=new PetState();
        rebound.KeepCurrentRuntimeFrom(cautious);
        string evidence=JsonSerializer.Serialize(rebound.Deliberation);
        check(ReferenceEquals(rebound.Deliberation,active) && TamagochiDecisionEngine.OwnsThought(rebound,owner) &&
            JsonSerializer.Serialize(rebound.Deliberation)==evidence &&
            TamagochiDecisionEngine.AdvanceThought(rebound,owner,20) && rebound.ThoughtOwner==null &&
            ReferenceEquals(cautious.Deliberation,active),"Rebind preserves the owner, remaining time and committed profile");

        var idle=new PetState{Energy=85,Fullness=80,SocialNeed=95,Personality=new TamagochiPersonality{Solitude=95}};
        var chatty=new PetState{Energy=85,Fullness=80,SocialNeed=95,Personality=new TamagochiPersonality{Chatty=95}};
        int SocialCount(PetState pet)
        {
            var rng=new Random(6511);
            return Enumerable.Range(0,4096).Count(_=>ExpeditionDecisions.Choose(pet,true,rng)==ExpeditionIntent.Social);
        }
        int social=SocialCount(chatty),solitary=SocialCount(idle);
        check(social>solitary && solitary>0,"Social need and solitude coexist without a hard archetype");

        var familiar=context with { Novelty=.1f,Familiarity=.9f,Experience=.6f };
        check(TamagochiDecisionEngine.Deliberate(chatty,familiar).Seconds<Duration(chatty),
            "Familiar successful experience reduces hesitation");
        var walker=new PetState{Swim=99,Energy=85,Fullness=90,Personality=new TamagochiPersonality{Curious=60}};
        var swimmer=new PetState{Swim=600,Energy=85,Fullness=90,Personality=walker.Personality!.Copy()};
        check(!TamagochiTraversalProfile.CanSwim(walker) && TamagochiTraversalProfile.CanSwim(swimmer) &&
            TamagochiToyAutonomy.TossLeaning(walker)==TamagochiToyAutonomy.TossLeaning(swimmer) &&
            TamagochiObservationPolicy.Probability(walker)==TamagochiObservationPolicy.Probability(swimmer),
            "Crossing the physical swim threshold does not change the appeal of ball play or observation");
        var preferences=new TamagochiLearnedPreferences();
        check(preferences.Credit(LearnedItemGroup.Toy,"rattle",0,"matrix") &&
            preferences.Multiplier(LearnedItemGroup.Toy,"rattle",0)>1 &&
            preferences.Multiplier(LearnedItemGroup.Toy,"ball",0)==1,
            "Success with one toy changes the learned appeal of that toy only");
        var factors=new TamagochiDecisionFactors(.2f,.1f,.05f,.04f,.03f,-.02f,0,.01f);
        var scored=TamagochiDecisionEngine.Evaluate(option,factors);
        check(Math.Abs(scored.FinalScore-.41f)<.00001f &&
            TamagochiDecisionEngine.Evaluate(option with {Feasibility=TamagochiFeasibility.Unavailable},factors).FinalScore==0,
            "The option score accounts for each independent factor once and still enforces feasibility");
        Console.WriteLine($"DECISION_MATRIX samples 1024 assessment / 4096 intent per profile; errors {accurate:F4}/{uncertain:F4}; social {social}/{solitary}");
    }
}
