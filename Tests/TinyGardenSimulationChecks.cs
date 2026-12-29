using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Mori;
using Mori.Tiny;

// The 2D world simulation (no Godot): clock, several Tamagochi, player, travel, commands and saving,
// always on generated saves in a temp folder.
internal static class TinyGardenSimulationChecks
{
    // A generated garden: Mori, `residents` hatched Tamagochi, and (optionally) one egg and one cocoon.
    internal static PetState Garden(int residents=1,bool resting=true)
    {
        // U.9.1b: a seeded source makes the generated Tamagochi (statistics, personality, favourite) the same every run.
        var random=new Random(9100+residents*2+(resting ? 1 : 0));
        var root=PetState.NewEgg(random);root.Hatch();root.Name="Mori";root.GardenEggs.Clear();
        string[] colors={"Black","White","Yellow","Red","Green","Pink","Purple"};
        for(int i=0;i<residents;i++){var r=PetState.NewEgg(random);r.Hatch();r.Name=i==0 ? "Pebble" : "Resident"+i;root.GardenEggs.Add(new(){Id=i==0 ? "pebble" : "r"+i,Hatched=true,Tamagochi=r,Color=colors[i%colors.Length],X=3+i,Z=-2});}
        if(resting)
        {
            root.GardenEggs.Add(new(){Id="egg-1",Hatched=false,Color="Yellow",X=1,Z=1});
            var cocoon=PetState.NewEgg(random);cocoon.Hatch();cocoon.Name="Sleepy";cocoon.CocoonSeconds=9;root.GardenEggs.Add(new(){Id="cocoon-1",Hatched=true,Tamagochi=cocoon,Color="Green"});
        }
        root.AddFruit(FruitKinds.Garden,3);root.Validate();return root;
    }
    private static string Json(object value)=>JsonSerializer.Serialize(value);
    private static TinySaveSession Open(string root,string name,PetState? garden=null)
    {
        string source=Path.Combine(root,name+"-3d","pet.json");Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        SaveStore.Save(source,garden ?? Garden());return TinySaveSession.Open(Path.Combine(root,name+"-tiny"),source,DateTime.UtcNow);
    }
    private static TinyGardenSimulation Sim(TinySaveSession session,TinyWorldRegistry? world=null)=>new(session,world ?? TinyWorldRegistry.Default,id=>7+id.Length);
    private static void Run(TinyGardenSimulation sim,float seconds,float fps=60){for(int i=0;i<(int)(seconds*fps);i++)sim.Advance(1f/fps);}
    // Stand the player beside a Tamagochi (in its map) with nothing in between.
    private static void StandBy(TinyGardenSimulation sim,TinyTamagochiActor tamagochi)
    {
        var nav=sim.Navigation(tamagochi.AreaId);
        foreach(var off in new[]{new Vector2(0,70),new Vector2(70,0),new Vector2(-70,0),new Vector2(0,-70),new Vector2(50,50)})
        {var at=tamagochi.Position+off;if(nav.Clear(at,TinyPlayer.Radius) && nav.SegmentClear(at,tamagochi.Position,4)){sim.Player.Place(tamagochi.AreaId,at,Vector2.UnitY);return;}}
        sim.Player.Place(tamagochi.AreaId,tamagochi.Position,Vector2.UnitY);
    }
    private static string Fingerprint(TinyGardenSimulation sim)=>string.Join(";",sim.Actors.Select(a=>$"{a.Id}:{a.AreaId}:{a.Position.X:R},{a.Position.Y:R}:{a.Brain?.Action}:{a.State?.Energy:R}:{a.State?.Fullness:R}:{a.State?.AgeSeconds:R}"))+$"|{sim.Player.AreaId}:{sim.Player.Position}";
    // Walks the player into the gate of a route in the current map and runs until the travel has finished.
    private static void Walk(TinyGardenSimulation sim,string routeId)
    {
        var gate=sim.World.Area(sim.CurrentAreaId).Gate(routeId)!;var nav=sim.Navigation(sim.CurrentAreaId);
        sim.Player.WalkTo(nav,gate.At);
        for(int i=0;i<60*40 && sim.Travelling==null;i++)sim.Advance(1f/60);
        for(int i=0;i<60 && sim.Travelling!=null;i++)sim.Advance(1f/60);
    }

