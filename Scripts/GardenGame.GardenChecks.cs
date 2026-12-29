using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --gardens-check: Leisure in Mori Garden and Coastal Cove, and travel between them, on a copied profile.
public partial class GardenGame
{
    private bool gardensStarted;
    private int gardensFrames;
    private void RunGardenChecks(){if(gardensStarted || ++gardensFrames<3)return;gardensStarted=true;CheckGardens();}

    private async void CheckGardens()
    {
        try
        {
            SetPhysicsProcess(false);
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            string input=OS.GetEnvironment("MORI_GARDENS_INPUT");
            if(!File.Exists(input))throw new Exception("An isolated copied save is required in MORI_GARDENS_INPUT.");
            var failures=new List<string>();var reports=new List<object>();
            void Check(bool ok,string text){GD.Print($"GARDENS: {(ok ? "PASS" : "FAIL")} {text}");if(!ok)failures.Add(text);}
            const float dt=1f/60;
            const string coast=LeisureDestinationCatalog.CoastalArea;
            void Quiet()
            {
                casualSocial.Cancel();introductions.Cancel();ballGame.Cancel();musicGroup.Cancel();companionWalk.Cancel();sharedRest.Cancel();
                moriLeisure.Cancel(friendArt);moriRest.Cancel();moriInterests.Cancel(friend,friendArt);CanInGarden?.Cancel(friend);
            }
            void Rested(PetState st){st.Energy=95;st.Fullness=95;st.Fun=40;st.SocialNeed=0;st.Joy=70;st.CourtshipReadiness=0;}
            async Task Fixture()
            {
                Quiet();
                pet=SaveStore.Load(input,out _);pet.GardenSeconds+=9000;
                foreach(var st in new[]{pet}.Concat(pet.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!)))Rested(st);
                navigationWanderOnly=false;mainActivity=null;carrying=false;callTime=0;sleeping=false;swimmingTrip=leavingWater=false;moriInFlight=false;
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                player.Position=new(40,0,30);friend.Visible=true;tamagochiMotion.Reset();
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            // Carry Mori through a portal exactly as the player does (SwitchZone with Mori in arms).
            async Task Carry(GardenZone next)
            {
                carrying=true;SwitchZone(next);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            async Task Put(Vector3 at)
            {
                carrying=false;friend.Position=at;friend.Rotation=Vector3.Zero;tamagochiMotion.Reset();ImportedTamagochi.ClearActionPause(friendArt);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            void HoldLeisure(){if(!MainActivity.Allows(TamagochiActivity.Leisure))MainActivity.Coordinator.Adopt(TamagochiActivity.Leisure,"TamagochiLeisure",ActivityInterruptibility.LongOptional);}
            float Depth(Vector3 p)=>CoastalCove.Water.Depth(new(p.X,p.Z));

            // Walk/rest one destination through the real Mori update; measure water, terrain and jumps.
            async Task<(bool done,float seconds,float maxDepth,float maxJump,float minAbove,string end,float sitting,float facing)> Outing(LeisureDestination d,float limit)
            {
                MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);HoldLeisure();
                int before=moriLeisure.Completions;moriLeisure.Begin(d);
                float t=0,maxDepth=0,maxJump=0,minAbove=float.MaxValue,sitting=0,facing=1;var prev=friend.Position;
                for(int f=0;t<limit && moriLeisure.Active;f++,t+=dt)
                {
                    pet.GardenSeconds+=dt;HoldLeisure();MoveFriend(dt);
                    var p=friend.Position;
                    if(zone==GardenZone.CoastalCove){maxDepth=Math.Max(maxDepth,Depth(p));minAbove=Math.Min(minAbove,p.Y-CoastalCove.Height(p.X,p.Z));}
                    maxJump=Math.Max(maxJump,new Vector2(p.X-prev.X,p.Z-prev.Z).Length());prev=p;
                    if(moriLeisure.WatchingSea){sitting+=dt;if(sitting>1.5f)facing=Math.Min(facing,friend.GlobalBasis.Z.Dot(Vector3.Left));}
                    if(f%600==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                bool done=moriLeisure.Completions>before && !moriLeisure.Active;
                var r=new{name=d.Id,done,seconds=Math.Round(t,1),maxDepth=Math.Round(maxDepth,3),maxJump=Math.Round(maxJump,3),minAbove=Math.Round(minAbove==float.MaxValue ? 0 : minAbove,3),
                    end=moriLeisure.LastFailureReason.Length>0 ? moriLeisure.LastFailureReason : pet.LeisureSelection?.Outcome,sitting=Math.Round(sitting,1),facing=Math.Round(facing,2)};
                GD.Print("GARDENS_OUTING: "+JsonSerializer.Serialize(r));reports.Add(r);
                if(moriLeisure.Active)moriLeisure.Cancel(friendArt);
                return (done,t,maxDepth,maxJump,minAbove==float.MaxValue ? 0 : minAbove,r.end ?? "",sitting,facing);
            }

            // ---- 1. Registry: garden IDs untouched, coastal IDs stable and separate ----
            Check(LeisureDestinationCatalog.All.Count==8 && LeisureDestinationCatalog.For("garden").SequenceEqual(LeisureDestinationCatalog.All) &&
                LeisureDestinationCatalog.Coastal.All(d=>d.Id.StartsWith("coastal-cove/leisure/")) && LeisureDestinationCatalog.For("plaza").Count==0,
                "Mori Garden keeps its 8 destinations; Coastal Cove has its own stable IDs; the plaza has none");

            // ---- 2. Garden → Plaza → Coastal Cove with an activity running ----
            await Fixture();
            foreach(var e in world.GetChildren().OfType<GardenEgg>())e.Position=new(60,0,40);
            int residentsBefore=world.GetChildren().OfType<GardenEgg>().Count();
            string personality=JsonSerializer.Serialize(pet.Personality),learned=JsonSerializer.Serialize(pet.LearnedPreferences);
            var oldEvents=pet.History.Events.Select(e=>(e.Kind,e.Source,e.Area)).ToArray();
            var gardenBias=LeisureDestinationCatalog.All.Select(d=>TamagochiLeisurePreferenceScorer.Evaluate(pet.History,"garden",d.Id).TotalBias).ToArray();
            friend.Position=TamagochiLeisure.Routes[1][0]+new Vector3(0,0,-1);
            MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);HoldLeisure();moriLeisure.BeginRoute(1);
            for(int f=0;f<60;f++){HoldLeisure();MoveFriend(dt);}
            bool wasActive=moriLeisure.Active;
            await Carry(GardenZone.Lobby);
            Check(wasActive && !moriLeisure.Active && !moriLeisure.Observation.Active && MainActivity.Coordinator.SelectedActivity==null && !swimmingTrip && !moriSwim.Active && moriLeisure.CurrentWaypointForReport==null,
                "leaving Mori Garden cancels the running Leisure route and clears goals and timers");
            await Carry(GardenZone.CoastalCove);
            await Put(CoastalCove.LandPoint(new(1,0,-3)));
            Check(zone==GardenZone.CoastalCove && petZone==GardenZone.CoastalCove && Depth(friend.Position)<.02f && Math.Abs(friend.Position.Y-CoastalCove.Height(friend.Position.X,friend.Position.Z))<.2f,
                $"Mori arrives in Coastal Cove on dry beach ({friend.Position})");

            // ---- 3. The coordinator sees coastal places of the right area ----
            MainActivity.Reset();
            for(int f=0;f<30;f++){pet.GardenSeconds+=dt;MoveFriend(dt);}
            var seen=pet.LeisureSelection;
            var coastalIds=LeisureDestinationCatalog.Coastal.Select(d=>d.Id).ToHashSet();
            var available=seen?.Destinations.Where(d=>d.Available).Select(d=>d.Id).ToArray() ?? Array.Empty<string>();
            reports.Add(new{name="coastal-availability",area=seen?.AreaId,available});
            GD.Print("GARDENS_AVAILABLE: "+string.Join(", ",available));
            Check(seen?.AreaId==coast && available.Length>=3 && available.All(coastalIds.Contains) && seen!.Destinations.All(d=>coastalIds.Contains(d.Id)),
                "the activity coordinator offers only Coastal Cove places there (both shore walks and sea views pass the route checks)");

            // ---- 4. Walks along the shore ----
            foreach(var d in LeisureDestinationCatalog.Coastal.Where(d=>d.Type==LeisureDestinationType.Route))
            {
                var first=LeisureAreas.Ground(coast,d.Points[0]);await Put(CoastalCove.LandPoint(first+new Vector3(1.6f,0,-1.2f)));Rested(pet);
                int memories=pet.History.Events.Count(e=>e.Source==d.Id);
                var walk=await Outing(d,150);
                var memory=pet.History.Events.FirstOrDefault(e=>e.Source==d.Id);
                Check(walk.done && memory!=null && memory.Area==coast && memory.Kind==TamagochiMemoryKind.Pleasant && pet.History.Events.Count(e=>e.Source==d.Id)>=Math.Max(1,memories),
                    $"{d.Id}: Mori walks the whole shore route and remembers it as a pleasant coastal place ({walk.seconds:0.0} s)");
                Check(walk.maxDepth<.02f && walk.minAbove>-.12f && walk.maxJump<.2f,
                    $"{d.Id}: never in the water (max depth {walk.maxDepth:0.000}), never below the terrain ({walk.minAbove:+0.00;-0.00}), no teleport (max step {walk.maxJump:0.000} m)");
            }

            // ---- 5. A calm rest with a view of the sea ----
            {
                var d=LeisureDestinationCatalog.Coastal.First(x=>x.Type==LeisureDestinationType.View);
                await Put(CoastalCove.LandPoint(LeisureAreas.Ground(coast,d.Points[0])+new Vector3(2.5f,0,1.5f)));Rested(pet);
                var rest=await Outing(d,60);
                Check(rest.done && rest.sitting>=5.5f && rest.sitting<=14.5f && rest.facing>.8f && rest.maxDepth<.02f,
                    $"{d.Id}: Mori sits facing the sea for a short calm rest ({rest.sitting:0.0} s, facing {rest.facing:0.00}) and then stands up");
                Check(pet.History.Events.Any(e=>e.Source==d.Id && e.Area==coast),"a completed sea-view rest is remembered for Coastal Cove");
            }

            // ---- 6. Watching the sea (and the palms) from land ----
            {
                await Put(CoastalCove.LandPoint(new(CoastalCove.Shore(2)+5,0,2)));Rested(pet);pet.GardenSeconds+=400;
                MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);HoldLeisure();
                bool began=moriLeisure.Observation.TryBegin(friend,friendArt,pet,GardenObservationKind.Sea);
                int done=moriLeisure.Observation.Completed;float watching=0,maxDepth=0,facing=1;
                for(int f=0;f<40/dt && moriLeisure.Active;f++)
                {
                    pet.GardenSeconds+=dt;HoldLeisure();MoveFriend(dt);maxDepth=Math.Max(maxDepth,Depth(friend.Position));
                    if(moriLeisure.Observation.Watching){watching+=dt;if(watching>1)facing=Math.Min(facing,friend.GlobalBasis.Z.Dot(Vector3.Left));}
                }
                reports.Add(new{name="sea-observation",began,watching=Math.Round(watching,1),facing=Math.Round(facing,2),maxDepth,reason=moriLeisure.Observation.LastReason});
                Check(began && moriLeisure.Observation.Completed==done+1 && watching>=3.9f && facing>.6f && maxDepth<.02f,
                    $"Mori walks to the waterline and watches the sea from dry land ({watching:0.0} s, facing {facing:0.00})");
                var palms=world.GetChildren().OfType<StaticBody3D>().Where(b=>b.HasMeta("coastal_palm")).ToArray();
                bool palm=false;string palmReason="no palms";
                foreach(var tree in palms.OrderBy(b=>b.Position.X))
                {
                    var foot=tree.Position+Vector3.Down*1.55f;var spot=CoastalCove.LandPoint(foot+new Vector3(-3,0,0));
                    if(Depth(spot)>.02f)continue;
                    await Put(spot);pet.GardenSeconds+=400;MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);HoldLeisure();
                    if(!moriLeisure.Observation.TryBegin(friend,friendArt,pet,GardenObservationKind.Palm)){palmReason="no safe viewing spot";continue;}
                    int was=moriLeisure.Observation.Completed;
                    for(int f=0;f<40/dt && moriLeisure.Active;f++){pet.GardenSeconds+=dt;HoldLeisure();MoveFriend(dt);}
                    palm=moriLeisure.Observation.Completed==was+1;palmReason=moriLeisure.Observation.LastReason;break;
                }
                reports.Add(new{name="palm-observation",palms=palms.Length,palm,palmReason});
                Check(palms.Length>0 && palm,$"the existing palms are landmarks Mori sometimes looks at ({palms.Length} palms, {palmReason})");
            }

            // ---- 7. Safety at the water ----
            {
                await Put(CoastalCove.LandPoint(new(CoastalCove.Shore(0)+3,0,0)));
                var sea=new Vector3(CoastalCove.Shore(0)-4,0,0);sea.Y=CoastalCove.Water.Bed(sea.X,sea.Z);
                var probe=TamagochiGroundNavigation.CheckPoint(friend,sea,NavigationContext.Coast,friend.Position.Y,3,drop:3);
                var segment=TamagochiGroundNavigation.CheckSegment(friend,friend.Position,sea,NavigationContext.Coast);
                Check(probe.Reason==GroundRejection.Water && segment!=GroundRejection.None,$"coastal Leisure ground rejects sea water ({probe.Reason}, {segment})");
                // A route whose path is walled off is not offered at all.
                var d=LeisureDestinationCatalog.Coastal.First(x=>x.Type==LeisureDestinationType.Route);var at=LeisureAreas.Ground(coast,d.Points[0]);
                var walls=new List<Node>();
                foreach(var (offset,size) in new[]{(new Vector3(0,0,1.6f),new Vector3(3.6f,2,.3f)),(new Vector3(0,0,-1.6f),new Vector3(3.6f,2,.3f)),(new Vector3(1.6f,0,0),new Vector3(.3f,2,3.6f)),(new Vector3(-1.6f,0,0),new Vector3(.3f,2,3.6f))})
                {var wall=new StaticBody3D{Position=at+offset+Vector3.Up};wall.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=size}});world.AddChild(wall);walls.Add(wall);}
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                await Put(CoastalCove.LandPoint(at+new Vector3(4,0,0)));TamagochiLeisure.ForgetReachability();
                moriLeisure.InspectTargets(friend);
                bool offered=pet.LeisureSelection?.Destinations.Any(x=>x.Id==d.Id && x.Available)==true;
                foreach(var w in walls)w.Free();
                Check(!offered,"a shore route whose waypoint is walled off is not offered (checked before it starts)");
                // Stuck on the way: cancelled, no pleasant memory, normal behaviour again.
                await Put(CoastalCove.LandPoint(at+new Vector3(1.5f,0,-1)));TamagochiLeisure.ForgetReachability();
                MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);HoldLeisure();
                var stuckRoute=LeisureDestinationCatalog.Coastal[1];
                int Remembered()=>pet.History.Events.Where(e=>e.Source==stuckRoute.Id).Sum(e=>e.Occurrences);
                int memories=Remembered();string habits=JsonSerializer.Serialize(pet.ActivityHabits);
                moriLeisure.Begin(stuckRoute);var frozen=friend.Position;
                for(int n=0;n<160 && moriLeisure.Active;n++){friend.Position=frozen;moriLeisure.Step(friend,friendArt,pet,tamagochiMotion,.1f,true);}
                reports.Add(new{name="stuck",active=moriLeisure.Active,reason=moriLeisure.LastFailureReason,outcome=pet.LeisureSelection?.Outcome,memories,after=Remembered()});
                Check(!moriLeisure.Active && moriLeisure.LastFailureReason=="Leisure route blocked" && Remembered()==memories && JsonSerializer.Serialize(pet.ActivityHabits)==habits,
                    $"a walk that gets stuck is cancelled safely and is not remembered as a good experience ({moriLeisure.LastFailureReason})");
                var start=friend.Position;wanderTime=0;
                for(int f=0;f<300;f++){pet.GardenSeconds+=dt;MoveFriend(dt);}
                Check(friend.Position.DistanceTo(start)>.4f && Depth(friend.Position)<=CoastalCove.MaxWadingDepth,"after a cancelled outing Mori goes on with ordinary life in the cove");
            }

            // ---- 7b. Mori left in the cove while the player visits the plaza ----
            {
                var spot=CoastalCove.LandPoint(new(4,0,3));await Put(spot);for(int f=0;f<10;f++)MoveFriend(dt);var left=friend.Position;
                carrying=false;SwitchZone(GardenZone.Lobby);bool hidden=!friend.Visible && petZone==GardenZone.CoastalCove;
                SwitchZone(GardenZone.CoastalCove);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                Check(hidden && friend.Visible && FlatDistance(friend.Position,left)<.3f && Depth(friend.Position)<.02f && !moriLeisure.Active,
                    $"Mori left on the beach waits there and is found at the same place ({left} → {friend.Position})");
            }

            // ---- 8. Separate preferences ----
            var gardenAfter=LeisureDestinationCatalog.All.Select(d=>TamagochiLeisurePreferenceScorer.Evaluate(pet.History,"garden",d.Id).TotalBias).ToArray();
            var coastalLearned=LeisureDestinationCatalog.Coastal.Select(d=>TamagochiLeisurePreferenceScorer.Evaluate(pet.History,coast,d.Id).LearnedBias).ToArray();
            reports.Add(new{name="preferences",gardenBefore=gardenBias,gardenAfter,coastalLearned});
            Check(gardenAfter.SequenceEqual(gardenBias) && coastalLearned.Count(b=>b>0)>=2 &&
                LeisureDestinationCatalog.Coastal.All(d=>TamagochiLeisurePreferenceScorer.Evaluate(pet.History,"garden",d.Id).SelectionWeight==0),
                "coastal outings raise interest in coastal places only; Mori Garden preferences are unchanged");

            // ---- 9. Coastal Cove → Plaza → Mori Garden ----
            {
                var d=LeisureDestinationCatalog.Coastal[0];await Put(CoastalCove.LandPoint(LeisureAreas.Ground(coast,d.Points[0])+new Vector3(1.5f,0,0)));
                MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);HoldLeisure();moriLeisure.Begin(d);
                for(int f=0;f<60;f++){HoldLeisure();MoveFriend(dt);}
                bool active=moriLeisure.Active;
                await Carry(GardenZone.Lobby);
                bool cleared=!moriLeisure.Active && moriLeisure.CurrentWaypointForReport==null && MainActivity.Coordinator.SelectedActivity==null;
                await Carry(GardenZone.Garden);
                for(int f=0;f<30;f++)MoveFriend(dt);   // in the player's hands, as in play
                bool carried=carrying && friend.Visible && petZone==GardenZone.Garden && friend.Position.DistanceTo(player.Position)<1.5f;
                ReleaseMori(false);var setDown=setDownTo;
                // The set-down animation runs in the player update (paused here); finish it at its real target.
                FinishSetDownForCheck();friend.Position=setDownTo;await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); // U.8.5в: the shared set-down
                // The plaza gate stands at the pond's edge: set down right there, Mori may land in the shallows and paddles out (3.3).
                bool wetAtSetDown=GardenArt.IsPondWater(setDown);float outAt=-1;
                for(int f=0;f<60/dt;f++){pet.GardenSeconds+=dt;MoveFriend(dt);if(f%600==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);if(!tamagochiMotion.IsSwimmingAt(friend) && !tamagochiMotion.Airborne){outAt=f*dt;if(f*dt>2)break;}}
                reports.Add(new{name="back-in-garden",carried,setDown=setDown.ToString(),at=friend.Position.ToString(),swimming=tamagochiMotion.IsSwimmingAt(friend),wetAtSetDown,outAt});
                Check(active && cleared && carried && zone==GardenZone.Garden && !tamagochiMotion.IsSwimmingAt(friend) && friend.Position.Y<.6f && friend.Position.Y>-.1f,
                    $"leaving the cove cancels its outing; Mori comes back to Mori Garden in arms and ends up on firm ground (set down {(wetAtSetDown ? "in the gate shallows" : "on land")}, dry after {outAt:0.0} s)");
                bool kept=oldEvents.All(o=>pet.History.Events.Any(e=>e.Kind==o.Kind && e.Source==o.Source && e.Area==o.Area));
                Check(JsonSerializer.Serialize(pet.Personality)==personality && JsonSerializer.Serialize(pet.LearnedPreferences)==learned && kept &&
                    pet.History.Events.Any(e=>e.Area==coast && e.Source.StartsWith("coastal-cove/leisure/")),
                    "character, learned preferences and old memories are kept; the coastal memories travel with Mori");
                Check(world.GetChildren().OfType<GardenEgg>().Count()==residentsBefore,"the residents stayed in Mori Garden");
            }

            // ---- 10. Mori Garden as before: an existing route, then the residents ----
            {
                await Fixture();
                var residents=world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi is {CanAct:true}).ToArray();
                foreach(var e in residents)e.Position=new(60,0,40);
                friend.Position=TamagochiLeisure.Routes[1][0]+new Vector3(-2.5f,0,1.5f);
                var route=await Outing(LeisureDestinationCatalog.All.First(x=>x.Id=="garden/leisure/route-1"),150);
                Check(route.done && pet.History.Events.Any(e=>e.Source=="garden/leisure/route-1" && e.Area=="garden"),$"Mori Garden route-1 completes as before and is remembered for the garden ({route.seconds:0.0} s)");
                friend.Position=TamagochiLeisure.SkySpots[0]+new Vector3(2.5f,0,1.5f);tamagochiMotion.Reset();ImportedTamagochi.ClearActionPause(friendArt);
                var sky=await Outing(LeisureDestinationCatalog.All.First(x=>x.Id=="garden/leisure/sky-0"),90);
                Check(sky.done,"Mori Garden sky watching completes as before");
                await Fixture();
                residents=world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi is {CanAct:true}).OrderBy(e=>e.Data.Id,StringComparer.Ordinal).ToArray();
                // The copied save has one resident stored inside a mountain ledge collider (a save-position problem
                // outside 3.4); start everyone on open grass so the check measures behaviour, not that spot.
                var embedded=residents.Where(e=>GardenArt.Ledges.Any(l=>Math.Abs(e.Position.X-l.Center.X)<l.Size.X*.5f && Math.Abs(e.Position.Z-l.Center.Z)<l.Size.Z*.5f && e.Position.Y<l.Center.Y+l.Size.Y*.5f-.2f)).Select(e=>e.Data.Id).ToArray();
                reports.Add(new{name="residents-saved-inside-ledge",embedded});GD.Print("GARDENS_EMBEDDED: "+string.Join(",",embedded));
                for(int i=0;i<residents.Length;i++){residents[i].Position=new(6+i*5,0,9+(i%2)*3);residents[i].Motion.Reset();}
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                var starts=residents.Select(e=>e.Position).ToArray();
                var busy=new bool[residents.Length];
                for(int f=0;f<20/dt;f++)
                {
                    pet.GardenSeconds+=dt;MoveFriend(dt);UpdateEggs(dt);
                    for(int i=0;i<residents.Length;i++)busy[i]|=residents[i].ActivityAdapter.Coordinator.SelectedActivity!=null;
                    if(f%600==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                int moved=residents.Where((e,i)=>e.Position.DistanceTo(starts[i])>.5f).Count();
                var doing=residents.Select((e,i)=>new{id=e.Data.Id,moved=Math.Round(e.Position.DistanceTo(starts[i]),2),busy=busy[i],at=e.Position.ToString(),
                    airborne=e.Motion.Airborne,recovering=e.Motion.Recovering,pausing=ImportedTamagochi.Pausing(e.Art),pose=(e.Art as ImportedTamagochi)?.PoseKind.ToString(),canAct=e.Tamagochi!.CanAct,energy=Math.Round(e.Tamagochi.Energy),activity=e.ActivityAdapter.Coordinator.SelectedActivity?.ToString() ?? "none",leisure=e.LeisureExecutor.CurrentDestinationId}).ToArray();
                reports.Add(new{name="residents",count=residents.Length,moved,doing});GD.Print("GARDENS_RESIDENTS: "+JsonSerializer.Serialize(doing));
                Check(residents.Length>0 && busy.All(b=>b) && moved>=1 &&
                    residents.All(e=>!GardenArt.IsPondWater(e.Position) || e.SwimOuting.Active) && residents.All(e=>e.LeisureExecutor.AreaId=="garden"),
                    $"the residents of Mori Garden live on as before: each chose activities, {moved}/{residents.Length} walked in 20 s, Leisure in the garden");
            }

            File.WriteAllText(Path.Combine(directory,"gardens-check.json"),JsonSerializer.Serialize(new{passed=failures.Count==0,failures,reports},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print(failures.Count==0 ? "GARDENS_OK" : "GARDENS_FAILED: "+string.Join(" | ",failures));
            GetTree().Quit(failures.Count==0 ? 0 : 1);
        }
        catch(Exception ex){GD.PushError("GARDENS_FAILED: "+ex);GetTree().Quit(1);}
    }
}
