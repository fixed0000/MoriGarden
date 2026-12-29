using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace Mori;

// --player-stars-check: the Tamagochi Editor's "player" request on a copied profile (MORI_STARS_INPUT), through
// the real bridge files and the game's own poll and save. Exact values, rejected values, duplicates and
// stale sessions, shop purchase and stadium reward afterwards, Tamagochi edits never touching the balance,
// nothing else in the save changed, and the balance after a restart.
public partial class GardenGame
{
    private bool playerStarsStarted;
    private async void RunPlayerStarsChecks()
    {
        if(playerStarsStarted)return;playerStarsStarted=true;
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_STARS_INPUT");
            if(!File.Exists(input))throw new Exception("A copied input profile is required in MORI_STARS_INPUT.");
            string dir=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(dir);int checks=0;
            void Check(bool ok,string text){GD.Print($"PLAYER_STARS: {(ok ? "PASS" : "FAIL")} {text}");if(!ok)throw new Exception(text);checks++;}
            pet=SaveStore.Load(input,out _);mainActivity=null;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            editor=new TamagochiEditorBridge(dir);
            void Poll(){editorClock=1;PollTamagochiEditor(0);}
            JsonNode Snapshot()=>JsonNode.Parse(File.ReadAllText(Path.Combine(dir,"tamagochi-editor-state.json")))!;
            string session()=>Snapshot()["session"]!.GetValue<string>();
            void Write(JsonObject request)=>File.WriteAllText(Path.Combine(dir,"tamagochi-editor-request.json"),request.ToJsonString());
            int requests=0;
            string Send(JsonNode? stars,string? id=null,string? sessionId=null,JsonObject? extra=null)
            {
                var request=new JsonObject{["session"]=sessionId ?? session(),["id"]=id ?? "stars-"+(++requests),["player"]=new JsonObject{["stars"]=stars?.DeepClone()}};
                if(extra!=null)foreach(var (key,value) in extra)request[key]=value?.DeepClone();
                Write(request);Poll();return Snapshot()["status"]!.GetValue<string>();
            }
            int SavedStars()=>SaveStore.Load(savePath,out _).Stars;
            // Everything but the balance, to show an edit touches nothing else.
            string Rest(){var node=JsonSerializer.SerializeToNode(pet)!.AsObject();node.Remove("Stars");node.Remove("GardenSeconds");return node.ToJsonString();}
            Poll();
            Check(Snapshot()["player"]?["stars"]?.GetValue<int>()==pet.Stars,"the snapshot shows the live balance");
            Check(Snapshot()["tamagochi"]!.AsArray().All(c=>c!["parameters"]!["Stars"]==null),"no Tamagochi carries a Stars parameter");
            string rest=Rest();
            foreach(int value in new[]{0,1,100,10000})
            {
                string status=Send(value);
                Check(status=="Applied" && pet.Stars==value && SavedStars()==value && Snapshot()["player"]!["stars"]!.GetValue<int>()==value,$"set exactly {value} stars (live, saved, shown)");
            }
            Check(Rest()==rest,"setting the balance changed nothing else in the profile");
            foreach(var (bad,why) in new (JsonNode? Value,string Why)[]{(-1,"negative"),(1.5,"fractional"),("100","text"),(1000000000L,"above the limit"),(null,"missing"),(JsonValue.Create(9999999999999L),"beyond int")})
            {
                string status=Send(bad);
                Check(status!="Applied" && pet.Stars==10000 && SavedStars()==10000,$"{why} value is refused ({status})");
            }
            Check(Send(5,extra:new JsonObject{["target"]="main"})!="Applied" && pet.Stars==10000,"a player edit cannot be mixed with a Tamagochi edit");
            string used="stars-repeat";Send(7,used);Write(new JsonObject{["session"]=session(),["id"]=used,["player"]=new JsonObject{["stars"]=9}});Poll();
            Check(pet.Stars==7,"an already processed request is never applied again");
            Send(8,sessionId:"an-old-game-session");
            Check(pet.Stars==7,"a request from an earlier game session is ignored");
            // Editing a Tamagochi never touches the balance, and Stars is not a Tamagochi parameter.
            var resident=pet.GardenEggs.First(e=>e.Tamagochi!=null);
            Write(new JsonObject{["session"]=session(),["id"]="tamagochi-edit",["target"]=resident.Id,["patch"]=new JsonObject{["Fullness"]=61}});Poll();
            Check(resident.Tamagochi!.Fullness==61 && pet.Stars==7,"editing another Tamagochi leaves the balance as it is");
            Write(new JsonObject{["session"]=session(),["id"]="main-stale-stars",["target"]="main",["patch"]=new JsonObject{["Stars"]=3}});Poll();
            Check(pet.Stars==7 && Snapshot()["status"]!.GetValue<string>()!="Applied","a Tamagochi edit carrying a stale Stars value is refused");
            // Shop and stadium use the edited balance at once, and the editor sees their changes.
            Send(100);shopColor=GardenEgg.Colors.Length;int hearts=pet.BagHeartFruit;BuyShopItem();Poll();
            Check(pet.Stars==100-HeartFruitPrice && pet.BagHeartFruit==hearts+1 && Snapshot()["player"]!["stars"]!.GetValue<int>()==pet.Stars,"a purchase right after the edit uses and shows the new balance");
            string ticket=pet.Stadium.Begin(resident.Id,"race-mushroom-forest-1");int before=pet.Stars;
            var prize=SportsRewards.Apply(pet,new SportsOutcome(ticket,resident.Id,"race-mushroom-forest-1",1,30));Poll();
            Check(prize!=null && pet.Stars==before+prize.Stars && Snapshot()["player"]!["stars"]!.GetValue<int>()==pet.Stars,$"a stadium reward is added to the edited balance and shown (+{prize?.Stars})");
            // Restart: a new game session reads the saved balance.
            Save();int saved=pet.Stars;pet=SaveStore.Load(savePath,out _);editor=new TamagochiEditorBridge(dir);Poll();
            Check(pet.Stars==saved && Snapshot()["player"]!["stars"]!.GetValue<int>()==saved,"the balance survives a restart and the new session shows it");
            File.WriteAllText(Path.Combine(dir,"player-stars-check.json"),JsonSerializer.Serialize(new{passed=true,checks}));
            GD.Print($"PLAYER_STARS_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("PLAYER_STARS_FAILED: "+e);GetTree().Quit(1);}
    }
}
