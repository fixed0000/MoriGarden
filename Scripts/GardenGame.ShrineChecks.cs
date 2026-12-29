using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --shrine-check: the fox lights in the forest, the gate they open and those who live behind it. --shrine-review also takes pictures.
public partial class GardenGame
{
    private bool shrineCheckStarted;
    private void RunShrineCheck(){if(shrineCheckStarted)return;shrineCheckStarted=true;CheckShrine();}
    private async void CheckShrine()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            bool review=OS.GetCmdlineUserArgs().Contains("--shrine-review") && DisplayServer.GetName()!="headless";const float dt=1f/60;int checks=0;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("SHRINE: "+text);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            pet.GardenEggs.Clear();
            void Add(string id,string name,string color,TamagochiPersonality who){pet.GardenEggs.Add(new(){Id=id,Hatched=true,Color=color,Tamagochi=new PetState{Name=name,Personality=who,Run=500,Bond=70,Energy=95,Fullness=95,Joy=70,Fun=60}});}
            Add("shrine-a","Fern","Yellow",new(){Energetic=-85,Kindness=50});Add("shrine-b","Pip","Pink",new(){Energetic=90,Carefree=60});
            pet.Expedition.LastTeamIds=pet.GardenEggs.Select(e=>e.Id).ToList();GD.Seed(7);
            var told=new List<string>();void Say(string text,float seconds){told.Add(text);Notify(text,seconds);}
            ExpeditionTeam Team()=>expeditionTeam!;
            Vector3 Flat3(Vector2 p)=>new(p.X,0,p.Y);Vector3 On(Vector3 p)=>p with{Y=Team().Navigation.Height(p.X,p.Z)+.02f};
            async System.Threading.Tasks.Task<bool> Go(string route)
            {
                var way=WorldCatalog.Default.Routes.Single(r=>r.Id==route);player.Position=On(WorldTravel.Point(way.Entrance));travel.Detect(zone,new(999,0,999),pet.Expedition);
                if(travel.Detect(zone,player.Position,pet.Expedition)?.Id!=route)return false;
                SwitchZone(WorldTravel.Zone(way.To));travel.Arrived();await Frames(3);Team().Discoveries.AutoScan=false;Team().Plays=false;Place!.Message=Say;return true;
            }
            async System.Threading.Tasks.Task Run(float seconds,Func<bool>? until=null,Func<Vector3>? walk=null)
            {
                for(int i=0;i<seconds*60 && until?.Invoke()!=true;i++)
                {
                    if(walk!=null){var to=walk();player.Position=to.Y>90 ? to with{Y=to.Y-100} : On(to);}Team().Step(dt,player.Position,camera);Place!.Advance(dt,player,Team());
                    if(i%180==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
            }
            // A step of a player who goes to a place and looks where they go.
            Vector3 Toward(Vector3 goal,float pace,float stop=0)
            {
                var way=(goal-player.Position) with{Y=0};if(way.Length()<=stop)return player.Position;player.Rotation=new(0,Mathf.Atan2(way.X,way.Z),0);return player.Position+way.LimitLength(1)*Mathf.Min(pace*dt,way.Length()-stop)/Mathf.Max(way.LimitLength(1).Length(),.001f);
            }

            // ---- The fox lights ----
            SwitchZone(GardenZone.Expedition);await Frames(3);Team().Discoveries.AutoScan=false;Team().Plays=false;var fox=(FoxfireMission)Place!;fox.Message=Say;
            var way=WorldCatalog.Default.Routes.Single(r=>r.Id=="meadow-shrine");var gate=On(WorldTravel.Point(way.Entrance));var home=On(WorldTravel.Point(WorldCatalog.Default.Routes.Single(r=>r.Id=="shrine-meadow").Arrival));
            Check(Mathf.Abs(gate.Y-way.Entrance.Y)<.35f && Mathf.Abs(home.Y-.95f)<.35f,$"The gate stands at {gate.Y:0.00}, one comes back at {home.Y:0.00}");
            var road=Team().Navigation.Plan(Team().Members[0].Body,Team().Navigation.Nearest(FoxfireMission.Threshold),null,out string why);Check(road.Length>3 && ExpeditionCompanion.Flat(road[^1],FoxfireMission.Threshold)<1.5f,$"A way of {road.Length} steps leads to the old gate {why}");
            Check(!WorldCatalog.Default.IsOpen(WorldCatalog.Shrine,pet.Expedition) && !await Go("meadow-shrine"),"At first the gate leads nowhere");
            Check(FoxfireMission.OnMap.Count==0,"The map knows nothing about it");
            player.Position=On(FoxfireMission.Threshold);Check(fox.Hint(player,Team()).Contains("tablet") && fox.Interact(player) && told[^1].Contains("does not",StringComparison.Ordinal)==false && FoxfireMission.OnMap.Count==4,"The tablet speaks: "+told[^1]);
            if(review){await Look("0-gate",On(Flat3(FoxfireMission.Gate))+new Vector3(5.6f,2.1f,-6.2f),On(Flat3(FoxfireMission.Gate))+Vector3.Up*1.7f,58);await Look("0-gate-night",On(Flat3(FoxfireMission.Gate))+new Vector3(4.6f,1.9f,-7.0f),On(Flat3(FoxfireMission.Gate))+Vector3.Up*1.7f,58,355);}
            // The quick one: only somebody who keeps up with it.
            var quick=fox.Lights[0];Vector3 Beside(Vector3 at,float far)=>On(at+((player.Position-at) with{Y=0}).Normalized()*far);player.Position=Beside(quick.At,12);await Run(3);Check(quick.Now==FoxfireMission.Doing.Rest,"The quick one waits on the path");
            await Run(6,()=>quick.Now==FoxfireMission.Doing.Run,()=>Toward(quick.At,5.5f,1));Check(quick.Now==FoxfireMission.Doing.Run && fox.Hint(player,Team()).Contains("Keep up"),"It runs off");
            var stood=player.Position;await Run(9,()=>quick.Now!=FoxfireMission.Doing.Run);Check(quick.Now==FoxfireMission.Doing.Rest && !fox.Lit(0),"Whoever only stands there loses it, and it waits further on");
            if(review)await Look("1-quick",quick.At+new Vector3(2.6f,.9f,2.4f),quick.At,50,355);
            float ran=0;var from=player.Position;await Run(60,()=>quick.Now==FoxfireMission.Doing.Spent,()=>{var q=Toward(quick.At,5.5f,1.6f);ran+=ExpeditionCompanion.Flat(q,player.Position);return q;});Check(quick.Now==FoxfireMission.Doing.Spent,$"After {ran:0} metres it is out of breath");
            await Run(8,()=>fox.Lit(0),()=>Toward(quick.At,5.5f));Check(fox.Lit(0) && told[^1].Contains("flies home"),"Caught: "+told[^1]);await Run(4);Check(!quick.Art.Visible,"It is back in its lantern");
            // The high one: only a jump reaches it.
            var high=fox.Lights[1];player.Position=On(high.At);await Run(4,walk:()=>On(high.At));Check(high.Touched==0,"From the ground the high one is out of reach");
            for(int i=0;i<3;i++){await Run(2.5f,walk:()=>On(high.At+Vector3.Right*2));if(review && i==1)await Look("1-high",high.At+new Vector3(3.2f,-.9f,2.6f),high.At,56);int was=high.Touched;await Run(3,()=>high.Touched>was || fox.Lit(1),()=>On(high.At)+Vector3.Up*100.9f);if(high.Touched==was)throw new Exception("The jump did not reach it");}
            Check(fox.Lit(1),"Three jumps: "+told[^1]);
            // The one that is three: the Pets know.
            var three=fox.Lights[2];var middle=On(new(-13.4f,0,43.5f));player.Position=middle;foreach(var m in Team().Members){m.Body.Position=Team().Navigation.Nearest(middle+new Vector3(1.2f,0,m.Pet.Id.EndsWith("a") ? 1 : -1));m.Body.ResetPhysicsInterpolation();}await Run(1);
            if(review)await Look("1-three",middle+new Vector3(5.4f,2.0f,4.6f),middle+Vector3.Up*.8f,54,355);
            var wrong=three.Copies.First(c=>c.Position!=fox.TrueOne);await Run(1,()=>three.Swirl>0,()=>On(wrong.Position));Check(three.Touched==0 && three.Swirl>0 && told[^1].Contains("right through"),"A false one: "+told[^1]);
            for(int i=0;i<2;i++){player.Position=middle;await Run(3,()=>three.Swirl<=0);await Run(1);await Run(1,()=>three.Swirl>0 || fox.Lit(2),()=>On(fox.TrueOne));}
            Check(fox.Lit(2) && fox.LitCount==3 && !fox.Progress.Completed,"The real one, twice: "+told[^1]);await Run(4);
            Save();var stored=SaveStore.Load(savePath,out _);Check(Enumerable.Range(0,3).All(i=>stored.Expedition.Mission(WorldCatalog.Shrine).Element("light-"+i).Value==1) && !stored.Expedition.UnlockedAreas.Contains(WorldCatalog.Shrine),"The save knows the lights; the gate is still shut");
            player.Position=On(FoxfireMission.Threshold);await Run(.2f);Check(fox.Hint(player,Team()).Contains("Bow") && fox.Interact(player),"Two bows, two claps");await Run(5);if(review)await Look("2-opening",On(Flat3(FoxfireMission.Gate))+new Vector3(4.2f,1.9f,-5.6f),On(Flat3(FoxfireMission.Gate))+Vector3.Up*1.5f);await Run(4,()=>fox.Progress.Completed);
            Check(fox.Open && pet.Expedition.UnlockedAreas.Contains(WorldCatalog.Shrine) && pet.GardenEggs.All(e=>e.Tamagochi!.History.Events.Any(m=>m.Source=="fox-lights")),"The bamboo opens: "+told[^1]);
            await Frames(3);bool through=true;player.Position=On(FoxfireMission.Threshold);for(int i=0;i<90;i++){var step=((gate-player.Position) with{Y=0}).LimitLength(.05f);if(player.MoveAndCollide(step)!=null)through=false;player.Position=On(player.Position);}
            Check(through && ExpeditionCompanion.Flat(player.Position,gate)<.3f,"One can walk through the gate");

            // ---- The Hidden Shrine ----
            Check(await Go("meadow-shrine") && travel.ExpeditionArea==WorldCatalog.Shrine,"The way leads to the Hidden Shrine");var shrine=(WildPets)Place!;
            Check(Team().Members.Count==0 && pet.Expedition.LastTeamIds.Count==2,"The own Pets wait at the gate: only wild ones live here");await Run(.5f);
            Check(shrine.All.Count==6 && shrine.All.Select(w=>w.Pet.Pet.State.Genome!.Colour.Shown).Distinct().Count()==6 && shrine.All.All(w=>Team().Navigation.Safe(w.At)),"Six wild Pets of six colours");
            Check(!pet.GardenEggs.Any(e=>e.Id.StartsWith("wild")),"They belong to nobody");
            foreach(var goal in new[]{BambooShrine.Bell,BambooShrine.Basin+new Vector2(-1.8f,0),BambooShrine.Persimmon+new Vector2(1.4f,0),BambooShrine.Wishes+new Vector2(-1.2f,.8f),new(9.6f,-22.8f)})
                if(Team().Navigation.Path(player.Position,Team().Navigation.Nearest(On(Flat3(goal)))) is var path && (path.Length<2 || ExpeditionCompanion.Flat(path[^1],Flat3(goal))>1.4f))throw new Exception("No way to "+goal);
            Check(true,"Every place of the court can be reached");
            if(review)
            {
                await Look("3-entrance",On(new(.4f,0,22.6f))+Vector3.Up*1.9f,On(new(.6f,0,8))+Vector3.Up*2.0f);await Look("3-gates",On(new(1.0f,0,8.6f))+Vector3.Up*1.5f,On(new(-.8f,0,-3))+Vector3.Up*1.4f);await Look("3-court",On(new(-1.6f,0,-8.6f))+Vector3.Up*3.0f,On(new(.4f,0,-24))+Vector3.Up*2.0f,64);
                await Look("3-hall",On(new(4.6f,0,-17.4f))+Vector3.Up*1.8f,On(Flat3(BambooShrine.Hall))+Vector3.Up*2.6f);await Look("3-basin",On(new(3.4f,0,-15.0f))+Vector3.Up*1.8f,On(Flat3(BambooShrine.Basin))+Vector3.Up*1.0f,52);await Look("3-kaki",On(new(-3.6f,0,-12.4f))+Vector3.Up*2.2f,On(Flat3(BambooShrine.Persimmon))+Vector3.Up*1.4f,56);
                await Look("3-cedar",On(new(7.4f,0,-20.2f))+Vector3.Up*1.8f,On(Flat3(BambooShrine.Cedar))+Vector3.Up*2.0f,62);await Look("3-small",On(new(-8.6f,0,-20.0f))+Vector3.Up*1.7f,On(Flat3(BambooShrine.Small))+Vector3.Up*.8f,52);await Look("3-fox",On(new(1.2f,0,-17.6f))+Vector3.Up*1.3f,On(Flat3(BambooShrine.Fox))+Vector3.Up*1.1f,46);await Look("3-night",On(new(0,0,-9.4f))+Vector3.Up*2.2f,On(new(0,0,-24))+Vector3.Up*2.0f,64,355);
            }
            void Put(Vector3 at){player.Position=at;shrine.PlacedForCheck();}
            WildPets.Wild Of(WildPets.Kind kind)=>shrine.All[(int)kind];
            // Haste frightens them.
            var splasher=Of(WildPets.Kind.Splasher);Put(On(splasher.At+new Vector3(-7,0,3)));await Run(.5f);await Run(4,()=>splasher.Now==WildPets.Doing.Flee,()=>Toward(splasher.At,5.5f));Check(splasher.Now==WildPets.Doing.Flee,"Whoever runs at a wild Pet frightens it");Put(On(new(0,0,-10)));await Run(24,()=>splasher.Now is WildPets.Doing.Idle);
            // The sleepy one: a quiet neighbour.
            var sleeper=Of(WildPets.Kind.Sleeper);Check(sleeper.Now==WildPets.Doing.Asleep,"The sleepy one sleeps under the old cedar");Put(On(sleeper.At+new Vector3(-6,0,2)));await Run(8,()=>ExpeditionCompanion.Flat(player.Position,sleeper.At)<1.8f,()=>Toward(sleeper.At,1.4f,1.7f));
            Check(sleeper.Now==WildPets.Doing.Asleep,"Soft steps do not wake it");if(review)await Look("4-sleeper",sleeper.At+new Vector3(-1.9f,1.2f,1.4f),sleeper.At+Vector3.Up*.25f,42);await Run(16,()=>shrine.Trust(WildPets.Kind.Sleeper)==1);Check(shrine.Trust(WildPets.Kind.Sleeper)==1,"Somebody stayed: "+told[^1]);
            // The hungry one.
            var hungry=Of(WildPets.Kind.Gourmand);Put(On(Flat3(BambooShrine.Persimmon)+new Vector3(1.7f,0,.4f)));Check(shrine.Interact(player) && shrine.Persimmon,"A persimmon is picked");await Run(50,()=>hungry.Now==WildPets.Doing.Eat);Check(hungry.Now==WildPets.Doing.Eat && !shrine.Persimmon,"It comes and eats: "+shrine.State());
            if(review){await Run(1.2f);await Look("4-hungry",hungry.At+new Vector3(1.5f,.8f,1.3f),hungry.At+Vector3.Up*.35f,42);}await Run(6,()=>shrine.Trust(WildPets.Kind.Gourmand)==1);Check(shrine.Trust(WildPets.Kind.Gourmand)==1,told[^1]);
            // The one at the water.
            Put(On(Flat3(BambooShrine.Basin)+new Vector3(-1.7f,0,.6f)));await Run(3);for(int i=0;i<7 && shrine.Trust(WildPets.Kind.Splasher)==0;i++){if(!shrine.Interact(player))throw new Exception("No water");await Run(3.2f,()=>shrine.Trust(WildPets.Kind.Splasher)==1);if(review && i==2)await Look("4-water",splasher.At+new Vector3(-2.0f,1.1f,1.6f),splasher.At+Vector3.Up*.4f,44);}
            Check(shrine.Trust(WildPets.Kind.Splasher)==1,"Water for the one who loves it: "+told[^1]);
            // The one that dances.
            var dancer=Of(WildPets.Kind.Dancer);Put(On(Flat3(BambooShrine.Bell)+new Vector3(.4f,0,1.0f)));Check(shrine.Interact(player) && dancer.Now==WildPets.Doing.Dance,"The bell rings");await Run(9);if(review)await Look("4-dancer",dancer.At+new Vector3(.6f,.9f,2.6f),dancer.At+Vector3.Up*.4f,44);await Run(20,()=>shrine.Trust(WildPets.Kind.Dancer)==1);Check(shrine.Trust(WildPets.Kind.Dancer)==1,told[^1]);
            // The quick one.
            var racer=Of(WildPets.Kind.Racer);Put(On(racer.At+new Vector3(-3,0,1)));await Run(12,()=>racer.Now==WildPets.Doing.Race);Check(racer.Now==WildPets.Doing.Race,"The quick one invites to a race");float top=0;var last=racer.At;
            await Run(26,()=>shrine.Trust(WildPets.Kind.Racer)==1 || racer.Now!=WildPets.Doing.Race,()=>{top=Mathf.Max(top,ExpeditionCompanion.Flat(last,racer.At)/dt);last=racer.At;return Toward(racer.At,5.5f,1.6f);});Check(shrine.Trust(WildPets.Kind.Racer)==1,$"Kept up with it ({top:0.0} m/s at most): "+told[^1]+" "+shrine.State());
            await Run(6);racer.Rest=0;racer.Wait=5;Put(On(racer.At+new Vector3(-3,0,1)));await Run(12,()=>racer.Now==WildPets.Doing.Race);await Run(38,()=>racer.Now!=WildPets.Doing.Race);Check(racer.Now==WildPets.Doing.Laugh && shrine.Trust(WildPets.Kind.Racer)==1,"Who does not run does not win");
            // The one behind you.
            var shadow=Of(WildPets.Kind.Shadow);await Run(20,()=>shadow.Now is WildPets.Doing.Idle);Put(On(shadow.At+new Vector3(4,0,3)));float round=0;var pivot=new Vector3(-1.0f,0,-15.6f);Vector3 Stroll(){var spot=pivot+new Vector3(Mathf.Cos(round)*6.4f,0,Mathf.Sin(round)*3.2f);if(ExpeditionCompanion.Flat(player.Position,spot)<1.2f)round+=.12f;return Toward(spot,1.35f);}
            await Run(30,()=>shadow.Now==WildPets.Doing.Trail,Stroll);Check(shadow.Now==WildPets.Doing.Trail,"Something follows");await Run(3,walk:Stroll);player.LookAt(shadow.At with{Y=player.Position.Y},Vector3.Up,true);await Run(3,()=>shadow.Now==WildPets.Doing.Flee);Check(shadow.Now==WildPets.Doing.Flee,$"Turned round ({ExpeditionCompanion.Flat(shadow.At,player.Position):0.0} m): {told[^1]} {shrine.State()}");
            await Run(40,()=>shadow.Now is WildPets.Doing.Idle);Put(On(shadow.At+new Vector3(4,0,3)));await Run(90,()=>shadow.Now==WildPets.Doing.Trail && shadow.Count>10,Stroll);Check(shadow.Count>10,"It follows as long as nobody looks: "+shrine.State());
            var ahead=player.Position+player.GlobalBasis.Z*.01f;await Run(9,()=>shadow.Now==WildPets.Doing.Poke);Check(shadow.Now==WildPets.Doing.Poke,"Standing still: "+shrine.State());if(review){await Run(.9f);await Look("4-shadow",shadow.At+new Vector3(1.6f,.9f,1.6f),shadow.At+Vector3.Up*.45f,46);}await Run(5,()=>shrine.Trust(WildPets.Kind.Shadow)==1);Check(shrine.Trust(WildPets.Kind.Shadow)==1,told[^1]);
            // Friends.
            Check(shrine.Friends==0,"One meeting does not make a friend");shrine.TrustForCheck(WildPets.Kind.Dancer,2);int seeds=pet.SeedBag.Values.Sum();dancer.Rest=0;await Run(12,()=>dancer.Now is WildPets.Doing.Idle or WildPets.Doing.Walk);Put(On(Flat3(BambooShrine.Bell)+new Vector3(.4f,0,1.0f)));shrine.Interact(player);await Run(32,()=>shrine.Friend(WildPets.Kind.Dancer));
            Check(shrine.Friends==1 && pet.SeedBag.Values.Sum()==seeds+1,told[^1]);await Run(1.5f);Check(BambooShrine.Fires[0].EmissionEnergyMultiplier>.4f && BambooShrine.Fires[1].EmissionEnergyMultiplier<.05f,"One lantern burns for one friend");
            await Run(6);Put(On(dancer.At+new Vector3(.9f,0,.6f)));await Run(.3f);Check(shrine.Hint(player,Team()).Contains("Stroke") && shrine.Interact(player) && dancer.Now==WildPets.Doing.Stroked,"A friend lets itself be stroked");if(review){await Run(1.2f);await Look("5-friend",dancer.At+new Vector3(-1.4f,.9f,1.5f),dancer.At+Vector3.Up*.4f,42);}
            Save();stored=SaveStore.Load(savePath,out _);Check(stored.Expedition.Mission(WorldCatalog.Shrine).Element("trust-5").Value==3 && stored.Expedition.UnlockedAreas.Contains(WorldCatalog.Shrine),"The save remembers who trusts whom");
            Check(await Go("shrine-meadow") && travel.ExpeditionArea==WorldCatalog.Meadow && Team().Members.Count==2,"At the gate the own Pets join again");Check(((FoxfireMission)Place!).Open && FoxfireMission.OnMap.Single().Title=="Hidden shrine","The gate stays open and is on the map");
            Check(await Go("meadow-shrine") && ((WildPets)Place!).Friends==0==false,"The friends are still friends");
            GD.Print($"SHRINE_CHECK_OK: {checks} checks");GetTree().Quit();

            async System.Threading.Tasks.Task Look(string file,Vector3 from,Vector3 to,float fov=58,double clock=60)
            {
                SetProcess(false);HideNameTags();foreach(var layer in FindChildren("*","CanvasLayer",true,false).OfType<CanvasLayer>())layer.Visible=false;
                camera.Fov=fov;camera.GlobalPosition=from;camera.LookAt(to);pet.GardenSeconds=clock;gardenSky.Advance(clock,false);horizonLightWait=0;UpdateHorizon(1);CairnMission.Gloom=clock>200 ? 1 : 0;for(int i=0;i<40;i++)if(Place is WildPets or FoxfireMission)Place.Advance(dt,player,Team());
                for(int i=0;i<5;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,file+".jpg"),.93f);
                // What the view costs.
                var view=GetViewport().GetViewportRid();RenderingServer.ViewportSetMeasureRenderTime(view,true);double gpu=0,cpu=0;for(int i=0;i<34;i++){await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);if(i<4)continue;gpu+=RenderingServer.ViewportGetMeasuredRenderTimeGpu(view)/30;cpu+=RenderingServer.ViewportGetMeasuredRenderTimeCpu(view)/30;}
                RenderingServer.ViewportSetMeasureRenderTime(view,false);GD.Print($"SHRINE VIEW {file}: gpu {gpu:0.0} ms, cpu {cpu:0.0} ms, draws {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):0}, primitives {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)/1e3:0}k");
            }
        }
        catch(Exception error){GD.PushError("SHRINE_CHECK_FAILED: "+error);GD.Print("SHRINE_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
