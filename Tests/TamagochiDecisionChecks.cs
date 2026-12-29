using System;
using System.Linq;
using System.Text.Json;
using Mori;

internal static class TamagochiDecisionChecks
{
    private sealed class CountingRandom(int seed) : Random(seed)
    {
        internal int Draws { get; private set; }
        public override double NextDouble(){Draws++;return base.NextDouble();}
    }

    internal static void Run(Action<bool,string> check)
    {
        const string baseline="93A0FB8863B7859F20CCC3F711F477770BA3883C0718138895B03986E190072A 2903,3169,3323,1804,583,183";
        check(GardenDecisionBaseline.Run()==baseline,"12,000 seeded garden selections, score rows and variations match the pre-change baseline");
        var traits=new TamagochiPersonalityActivityWeights(null).Traits;
        var crossing=new TamagochiOption("cross","bank",TamagochiFeasibility.Attemptable,"Launchable",4,Difficulty:.48f,Risk:.37f,EstimatedSuccess:.62f);
        var seed=new Random(417);
        double low=0, medium=0, high=0;
        float Error(TamagochiAssessment a)=>MathF.Abs(a.Success!.Value-.62f)+MathF.Abs(a.Risk!.Value-.37f)+MathF.Abs(a.Difficulty!.Value-.48f);
        for(int i=0;i<2048;i++)
        {
            int value=seed.Next();
            low+=Error(TamagochiDecisionEngine.Assess(crossing,0,traits,0,new Random(value))!);
            medium+=Error(TamagochiDecisionEngine.Assess(crossing,495,traits,0,new Random(value))!);
            high+=Error(TamagochiDecisionEngine.Assess(crossing,990,traits,0,new Random(value))!);
        }
        check(high<medium && medium<low && high>0,$"Mean combined error falls with Intelligence: {low/2048:F4}, {medium/2048:F4}, {high/2048:F4}");
        var noisy=new CountingRandom(3);
        var impossible=crossing with{Feasibility=TamagochiFeasibility.Unavailable};
        check(TamagochiDecisionEngine.Assess(impossible,0,traits,0,noisy)==null &&
              TamagochiDecisionEngine.Assess(crossing with{Feasibility=TamagochiFeasibility.Routine},0,traits,0,noisy)==null &&
              noisy.Draws==0,"Hard exclusion and routine activity consume no assessment randomness");
        var confident=traits with{Skillful=1,Naive=-1,Carefree=1};
        var highConfidence=TamagochiDecisionEngine.Assess(crossing,600,confident,0,new Random(14))!;
        var neutral=TamagochiDecisionEngine.Assess(crossing,600,traits,0,new Random(14))!;
        check(highConfidence.Confidence>neutral.Confidence && highConfidence.Risk<neutral.Risk &&
              highConfidence.Success==neutral.Success && highConfidence.Difficulty==neutral.Difficulty,
            "Signed personality affects confidence and risk without changing objective data or accuracy");
        check(neutral==TamagochiDecisionEngine.Assess(crossing,600,traits,0,new Random(14)),"Assessment is reproducible");
        var factors=new TamagochiDecisionFactors(.25f,.10f,.05f,Habit:.02f,Preference:.03f,Experience:.04f,Rhythm:.01f,Initiative:.02f);
        var evaluated=TamagochiDecisionEngine.Evaluate(crossing,factors,.06f);
        check(MathF.Abs(evaluated.FinalScore-.46f)<.00001f,"Each supplied factor and repeat penalty is counted once");
        check(TamagochiDecisionEngine.Evaluate(crossing,factors with{Experience=-.04f}).FinalScore < evaluated.FinalScore &&
              TamagochiDecisionEngine.Evaluate(impossible,factors,assessment:neutral).FinalScore==0,
            "Experience can favor or disfavor a feasible option and cannot override physical rejection");

        var pet=new PetState { Fullness=0,Energy=50,Fun=35,Swim=140,Fly=395,Personality=new() };
        var original=TamagochiTraversalProfile.Flight(pet);
        float pace=TamagochiTraversalProfile.FreeSwimPace(pet);
        pet.Intelligence=4000;pet.Personality.Skillful=100;
        check(original==TamagochiTraversalProfile.Flight(pet) && pace==TamagochiTraversalProfile.FreeSwimPace(pet),
            "Intelligence and Skillful cannot change actual movement profiles");
        pet.Personality.Curious=100;
        var options=Enum.GetValues<TamagochiActivity>().Select(a=>new ActivityAvailability(a,true,"available",8,
            ActivityInterruptibility.LongOptional,1)).ToArray();
        var choiceRandom=new CountingRandom(12);
        var coordinator=new TamagochiActivityCoordinator(choiceRandom);
        pet.GardenActivity=coordinator;
        string traitsBefore=JsonSerializer.Serialize(pet.Personality);
        check(coordinator.Choose(pet,options)==TamagochiActivity.Eat && choiceRandom.Draws==0,"Critical hunger preempts the lottery");
        var captured=coordinator.DecisionScores;
        var decision=coordinator.LastDecision;
        var leisure=captured.Single(row=>row.Availability.Activity==TamagochiActivity.Leisure);
        pet.Swim=3266;pet.Fly=3266;
        check(coordinator.Evaluate(pet,options).Single(row=>row.Availability.Activity==TamagochiActivity.Leisure).Score==leisure.Score,
            "Physical training does not alter category preference for the same feasible options");
        int draws=choiceRandom.Draws;
        for(int i=0;i<120;i++)
        {
            coordinator.Advance(1f/60);
            coordinator.ShouldInterrupt(pet,options);
            TamagochiStateDiagnostics.Capture(pet);
        }
        check(draws==choiceRandom.Draws && ReferenceEquals(captured,coordinator.DecisionScores) &&
              decision==coordinator.LastDecision && JsonSerializer.Serialize(pet.Personality)==traitsBefore,
            "Frame updates and diagnostic export preserve draws, selected snapshot and innate traits");
        pet.Personality=pet.Personality.Copy();pet.Personality.Curious=-100;
        check(coordinator.Evaluate(pet,options).Single(row=>row.Availability.Activity==TamagochiActivity.Leisure).Score<leisure.Score &&
              ReferenceEquals(captured,coordinator.DecisionScores),"Editor replacement affects future evaluations while previous decision stays frozen");
    }
}
