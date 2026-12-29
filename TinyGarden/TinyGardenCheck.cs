using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using NVector2=System.Numerics.Vector2;

namespace Mori.Tiny;

// --tiny-check: drives the real 2D scene on a COPY of a MoriGarden save (MORI_TINY_SOURCE) in a test
// folder (MORI_TEST_DIRECTORY), both inside artifacts. Writes tiny-check.txt and screenshots there.
// MORI_TINY_CHECK_PART=perf runs only the many-Tamagochi movement and frame-time part.
public partial class TinyGardenGame
{
    private bool checkDriving;
    private async void RunCheck()
    {
        checkDriving=true;var log=new StringBuilder();int checks=0,failures=0;
        void Line(string text){GD.Print("TINY_CHECK: "+text);log.AppendLine(text);}
        void Check(bool ok,string text){checks++;if(!ok)failures++;Line((ok ? "PASS " : "FAIL ")+text);}
        string dir=Session!.Directory;string part=OS.GetEnvironment("MORI_TINY_CHECK_PART");
        async Task Frames(int count,float dt=1f/60,int every=1){for(int i=0;i<count;i++){Advance(dt);if(i%every==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}}
        async Task Shot(string name){await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(Path.Combine(dir,name+".png"));}
        string Json(object value)=>JsonSerializer.Serialize(value);
        var sim=Simulation!;
        int CountInTree<T>() where T:Node{int n=0;void Walk(Node node){if(node is T)n++;foreach(Node c in node.GetChildren())Walk(c);}Walk(GetTree().Root);return n;}
        // Walks into a route's gate (as the player would) and waits until the next map is shown.
        async Task<bool> Travel(string routeId)
        {
            var gate=World.Area(sim.CurrentAreaId).Gate(routeId)!;string from=sim.CurrentAreaId;
            if(!sim.Player.WalkTo(sim.Navigation(from),gate.At))return false;
            for(int i=0;i<60*40 && sim.Travelling==null;i++){Advance(1f/60);if(i%2==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            for(int i=0;i<90 && sim.Travelling!=null;i++){Advance(1f/60);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            await Frames(10);return sim.CurrentAreaId!=from;
        }
        void StandBy(TinyTamagochiActor tamagochi)
        {
            var nav=sim.Navigation(tamagochi.AreaId);
            foreach(var off in new[]{new NVector2(0,80),new NVector2(80,0),new NVector2(-80,0),new NVector2(0,-80)})
            {var at=tamagochi.Position+off;if(nav.Clear(at,TinyPlayer.Radius) && nav.SegmentClear(at,tamagochi.Position,4)){sim.Player.Place(tamagochi.AreaId,at,NVector2.UnitY);return;}}
        }
        try
        {
            var garden=Session.Garden!;
            if(part=="perf"){await Performance(Line,Check,Frames,Shot);goto Done;}
            Check(!Session.Demo && Session.Writable && Session.Unsaved && !File.Exists(Session.WorkingPath),"A copy of an existing MoriGarden save was loaded; nothing was written yet");
            Line($"Members: {string.Join(", ",sim.Actors.Select(a=>$"{a.Name} [{a.Id[..Math.Min(8,a.Id.Length)]}] {a.Status} in {a.AreaId}"))}; bag {string.Join(", ",FeedableFruit.Select(k=>k+"×"+garden.FruitCount(k)))}");
            var ids=sim.Actors.Select(a=>a.Id).ToList();
            Check(ids.Distinct().Count()==ids.Count && sim.Actors.Count(a=>a.Alive)==Session.Residents.Count && sim.Actors.Count==Session.Residents.Count+Session.Resting.Count,"Every member of the save appears once by stable ID (hatched Tamagochi live, eggs and cocoons stay still)");

            // 1. Scene structure, built from the garden map's definition.
            await Frames(40);await Shot("01-garden");
            var area=World.Area("garden");var root=AreaRoot!;
            int expectedProps=area.Props.Count(p=>Art.Art(p.Art)!=null);
            int drawnProps=root.GetNode("World").GetChildren().Count(n=>n.Name.ToString().StartsWith("Prop"))+root.GetNode("GroundDecor").GetChildren().Count(n=>n.Name.ToString().StartsWith("Prop"))+root.GetNode("Foreground").GetChildren().Count(n=>n.Name.ToString().StartsWith("Prop"));
            Check(root.GetNode("Ground") is Sprite2D && root.GetNode("Water") is TinyWaterSparkles && root.GetNode("World") is Node2D {YSortEnabled:true} && drawnProps==expectedProps,$"The garden is built from its map definition: tiled ground, water, {drawnProps} objects in a Y-sorted world");
            Check(CountInTree<Camera2D>()==1 && CountInTree<CanvasLayer>()==1 && CountInTree<TinyPlayerView>()==1,"One camera, one HUD and one player in the scene");
            Check(views.Count==sim.InArea("garden").Count(a=>a.Alive) && resting.Count==sim.InArea("garden").Count(a=>!a.Alive),$"Every member in the garden is drawn once ({views.Count} Tamagochi, {resting.Count} still)");
            var visible=CameraVisibleSize;Check(visible.X<=area.Size.X+.5f && visible.Y<=area.Size.Y+.5f && camera.LimitRight==(int)area.Size.X && camera.LimitBottom==(int)area.Size.Y,$"The camera shows {visible.X:0}×{visible.Y:0} of the {area.Size.X}×{area.Size.Y} map and is held inside its edges");

            // 2. Several Tamagochi live at once: all move on their own, never through obstacles, never overlapping much.
            var nav=sim.Navigation("garden");var start=sim.Actors.Where(a=>a.Alive).ToDictionary(a=>a.Id,a=>a.Position);bool clear=true;float closest=999;
            for(int i=0;i<900;i++)
            {
                Advance(1f/30);if(i%3==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                var living=sim.InArea("garden").Where(a=>a.Alive).ToList();
                foreach(var a in living){clear&=nav.Clear(a.Position,TinyAreas.ActorRadius-.5f);foreach(var b in living)if(a!=b && a.Brain!.Walking && b.Brain!.Walking)closest=Math.Min(closest,NVector2.Distance(a.Position,b.Position));}
                if(i==300)await Shot("02-garden-tamagochi-a");if(i==600)await Shot("03-garden-tamagochi-b");
            }
            int moved=sim.Actors.Count(a=>a.Alive && NVector2.Distance(start[a.Id],a.Position)>40);
            Line($"30 s of garden life: {moved}/{start.Count} Tamagochi moved, closest walking pair {closest:0} px");
            Check(clear && moved>=Math.Max(1,start.Count-1),"Several Tamagochi move on their own at the same time and never stand in water, trunks or rocks");
            Check(closest>=TinyAreas.ActorRadius*2-8,"Walking Tamagochi do not walk through each other");

            // 3. Depth: the selected Tamagochi behind a fruit tree (crown covers it) and in front of it.
            var tamagochi=sim.Active!.Alive ? sim.Active : sim.Actors.First(a=>a.Alive);sim.Select(tamagochi.Id);
            var tree=area.Props.First(p=>p.Art=="shared/plants/tree_fruit_0");var behind=nav.NearestClear(tree.At+new NVector2(0,-46));var front=nav.NearestClear(tree.At+new NVector2(0,60));
            tamagochi.Brain!.Force(TinyAction.Idle,tamagochi.State!);tamagochi.Brain.PlaceAt(behind);sim.Player.Place("garden",nav.NearestClear(tree.At+new NVector2(150,90)),NVector2.UnitY);
            await Frames(20);camera.ResetSmoothing();await Shot("04-depth-behind-tree");
            var treeSprite=root.GetNode("World").GetChildren().OfType<Sprite2D>().First(s=>s.Position==new Vector2(tree.At.X,tree.At.Y));
            bool behindOrder=View!.Position.Y<treeSprite.Position.Y;
            tamagochi.Brain.PlaceAt(front);await Frames(20);await Shot("05-depth-front-of-tree");bool frontOrder=View.Position.Y>treeSprite.Position.Y;
            Check(behindOrder && frontOrder,$"Depth follows the feet: behind the trunk ({behind.Y:0} < {tree.At.Y:0}) and in front of it ({front.Y:0} > {tree.At.Y:0}); see screenshots 04 and 05");

            // 4. Travel through all six maps by walking, there and back, bringing a Tamagochi into each.
            var states=Json(sim.Actors.Where(a=>a.State!=null).Select(a=>new{a.Id,a.State!.Name,a.State.Statistics,a.State.Personality}));
            var tour=new[]{"garden-plaza","plaza-coast","coast-plaza","plaza-stadium","stadium-plaza","plaza-meadow","meadow-greenhouse","greenhouse-meadow","meadow-plaza","plaza-garden"};
            int shotIndex=6;var seenAreas=new HashSet<string>{"garden"};
            foreach(var routeId in tour)
            {
                var oldRoot=AreaRoot;int loads=AreaLoads;var route=World.Catalog.Routes.Single(r=>r.Id==routeId);
                bool arrived=await Travel(routeId);var here=World.Area(sim.CurrentAreaId);
                Check(arrived && sim.CurrentAreaId==route.To && AreaLoads==loads+1 && !IsInstanceValid(oldRoot),$"Route {routeId}: walking into the gate leads to {route.To}; the previous map's nodes are freed");
                if(!seenAreas.Add(route.To))continue;
                // Walk into the middle of the map, so the picture shows the place, then call the Tamagochi.
                sim.Player.WalkTo(sim.Navigation(here.Id),here.DefaultSpawn);for(int i=0;i<60*20 && sim.Player.HasPath;i++){Advance(1f/60);if(i%2==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
                tamagochi.Brain!.Force(TinyAction.Idle,tamagochi.State!);sim.Select(tamagochi.Id);var call=sim.CallHere();ShowMessage(call.Message,3);await Frames(40);
                visible=CameraVisibleSize;
                int props=AreaRoot!.GetNode("World").GetChildren().Count(n=>n.Name.ToString().StartsWith("Prop"))+AreaRoot.GetNode("GroundDecor").GetChildren().Count(n=>n.Name.ToString().StartsWith("Prop"))+AreaRoot.GetNode("Foreground").GetChildren().Count(n=>n.Name.ToString().StartsWith("Prop"));
                Check(props==here.Props.Count(p=>Art.Art(p.Art)!=null) && AreaRoot.GetNode("GroundDecor").GetChildren().OfType<TinyGateMarker>().Count()==here.Gates.Count && visible.X<=here.Size.X+.5f && visible.Y<=here.Size.Y+.5f,$"{here.Title}: own map built ({props} objects, {here.Gates.Count} gates), camera inside the map");
                Check(CountInTree<Camera2D>()==1 && CountInTree<CanvasLayer>()==1 && CountInTree<TinyPlayerView>()==1 && views.Count==sim.InArea(here.Id).Count(a=>a.Alive),$"{here.Title}: still one camera, one HUD, one player; {views.Count} Tamagochi drawn ({call.Message})");
                Check(call.Done && views.ContainsKey(tamagochi.Id) && sim.Navigation(here.Id).Clear(tamagochi.Position),$"{here.Title}: {tamagochi.Name} was called here and stands on open ground near the player");
                int creatures=AreaRoot.GetNode("World").GetChildren().OfType<TinyCreatureView>().Count()+AreaRoot.GetNode("GroundDecor").GetChildren().OfType<TinyCreatureView>().Count();
                Line($"{here.Title}: creatures shown {creatures} of {here.Creatures.Count} defined (collected or locked habitats stay empty)");
                await Shot($"{shotIndex++:00}-area-{here.Id}");
            }
            Check(seenAreas.Count==6 && sim.CurrentAreaId=="garden","All six maps were visited by walking and the last way back led home");
            Check(Json(sim.Actors.Where(a=>a.State!=null).Select(a=>new{a.Id,a.State!.Name,a.State.Statistics,a.State.Personality}))==states && sim.Actors.Select(a=>a.Id).SequenceEqual(ids),"No member was lost, duplicated or changed in name, stats or personality by travelling");
            tamagochi.Brain!.Force(TinyAction.Idle,tamagochi.State!);sim.Select(tamagochi.Id);CallHere();await Frames(20);

            // 5. Rest: sit down, sit, stand up.
            tamagochi.Brain.PlaceAt(nav.NearestClear(area.RestSpots[0]+new NVector2(-120,-40)));tamagochi.Brain.Force(TinyAction.Rest,tamagochi.State!,area.RestSpots[0]);
            var stages=new List<string>();
            for(int i=0;i<300 && (tamagochi.Brain.Action==TinyAction.Rest || stages.Count==0);i++){Advance(1f/30);string s=tamagochi.Brain.Action+":"+tamagochi.Brain.Stage;if(stages.Count==0 || stages[^1]!=s)stages.Add(s);if(i%2==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            Check(stages.Take(3).SequenceEqual(new[]{"Rest:Starting","Rest:Doing","Rest:Ending"}),"Rest has a visible sit-down, a seated rest and a stand-up");
            // 6. Sleep restores Energy through PetState.Tick.
            tamagochi.State!.Energy=18;tamagochi.Brain.Choose(tamagochi.State);bool slept=false;bool shotSleep=false;
            for(int i=0;i<2400 && !(slept && tamagochi.Brain.Action!=TinyAction.Sleep);i++){Advance(1f/30);slept|=tamagochi.Brain.Sleeping;if(i%4==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);if(!shotSleep && tamagochi.Brain.Sleeping && tamagochi.Brain.StageTime>1.5f){shotSleep=true;sim.Player.Place("garden",nav.NearestClear(tamagochi.Position+new NVector2(140,80)),NVector2.UnitY);await Frames(10);await Shot("12-sleep");}}
            Check(slept && tamagochi.State.Energy>=TinyTamagochiBrain.WakeAtEnergy && tamagochi.Brain.Action!=TinyAction.Sleep,"A tired Tamagochi goes to rest, sleeps until Energy is restored by the shared rules, then wakes");
            // 7. Pet once per press, only within reach.
            await Frames(30);tamagochi.Brain.Force(TinyAction.Idle,tamagochi.State);sim.Player.Place("garden",nav.NearestClear(tamagochi.Position+new NVector2(500,0)),NVector2.UnitY);
            int bond=tamagochi.State.Bond;TryPet();ReleasePet();Check(tamagochi.State.Bond==bond,"A Tamagochi out of reach is not petted");
            StandBy(tamagochi);await Frames(70);bond=tamagochi.State.Bond;
            TryPet();for(int i=0;i<90;i++){TryPet();Advance(1f/60);if(i==20)await Shot("13-pet");await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            int afterHold=tamagochi.State.Bond;ReleasePet();await Frames(70);StandBy(tamagochi);TryPet();ReleasePet();
            Check(afterHold==bond+1 && tamagochi.State.Bond==bond+2,"Petting uses PetState.Pet once per press; holding the press gives nothing more");
            // 8. Feed: one fruit, eaten in four bites, put down where the Tamagochi can walk.
            await Frames(80);if(FeedableFruit.All(k=>garden.FruitCount(k)<=0)){garden.AddFruit(FruitKinds.Garden,1);Line("test fixture added 1 Garden Fruit to the copied bag");}
            for(int i=0;i<300 && (tamagochi.Brain.Busy || tamagochi.Brain.Action==TinyAction.Sleep);i++)await Frames(1);
            StandBy(tamagochi);string kind=FeedableFruit.First(k=>garden.FruitCount(k)>0);int before=garden.FruitCount(kind);tamagochi.State.Fullness=40;float fullness=tamagochi.State.Fullness;
            bool fed=Feed(kind);bool again=Feed(kind);int afterOffer=garden.FruitCount(kind);bool shotEat=false;var fruitAt=tamagochi.Brain.FruitAt;
            for(int i=0;i<900 && tamagochi.Brain.FruitKind!=null;i++){Advance(1f/30);if(i%2==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);if(!shotEat && tamagochi.Brain.Action==TinyAction.Eat && tamagochi.Brain.BitesTaken>=2){shotEat=true;await Shot("14-eat");}}
            Check(fed && !again && afterOffer==before-1 && garden.FruitCount(kind)==before-1 && fruitAt is {} at && nav.Clear(at),"Feeding takes exactly one fruit and puts it on open ground the Tamagochi can reach; a second offer is refused");
            Check(tamagochi.Brain.BitesTaken==TinyTamagochiBrain.Bites && tamagochi.State.Fullness-fullness>23,"The meal runs through PetState.FeedBite: four bites, +24 Fullness");
            // 9. Replaceable sprites: a folder with the artist's PNG takes over that picture.
            string artDir=Path.Combine(dir,"art-override");Directory.CreateDirectory(Path.Combine(artDir,"tamagochi"));
            var custom=Image.CreateEmpty(96,128,false,Image.Format.Rgba8);custom.Fill(new Color(0,0,0,0));custom.FillRect(new Rect2I(16,8,64,112),new Color("d24fd8"));custom.SavePng(Path.Combine(artDir,"tamagochi","idle_front_0.png"));
            var overrideArt=new TinySprites(new Color("8fc4ef"),artDir);var probe=new TinyTamagochiView();AddChild(probe);probe.Build(overrideArt);
            var frame=probe.Sprite.SpriteFrames.GetFrameTexture("idle_front",0);
            Check(frame.GetWidth()==96 && frame.GetHeight()==128 && probe.ReplacedAnimations>=1 && probe.Sprite.SpriteFrames.GetFrameTexture("walk_side",0).GetWidth()==TinyPlaceholders.TamagochiCanvas,"A PNG named tamagochi/idle_front_0.png replaces that animation; pictures not supplied keep their built-in look");
            probe.QueueFree();
            Check(SharedFrameSets<=sim.Actors.Select(a=>a.Color).Distinct().Count(),$"Tamagochi pictures are shared per colour ({SharedFrameSets} frame sets for {sim.Actors.Count(a=>a.Alive)} Tamagochi)");

            // 10. Save, reload in a fresh session: every member's map and place, the player's map and place.
            var personality=Json(tamagochi.State.Personality!);var others=garden.GardenEggs.ToDictionary(e=>e.Id,e=>(e.X,e.Y,e.Z));string manual=Json(garden.ManualLocation ?? (object)"none");
            Check(SaveCopy() && File.Exists(Session.WorkingPath) && !Session.Unsaved,"Save writes the Tiny Garden copy through SaveStore");
            var places=sim.Actors.ToDictionary(a=>a.Id,a=>(a.AreaId,a.Position));var player=(sim.Player.AreaId,sim.Player.Position);
            var reloaded=SaveStore.LoadSlot(Session.WorkingPath)!;
            Check(reloaded.GardenEggs.All(e=>others[e.Id]==(e.X,e.Y,e.Z)) && Json(reloaded.ManualLocation ?? (object)"none")==manual && !File.ReadAllText(Session.WorkingPath).Contains("AreaId"),"3D positions and the saved 3D location are unchanged; 2D places stay in tiny-layout.json");
            string source=Session.SourcePath!;Session.Dispose();
            using(var reopened=TinySaveSession.Open(dir,source,DateTime.UtcNow))
            {
                var back=new TinyGardenSimulation(reopened,World,id=>7);
                Check(reopened.Writable && back.Actors.All(a=>places[a.Id].AreaId==a.AreaId && NVector2.Distance(places[a.Id].Position,a.Position)<.01f) && back.Player.AreaId==player.AreaId && NVector2.Distance(back.Player.Position,player.Position)<.01f,"Reloading restores every member's map and place and the player's");
                var reTamagochi=back.Find(tamagochi.Id)!.State!;Check(reTamagochi.Name==tamagochi.State.Name && reTamagochi.Bond==tamagochi.State.Bond && Json(reTamagochi.Personality!)==personality,"The reloaded Tamagochi keeps its name, Bond and personality");
            }
            Session=TinySaveSession.Open(dir,source,DateTime.UtcNow);

            // 11. Protections.
            using(var second=TinySaveSession.Open(dir,null,DateTime.UtcNow))Check(!second.Writable && second.Garden!=null,"A second Tiny Garden window on the same save opens read-only");
            string broken=Path.Combine(dir,"broken");Directory.CreateDirectory(broken);File.WriteAllText(Path.Combine(broken,"pet.json"),"{\"Name\":\"Mori\",\"Fullness\":");byte[] brokenBytes=File.ReadAllBytes(Path.Combine(broken,"pet.json"));
            using(var damaged=TinySaveSession.Open(broken,null,DateTime.UtcNow)){bool refused=false;try{damaged.Save();}catch(InvalidOperationException){refused=true;}Check(damaged.Problem!=null && refused && File.ReadAllBytes(Path.Combine(broken,"pet.json")).SequenceEqual(brokenBytes),"An unreadable save is reported and never overwritten");}
            string sourceDir=Path.GetDirectoryName(source)!;using(var same=TinySaveSession.Open(sourceDir,source,DateTime.UtcNow))Check(same.Problem!=null && same.Garden==null,"The 2D garden refuses to use the 3D save's own folder");
            // 12. Transfer groundwork.
            string package=TinyTransfer.Export(reloaded,tamagochi.Id,"check",DateTime.UtcNow);Check(TinyTransfer.Inspect(package,reloaded,out _)==TransferVerdict.AlreadyHere,"Transfer packages still recognise the saved Tamagochi");
            // 13. Clock and pause.
            long steps=sim.Steps;await Frames(60,1f/60);await Frames(30,1f/30);await Frames(144,1f/144);
            Check(sim.Steps==steps+180,$"Three seconds of frames at 60, 30 and 144 fps run 180 fixed steps ({sim.Steps-steps})");
            SetPaused(true);string frozen=string.Join(";",sim.Actors.Select(a=>$"{a.Position}{a.State?.Energy}"));await Frames(120);await Shot("15-paused");
            Check(frozen==string.Join(";",sim.Actors.Select(a=>$"{a.Position}{a.State?.Energy}")) && petButton.Disabled && feedButton.Disabled && Status.StartsWith("Paused"),"Pause stops every Tamagochi; Pet and Feed are unavailable while paused");
            SetPaused(false);
            await Performance(Line,Check,Frames,Shot);
        }
        catch(Exception error){failures++;Line("EXCEPTION "+error);}
        Done:
        Line(failures==0 ? $"TINY_CHECK_OK {checks}/{checks}" : $"TINY_CHECK_FAILED {checks-failures}/{checks}");
        File.WriteAllText(Path.Combine(dir,"tiny-check.txt"),log.ToString());
        Session?.Dispose();GetTree().Quit(failures==0 ? 0 : 1);
    }
    // Real-time frames in the garden with every member there (not driven by the check): FPS and frame time.
    private async Task Performance(Action<string> line,Action<bool,string> check,Func<int,float,int,Task> frames,Func<string,Task> shot)
    {
        var sim=Simulation!;
        foreach(var a in sim.Actors.Where(a=>a.Alive && a.AreaId!="garden").ToList()){sim.Select(a.Id);if(sim.CurrentAreaId=="garden"){a.Brain!.Force(TinyAction.Idle,a.State!);CallHere();}}
        if(sim.CurrentAreaId!="garden"){line("Performance: not in the garden");return;}
        await frames(30,1f/60,1);
        checkDriving=false;var watch=Stopwatch.StartNew();int frameCount=0;double worst=0,last=0;var processTimes=new List<double>();
        while(watch.Elapsed.TotalSeconds<8)
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);frameCount++;double now=watch.Elapsed.TotalMilliseconds;
            // The screenshot frame (saving a PNG) is not counted as a game frame time.
            if(frameCount>5 && frameCount!=121 && frameCount!=122)worst=Math.Max(worst,now-last);last=now;
            processTimes.Add(LastFrameWork);
            if(frameCount==120){await shot("16-many-tamagochi");last=watch.Elapsed.TotalMilliseconds;}
        }
        checkDriving=true;
        var simWatch=Stopwatch.StartNew();for(int i=0;i<600;i++)sim.Advance(1f/60);double simMs=simWatch.Elapsed.TotalMilliseconds/600;
        double fps=frameCount/watch.Elapsed.TotalSeconds;double avgProcess=processTimes.Skip(5).DefaultIfEmpty(0).Average();
        line($"Performance with {sim.Actors.Count(a=>a.Alive)} Tamagochi in the garden: {fps:0.0} FPS over 8 s, average frame {1000/fps:0.00} ms, worst frame {worst:0.0} ms, game update {avgProcess:0.00} ms per frame, simulation step {simMs:0.000} ms; navigation maps built {World.BuiltNavigationMaps}, ground pictures built {TinyAreaRenderer.GroundBuilds}");
        check(fps>=30 && simMs<4,$"Frame rate stays playable with every member in the garden ({fps:0.0} FPS)");
    }
}
