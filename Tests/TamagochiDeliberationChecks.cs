using System;
using System.Text.Json;
using Mori;

internal static class TamagochiDeliberationChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var context=new TamagochiDeliberationContext("crossing","Compare routes",1,0,0,.7f,.45f,3);
        var tamagochi=new PetState { Energy=85,Initiative=250,Intelligence=0 };
        var baseline=TamagochiDecisionEngine.Deliberate(tamagochi,context);
        tamagochi.Intelligence=990;
        check(TamagochiDecisionEngine.Deliberate(tamagochi,context)==baseline,"Intelligence leaves fixed-context duration identical");
        tamagochi.Initiative=950;
        check(TamagochiDecisionEngine.Deliberate(tamagochi,context).Seconds<baseline.Seconds,"Initiative reduces hesitation");
        var energetic=TamagochiDecisionEngine.Deliberate(tamagochi,context);
        tamagochi.Personality=new TamagochiPersonality { Energetic=100,Carefree=100 };
        check(TamagochiDecisionEngine.Deliberate(tamagochi,context).Seconds<energetic.Seconds,"Traits affect hesitation");
        check(TamagochiDecisionEngine.Deliberate(tamagochi,context with { PerceivedRisk=.9f }).Seconds>
            TamagochiDecisionEngine.Deliberate(tamagochi,context with { PerceivedRisk=.1f }).Seconds,"Perceived risk adds time");
        check(TamagochiDecisionEngine.Deliberate(tamagochi,context with { Novelty=.1f,Familiarity=.9f,Experience=.4f }).Seconds<
            TamagochiDecisionEngine.Deliberate(tamagochi,context with { Experience=-.4f }).Seconds,"Familiar success shortens deliberation");
        var owner=new object();
        var routine=TamagochiDecisionEngine.Deliberate(tamagochi,new("eat","Familiar fruit",.05f,.95f,0,.05f,.05f,1));
        TamagochiDecisionEngine.BeginThought(tamagochi,owner,routine);
        check(routine.Seconds==0 && TamagochiDecisionEngine.AdvanceThought(tamagochi,owner,0) &&
            tamagochi.Deliberation?.State=="Direct","Routine action needs neither a thought tick nor a pose");

        foreach (int hz in new[]{20,60,144})
        {
            float step=1f/hz;
            double elapsed=0;
            TamagochiDecisionEngine.BeginThought(tamagochi,owner,baseline);
            do
            {
                var snapshot=tamagochi.Deliberation;
                _=JsonSerializer.Serialize(snapshot);
                checkSnapshot(snapshot);
                elapsed+=step;
            } while(!TamagochiDecisionEngine.AdvanceThought(tamagochi,owner,step));
            check(elapsed>=baseline.Seconds-.00002 && elapsed<=baseline.Seconds+step+.00002 &&
                tamagochi.Deliberation?.State=="Resolved","Resolution is within one fixed simulation step");
            var resolved=tamagochi.Deliberation;
            TamagochiDecisionEngine.AdvanceThought(tamagochi,owner,60);
            check(ReferenceEquals(tamagochi.Deliberation,resolved),"Repeated execution ticks cannot restart thought");
        }
        TamagochiDecisionEngine.BeginThought(tamagochi,owner,baseline);
        TamagochiDecisionEngine.CancelThought(tamagochi,owner,"Goal unavailable");
        check(tamagochi.Deliberation is {State:"Cancelled",Remaining:0,EndReason:"Goal unavailable"} &&
            TamagochiDecisionEngine.AdvanceThought(tamagochi,owner,1),"Cancellation records reason and clears the timer");
        check(!JsonSerializer.Serialize(tamagochi).Contains("\"Deliberation\""),"Deliberation is runtime only");
        void checkSnapshot(TamagochiDeliberationSnapshot? snapshot)
        {
            if(!ReferenceEquals(snapshot,tamagochi.Deliberation) || snapshot?.Profile!=baseline)
                throw new InvalidOperationException("A diagnostic read changed the active plan");
        }
    }
}
