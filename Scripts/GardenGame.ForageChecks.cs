using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --forage-check: berries of the meadow. A hungry Pet finds and eats them by itself, a full one does not, an interrupted
// meal keeps what was eaten, the bush grows again and the player picks a handful. --forage-review takes pictures.
public partial class GardenGame
{
    private bool forageStarted;
    private void RunForageCheck(){if(forageStarted)return;forageStarted=true;CheckForage();}
    private async void CheckForage()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            bool review=OS.GetCmdlineUserArgs().Contains("--forage-review") && DisplayServer.GetName()!="headless";
            GetWindow().Title="MoriGarden — Isolated berry check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("FORAGE: "+description);}
            pet.GardenEggs.Clear();
            pet.GardenEggs.Add(new(){Id="forage-a",Hatched=true,Color="Yellow",Tamagochi=new(){Name="Fern",Personality=new(){Energetic=-40,Kindness=40}}});
            pet.GardenEggs.Add(new(){Id="forage-b",Hatched=true,Color="Blue",Tamagochi=new(){Name="Pip",Personality=new(){Curious=60}}});
            foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!))){p.Run=400;p.Swim=300;p.Bond=90;p.Energy=p.Fullness=95;p.Joy=p.Fun=60;p.Curiosity=80;p.Initiative=500;}
            pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();
            SwitchZone(GardenZone.Expedition);GD.Seed(5);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;var finds=team.Discoveries;var gate=nav.Nearest(new(0,0,23));
            Check(finds.Bushes.Length==BerryBush.Places.Length && finds.Bushes.All(b=>b.Berries==BerryBush.Full),"Ten bushes full of berries");
            foreach(var b in finds.Bushes)
            {
                var at=b.GlobalPosition;var way=nav.Path(gate,at);if(way.Length==0)way=nav.Path(nav.Nearest(new(60,0,12)),at);
                if(way.Length==0 || ExpeditionCompanion.Flat(way[^1],at)>2.2f || way.Any(p=>!nav.Safe(p)))throw new Exception($"{b.Interest.Definition.Id} at {at} cannot be reached: {(way.Length==0 ? 99 : ExpeditionCompanion.Flat(way[^1],at)):0.0}");
                if(nav.Water.Depth(new(at.X,at.Z))>.01f || WindfallMeadow.Trees.Any(t=>t.At.DistanceTo(new(at.X,at.Z))<1.1f) || MeadowDiscoveries.All.Any(f=>MeadowDiscoveries.Spot(f).DistanceTo(new(at.X,at.Z))<3.5f))throw new Exception($"{b.Interest.Definition.Id} has no room at {at}");
            }
            Check(true,"A safe way leads to every bush and nothing stands on it");
            async System.Threading.Tasks.Task Shot(string name,Vector3 at,Vector3 from)
            {
                if(!review)return;
                for(int i=0;i<3;i++){camera.GlobalPosition=at+from;camera.LookAt(at+Vector3.Up*.28f);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.92f);
            }
            if(review)
            {
                teamUi.Visible=false;foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Visible=false;
                foreach(var b in finds.Bushes){player.Position=nav.Nearest(b.GlobalPosition+new Vector3(-4,0,14));for(int i=0;i<8;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await Shot("bush-"+b.Interest.Definition.Id.Replace('/','-'),b.GlobalPosition,new(-.5f,.9f,1.7f));}
            }
            var bush=finds.Bushes.Single(b=>b.Interest.Definition.Id=="berry/west-path");var spot=bush.GlobalPosition;var observer=nav.Nearest(spot+new Vector3(2.5f,0,3.5f));player.Position=observer;
            void Place(float fullness)
            {
                finds.CancelAll("Fixture");
                for(int i=0;i<3;i++)
                {
                    var m=team.Members[i];m.Pet.State.Energy=95;m.Pet.State.Fullness=i==0 ? fullness : 95;
                    m.Body.Position=nav.Nearest(i==0 ? spot+new Vector3(3.4f,0,1.2f) : observer+new Vector3(i*.9f,0,1.6f));m.Body.ResetPhysicsInterpolation();m.SetIntent(ExpeditionIntent.Observe,m.Body.Position,.2f);
                }
            }
            var hungry=team.Members[0];var state=hungry.Pet.State;
            // Nobody touches finds on the way: only hunger may lead to the bush here.
            foreach(var item in finds.Perception.Interests)foreach(var m in team.Members){var note=pet.Expedition.Memory(m.Pet.Id).Notice(item.Definition.Id,0);if(item.Interaction is BerryBush)pet.Expedition.Memory(m.Pet.Id).Objects.Remove(note);}
            Place(95);
            for(int i=0;i<60*20;i++){team.Step(dt,observer,camera);if(i%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);if(finds.Sessions.Any(s=>s.Pet==hungry && s.Item==bush.Interest && s.Plan.Decision?.Context=="Expedition / Hunger"))throw new Exception("A full Pet went foraging");}
            Check(true,"A Pet that is not hungry does not forage");
            Place(18);float before=state.Fullness;int full=bush.Berries;double joy=state.Joy;bool called=false;int bites=0,shots=0;DiscoverySession? meal=null;
            for(int i=0;i<60*70;i++)
            {
                team.Step(dt,observer,camera);meal??=finds.Sessions.FirstOrDefault(s=>s.Pet==hungry && s.Item==bush.Interest);
                if(bush.Eaten>bites){bites=bush.Eaten;called|=DiscoveryPresentation.Title(bush.Interest)=="Cloudberry bush";}
                if(meal!=null && meal.Phase==DiscoveryPhase.Inspect && review && i%36==0 && shots<14)await Shot($"eat-{shots++:00}",hungry.Body.Position,hungry.Body.GlobalBasis*new Vector3(.72f,.40f,.30f));
                if(meal!=null && !finds.HasSession(hungry))break;
                if(i%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            Check(meal!=null && bites>=4 && called,$"A starving Pet went to the bush by itself and took {bites} bites");
            Check(state.Fullness>before+BerryBush.Fills*bites-3 && bush.Berries<=full-bites*BerryBush.Handful+1,$"It is fed: {before:0} -> {state.Fullness:0}, and the berries are gone from the bush: {full} -> {bush.Berries}");
            Check(finds.Notes.Any(n=>n.Text.Contains("Cloudberry bush")) && pet.Expedition.Memory(hungry.Pet.Id).Find("berry/west-path") is {Visits:1,Feeling:not null},"The team panel tells about the meal and the Pet remembers the taste");
            Check(hungry.Body.FindChild("BerryInPaws",true,false) is not Node3D {Visible:true} left || left.IsQueuedForDeletion(),"Nothing is left in its paws");
            // An interrupted meal.
            bush.Grow(0);for(int i=0;i<BerryBush.Regrow*BerryBush.Full+5;i++)bush.Grow(1);
            Check(bush.Berries==BerryBush.Full,"The berries grow again");
            await Shot("eat-regrown",spot,new(-.5f,.9f,1.7f));
            Place(20);before=state.Fullness;int eaten=bush.Eaten;
            for(int i=0;i<60*60 && bush.Eaten<eaten+2;i++){team.Step(dt,observer,camera);if(i%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            Check(bush.Eaten==eaten+2,"It comes back to the bush although it knows it");
            await Shot("eat-two-bites",spot,new(.9f,.9f,1.5f));
            finds.CancelAll("Fixture");for(int i=0;i<30;i++)team.Step(dt,observer,camera);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Check(state.Fullness>before+BerryBush.Fills*2-2 && bush.Eaten==eaten+2 && hungry.Body.FindChild("BerryInPaws",true,false)==null,"An interrupted meal keeps what was eaten and puts nothing in the paws");
            // The player's own handful.
            Place(60);player.Position=nav.Nearest(spot+new Vector3(0,0,1.1f));player.Position=spot+(player.Position-spot).Normalized()*1.1f;
            foreach(var m in team.Members){m.Body.Position=nav.Nearest(spot+new Vector3(9,0,6));m.Body.ResetPhysicsInterpolation();}
            finds.AutoScan=false;int ripe=bush.Berries;string hint=ContextActions();
            Check(hint.Contains("E: Pick cloudberries"),"E is offered at a bush: "+hint);
            Interact();Check(heldFruit is {Berry:not null} && bush.Berries==ripe-BerryBush.Handful && !CanStoreFruit(),"E takes two berries into the hands; they do not go to the bag");
            var picked=heldFruit!;for(int i=0;i<60;i++){pickupTime+=dt;}pickingItem=false;picked.Hold(HandPosition());
            hungry.Body.Position=nav.Nearest(player.Position+new Vector3(.4f,0,.75f));hungry.Body.ResetPhysicsInterpolation();state.Fullness=50;before=state.Fullness;hungry.SetIntent(ExpeditionIntent.Observe,hungry.Body.Position,60);SetPhysicsProcess(true);
            for(int i=0;i<60*45 && heldFruit!=null;i++){Face(hungry.Body.Position);if(review && i%80==0 && shots<30)await Shot($"give-{shots++:00}",(player.Position+hungry.Body.Position)/2,new(1.6f,.9f,-1.2f));await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            SetPhysicsProcess(false);
            Check(heldFruit==null && state.Fullness>before+15,$"A Pet eats the berries from the player's hands: {before:0} -> {state.Fullness:0}");
            GD.Print($"FORAGE_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("FORAGE_CHECK_FAILED: "+error);GD.Print("FORAGE_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
