using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mori;

internal static class EditorFixChecks
{
    internal static void Run(Action<bool,string> check)
    {
        float Pace(int points)=>ChaoWalkingPace.Evaluate(points,ChaoStatistics.Ability(points),false);
        check(Math.Abs(Pace(49)-Pace(50))<.005f && Math.Abs(Pace(50)-Pace(51))<.005f,"Walking crosses crawl threshold without a speed jump");
        check(Pace(50)<.5f && Pace(100)<.6f && Pace(200)>Pace(100) && Pace(400)>Pace(200),"New walkers are slow and progress gradually with Run");
        check(Enumerable.Range(0,3266).All(i=>Pace(i+1)>=Pace(i)) && Math.Abs(Pace(400)-(.95f+ChaoStatistics.Ability(400)*.0042f))<.0001f,"Walking pace is monotonic and mature pace preserved");
        check(EggImpact.Breaks(true,3) && !EggImpact.Breaks(false,8) && !EggImpact.Breaks(true,.3f),"Only a thrown egg's solid impact cracks the shell");
        var root=new PetState();root.GardenEggs.Clear();root.EnsureStatisticsTree();root.GardenEggs.Add(new(){Id="original",Hatched=true,Chao=new PetState{GardenEggs=new()}});
        SaveIntegrity.Validate(root);
        string original=JsonSerializer.Serialize(root);var slots=GardenChaoSlots.Capture(root);
        check(slots.Length==12 && slots[0].Id=="original" && slots[8].Id==null && original==JsonSerializer.Serialize(root),"Slot display is bounded, legacy-compatible and read-only");
        var created=GardenChaoSlots.Create(root,8,"chao");root.GardenEggs.Add(created);
        check(created.Slot==8 && created.Id!="original" && created.Chao!.CanAct && GardenChaoSlots.Capture(root)[8].Id==created.Id,"New Chao occupies exact free slot with its own identity");
        bool refused=false;try{GardenChaoSlots.Create(root,8,"egg");}catch(ArgumentException){refused=true;}check(refused,"Occupied slot cannot be overwritten");
        var egg=GardenChaoSlots.Create(root,4,"egg");root.GardenEggs.Add(egg);check(!egg.Hatched && egg.Chao!.IsEgg,"New Egg has canonical editable state");
        string dir=Path.Combine(Path.GetTempPath(),"MoriEditorFix-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try
        {
            string file=Path.Combine(dir,"pet.json");SaveStore.Save(file,root);var loaded=SaveStore.Load(file,out _);
            check(loaded.GardenEggs.Count==3 && GardenChaoSlots.Capture(loaded)[8].Id==created.Id && GardenChaoSlots.Capture(loaded)[4].Id==egg.Id,"Save/load preserves chosen slots, eggs and IDs");
            var roster=new System.Collections.Generic.Dictionary<string,PetState>{{"main",loaded}};foreach(var e in loaded.GardenEggs)roster[e.Id]=e.Chao!;
            var bridge=new ChaoEditorBridge(dir);bridge.Poll(roster,true);var snapshot=JsonNode.Parse(File.ReadAllText(Path.Combine(dir,"chao-editor-state.json")))!;
            string Request(string id,int slot)=>new JsonObject{["session"]=snapshot["session"]!.DeepClone(),["id"]=id,["create"]=new JsonObject{["slot"]=slot,["kind"]="chao"}}.ToJsonString();
            File.WriteAllText(Path.Combine(dir,"chao-editor-request.json"),Request("create-one",9));var result=bridge.Poll(roster,true);string newId=bridge.CreatedId!;
            check(result!=null && result.GardenEggs.Count==4 && GardenChaoSlots.Capture(result)[9].Id==newId,"Actual bridge request creates exactly one chosen slot");
            check(bridge.Poll(roster,true)==null && roster["main"].GardenEggs.Count==4 && bridge.CreatedId==newId,"Repeated poll cannot duplicate creation and acknowledgement remains visible");
            File.WriteAllText(Path.Combine(dir,"chao-editor-request.json"),Request("occupied",9));check(bridge.Poll(roster,true)==null && roster["main"].GardenEggs.Count==4,"Server rejects a stale occupied-slot request");
            for(int i=0;i<12;i++)if(GardenChaoSlots.Capture(root)[i].Id==null)root.GardenEggs.Add(GardenChaoSlots.Create(root,i,"egg"));
            bool full=false;try{GardenChaoSlots.Create(root,11,"chao");}catch(ArgumentException){full=true;}check(full && root.GardenEggs.Count==12,"Full garden has no creation slot");
        }
        finally{Directory.Delete(dir,true);}
    }
}
