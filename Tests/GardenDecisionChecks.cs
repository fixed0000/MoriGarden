using System;
using System.Linq;
using System.Text.Json;
using Mori;

internal static class GardenDecisionChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var unavailable=new ChaoOption("Unavailable",null,ChaoFeasibility.Unavailable,"Blocked route",0);
        var eligible=unavailable with { Feasibility=ChaoFeasibility.Routine };
        check(ChaoDecisionEngine.Probability(unavailable,.65f,.15f,.85f)==0 &&
            ChaoDecisionEngine.Probability(eligible,.65f,.15f,.85f)==.65f &&
            !ChaoDecisionEngine.PassesProbability(.5,.5),"Absolute chance retains its own scale and cannot bypass a gate");
        var rows=new[]{
            ChaoDecisionEngine.Evaluate(unavailable,new(1,0,0)),
            ChaoDecisionEngine.Evaluate(eligible,new(0,0,0)),
            ChaoDecisionEngine.Evaluate(eligible,new(.5f,0,0))};
        check(ChaoDecisionEngine.PickRelative(rows,r=>r.FinalScore,()=>0)==rows[2] &&
            ChaoDecisionEngine.PickRelative(rows,r=>r.FinalScore,()=>Math.BitDecrement(1d))==rows[2] &&
            ChaoDecisionEngine.PickRelative(Array.Empty<ChaoOptionScore>(),r=>r.FinalScore,()=>0)==null,
            "Relative draws handle empty options and exclude zero or unavailable rows at endpoints");

        var p=new PetState { Personality=new ChaoPersonality { Skillful=85,Curious=40,Chatty=100 } };
        var autonomy=ChaoToyAutonomy.For(p);autonomy.Bind("garden-core");
        check(autonomy.ChooseBallVariant(p,false,false)==null &&
            autonomy.ChooseBallVariant(p,true,false)==BallVariant.Ground &&
            autonomy.ChooseBallVariant(p,false,true)==BallVariant.Toss,"Ball variants respect all three asymmetric space cases");
        int toss=Enumerable.Range(0,200).Count(_=>autonomy.ChooseBallVariant(p,true,true)==BallVariant.Toss);
        check(toss>30 && toss<190,"Both ball variants can be chosen when both fit");
        var cloned=new PetState { Personality=p.Personality!.Copy() };
        var independent=ChaoToyAutonomy.For(cloned);independent.Bind("garden-core");
        check(Enumerable.Range(0,200).Count(_=>independent.ChooseBallVariant(cloned,true,true)==BallVariant.Toss)==toss,
            "Physical gate, direct selection and diagnostics consume no variant random draws");

        var social=ChaoSocialActivityChoice.Order(p,Enum.GetValues<ChaoSocialActivityKind>(),new Random(4));
        check(social.Count==3 && social.Distinct().Count()==3 &&
            ChaoSocialActivityChoice.Order(p,Array.Empty<ChaoSocialActivityKind>(),new Random(4)).Count==0,
            "Social fallback is a bounded weighted order without replacement");
        var kinds=Enum.GetValues<ChaoSocialActivityKind>();
        var weights=ChaoSocialActivityChoice.Evaluate(p,kinds);
        const int draws=12000;
        var random=new Random(463);
        var counts=kinds.ToDictionary(kind=>kind,_=>0);
        for(int i=0;i<draws;i++)counts[ChaoSocialActivityChoice.Order(p,kinds,random)[0]]++;
        float total=weights.Sum(row=>row.Weight);
        check(weights.All(row=>Math.Abs(counts[row.Kind]/(double)draws-row.Weight/total)<.016),
            "The first social option follows the relative weights over 12000 deterministic draws");
        var before=JsonSerializer.Serialize(p.GardenDecisionDiagnostics());
        var copy=new PetState();
        copy.KeepCurrentRuntimeFrom(p);
        check(before==JsonSerializer.Serialize(copy.GardenDecisionDiagnostics()) &&
            !JsonSerializer.Serialize(p).Contains("Ball session variant",StringComparison.Ordinal),
            "Decision diagnostics survive rebind and are excluded from persistent state");
    }
}
