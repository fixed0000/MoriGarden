using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori.Tiny;

// --tiny-check: drives the real 2D scene on a COPY of a MoriGarden save (MORI_TINY_SOURCE) in a test
// folder (MORI_TEST_DIRECTORY), both inside artifacts. Writes tiny-check.txt and screenshots there.
public partial class TinyGardenGame
{
    private bool checkDriving;
    private async void RunCheck()
    {
        checkDriving=true;var log=new StringBuilder();int checks=0,failures=0;
        void Line(string text){GD.Print("TINY_CHECK: "+text);log.AppendLine(text);}
        void Check(bool ok,string text){checks++;if(!ok)failures++;Line((ok ? "PASS " : "FAIL ")+text);}
        string dir=Session!.Directory;
        async Task Frames(int count,float dt=1f/60){for(int i=0;i<count;i++){Advance(dt);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}}
        async Task Shot(string name){await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(Path.Combine(dir,name+".png"));}
        try
        {
            var garden=Session.Garden!;var chao=Chao!;var brain=Brain!;
            Check(!Session.Demo && Session.Writable && Session.Unsaved && !File.Exists(Session.WorkingPath),"A copy of an existing MoriGarden save was loaded; nothing was written yet");
            Line($"Selected '{chao.Name}' id={ChaoId} stage={chao.LifeStage} residents={Session.Residents.Count} bag: {string.Join(", ",FeedableFruit.Select(k=>k+"×"+garden.FruitCount(k)))}");
            string Json(object value)=>JsonSerializer.Serialize(value);
            var others=garden.GardenEggs.Where(e=>e.Id!=ChaoId).ToDictionary(e=>e.Id,e=>Json(e));
            var positions=garden.GardenEggs.ToDictionary(e=>e.Id,e=>(e.X,e.Y,e.Z));string manual=Json(garden.ManualLocation ?? (object)"none");
            string personality=Json(chao.Personality!);int bond=chao.Bond;double age=chao.AgeSeconds;string mainOther=ChaoId=="main" ? "" : Json(SaveStore.Snapshot(garden) is var root ? new{root.Name,root.Bond,root.Fullness,root.Joy,root.Statistics,root.Personality} : null!);

            // 1. Garden and Chao on screen.
            await Frames(40);await Shot("01-garden");
            Check(GetNode("Background") is Sprite2D && GetNode("Pond") is Sprite2D && GetNode("World").GetChildren().Count(n=>n.Name.ToString().StartsWith("Tree"))==2 && GetNode("World").GetChildren().Count(n=>n.Name.ToString().StartsWith("Flower"))>=8 && GetNode("RestSpot") is Sprite2D,"Garden shows grass, pond, two trees, flowers and a rest cushion");
            Check(View!.Visible && View.Sprite.SpriteFrames.GetAnimationNames().Length==TinySprites.States.Length*3+3 && Layout.Walkable(brain.Position),"The selected Chao stands on the lawn with all seven states in three directions");

            // 2. Walking: autonomous for a while, never off the lawn, into the pond or through a trunk.
            bool alwaysWalkable=true;var seen=new HashSet<string>();var anims=new HashSet<string>();float travelled=0;var last=brain.Position;
            brain.Force(TinyAction.Walk,chao,new System.Numerics.Vector2(1000,640));bool shotWalk=false;
            for(int i=0;i<600;i++)
            {
                Advance(1f/30);alwaysWalkable&=Layout.Walkable(brain.Position);seen.Add(brain.Action.ToString());anims.Add(View.Animation);travelled+=System.Numerics.Vector2.Distance(last,brain.Position);last=brain.Position;
                if(i%3==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(!shotWalk && brain.Action==TinyAction.Walk && i>20){shotWalk=true;await Shot("02-walk");}
            }
            Line($"Autonomous 20 s: actions={string.Join(",",seen)} animations={string.Join(",",anims.OrderBy(a=>a))} travelled={travelled:0} px");
            Check(alwaysWalkable && travelled>150 && seen.Contains("Walk") && anims.Any(a=>a.StartsWith("walk_side")),"The Chao picks its own destinations and walks there with the walk animation, staying on walkable ground");
            // Try to walk straight across the pond: it must stop at the shore.
            brain.PlaceAt(new(Layout.PondCentre.X+Layout.PondRadii.X+60,Layout.PondCentre.Y));brain.Force(TinyAction.Walk,chao,new(Layout.PondCentre.X-Layout.PondRadii.X-60,Layout.PondCentre.Y));
            bool dry=true;for(int i=0;i<240;i++){Advance(1f/30);dry&=Layout.Walkable(brain.Position);}
            Check(dry && brain.Position.X>Layout.PondCentre.X,"A walk aimed across the pond stops at the shore instead of crossing the water");
            int bad=0;var test=new TinyChaoBrain(Layout,Layout.RestSpot,11);var simulated=SaveStore.Snapshot(chao);for(int i=0;i<20000;i++){simulated.Tick(.05f,test.Sleeping);test.Update(.05f,simulated);if(!Layout.Walkable(test.Position))bad++;}
            Check(bad==0,"16 minutes of simulated autonomous life never leave the walkable lawn");

            // 3. Rest: sit down, sit, stand up.
            brain.PlaceAt(Layout.RestSpot+new System.Numerics.Vector2(-120,-40));brain.Force(TinyAction.Rest,chao,Layout.RestSpot);
            var stages=new List<string>();bool shotSit=false;
            for(int i=0;i<300 && (brain.Action==TinyAction.Rest || stages.Count==0);i++)
            {
                Advance(1f/30);string s=brain.Action+":"+brain.Stage;if(stages.Count==0 || stages[^1]!=s)stages.Add(s);
                if(i%2==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(!shotSit && brain.Action==TinyAction.Rest && brain.Stage==TinyStage.Doing && brain.StageTime>.5f){shotSit=true;await Shot("03-rest");}
            }
            Line("Rest stages: "+string.Join(" > ",stages));
            Check(stages.Take(3).SequenceEqual(new[]{"Rest:Starting","Rest:Doing","Rest:Ending"}) && brain.Action!=TinyAction.Rest,"Rest has a visible sit-down, a seated rest and a stand-up, then life continues");

            // 4. Sleep when tired: goes to the cushion, sleeps until Energy is restored by PetState.Tick.
            chao.Energy=18;brain.Choose(chao);float lowest=chao.Energy,start=chao.Energy;bool slept=false,shotSleep=false,shotWake=false;var sleepStages=new List<string>();
            for(int i=0;i<2400 && !(slept && brain.Action!=TinyAction.Sleep);i++)
            {
                Advance(1f/30);slept|=brain.Sleeping;lowest=Mathf.Min(lowest,chao.Energy);string s=brain.Action+":"+brain.Stage;if(sleepStages.Count==0 || sleepStages[^1]!=s)sleepStages.Add(s);
                if(i%4==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(!shotSleep && brain.Sleeping && brain.StageTime>1.5f){shotSleep=true;await Shot("04-sleep");}
                if(!shotWake && brain.Action==TinyAction.Sleep && brain.Stage==TinyStage.Ending && brain.StageTime>.15f){shotWake=true;await Shot("05-wake");}
            }
            Line($"Sleep: {string.Join(" > ",sleepStages)}; energy {start:0} -> {chao.Energy:0}; at cushion {System.Numerics.Vector2.Distance(brain.Position,Layout.RestSpot):0} px");
            Check(slept && chao.Energy>=TinyChaoBrain.WakeAtEnergy && brain.Action!=TinyAction.Sleep && sleepStages.Contains("Sleep:Starting") && sleepStages.Contains("Sleep:Ending"),"A tired Chao lies down, sleeps until Energy is restored by the shared rules, wakes visibly and carries on");

            // 5. Pet: one reward per press, even when the press is held.
            await Frames(10);float joy=chao.Joy;bond=chao.Bond;brain.Force(TinyAction.Idle,chao);
            TryPet();for(int i=0;i<90;i++){TryPet();Advance(1f/60);if(i==20)await Shot("06-pet");await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            int afterHold=chao.Bond;ReleasePet();await Frames(70);TryPet();ReleasePet();
            Line($"Pet: Bond {bond} -> held {afterHold} -> second press {chao.Bond}; Joy {joy:0.0} -> {chao.Joy:0.0}; rewarded presses {PetsGiven}");
            Check(afterHold==bond+1 && chao.Bond==bond+2 && PetsGiven==2 && chao.Joy>joy,"Petting uses PetState.Pet once per press; holding the press gives nothing more");

            // 6. Feed: needs a real fruit from the bag; one fruit per meal, eaten in four bites.
            await Frames(80);
            int total=FeedableFruit.Sum(k=>garden.FruitCount(k));string? fixture=null;
            if(total==0)
            {
                Check(FeedProblem()=="No fruit in the bag." && feedButton.Disabled,"With an empty bag Feed is unavailable and no fruit is created");
                // Test fixture only (copied save): put one garden fruit in the bag to exercise eating.
                garden.AddFruit(FruitKinds.Garden,1);fixture="test fixture added 1 Garden Fruit to the copied bag";Line(fixture);
            }
            string kind=FeedableFruit.First(k=>garden.FruitCount(k)>0);int before=garden.FruitCount(kind);
            chao.Fullness=40;float fullness=chao.Fullness,food=chao.EvolutionFoodSeconds;bond=chao.Bond;int care=chao.Care;
            bool fed=Feed(kind);bool again=Feed(kind);int afterOffer=garden.FruitCount(kind);bool shotEat=false;
            for(int i=0;i<600 && brain.FruitKind!=null;i++){Advance(1f/30);if(i%2==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);if(!shotEat && brain.Action==TinyAction.Eat && brain.BitesTaken>=2){shotEat=true;await Shot("07-eat");}}
            float fed24=chao.Fullness-fullness;
            Line($"Feed {kind}: bag {before} -> {afterOffer}; second offer accepted={again}; Fullness {fullness:0.0} -> {chao.Fullness:0.0}; bites={brain.BitesTaken}; Bond {bond}->{chao.Bond}; Care {care}->{chao.Care}; food seconds +{chao.EvolutionFoodSeconds-food:0}");
            Check(fed && !again && afterOffer==before-1 && garden.FruitCount(kind)==before-1,"Feeding takes exactly one fruit from the shared bag; a second offer during the meal is refused");
            Check(brain.BitesTaken==TinyChaoBrain.Bites && fed24>23 && fed24<24.5f && chao.Bond==bond+1 && chao.Care==care+1 && chao.EvolutionFoodSeconds>food,"The meal runs through PetState.FeedBite: four bites, +24 Fullness, development food time, Care and Bond once");

            // 7. Replaceable sprites: a folder with the artist's PNG takes over that picture.
            string artDir=Path.Combine(dir,"art-override");Directory.CreateDirectory(Path.Combine(artDir,"chao"));
            var custom=Image.CreateEmpty(96,128,false,Image.Format.Rgba8);custom.Fill(new Color(0,0,0,0));custom.FillRect(new Rect2I(16,8,64,112),new Color("d24fd8"));custom.SavePng(Path.Combine(artDir,"chao","idle_front_0.png"));
            var overrideArt=new TinySprites(new Color("8fc4ef"),artDir);View.Build(overrideArt);brain.Force(TinyAction.Idle,chao);await Frames(6);
            var frame=View.Sprite.SpriteFrames.GetFrameTexture("idle_front",0);
            Check(frame.GetWidth()==96 && frame.GetHeight()==128 && View.ReplacedAnimations>=1 && View.Sprite.SpriteFrames.GetFrameTexture("walk_side",0).GetWidth()==TinyPlaceholders.ChaoCanvas,"A PNG named chao/idle_front_0.png replaces that animation; pictures not supplied keep their placeholders");
            await Shot("08-custom-sprite");View.Build(Art!);await Frames(4);

            // 8. Save through SaveStore and read it back.
            Check(SaveCopy() && File.Exists(Session.WorkingPath) && !Session.Unsaved,"Save writes the Tiny Garden copy through SaveStore");
            var reloaded=SaveStore.LoadSlot(Session.WorkingPath)!;var reChao=ChaoId=="main" ? reloaded : reloaded.GardenEggs.First(e=>e.Id==ChaoId).Chao!;
            Check(reloaded!=null && reChao.Name==chao.Name && reChao.Bond==chao.Bond && Math.Abs(reChao.Fullness-chao.Fullness)<.01f && reChao.AgeSeconds>=age && Json(reChao.Personality!)==personality && reChao.LifeStage==chao.LifeStage,"Reloaded file keeps the selected Chao's name, age, life stage, personality and the new Bond/Fullness");
            Check(reloaded.GardenEggs.Where(e=>e.Id!=ChaoId).All(e=>others.TryGetValue(e.Id,out var j) && Json(e)==j) && reloaded.GardenEggs.Count==garden.GardenEggs.Count,"Every other resident (stats, genetics, memory, relationships, achievements) is byte-for-byte the same");
            Check(reloaded.GardenEggs.All(e=>positions[e.Id]==(e.X,e.Y,e.Z)) && Json(reloaded.ManualLocation ?? (object)"none")==manual,"3D garden positions of all Chao and the saved 3D location are unchanged");
            string text=File.ReadAllText(Session.WorkingPath);
            Check(!text.Contains("Tiny",StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(dir,TinySaveSession.LayoutName)),"2D positions are kept in tiny-layout.json, not inside the shared PetState file");

            // 9. Protections.
            using(var second=TinySaveSession.Open(dir,null,DateTime.UtcNow))Check(!second.Writable && second.Garden!=null,"A second Tiny Garden window on the same save opens read-only");
            string broken=Path.Combine(dir,"broken");Directory.CreateDirectory(broken);File.WriteAllText(Path.Combine(broken,"pet.json"),"{\"Name\":\"Mori\",\"Fullness\":");byte[] brokenBytes=File.ReadAllBytes(Path.Combine(broken,"pet.json"));
            using(var damaged=TinySaveSession.Open(broken,null,DateTime.UtcNow)){bool refused=false;try{damaged.Save();}catch(InvalidOperationException){refused=true;}Check(damaged.Problem!=null && damaged.Garden==null && refused && File.ReadAllBytes(Path.Combine(broken,"pet.json")).SequenceEqual(brokenBytes),"An unreadable save is reported and never overwritten");}
            string future=Path.Combine(dir,"future");Directory.CreateDirectory(future);var node=System.Text.Json.Nodes.JsonNode.Parse(text)!;node["PersonalitySchemaVersion"]=99;File.WriteAllText(Path.Combine(future,"pet.json"),node.ToJsonString());byte[] futureBytes=File.ReadAllBytes(Path.Combine(future,"pet.json"));
            using(var newer=TinySaveSession.Open(future,null,DateTime.UtcNow))Check(newer.Problem!=null && !newer.Writable && File.ReadAllBytes(Path.Combine(future,"pet.json")).SequenceEqual(futureBytes),"A save with an unsupported schema version is refused and left untouched");
            string sourceDir=Path.GetDirectoryName(Session.SourcePath!)!;using(var same=TinySaveSession.Open(sourceDir,Session.SourcePath,DateTime.UtcNow))Check(same.Problem!=null && same.Garden==null,"The 2D garden refuses to use the 3D save's own folder");

            // 10. Transfer groundwork: package one Chao and inspect it against gardens.
            string package=TinyTransfer.Export(reloaded,ChaoId,"check",DateTime.UtcNow);
            var same1=TinyTransfer.Inspect(package,reloaded,out _);
            var older=SaveStore.Snapshot(reloaded);var olderChao=ChaoId=="main" ? older : older.GardenEggs.First(e=>e.Id==ChaoId).Chao!;olderChao.AgeSeconds+=500;
            var stale=TinyTransfer.Inspect(package,older,out _);
            var tampered=TinyTransfer.Inspect(package.Replace("\"Bond\": "+reChao.Bond,"\"Bond\": "+(reChao.Bond+50)).Replace("\"Bond\":"+reChao.Bond,"\"Bond\":"+(reChao.Bond+50)),reloaded,out _);
            Line($"Transfer package {package.Length} bytes: same garden={same1}, newer garden={stale}, edited={tampered}");
            Check(same1==TransferVerdict.AlreadyHere && stale==TransferVerdict.OlderThanHere && tampered==TransferVerdict.Corrupt,"Transfer packages detect duplicates, outdated copies and edited data");
            if(ChaoId!="main")Check(Json(new{reloaded.Name,reloaded.Bond,reloaded.Fullness,reloaded.Joy,reloaded.Statistics,reloaded.Personality})==mainOther,"Mori (the main Chao) was not changed while a resident was shown");
            await Shot("09-saved");
        }
        catch(Exception error){failures++;Line("EXCEPTION "+error);}
        Line(failures==0 ? $"TINY_CHECK_OK {checks}/{checks}" : $"TINY_CHECK_FAILED {checks-failures}/{checks}");
        File.WriteAllText(Path.Combine(dir,"tiny-check.txt"),log.ToString());
        Session?.Dispose();GetTree().Quit(failures==0 ? 0 : 1);
    }
}
