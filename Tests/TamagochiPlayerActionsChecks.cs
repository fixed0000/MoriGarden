using System;
using System.Linq;
using Mori;

// FIX.U7B deterministic checks: the player's call walks in every context (one running rule), the pace
// is the published TamagochiWalkingPace for Mori, residents and companions alike, and the expedition list is
// built from the garden's residents (hatched, able to act, one entry per id).
internal static class TamagochiPlayerActionsChecks
{
    internal static void Run(Action<bool,string> check)
    {
        float[] distances={0,3,7,7.01f,8,15,40};
        check(distances.All(d=>!TamagochiPlayerCall.Runs(TamagochiActionContext.Garden,true,false,d) && !TamagochiPlayerCall.Runs(TamagochiActionContext.Expedition,true,true,d)),
            "answering the call never runs, in the garden or on an expedition, at any distance");
        check(distances.All(d=>!TamagochiPlayerCall.Runs(TamagochiActionContext.Garden,false,true,d)),"nothing in the garden runs through the call rule");
        check(distances.All(d=>TamagochiPlayerCall.Runs(TamagochiActionContext.Expedition,false,true,d)==(d>TamagochiPlayerCall.FollowRunDistance)),
            "an expedition's travelling-together follow (not the call) keeps its run beyond 7 m");
        check(!TamagochiPlayerCall.Runs(TamagochiActionContext.Expedition,false,false,40),"no follow, no run");

        // The same Run/RunAbility answers at the same pace in both contexts: the walking pace.
        var profiles=new[]{(57,17),(188,57),(1320,400),(3266,990),(40,0)};
        check(profiles.All(p=>
        {
            bool garden=TamagochiPlayerCall.Runs(TamagochiActionContext.Garden,true,false,15),expedition=TamagochiPlayerCall.Runs(TamagochiActionContext.Expedition,true,true,15);
            return Math.Abs(TamagochiPlayerCall.Pace(p.Item1,p.Item2,garden)-TamagochiPlayerCall.Pace(p.Item1,p.Item2,expedition))<1e-6f &&
                Math.Abs(TamagochiPlayerCall.Pace(p.Item1,p.Item2,expedition)-TamagochiWalkingPace.Evaluate(p.Item1,p.Item2,false))<1e-6f;
        }),"answer pace is identical in the garden and on an expedition and equals the published walking pace");
        // The published formulas are untouched (spot values of TamagochiWalkingPace).
        check(Math.Abs(TamagochiWalkingPace.Evaluate(400,400,true)-(2.2f+400*.0042f))<1e-5f && Math.Abs(TamagochiWalkingPace.Evaluate(400,400,false)-(.95f+400*.0042f))<1e-5f &&
            Math.Abs(TamagochiWalkingPace.Evaluate(40,100,false)-(.38f+100*.003f))<1e-5f && TamagochiWalkingPace.Sprints(400,650,3.15f) && !TamagochiWalkingPace.Sprints(400,649,5),
            "TamagochiWalkingPace values and the sprint rule are unchanged");

        // The expedition list is the garden's residents.
        var root=new PetState{Name="Mori",Energy=80};root.GardenEggs.Clear();
        PetState Tamagochi(string n)=>new(){Name=n,Energy=80};
        root.GardenEggs.Add(new(){Id="a",Hatched=true,Color="White",Tamagochi=Tamagochi("A")});
        root.GardenEggs.Add(new(){Id="b",Hatched=true,Color="Black",Tamagochi=Tamagochi("B")});
        root.GardenEggs.Add(new(){Id="egg",Hatched=false,Color="Blue",Tamagochi=PetState.NewEgg()});
        root.GardenEggs.Add(new(){Id="a",Hatched=true,Color="White",Tamagochi=Tamagochi("A copy")});
        root.GardenEggs.Add(new(){Id=" ",Hatched=true,Color="Green",Tamagochi=Tamagochi("Blank")});
        var list=ExpeditionRoster.Available(root).Select(p=>p.Id).ToArray();
        check(list.SequenceEqual(new[]{"main","a","b"}),$"the expedition list: Mori and the hatched residents able to act, once per id ({string.Join(",",list)})");
        check(ExpeditionRoster.Available(root).Single(p=>p.Id=="a").Color=="White" && ReferenceEquals(ExpeditionRoster.Available(root).Single(p=>p.Id=="a").State,root.GardenEggs[0].Tamagochi),
            "a listed Tamagochi is the garden record's own state and colour (no copy)");
        check(ExpeditionRoster.Resolve(root,new[]{"egg","b","b","main","ghost"}).SequenceEqual(new[]{"b","main"}),"a team is resolved from the same list (no eggs, no unknown ids, no duplicates)");
    }
}
