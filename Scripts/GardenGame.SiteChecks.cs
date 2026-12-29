using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --sites-check: the two places behind the forest and what has to be understood there. --sites-review also takes pictures.
public partial class GardenGame
{
    private bool sitesCheckStarted;
    private void RunSitesCheck(){if(sitesCheckStarted)return;sitesCheckStarted=true;CheckSites();}
    private async void CheckSites()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            bool review=OS.GetCmdlineUserArgs().Contains("--sites-review") && DisplayServer.GetName()!="headless";const float dt=1f/60;int checks=0;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("SITES: "+text);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            pet.GardenEggs.Clear();
            void Add(string id,string name,string color,TamagochiPersonality who,int temper){pet.GardenEggs.Add(new(){Id=id,Hatched=true,Color=color,Tamagochi=new PetState{Name=name,Personality=who,Aggressiveness=temper,Run=400,Bond=70,Energy=95,Fullness=95,Joy=70,Fun=60}});}
            Add("site-a","Fern","Yellow",new(){Energetic=-85,Kindness=50,Solitude=30},-70);Add("site-b","Pip","Pink",new(){Energetic=90,Carefree=60,Chatty=70},20);Add("site-c","Reed","Blue",new(){Curious=85,Kindness=10,BigEater=40},0);
            pet.Expedition.LastTeamIds=pet.GardenEggs.Select(e=>e.Id).ToList();GD.Seed(7);
            var told=new List<string>();void Say(string text,float seconds){told.Add(text);Notify(text,seconds);}
            ExpeditionTeam Team()=>expeditionTeam!;
            async System.Threading.Tasks.Task Go(string route)
            {
                var way=WorldCatalog.Default.Routes.Single(r=>r.Id==route);player.Position=WorldTravel.Point(way.Entrance)+Vector3.Up*.02f;
                if(travel.Detect(zone,player.Position,pet.Expedition)==null){travel.Detect(zone,new(999,0,999),pet.Expedition);if(travel.Detect(zone,player.Position,pet.Expedition)?.Id!=route)throw new Exception("The gate "+route+" does not open");}
                SwitchZone(WorldTravel.Zone(way.To));travel.Arrived();await Frames(3);if(zone==GardenZone.Expedition){Team().Discoveries.AutoScan=false;Team().Plays=false;}if(Place is {} p)p.Message=Say;
            }
            Vector3 On(Vector3 p)=>p with{Y=Team().Navigation.Height(p.X,p.Z)+.02f};
            async System.Threading.Tasks.Task Run(float seconds,Func<bool>? until=null,Func<Vector3>? walk=null)
            {
                for(int i=0;i<seconds*60 && until?.Invoke()!=true;i++)
                {
                    if(walk!=null)player.Position=On(walk());Team().Step(dt,player.Position,camera);Place!.Advance(dt,player,Team());
                    if(i%180==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
            }
            void Stand(Vector3 at,params string[] near){player.Position=On(at);int k=0;foreach(var m in Team().Members.Where(m=>near.Contains(m.Pet.State.Name))){m.Body.Position=Team().Navigation.Nearest(player.Position+new Vector3(-1.2f+1.2f*k++,0,1.3f));m.Body.ResetPhysicsInterpolation();}}
            Vector3 Flat3(Vector2 p)=>new(p.X,0,p.Y);
            SwitchZone(GardenZone.Expedition);await Frames(3);
            foreach(var id in new[]{"meadow-birches","meadow-pass"})
            {
                var way=WorldCatalog.Default.Routes.Single(r=>r.Id==id);var gate=On(WorldTravel.Point(way.Entrance));var back=WorldCatalog.Default.Routes.Single(r=>r.From==way.To).Arrival;var home=On(WorldTravel.Point(back));
                Check(Mathf.Abs(gate.Y-way.Entrance.Y)<.35f && Mathf.Abs(home.Y-back.Y)<.35f,$"{id}: gate at height {gate.Y:0.00}, arrival {home.Y:0.00}");
                var road=Team().Navigation.Plan(Team().Members[0].Body,home,null,out string why);Check(road.Length>3 && Team().Navigation.CrossingOn(road)==null,$"{id}: a way of {road.Length} steps leads from the entrance to the gate {why}");
                Check(Team().Navigation.Safe(gate) && WindfallMeadow.Water.Depth(new(gate.X,gate.Z))<=0,id+": the ground in the gate is free");
            }
            if(review){await Look("0-gate-birches",new(-38.8f,3.4f,23.6f),new(-44,2.9f,30));await Look("0-gate-pass",new(-54.6f,18.6f,-45.6f),new(-61,17.6f,-51));}

            // ---- The quiet guest ----
            await Go("meadow-birches");var grove=(FawnMission)Place!;
            Check(travel.ExpeditionArea==WorldCatalog.Birches && Team().Members.Count==3 && Team().Navigation.Area==WorldCatalog.Birches && Team().Members.All(m=>Team().Navigation.Safe(m.Body.Position)),"Everybody has arrived among the birches");
            foreach(var goal in BirchGrove.Traces.Select(t=>t.At).Concat(BirchGrove.Foods.Select(f=>f.At+new Vector2(1.6f,.6f))).Concat(BirchGrove.Clearings.Select(c=>c.At+new Vector2(.9f,.4f))))
                if(Team().Navigation.Path(player.Position,Team().Navigation.Nearest(On(Flat3(goal)))) is var road && (road.Length<2 || ExpeditionCompanion.Flat(road[^1],Flat3(goal))>1.3f))throw new Exception("No way to "+goal);
            Check(grove.Likes!=BirchGrove.Food.None && grove.Sleeps!=BirchGrove.Clearing.None,$"This time it likes {grove.Likes} and sleeps at {grove.Sleeps}; every place can be reached");
            var texts=new HashSet<string>();foreach(var f in new[]{BirchGrove.Food.Rowan,BirchGrove.Food.Acorn,BirchGrove.Food.Apple})foreach(var c in new[]{BirchGrove.Clearing.Ferns,BirchGrove.Clearing.Stones,BirchGrove.Clearing.OldBirch}){grove.ChooseForCheck(f,c);if(grove.Tells("supper").Contains(BirchGrove.Foods.First(x=>x.Kind==f).Name))throw new Exception("The trace names "+f);texts.Add(grove.Tells("supper"));texts.Add(grove.Tells("wool"));}
            Check(texts.Count==6 && texts.All(t=>BirchGrove.Clearings.All(c=>!t.Contains(c.Name))),"Six different traces, none of them says the answer aloud");
            grove.ChooseForCheck(BirchGrove.Food.Acorn,BirchGrove.Clearing.Stones);
            foreach(var (id,at) in BirchGrove.Traces){player.Position=On(Flat3(at)+Vector3.Right);if(!grove.Hint(player,Team()).StartsWith("E: Look closely") || !grove.Interact(player))throw new Exception("Cannot read "+id);}
            Check(grove.ReadCount==3 && told.Count==3,"The three traces can be read");
            Stand(Flat3(BirchGrove.Traces[1].At)+new Vector3(0,0,1),"Reed");Check(grove.Ask(player,Team()) && grove.Watch!.Runners.Count==1,"A Pet is asked to sniff at the wool");
            var nose=grove.Watch!.Runners[0].Pet;await Run(26,()=>grove.Watch.Noses>0);await Run(2.6f);var facing=nose.Body.GlobalBasis.Z;var toStones=(Flat3(BirchGrove.Clearings[1].At)-nose.Body.Position) with{Y=0};
            Check(grove.Watch.Noses==1 && facing.Dot(toStones.Normalized())>.8f,nose.Pet.State.Name+" looks where the smell comes from");await Run(4);
            void TakeFood(int i){player.Position=On(Flat3(BirchGrove.Foods[i].At)+new Vector3(1.4f,0,.8f));if(!grove.Interact(player))throw new Exception("Cannot take food "+i);}
            async System.Threading.Tasks.Task Lay(int where)
            {
                var stone=Flat3(BirchGrove.Clearings[where].At);player.Position=On(stone+new Vector3(.9f,0,.5f));if(!grove.Interact(player) || (int)grove.Laid.Where!=where+1)throw new Exception("Cannot lay it down at "+where);
                var way=(-stone).Normalized();foreach(var m in Team().Members){m.Body.Position=Team().Navigation.Nearest(stone+way*8+new Vector3(m.Pet.State.Name.Length-4,0,1));m.Body.ResetPhysicsInterpolation();}
                player.Position=On(stone+way*9.5f);Team().Command("Wait",player.Position);await Run(1);
            }
            TakeFood(1);Check(grove.InHand==BirchGrove.Food.Acorn,"A handful of acorns");await Lay(2);await Run(26);Check(!grove.Seen && told[^1].StartsWith("Nothing stirs"),"In the wrong place nothing stirs");
            player.Position=On(Flat3(BirchGrove.Clearings[2].At)+new Vector3(.9f,0,.5f));Check(grove.Interact(player) && grove.InHand==BirchGrove.Food.Acorn && grove.Laid.Where==BirchGrove.Clearing.None,"The acorns can be taken back");
            TakeFood(0);await Lay(1);await Run(20,()=>grove.Now==FawnMission.Doing.Peek);Check(grove.Now==FawnMission.Doing.Peek,"In the right place with the wrong supper it only looks round the trunks");await Run(9);Check(!grove.Seen && grove.Laid.Where==BirchGrove.Clearing.Stones && told.Any(t=>t.Contains("not its supper")),"and goes again");
            player.Position=On(Flat3(BirchGrove.Clearings[1].At)+new Vector3(.9f,0,.5f));grove.Interact(player);TakeFood(1);await Lay(1);var place=player.Position;
            await Run(45,()=>grove.Now is FawnMission.Doing.Come or FawnMission.Doing.Listen);Check(grove.Fawn.Visible,"The right supper in the right place: it comes out");await Run(2);
            float lap=0;await Run(3,()=>grove.Now==FawnMission.Doing.Flee,()=>{lap+=dt;return place+new Vector3(Mathf.Sin(lap*4)*1.4f,0,0);});Check(grove.Frights==1 && told[^1].Contains("It leaps away"),"Running about frightens it: "+told[^1]);
            player.Position=place;await Run(110,()=>grove.Now==FawnMission.Doing.Eat);Check(grove.Now==FawnMission.Doing.Eat && ExpeditionCompanion.Flat(grove.At,Flat3(BirchGrove.Clearings[1].At))<1,"With patience it comes back and eats: "+grove.State(Team()));
            var sitting=grove.Watch!.Sitting;Check(sitting!=null && sitting.Pet.State.Name=="Fern","The calmest Pet sits beside it: "+sitting?.Pet.State.Name+" / "+grove.Watch.Runners.Select(r=>$"spot {r.Spot} {r.Pet.RouteDebug}").FirstOrDefault()+string.Join(", ",Team().Members.Select(m=>$"{m.Pet.State.Name} {FawnWatch.Quiet(m.Pet.Id,m.Pet.State):0.00} {m.BusyWith} E{m.Pet.State.Energy:0} order {m.FollowingOrder} sess {Team().Discoveries.HasSession(m)}")));
            if(review){await Run(2.5f);var a=grove.At;await Look("2-eats",a+new Vector3(-1.9f,1.0f,1.6f),a+Vector3.Up*.45f,38);}
            await Run(40,()=>grove.Now==FawnMission.Doing.Touch);Check(grove.Now==FawnMission.Doing.Touch,"It goes up to the Pet");
            if(review){await Run(2.2f);var a=grove.At.Lerp(sitting!.Body.Position,.5f);var across=(grove.At-sitting.Body.Position).Normalized().Cross(Vector3.Up);await Look("3-touch",a+across*1.9f+Vector3.Up*.75f,a+Vector3.Up*.45f,40);}
            await Run(8,()=>grove.Progress.Completed);var fern=pet.GardenEggs[0].Tamagochi!;
            Check(grove.Progress.Completed && fern.History.Events.Any(e=>e.Source=="white-fawn" && e.Area==WorldCatalog.Birches) && told[^1].Contains("Fern"),"They are friends: "+told[^1]);
            Team().Command("Follow",player.Position);var fawnAt=grove.At;float fawnWalk=0;for(int i=0;i<40;i++){var before=grove.At;await Run(1);fawnWalk+=ExpeditionCompanion.Flat(before,grove.At);}
            Check(grove.Now==FawnMission.Doing.Home && grove.Fawn.Visible && fawnWalk>2 && BirchGrove.Bounds.HasPoint(new(grove.At.X,grove.At.Z)),$"Now it lives here in the open ({fawnWalk:0} m walked)");
            if(review)
            {
                await Look("1-grove",new(1.2f,3.2f,22),new(-1,1.6f,4));await Look("1-ferns",Flat3(new(-12.4f,-5.4f))+Vector3.Up*2.4f,Flat3(BirchGrove.Clearings[0].At)+Vector3.Up*.3f);await Look("1-stones",Flat3(new(7.6f,-10.2f))+Vector3.Up*3.0f,Flat3(BirchGrove.Clearings[1].At)+Vector3.Up*1.2f);
                await Look("1-old-birch",Flat3(new(10.4f,15.6f))+Vector3.Up*2.5f,Flat3(BirchGrove.Clearings[2].At)+Vector3.Up*.9f);
                foreach(var (id,at) in BirchGrove.Traces){var p=On(Flat3(at));await Look("1-trace-"+id,p+new Vector3(.2f,1.25f,1.5f),p+Vector3.Up*.2f,48);}
                foreach(var f in BirchGrove.Foods){var p=On(Flat3(f.At));await Look("1-food-"+f.Kind,p+new Vector3(3.6f,2.2f,4.6f),p+Vector3.Up*1.9f,50);}
            }
            Save();var stored=SaveStore.Load(savePath,out _);Check(stored.Expedition.Mission(WorldCatalog.Birches).Completed && stored.Expedition.Mission(WorldCatalog.Birches).Element("likes").Value==(int)BirchGrove.Food.Acorn,"The save keeps it");
            await Go("birches-meadow");Check(travel.ExpeditionArea==WorldCatalog.Meadow && Team().Navigation.Safe(On(player.Position)),"Back in the forest");

            // ---- What the mountain wants to hear ----
            await Go("meadow-pass");var pass=(CairnMission)Place!;await Run(.2f);
            Check(Team().Members.Count==3 && Enumerable.Range(0,3).Select(pass.Wants).Distinct().Count()==3 && Enumerable.Range(0,3).Select(i=>pass.Meant(i,Team())!.Pet.Id).Distinct().Count()==3,
                "Each cairn speaks of another Pet: "+string.Join(", ",Enumerable.Range(0,3).Select(i=>$"{pass.Wants(i)} = {pass.Meant(i,Team())!.Pet.State.Name}")));
            foreach(var c in SnowPass.Cairns.Append(new(-1,-25)))if(Team().Navigation.Path(player.Position,Team().Navigation.Nearest(On(Flat3(c)+Vector3.Back*1.2f))) is var road && (road.Length<2 || ExpeditionCompanion.Flat(road[^1],Flat3(c))>2.4f))throw new Exception("No way to the cairn at "+c);
            Check(true,"The way up is open");if(review){await Look("5-pass",new(.6f,3.2f,23.4f),new(-2.4f,2.2f,8));}
            for(int i=0;i<3;i++)
            {
                var at=Flat3(SnowPass.Cairns[i]);var meant=pass.Meant(i,Team())!;Stand(at+new Vector3(0,0,1.8f));if(!pass.Interact(player) || !told[^1].Contains("“"))throw new Exception("Cannot read cairn "+i);
                if(i==0)
                {
                    var other=Team().Members.First(m=>m!=meant);foreach(var m in Team().Members)m.Body.Position=Team().Navigation.Nearest(at+new Vector3(m==other ? 1.5f : 4.4f,0,m==meant ? 3 : 1.2f));
                    Check(pass.Ask(player,Team()),"Asked: "+other.Pet.State.Name);await Run(25,()=>pass.Misses>0);await Run(5);Check(pass.Misses==1 && !pass.Warm(0),"The wrong paw leaves the stone cold: "+told[^1]);
                }
                foreach(var m in Team().Members)m.Body.Position=Team().Navigation.Nearest(at+new Vector3(m==meant ? 1.4f : m.Pet.Id.EndsWith("a") ? 4.6f : -4.6f,0,m==meant ? 1.0f : 2.6f));
                if(!pass.Ask(player,Team()))throw new Exception("Nobody was asked");await Run(25,()=>pass.Warm(i));Check(pass.Warm(i) && pass.WarmCount==i+1,told[^1]);
                if(review && i==0){await Run(2);var look=On(at);await Look("6-warm",look+new Vector3(2.6f,1.6f,3.4f),look+Vector3.Up*.8f,48);}
                await Run(4.5f);
            }
            await Run(12,()=>pass.Progress.Completed);Check(pass.Progress.Completed && pet.GardenEggs.All(e=>e.Tamagochi!.History.Events.Any(m=>m.Source=="mountain-lights")),told[^1]);await Run(10);Check(pass.Storm<.05f && pass.Shine>.9f,"The storm has lain down");
            if(review)
            {
                await Look("7-day",On(new(2.6f,0,-13))+Vector3.Up*2.0f,On(new(-1,0,-25))+Vector3.Up*3.4f);await Look("7-aurora",On(new(1.8f,0,-15))+Vector3.Up*1.9f,On(new(-1,0,-26))+Vector3.Up*5.6f,62,355);await Look("7-down",On(new(0,0,-24))+Vector3.Up*3.0f,On(new(0,0,4))+Vector3.Up*1.5f);
            }
            await Go("pass-meadow");Check(travel.ExpeditionArea==WorldCatalog.Meadow && Mathf.Abs(player.Position.Y-On(player.Position).Y)<.4f,"Down in the forest again");
            GD.Print($"SITES_CHECK_OK: {checks} checks");GetTree().Quit();

            async System.Threading.Tasks.Task Look(string file,Vector3 from,Vector3 to,float fov=58,double clock=60)
            {
                SetProcess(false);HideNameTags();foreach(var layer in FindChildren("*","CanvasLayer",true,false).OfType<CanvasLayer>())layer.Visible=false;
                camera.Fov=fov;camera.GlobalPosition=from;camera.LookAt(to);pet.GardenSeconds=clock;gardenSky.Advance(clock,false);horizonLightWait=0;UpdateHorizon(1);for(int i=0;i<30;i++)if(Place is CairnMission)Place.Advance(dt,player,Team());
                for(int i=0;i<5;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,file+".jpg"),.93f);
                // What the view costs.
                var view=GetViewport().GetViewportRid();RenderingServer.ViewportSetMeasureRenderTime(view,true);double gpu=0,cpu=0;for(int i=0;i<34;i++){await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);if(i<4)continue;gpu+=RenderingServer.ViewportGetMeasuredRenderTimeGpu(view)/30;cpu+=RenderingServer.ViewportGetMeasuredRenderTimeCpu(view)/30;}
                RenderingServer.ViewportSetMeasureRenderTime(view,false);GD.Print($"SITES VIEW {file}: gpu {gpu:0.0} ms, cpu {cpu:0.0} ms, draws {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):0}, primitives {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)/1e3:0}k");
            }
        }
        catch(Exception error){GD.PushError("SITES_CHECK_FAILED: "+error);GD.Print("SITES_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