    internal static void Run(Action<bool,string> check)
    {
        string root=Path.Combine(Path.GetTempPath(),"mori-tiny-sim-"+Guid.NewGuid().ToString("N"));
        try
        {
            // ---- Roster: every member once, by stable ID; eggs and cocoons kept as still members ----
            using(var session=Open(root,"roster",Garden(3)))
            {
                var sim=Sim(session);var ids=sim.Actors.Select(a=>a.Id).ToArray();
                check(ids.Distinct().Count()==ids.Length && ids.ToHashSet().SetEquals(new[]{"main","pebble","r1","r2","egg-1","cocoon-1"}) && sim.Actors.Count(a=>a.Alive)==session.Residents.Count,"Tiny world: every garden member appears once by stable ID (4 Tamagochi, an egg and a cocoon)");
                check(sim.Actors.Where(a=>a.Alive).Select(a=>a.Brain).Distinct().Count()==4 && sim.Find("egg-1") is {Alive:false,Status:"Egg"} && sim.Find("cocoon-1") is {Alive:false,Status:"Cocoon"},"Tiny world: each Tamagochi has its own brain; the egg and the cocoon stay still with their status");
                check(sim.Actors.All(a=>a.AreaId=="garden") && sim.Actors.All(a=>sim.Navigation("garden").Clear(a.Position)) && sim.Actors.SelectMany(a=>sim.Actors.Where(b=>b!=a),(a,b)=>Vector2.Distance(a.Position,b.Position)).Min()>40,"Tiny world: without saved places everyone starts in the garden on separate open spots");
                long before=sim.TamagochiUpdates;var ages=sim.Actors.Where(a=>a.Alive).ToDictionary(a=>a.Id,a=>a.State!.AgeSeconds);Run(sim,1);
                check(sim.TamagochiUpdates-before==60*4 && sim.Actors.Where(a=>a.Alive).All(a=>Math.Abs(a.State!.AgeSeconds-ages[a.Id]-1)<1e-6),"Tiny world: every living Tamagochi is updated exactly once per step (4 × 60) and ages 1.0 s per second");
                var cocoonAge=sim.Find("cocoon-1")!.State!.AgeSeconds;Run(sim,1);
                check(sim.Find("cocoon-1")!.State!.AgeSeconds==cocoonAge && session.Garden!.GardenEggs.Count==5,"Tiny world: eggs and cocoons are not advanced or removed (their life stays in the 3D garden)");
            }
            // ---- Independence: selection never changes anyone's life ----
            {
                var shared=Garden(2);
                using var s1=Open(root,"sel-a",SaveStore.Snapshot(shared));using var s2=Open(root,"sel-b",SaveStore.Snapshot(shared));
                var a=Sim(s1);var b=Sim(s2);int switches=0;
                for(int i=0;i<60*90;i++){if(i%240==0 && a.SelectNext().Done)switches++;a.Advance(1f/60);b.Advance(1f/60);}
                check(switches>10 && Fingerprint(a)==Fingerprint(b),$"Tiny world: switching the selected Tamagochi ({switches} times) changes only the interaction target, never anyone's needs, place or action");
                var brains=a.Actors.Where(x=>x.Alive).Select(x=>x.Brain!).ToArray();
                check(brains.Select(x=>x.Position).Distinct().Count()==brains.Length && brains.Select(x=>x.PathsPlanned).Distinct().Count()>1,"Tiny world: Tamagochi move independently (own places, own decisions)");
            }
            // ---- Clock (fixed step, cap, pause), as in stage 0.1 ----
            using(var session=Open(root,"clock"))
            {
                var sim=Sim(session);long steps=sim.Steps;sim.Advance(30);long burst=sim.Steps-steps;sim.Advance(float.NaN);sim.Advance(-1);
                check(burst==15 && sim.Steps==steps+15,"Tiny world: a 30 s frame stall advances at most 0.25 s; NaN and negative frames are ignored");
                sim.Paused=true;string frozen=Fingerprint(sim);Run(sim,5);var tamagochi=sim.Active!;StandBy(sim,tamagochi);int bond=tamagochi.State!.Bond;
                check(Fingerprint(sim).Split('|')[0]==frozen.Split('|')[0] && !sim.Pet().Done && !sim.OfferFruit(FruitKinds.Garden).Done && tamagochi.State.Bond==bond,"Tiny world: pause stops every Tamagochi and refuses commands");
                sim.Paused=false;
            }
            var sharedFps=Garden(2);
            string Fps(int fps){using var session=Open(root,"fps"+fps,SaveStore.Snapshot(sharedFps));var sim=Sim(session);sim.MoveInput=new Vector2(1,1);Run(sim,6,fps);sim.MoveInput=Vector2.Zero;Run(sim,114,fps);return Fingerprint(sim);}
            string f30=Fps(30),f60=Fps(60),f144=Fps(144);
            check(f30==f60 && f60==f144,"Tiny world: two minutes at 30, 60 and 144 fps give the identical world (all Tamagochi and the player)");

            // ---- Life: walking around obstacles, never through them, no teleport; sleep ----
            using(var session=Open(root,"life",Garden(3,false)))
            {
                var sim=Sim(session);var nav=sim.Navigation("garden");bool clear=true;float worstStep=0;var last=sim.Actors.ToDictionary(a=>a.Id,a=>a.Position);var acts=new HashSet<TinyAction>();
                for(int i=0;i<60*300;i++)
                {
                    sim.Advance(1f/60);
                    foreach(var a in sim.Actors){clear&=nav.Clear(a.Position,TinyAreas.ActorRadius-.5f);worstStep=Math.Max(worstStep,Vector2.Distance(last[a.Id],a.Position));last[a.Id]=a.Position;acts.Add(a.Brain!.Action);}
                }
                float speed=sim.Actors.Max(a=>TinyTamagochiBrain.WalkSpeed(a.State!));
                check(clear && acts.Contains(TinyAction.Walk) && acts.Contains(TinyAction.Rest),"Tiny world: five minutes of four Tamagochi walking, resting and idling never put a foot into water, trunks or walls");
                check(worstStep<=speed/60+30f/60+.01f,$"Tiny world: no Tamagochi ever jumps: largest move {worstStep:0.00} px per step (walk {speed/60:0.00})");
                var tamagochi=sim.Active!;tamagochi.State!.Energy=12;tamagochi.Brain!.Choose(tamagochi.State);bool slept=false;
                for(int i=0;i<60*150 && !(slept && tamagochi.Brain.Action!=TinyAction.Sleep);i++){sim.Advance(1f/60);slept|=tamagochi.Brain.Sleeping;}
                check(slept && tamagochi.State.Energy>=TinyTamagochiBrain.WakeAtEnergy,"Tiny world: a tired Tamagochi sleeps until PetState.Tick restores Energy");
            }
            // ---- Meeting: two Tamagochi walking at each other wait, go round, and do not loop forever ----
            using(var session=Open(root,"meet",Garden(1,false)))
            {
                var sim=Sim(session);var a=sim.Find("main")!;var b=sim.Find("pebble")!;var nav=sim.Navigation("plaza");
                foreach(var (x,from) in new[]{(a,new Vector2(700,780)),(b,new Vector2(1100,780))}){x.AreaId="plaza";x.Brain!.MoveTo(nav,from);}
                a.Brain!.Force(TinyAction.Walk,a.State!,new Vector2(1100,780));b.Brain!.Force(TinyAction.Walk,b.State!,new Vector2(700,780));
                float closest=999;for(int i=0;i<60*20;i++){sim.Advance(1f/60);closest=Math.Min(closest,Vector2.Distance(a.Position,b.Position));}
                int replans=a.Brain.Replans+b.Brain.Replans;
                check(closest>=TinyAreas.ActorRadius*2-6 && replans<=2*TinyTamagochiBrain.MaxReplans+4 && (Vector2.Distance(a.Position,new Vector2(700,780))>150 || Vector2.Distance(b.Position,new Vector2(1100,780))>150),$"Tiny world: two Tamagochi meeting head-on keep apart (closest {closest:0} px), go round with {replans} replans and no endless replanning");
            }
            // ---- Commands with the player: reach, across water, pet once, one fruit, unreachable fruit ----
            using(var session=Open(root,"commands"))
            {
                var sim=Sim(session);var tamagochi=sim.Active!;var garden=session.Garden!;var nav=sim.Navigation("garden");
                sim.Player.Place("garden",nav.NearestClear(tamagochi.Position+new Vector2(400,0)),Vector2.UnitY);
                check(!sim.Pet().Done && sim.ReachProblem(tamagochi)!.StartsWith("Walk closer"),"Tiny world: a Tamagochi too far from the player cannot be petted");
                var pond=sim.World.Area("garden").Water.First(w=>w.Id=="pond");
                var north=nav.NearestClear(new Vector2(560,(pond.Shape.Min.Y+pond.Shape.Max.Y)/2-150));var south=nav.NearestClear(new Vector2(560,pond.Shape.Max.Y+40));
                tamagochi.Brain!.PlaceAt(south);sim.Player.Place("garden",nav.NearestClear(new Vector2(560,pond.Shape.Min.Y+10)),Vector2.UnitY);
                bool across=Vector2.Distance(sim.Player.Position,tamagochi.Position)<=TinyGardenSimulation.InteractRange && !nav.SegmentClear(sim.Player.Position,tamagochi.Position,4);
                check(!across || !sim.Pet().Done,"Tiny world: the player cannot pet a Tamagochi across water or through an obstacle");
                StandBy(sim,tamagochi);int bond=tamagochi.State!.Bond;float joy=tamagochi.State.Joy;
                var first=sim.Pet();var second=sim.Pet();
                check(first.Done && !second.Done && tamagochi.State.Bond==bond+1 && sim.PetsGiven==1 && tamagochi.State.Joy>joy,"Tiny world: Pet Tamagochi applies PetState.Pet once; a repeat inside the cooldown changes nothing");
                Run(sim,2);StandBy(sim,tamagochi);tamagochi.State.Fullness=40;int fruit=garden.FruitCount(FruitKinds.Garden);bond=tamagochi.State.Bond;
                var offer=sim.OfferFruit(FruitKinds.Garden);var again=sim.OfferFruit(FruitKinds.Garden);
                check(offer.Done && !again.Done && garden.FruitCount(FruitKinds.Garden)==fruit-1 && nav.Clear(tamagochi.Brain.FruitAt!.Value),"Tiny world: Offer Fruit takes exactly one fruit and puts it on open ground the Tamagochi can reach");
                float full=tamagochi.State.Fullness;for(int i=0;i<60*20 && tamagochi.Brain.FruitKind!=null;i++)sim.Advance(1f/60);
                check(tamagochi.Brain.FruitKind==null && tamagochi.State.Fullness-full>23 && tamagochi.State.Bond==bond+1 && garden.FruitCount(FruitKinds.Garden)==fruit-1,"Tiny world: the Tamagochi walks to the fruit and eats it in four FeedBite calls");
                // The way to the fruit closes while walking: the walk is given up and the fruit returns to the bag.
                for(int i=0;i<60*5 && tamagochi.Brain.Busy;i++)sim.Advance(1f/60);
                StandBy(sim,tamagochi);tamagochi.State.Fullness=40;fruit=garden.FruitCount(FruitKinds.Garden);tamagochi.Brain.Force(TinyAction.Idle,tamagochi.State);
                var placed=sim.OfferFruit(FruitKinds.Garden);var keep=tamagochi.Position;
                for(int k=0;k<24;k++){float ang=k*MathF.Tau/24;nav.SetBlocker("cage"+k,new TinyCircle(keep+new Vector2(MathF.Cos(ang),MathF.Sin(ang))*30,11));}
                int replansBefore=tamagochi.Brain.Replans;for(int i=0;i<60*10 && tamagochi.Brain.FruitKind!=null;i++)sim.Advance(1f/60);
                for(int k=0;k<24;k++)nav.SetBlocker("cage"+k,null);
                check(placed.Done && tamagochi.Brain.FruitKind==null && garden.FruitCount(FruitKinds.Garden)==fruit && tamagochi.Brain.Replans-replansBefore<=TinyTamagochiBrain.MaxReplans,$"Tiny world: when the way to the fruit is closed the Tamagochi gives up ({tamagochi.Brain.Replans-replansBefore} replans) and the uneaten fruit goes back to the bag");
                check(sim.Select("egg-1").Done && !sim.Pet().Done && sim.FeedProblem()!=null && !sim.CallHere().Done,"Tiny world: an egg can be selected and looked at, but not petted, fed or moved");
            }
            // ---- Travel: gates of WorldCatalog routes only; there and back; closed areas refused ----
            using(var session=Open(root,"travel"))
            {
                var sim=Sim(session);var visited=new List<string>{sim.CurrentAreaId};bool all=true;string failed="";
                foreach(var route in new[]{"garden-plaza","plaza-coast","coast-plaza","plaza-stadium","stadium-plaza","plaza-academy","academy-plaza","plaza-meadow","meadow-greenhouse","greenhouse-meadow","meadow-plaza","plaza-garden"})
                {
                    var r=WorldCatalog.Default.Routes.Single(x=>x.Id==route);Walk(sim,route);visited.Add(sim.CurrentAreaId);
                    var arrival=sim.World.Area(r.To).Arrival(r.Id)!;bool ok=sim.CurrentAreaId==r.To && Vector2.Distance(sim.Player.Position,arrival.Spawn)<1;all&=ok;if(!ok)failed+=" "+route;
                }
                check(all && visited.Distinct().Count()==7 && sim.Travels==12,"Tiny world: walking through the gates uses all twelve WorldCatalog routes there and back and arrives at each arrival point"+failed);
                Run(sim,1);check(sim.CurrentAreaId=="garden" && sim.Travelling==null,"Tiny world: standing at an arrival does not trigger the way back by itself");
            }
            {
                var closedCatalog=new WorldCatalog(WorldCatalog.Default.Areas.Values.Select(a=>a.Id==WorldCatalog.Greenhouse ? a with {InitiallyOpen=false} : a),WorldCatalog.Default.Routes);
                var closedWorld=new TinyWorldRegistry(TinyAreas.All,closedCatalog);
                using var session=Open(root,"closed");var sim=Sim(session,closedWorld);
                Walk(sim,"garden-plaza");Walk(sim,"plaza-meadow");var gate=closedWorld.Area(WorldCatalog.Meadow).Gate("meadow-greenhouse")!;
                sim.Player.Place(WorldCatalog.Meadow,gate.At+new Vector2(0,90),Vector2.UnitY);sim.Player.WalkTo(sim.Navigation(WorldCatalog.Meadow),gate.At);Run(sim,4);
                check(sim.CurrentAreaId==WorldCatalog.Meadow && sim.Travelling==null && sim.LastTravelProblem!=null && sim.LastTravelProblem.Contains("not open"),"Tiny world: a gate to an area that WorldCatalog.IsOpen calls closed does not let the player through");
                session.Garden!.Expedition.UnlockedAreas.Add(WorldCatalog.Greenhouse);sim.Player.Place(WorldCatalog.Meadow,gate.At+new Vector2(0,90),Vector2.UnitY);Run(sim,.2f);Walk(sim,"meadow-greenhouse");
                check(sim.CurrentAreaId==WorldCatalog.Greenhouse,"Tiny world: once the area is unlocked in the save, the same gate opens");
            }
            // ---- Moving a Tamagochi between maps: only Call here; expedition team limit; saved and reloaded ----
            using(var session=Open(root,"places",Garden(4)))
            {
                var sim=Sim(session);string before=Json(session.Garden!.GardenEggs.Select(e=>new{e.Id,e.X,e.Y,e.Z}))+Json(session.Garden.ManualLocation ?? (object)"none");
                Walk(sim,"garden-plaza");Walk(sim,"plaza-meadow");
                var called=new List<string>();
                foreach(var id in new[]{"main","pebble","r1","r2"})
                {
                    var tamagochi=sim.Find(id)!;for(int i=0;i<60*20 && (tamagochi.Brain!.Busy || tamagochi.Brain.Action==TinyAction.Sleep);i++)sim.Advance(1f/60);
                    sim.Select(id);if(sim.CallHere().Done)called.Add(id);
                }
                check(called.Count==TinyGardenSimulation.ExpeditionTeamLimit && sim.InArea(WorldCatalog.Meadow).Count(a=>a.Alive)==3 && sim.InArea("garden").Count(a=>a.Alive)==2,"Tiny world: Call here brings Tamagochi into the meadow until the expedition team of three is full; the rest stay home");
                check(sim.Actors.Where(a=>a.AreaId==WorldCatalog.Meadow).All(a=>sim.Navigation(WorldCatalog.Meadow).Clear(a.Position)) && sim.Find("egg-1")!.AreaId=="garden","Tiny world: called Tamagochi stand on open ground near the player; the egg stays in the garden");
                Run(sim,10);string places=Json(sim.Actors.Select(a=>new{a.Id,a.AreaId}));var spots=sim.Actors.ToDictionary(a=>a.Id,a=>a.Position);var player=sim.Player.Position;
                var saved=sim.Save();
                check(saved.Done && Json(session.Garden.GardenEggs.Select(e=>new{e.Id,e.X,e.Y,e.Z}))+Json(session.Garden.ManualLocation ?? (object)"none")==before,"Tiny world: 3D garden positions and PetState.ManualLocation are unchanged by 2D places");
                session.Dispose();
                using var again=TinySaveSession.Open(session.Directory,session.SourcePath,DateTime.UtcNow);var back=Sim(again);
                check(Json(back.Actors.Select(a=>new{a.Id,a.AreaId}))==places && back.Actors.All(a=>Vector2.Distance(a.Position,spots[a.Id])<.01f) && back.CurrentAreaId==WorldCatalog.Meadow && Vector2.Distance(back.Player.Position,player)<.01f,"Tiny world: reloading restores every Tamagochi's map and spot and the player's map and spot");
                var layout=File.ReadAllText(Path.Combine(again.Directory,TinySaveSession.LayoutName));
                check(layout.Contains("\"Version\": 2") && !File.ReadAllText(again.WorkingPath).Contains("AreaId"),"Tiny world: places live in tiny-layout.json version 2, never inside pet.json");
                check(SaveStore.Load(again.WorkingPath,out string warning) is {} loaded && warning=="" && loaded.GardenEggs.Count==6,"Tiny world: the 3D loader reads the saved 2D file (all members kept)");
            }
            // ---- Old layout (version 1), duplicates and damaged layouts ----
            using(var session=Open(root,"legacy"))
            {
                var dir=session.Directory;var source=session.SourcePath;session.Dispose();
                File.WriteAllText(Path.Combine(dir,TinySaveSession.LayoutName),"{\"Version\":1,\"SelectedId\":\"pebble\",\"Positions\":{\"main\":[640,455],\"pebble\":[300,560]}}");
                using var reopened=TinySaveSession.Open(dir,source,DateTime.UtcNow);
                check(reopened.Layout.Tamagochi.Count==2 && reopened.Layout.Tamagochi.Values.All(p=>p.Legacy && p.AreaId=="garden") && reopened.Layout.SelectedId=="pebble","Tiny world: an old version 1 layout is read: both positions and the selection survive");
                var sim=Sim(reopened);var garden=sim.World.Area("garden");
                check(Vector2.Distance(sim.Find("main")!.Position,garden.LegacyToMap(new(640,455)))<1 && sim.Navigation("garden").Clear(sim.Find("pebble")!.Position) && sim.Active!.Id=="pebble","Tiny world: old garden positions are mapped into the new garden (moved to open ground if needed)");
                sim.Save();var text=File.ReadAllText(Path.Combine(dir,TinySaveSession.LayoutName));
                check(text.Contains("\"Version\": 2") && !text.Contains("Positions") && !text.Contains("Legacy"),"Tiny world: saving migrates the layout to version 2");
                File.WriteAllText(Path.Combine(dir,"dup.json"),"{\"Version\":2,\"Tamagochi\":{\"main\":{\"AreaId\":\"plaza\",\"X\":900,\"Y\":800},\"main\":{\"AreaId\":\"coastal-cove\",\"X\":1500,\"Y\":700}}}");
                var dup=TinyLayoutState.Read(Path.Combine(dir,"dup.json"),out var dupProblem);
                check(dup.Tamagochi.Count<=1,"Tiny world: one ID never gets two places, even from a hand-edited layout ("+(dupProblem ?? "last entry kept")+")");
            }
            using(var session=Open(root,"damaged"))
            {
                var dir=session.Directory;var source=session.SourcePath;session.Dispose();string path=Path.Combine(dir,TinySaveSession.LayoutName);File.WriteAllText(path,"{\"Version\":2,\"Tamagochi\":");
                using var reopened=TinySaveSession.Open(dir,source,DateTime.UtcNow);bool flagged=reopened.LayoutProblem!=null;var sim=Sim(reopened);bool saved=sim.Save().Done;
                check(flagged && saved && File.ReadAllText(Path.Combine(dir,"tiny-layout.damaged.json"))=="{\"Version\":2,\"Tamagochi\":" && TinyLayoutState.Read(path,out var p2).Version==2 && p2==null,"Tiny world: a damaged layout is reported and kept as tiny-layout.damaged.json, never silently overwritten");
            }
            // ---- Read-only window: looks, changes nothing ----
            using(var owner=Open(root,"locked"))
            using(var reader=TinySaveSession.Open(owner.Directory,owner.SourcePath,DateTime.UtcNow))
            {
                var sim=Sim(reader);var tamagochi=sim.Active!;StandBy(sim,tamagochi);int bond=tamagochi.State!.Bond;tamagochi.State.Fullness=40;int fruit=reader.Garden!.FruitCount(FruitKinds.Garden);
                check(!reader.Writable && !sim.Pet().Done && !sim.OfferFruit(FruitKinds.Garden).Done && !sim.Save().Done && !sim.CallHere().Done && tamagochi.State.Bond==bond && reader.Garden.FruitCount(FruitKinds.Garden)==fruit,"Tiny world: a read-only window refuses Pet, Offer Fruit, Call here and Save");
            }
            // ---- The largest garden: 12 residents + Mori ----
            using(var session=Open(root,"full",Garden(GardenTamagochiSlots.Capacity,false)))
            {
                var sim=Sim(session);var watch=Stopwatch.StartNew();Run(sim,60);double ms=watch.Elapsed.TotalMilliseconds;
                Console.WriteLine($"TINY_PERF: {sim.Actors.Count} Tamagochi, 60 s (3600 steps) simulated in {ms:0} ms = {ms/3600:0.000} ms per step");
                check(sim.Actors.Count==GardenTamagochiSlots.Capacity+1 && ms/3600<4,$"Tiny world: {sim.Actors.Count} Tamagochi (the most a garden holds) simulate at {ms/3600:0.000} ms per step");
            }
        }
        finally{try{Directory.Delete(root,true);}catch(IOException){}}
    }
}
