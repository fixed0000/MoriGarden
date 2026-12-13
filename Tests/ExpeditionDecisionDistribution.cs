using System;
using Mori;

internal static class ExpeditionDecisionDistribution
{
    internal static string Run()
    {
        var profiles=new[]{
            new PetState { Energy=85,Curiosity=85,Initiative=850,Sociability=80,Bond=85 },
            new PetState { Energy=75,Curiosity=-75,Initiative=120,Sociability=10,Bond=60 },
            new PetState { Energy=30,Curiosity=0,Initiative=495,Sociability=50,Bond=50 }};
        var item=new DiscoveryDefinition("fixture/flower",DiscoveryKind.Plant,new(0,0,0),10,1,DiscoveryReaction.Inspect);
        var rows=new System.Collections.Generic.List<string>();
        for(int i=0;i<profiles.Length;i++)
        {
            var state=profiles[i];var memory=new DiscoveryMemory();var rng=new Random(31415);
            var expedition=new int[7];var discovery=new int[3];
            for(int n=0;n<12000;n++)
            {
                expedition[(int)ExpeditionDecisions.Choose(state,true,rng)]++;
                discovery[(int)DiscoveryDecisions.Choose(item,state,memory,0,rng).Choice]++;
            }
            rows.Add($"Profile {i}: expedition {string.Join(',',expedition)} discovery {string.Join(',',discovery)}");
        }
        return string.Join(Environment.NewLine,rows);
    }
}
