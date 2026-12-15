using System;
using System.Linq;
using Mori;

// FIX.U7B deterministic checks: the player's call walks in every context (one running rule), the pace
// is the published ChaoWalkingPace for Mori, residents and companions alike, and the expedition list is
// built from the garden's residents (hatched, able to act, one entry per id).
internal static class ChaoPlayerActionsChecks
{
    internal static void Run(Action<bool,string> check)
    {
        float[] distances={0,3,7,7.01f,8,15,40};
        check(distances.All(d=>!ChaoPlayerCall.Runs(ChaoActionContext.Garden,true,false,d) && !ChaoPlayerCall.Runs(ChaoActionContext.Expedition,true,true,d)),
            "answering the call never runs, in the garden or on an expedition, at any distance");
        check(distances.All(d=>!ChaoPlayerCall.Runs(ChaoActionContext.Garden,false,true,d)),"nothing in the garden runs through the call rule");
        check(distances.All(d=>ChaoPlayerCall.Runs(ChaoActionContext.Expedition,false,true,d)==(d>ChaoPlayerCall.FollowRunDistance)),
            "an expedition's travelling-together follow (not the call) keeps its run beyond 7 m");
        check(!ChaoPlayerCall.Runs(ChaoActionContext.Expedition,false,false,40),"no follow, no run");

        // The same Run/RunAbility answers at the same pace in both contexts: the walking pace.
        var profiles=new[]{(57,17),(188,57),(1320,400),(3266,990),(40,0)};
        check(profiles.All(p=>
        {
            bool garden=ChaoPlayerCall.Runs(ChaoActionContext.Garden,true,false,15),expedition=ChaoPlayerCall.Runs(ChaoActionContext.Expedition,true,true,15);
            return Math.Abs(ChaoPlayerCall.Pace(p.Item1,p.Item2,garden)-ChaoPlayerCall.Pace(p.Item1,p.Item2,expedition))<1e-6f &&
                Math.Abs(ChaoPlayerCall.Pace(p.Item1,p.Item2,expedition)-ChaoWalkingPace.Evaluate(p.Item1,p.Item2,false))<1e-6f;
        }),"answer pace is identical in the garden and on an expedition and equals the published walking pace");
        // The published formulas are untouched (spot values of ChaoWalkingPace).
        check(Math.Abs(ChaoWalkingPace.Evaluate(400,400,true)-(2.2f+400*.0042f))<1e-5f && Math.Abs(ChaoWalkingPace.Evaluate(400,400,false)-(.95f+400*.0042f))<1e-5f &&
            Math.Abs(ChaoWalkingPace.Evaluate(40,100,false)-(.38f+100*.003f))<1e-5f && ChaoWalkingPace.Sprints(400,650,3.15f) && !ChaoWalkingPace.Sprints(400,649,5),
            "ChaoWalkingPace values and the sprint rule are unchanged");

        // The expedition list is the garden's residents.
        var root=new PetState{Name="Mori",Energy=80};root.GardenEggs.Clear();
        PetState Chao(string n)=>new(){Name=n,Energy=80};
        root.GardenEggs.Add(new(){Id="a",Hatched=true,Color="White",Chao=Chao("A")});
        root.GardenEggs.Add(new(){Id="b",Hatched=true,Color="Black",Chao=Chao("B")});
        root.GardenEggs.Add(new(){Id="egg",Hatched=false,Color="Blue",Chao=PetState.NewEgg()});
        root.GardenEggs.Add(new(){Id="a",Hatched=true,Color="White",Chao=Chao("A copy")});
        root.GardenEggs.Add(new(){Id=" ",Hatched=true,Color="Green",Chao=Chao("Blank")});
        var list=ExpeditionRoster.Available(root).Select(p=>p.Id).ToArray();
        check(list.SequenceEqual(new[]{"main","a","b"}),$"the expedition list: Mori and the hatched residents able to act, once per id ({string.Join(",",list)})");
        check(ExpeditionRoster.Available(root).Single(p=>p.Id=="a").Color=="White" && ReferenceEquals(ExpeditionRoster.Available(root).Single(p=>p.Id=="a").State,root.GardenEggs[0].Chao),
            "a listed Chao is the garden record's own state and colour (no copy)");
        check(ExpeditionRoster.Resolve(root,new[]{"egg","b","b","main","ghost"}).SequenceEqual(new[]{"b","main"}),"a team is resolved from the same list (no eggs, no unknown ids, no duplicates)");
    }
}
