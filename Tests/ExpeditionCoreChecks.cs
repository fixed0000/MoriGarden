using System;
using System.Linq;
using System.Text.Json;
using Mori;

internal static class ExpeditionCoreChecks
{
    private sealed class EdgeRandom(double value) : Random
    {
        public override double NextDouble() => value;
    }

    internal static void Run(Action<bool,string> check)
    {
        var pet=new PetState { Energy=12,Fullness=80 };
        var intent=ExpeditionDecisions.Choose(pet,true,new EdgeRandom(0),true,true,false,out var tired);
        check(intent==ExpeditionIntent.Sleep && tired.Options.Single(r=>r.Option.ActionId=="Explore").FinalScore==0,
            "Critical fatigue beats optional activity on a safe surface");
        intent=ExpeditionDecisions.Choose(pet,true,new EdgeRandom(0),false,false,false,out var unsafeRest);
        check(intent==ExpeditionIntent.Observe && unsafeRest.Options.Single(r=>r.Option.ActionId=="Sleep").FinalScore==0,
            "A critical need cannot create a safe resting surface");
        var hungry=new PetState { Energy=90,Fullness=3 };
        ExpeditionDecisions.Choose(hungry,true,new EdgeRandom(.5),true,false,false,out var hunger);
        check(hunger.Options.All(row=>row.FinalScore==0 || row.Option.ActionId is "Rest" or "Observe"),
            "Critical hunger suspends optional work without inventing expedition food");

        var curious=new PetState { Curiosity=70,Initiative=600,Energy=80,Fullness=80 };
        var flower=new DiscoveryDefinition("test/fern",DiscoveryKind.Plant,new(0,0,0),10,1,DiscoveryReaction.Inspect);
        var memory=new DiscoveryMemory();
        var planned=DiscoveryDecisions.Choose(flower,curious,memory,0,new EdgeRandom(.99999999),assessmentRandom:new Random(13));
        var same=DiscoveryDecisions.Choose(flower,curious,memory,0,new EdgeRandom(.99999999),assessmentRandom:new Random(13));
        check(planned.Choice==DiscoveryChoice.Approach && planned.Thought==same.Thought &&
            JsonSerializer.Serialize(planned.Decision)==JsonSerializer.Serialize(same.Decision),"Discovery selection and estimates are reproducible");
        var blocked=DiscoveryDecisions.Choose(flower,curious,memory,0,new EdgeRandom(.99999999),safeApproach:false);
        check(blocked.Choice==DiscoveryChoice.Observe && blocked.Decision!.Options.Last().Assessment==null &&
            blocked.Decision.Options.Last().FinalScore==0,"An unreachable discovery can still be observed");
        var row=planned.Decision!.Options.Last();
        check(planned.Thought.Context.PerceivedRisk==row.Assessment!.Risk &&
            planned.Thought.Context.Difficulty==row.Assessment.Difficulty,"Thought consumes the selected estimate");
        var owner=new object();
        TamagochiDecisionEngine.BeginThought(curious,owner,planned.Thought);
        var diagnostic=JsonSerializer.Serialize(planned.Decision);
        TamagochiDecisionEngine.AdvanceThought(curious,owner,10);
        check(planned.Choice==DiscoveryChoice.Approach && curious.Deliberation?.State=="Resolved" &&
            diagnostic==JsonSerializer.Serialize(planned.Decision),"Resolution and diagnostics keep the committed action and assessment");

        var unavailable=TamagochiDecisionEngine.Evaluate(new("blocked",null,TamagochiFeasibility.Unavailable,"No landing",0),new(10,10,10));
        var zero=TamagochiDecisionEngine.Evaluate(new("zero",null,TamagochiFeasibility.Routine,"Allowed",0),new(0,0,0));
        var positive=TamagochiDecisionEngine.Evaluate(new("positive",null,TamagochiFeasibility.Routine,"Allowed",0),new(.5f,0,0));
        check(TamagochiDecisionEngine.PickWeighted(Array.Empty<TamagochiOptionScore>(),new EdgeRandom(0))==null &&
            TamagochiDecisionEngine.PickWeighted(new[]{unavailable,zero},new EdgeRandom(.5))==null &&
            TamagochiDecisionEngine.PickWeighted(new[]{zero,positive,unavailable},new EdgeRandom(0))==positive &&
            TamagochiDecisionEngine.PickWeighted(new[]{zero,positive,unavailable},new EdgeRandom(Math.BitDecrement(1d)))==positive,
            "Empty, zero and endpoint draws cannot choose a zero-weight or unavailable row");
    }
}
