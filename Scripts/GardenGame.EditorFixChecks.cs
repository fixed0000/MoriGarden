using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool editorFixStarted;
    private async void RunEditorFixChecks()
    {
        if(editorFixStarted)return;editorFixStarted=true;
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_FIX_INPUT");
            if(!File.Exists(input))throw new Exception("A copied input profile is required");
            string dir=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(dir);int checks=0;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("EDITOR_FIX: "+text);}
            pet=SaveStore.Load(input,out _);mainActivity=null;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            friend.Visible=true;friendArt.QueueFree();friendArt=BuildLifeArt();player.Position=new(40,0,30);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var originalIds=pet.GardenEggs.Select(e=>e.Id).Prepend("main").ToArray();int count=pet.GardenEggs.Count;
            string Traits()=>JsonSerializer.Serialize(new[]{pet}.Concat(pet.GardenEggs.Where(e=>e.Tamagochi!=null && originalIds.Contains(e.Id)).Select(e=>e.Tamagochi!)).Select(p=>p.Personality));string traits=Traits();
            editor=new TamagochiEditorBridge(dir);
            void Poll(){editorClock=1;PollTamagochiEditor(0);}
            JsonNode Snapshot()=>JsonNode.Parse(File.ReadAllText(Path.Combine(dir,"tamagochi-editor-state.json")))!;
            void Send(string id,JsonObject request)
            {request["session"]=Snapshot()["session"]!.DeepClone();request["id"]=id;File.WriteAllText(Path.Combine(dir,"tamagochi-editor-request.json"),request.ToJsonString());Poll();}
            Poll();
            int slot=GardenTamagochiSlots.Capture(pet).Last(s=>s.Id==null).Index;
            Send("create-test-tamagochi",new(){["create"]=new JsonObject{["slot"]=slot,["kind"]="tamagochi"}});
            string created=editor.CreatedId!;
            Check(pet.GardenEggs.Count==count+1 && GardenTamagochiSlots.Capture(pet)[slot].Id==created && world.GetChildren().OfType<GardenEgg>().Count(e=>e.Data.Id==created)==1,"real editor creation spawns exactly one Tamagochi in the selected free slot");
            Send("edit-created-tamagochi",new(){["target"]=created,["patch"]=new JsonObject{["Fullness"]=79}});
            Check(pet.GardenEggs.Single(e=>e.Id==created).Tamagochi!.Fullness==79,"created Tamagochi is editable through the real bridge");
            int eggSlot=GardenTamagochiSlots.Capture(pet).Last(s=>s.Id==null).Index;
            Send("create-test-egg",new(){["create"]=new JsonObject{["slot"]=eggSlot,["kind"]="egg"}});
            string eggId=editor.CreatedId!;
            Save();var saved=SaveStore.Load(savePath,out _);
            Check(GardenTamagochiSlots.Capture(saved)[slot].Id==created && GardenTamagochiSlots.Capture(saved)[eggSlot].Id==eggId && saved.GardenEggs.Single(e=>e.Id==created).Tamagochi!.Fullness==79,"actual save/load preserves chosen slots, new pet, egg and edited value");
            var distances=new System.Collections.Generic.Dictionary<int,float>();
            var phases=new System.Collections.Generic.Dictionary<int,float>();
            var phaseField=typeof(ImportedTamagochi).GetField("stridePhase",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
            foreach(int points in new[]{49,50,51,100,200,400})
            {
                var state=new PetState{GardenEggs=new()};state.InitializeFreshStatistics();state.Stat("Run").Level=1;state.Stat("Run").Points=points;
                var motion=new TamagochiMotion();friend.Position=new(20,0,14);friend.Rotation=new(0,Mathf.Pi/2,0);
                ImportedTamagochi.ApplyDevelopment(friendArt,state);ImportedTamagochi.MovePose(friendArt,0,false,false,false,false,false,false);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);var start=friend.Position;
                float beforePhase=(float)phaseField.GetValue(friendArt)!;
                for(int f=0;f<60;f++){bool moved=motion.Step(friend,Vector3.Right*3,state,false,false,1f/60,false,out _);ImportedTamagochi.MovePose(friendArt,0,moved,false,false,false,false,false);}
                distances[points]=FlatDistance(start,friend.Position);
                phases[points]=(float)phaseField.GetValue(friendArt)!-beforePhase;
            }
            GD.Print("PACE_MEASUREMENTS: "+JsonSerializer.Serialize(distances));
            Check(Math.Abs(distances[49]-distances[50])<.01f && distances[50]<.5f && distances[100]<distances[200] && distances[200]<distances[400],"real movement is slow near the crawl threshold and grows smoothly with Run");
            Check(phases[50]>0 && Math.Abs(phases[50]/distances[50]-phases[200]/distances[200])<.02f,"actual step cadence follows distance, not fixed animation time");
            var tree=new FruitTree{Position=new(24,0,14)};world.AddChild(tree);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            foreach(bool atTree in new[]{false,true})
            {
                var egg=atTree ? world.GetChildren().OfType<GardenEgg>().Single(e=>e.Data.Id==eggId) : new GardenEgg{Data=new GardenEggState(),Position=new(20,.8f,20)};
                if(!atTree)world.AddChild(egg);else egg.Position=new(22,1,14);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                egg.Release(atTree ? Vector3.Right*6 : Vector3.Down*3,true);
                for(int f=0;f<100 && !egg.Data.Hatched;f++)egg.Advance(.02f);
                float impactY=egg.Position.Y;egg.Advance(.05f);
                Check(egg.Data.Hatched && egg.Tamagochi!.CanAct && egg.InFlight && egg.Position.Y>impactY+.01f,"resident egg cracks and emerges on "+(atTree ? "actual tree trunk" : "ground"));
                if(!atTree)egg.Free();
            }
            foreach(bool atTree in new[]{false,true})
            {
                pet.IsEgg=true;pet.EggSeconds=28;friendArt.QueueFree();friendArt=BuildLifeArt();friend.Position=atTree ? new(22,1,14) : new(20,.8f,20);
                moriInFlight=tossedMori=true;throwVelocity=atTree ? Vector3.Right*6 : Vector3.Down*3;carrying=false;
                for(int f=0;f<100 && pet.IsEgg;f++)MoveFriend(.02f);
                float impactY=friend.Position.Y;MoveFriend(.05f);
                Check(!pet.IsEgg && moriInFlight && friend.Position.Y>impactY+.01f,"primary egg also cracks and emerges on "+(atTree ? "tree" : "ground"));
                moriInFlight=tossedMori=false;
            }
            Save();saved=SaveStore.Load(savePath,out _);
            Check(originalIds.All(id=>id=="main" || saved.GardenEggs.Any(e=>e.Id==id)) && Traits()==traits,"all original IDs and innate personalities survive creation and hatching checks");
            if(OS.GetCmdlineUserArgs().Contains("--editor-fixes-live"))
            {
                Poll();File.WriteAllText(Path.Combine(dir,"live-ready.json"),"{}");
                for(int n=0;n<150 && !File.Exists(Path.Combine(dir,"live-done.json"));n++)
                {await ToSignal(GetTree().CreateTimer(.1),SceneTreeTimer.SignalName.Timeout);Poll();}
                Check(File.Exists(Path.Combine(dir,"live-done.json")) && JsonNode.Parse(File.ReadAllText(Path.Combine(dir,"live-done.json")))!["passed"]!.GetValue<bool>(),"actual Tk Create Tamagochi button, subsequent edit and game save succeed together");
            }
            File.WriteAllText(Path.Combine(dir,"editor-fixes-check.json"),JsonSerializer.Serialize(new{passed=true,checks,created,slot,eggId,eggSlot,distances}));
            GD.Print("EDITOR_FIXES_SCENE_OK");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("EDITOR_FIXES_SCENE_FAILED: "+e);GetTree().Quit(1);}
    }
}
