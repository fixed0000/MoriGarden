using System;
using System.Text.Json;
using Mori;

internal static class ChaoDeliberationChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var context=new ChaoDeliberationContext("crossing","Compare routes",1,0,0,.7f,.45f,3);
        var chao=new PetState { Energy=85,Initiative=250,Intelligence=0 };
        var baseline=ChaoDecisionEngine.Deliberate(chao,context);
        chao.Intelligence=990;
        check(ChaoDecisionEngine.Deliberate(chao,context)==baseline,"Intelligence leaves fixed-context duration identical");
        chao.Initiative=950;
        check(ChaoDecisionEngine.Deliberate(chao,context).Seconds<baseline.Seconds,"Initiative reduces hesitation");
        var energetic=ChaoDecisionEngine.Deliberate(chao,context);
        chao.Personality=new ChaoPersonality { Energetic=100,Carefree=100 };
        check(ChaoDecisionEngine.Deliberate(chao,context).Seconds<energetic.Seconds,"Traits affect hesitation");
        check(ChaoDecisionEngine.Deliberate(chao,context with { PerceivedRisk=.9f }).Seconds>
            ChaoDecisionEngine.Deliberate(chao,context with { PerceivedRisk=.1f }).Seconds,"Perceived risk adds time");
        check(ChaoDecisionEngine.Deliberate(chao,context with { Novelty=.1f,Familiarity=.9f,Experience=.4f }).Seconds<
            ChaoDecisionEngine.Deliberate(chao,context with { Experience=-.4f }).Seconds,"Familiar success shortens deliberation");
        var owner=new object();
        var routine=ChaoDecisionEngine.Deliberate(chao,new("eat","Familiar fruit",.05f,.95f,0,.05f,.05f,1));
        ChaoDecisionEngine.BeginThought(chao,owner,routine);
        check(routine.Seconds==0 && ChaoDecisionEngine.AdvanceThought(chao,owner,0) &&
            chao.Deliberation?.State=="Direct","Routine action needs neither a thought tick nor a pose");

        foreach (int hz in new[]{20,60,144})
        {
            float step=1f/hz;
            double elapsed=0;
            ChaoDecisionEngine.BeginThought(chao,owner,baseline);
            do
            {
                var snapshot=chao.Deliberation;
                _=JsonSerializer.Serialize(snapshot);
                checkSnapshot(snapshot);
                elapsed+=step;
            } while(!ChaoDecisionEngine.AdvanceThought(chao,owner,step));
            check(elapsed>=baseline.Seconds-.00002 && elapsed<=baseline.Seconds+step+.00002 &&
                chao.Deliberation?.State=="Resolved","Resolution is within one fixed simulation step");
            var resolved=chao.Deliberation;
            ChaoDecisionEngine.AdvanceThought(chao,owner,60);
            check(ReferenceEquals(chao.Deliberation,resolved),"Repeated execution ticks cannot restart thought");
        }
        ChaoDecisionEngine.BeginThought(chao,owner,baseline);
        ChaoDecisionEngine.CancelThought(chao,owner,"Goal unavailable");
        check(chao.Deliberation is {State:"Cancelled",Remaining:0,EndReason:"Goal unavailable"} &&
            ChaoDecisionEngine.AdvanceThought(chao,owner,1),"Cancellation records reason and clears the timer");
        check(!JsonSerializer.Serialize(chao).Contains("\"Deliberation\""),"Deliberation is runtime only");
        void checkSnapshot(ChaoDeliberationSnapshot? snapshot)
        {
            if(!ReferenceEquals(snapshot,chao.Deliberation) || snapshot?.Profile!=baseline)
                throw new InvalidOperationException("A diagnostic read changed the active plan");
        }
    }
}
