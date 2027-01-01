using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --arrival-check walks both places with the real hero, the real camera and the bodies of a young and a grown Pet.
// --arrival-views photographs them, --arrival-walk writes the frames of a walk from the train to the exit.
public partial class GardenGame
{
    private bool arrivalChecking;
    private static readonly Dictionary<GardenZone,string[]> ArrivalRoutes=new()
    {
        [GardenZone.FloodedStation]=new[]{"Train","PlatformNorth","OverTheTrack","SideDoor","CorridorTurn","CorridorLow","CorridorUp","PassageMid","CourtDoor","Court","CourtDoor","PassageMid","RotundaWest","RotundaSouth","BridgeWest","BridgeTop","BridgeEast","RotundaEast","GateHall","GateSteps","Gate","Shore1","Shore2","Shore3","Exit"},
        [GardenZone.ForgottenHillside]=new[]{"Train","Meadow","Lookout","StairTop","StairTurn","Ravine","Hollow","Ravine","Ford","Bend","Terraces","RuinGate","Valley","Exit"}
    };
    // The same way as the hero's, from the meeting place on: a Pet flies along it above the heads.
    private static readonly Dictionary<GardenZone,(string From,float Above)> ArrivalFlights=new(){[GardenZone.FloodedStation]=("Court",2.0f),[GardenZone.ForgottenHillside]=("Hollow",2.2f)};

    private async void RunArrivalCheck()
    {
        if(arrivalChecking)return;arrivalChecking=true;SetPhysicsProcess(false);var args=OS.GetCmdlineUserArgs();
        bool pictures=args.Contains("--arrival-views"),film=args.Contains("--arrival-walk");string only=args.FirstOrDefault(a=>a.StartsWith("--arrival-preview="))?.Split('=')[1] ?? "";
        string output=System.Environment.GetEnvironmentVariable("MORI_TEST_DIRECTORY") ?? ProjectSettings.GlobalizePath("res://artifacts/arrival");Directory.CreateDirectory(output);int done=0;
        try
        {
            foreach(var area in new[]{GardenZone.FloodedStation,GardenZone.ForgottenHillside})
            {
                if(only=="station" && area!=GardenZone.FloodedStation || only=="hillside" && area!=GardenZone.ForgottenHillside)continue;
                EnterArrival(area);var site=ArrivalSites.Of(area)!;gardenHudRoot.Hide();fpsLabel.Hide();await Frames(6);
                if(pictures){await Views(site);continue;}
                if(film){await Film(site);continue;}
                await Inspect(area,site);
            }
            GD.Print($"ARRIVAL_CHECK_OK: {done} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("ARRIVAL_CHECK_FAILED: "+error);GetTree().Quit(1);}

        async Task Inspect(GardenZone area,ArrivalSite site)
        {
            var wrong=new List<string>();void Note(bool good,string what){if(good)Check(true,what);else{wrong.Add(what);GD.Print("ARRIVAL WRONG: "+what);}}
            string name=site.Place.Name;var root=world.GetNode<Node3D>(name);
            Check(WorldTravel.Zone(ArrivalSites.Area(area))==area && travel.AreaId(area)==ArrivalSites.Area(area) && !WorldCatalog.Flat.Areas.ContainsKey(ArrivalSites.Area(area)) && !WorldCatalog.Default.Exits(ArrivalSites.Area(area),pet.Expedition).Any(),name+": an area of its own, and nothing in the story leads into it or out of it");
            Words.Speak("ja");Check(ArrivalTitle(area)==(area==GardenZone.FloodedStation ? "水没駅" : "忘れられた斜面"),name+": Japanese title");Words.Speak("en");
            Check(!root.FindChildren("*","Area3D",true,false).Any(),name+": no triggers");
            Check(!GardenTamagochi().Any(p=>p.Body.IsVisibleInTree()),name+": nobody waits here yet");
            // Pets, small and grown, along every way.
            foreach(var stage in new[]{PetState.Child,PetState.Adult})
            {
                var walker=new CharacterBody3D{CollisionLayer=0,CollisionMask=Barrier.Walkers,Position=site.Arrival};walker.AddChild(TamagochiBodyShape.For(new PetState{Stage=stage},Vector3.One).Collider());world.AddChild(walker);await Frames(2);
                foreach(var (a,b) in site.Place.Map.Ways)
                {
                    var why=TamagochiGroundNavigation.CheckSegment(walker,site.Place.Map.Nodes[a],site.Place.Map.Nodes[b],site.Ground);
                    // The hero may wade where a Pet would go round on dry stones.
                    bool ford=site.Water.Contains(site.Place.Map.Nodes[a]) || site.Water.Contains(site.Place.Map.Nodes[b]);
                    Note(why==GroundRejection.None || ford && why==GroundRejection.Water,$"{name}: {stage} walks {site.Place.Nodes.Keys.ElementAt(a)} - {site.Place.Nodes.Keys.ElementAt(b)} ({why})");
                }
                walker.QueueFree();
            }
            // The free air along the way from the meeting place to the exit.
            var (from,above)=ArrivalFlights[area];var route=ArrivalRoutes[area];var ball=new SphereShape3D{Radius=.45f};var space=GetViewport().World3D.DirectSpaceState;
            for(int i=Array.IndexOf(route,from);i+1<route.Length;i++)
            {
                Vector3 a=site.Place[route[i]]+Vector3.Up*above,b=site.Place[route[i+1]]+Vector3.Up*above;using var sweep=new PhysicsShapeQueryParameters3D{Shape=ball,CollisionMask=1,Transform=new(Basis.Identity,a),Motion=b-a};
                Note(space.CastMotion(sweep)[0]>.999f,$"{name}: free air from {route[i]} to {route[i+1]}");
            }
            // The hero, and the camera behind: never inside a stone.
            int inside=0,looks=0;var eye=new SphereShape3D{Radius=.12f};
            bool Buried(){using var q=new PhysicsShapeQueryParameters3D{Shape=eye,CollisionMask=1,Transform=new(Basis.Identity,camera.GlobalPosition)};return space.IntersectShape(q,1).Count>0;}
            foreach(string node in route)
            {
                var at=site.Place[node];int frame=await Walk(at,()=>{looks++;if(Buried()){inside++;if(inside<12)GD.Print("ARRIVAL WRONG: buried eye "+camera.GlobalPosition+" hero "+player.Position);}});
                Note(frame<2400 && MathF.Abs(player.Position.Y-at.Y)<.45f,$"{name}: the hero reaches {node} in {frame/60f:F1} s, height {player.Position.Y:F2} for {at.Y:F2}, at {player.Position}");
            }
            Note(inside==0,$"{name}: the camera was inside the walls in {inside} of {looks} looks");
            foreach(string node in route.Distinct())
            {
                player.Position=site.Place[node]+Vector3.Up*.02f;
                for(int k=0;k<12;k++){cameraRig.Yaw=k*MathF.Tau/12;cameraRig.Follow(player.Position,0,true);await Frames(1);if(Buried())Note(false,$"{name}: the camera looks out of a wall at {node}, turn {k}, {camera.GlobalPosition}");}
            }
            Check(true,$"{name}: all round at {route.Distinct().Count()} places the camera stays in the open");
            Check(wrong.Count==0,name+": every way is free; "+string.Join("; ",wrong));
            arrivalSafePosition=site.Arrival;player.Position=new(site.Place.Bounds.End.X-2,site.Place.Lowest-3,0);MovePlayer(1/60f,Vector3.Zero);Check(player.Position.DistanceTo(site.Arrival)<.5f,name+": a fall ends on firm ground again");
            if(DisplayServer.GetName()!="headless")
            {
                var rates=new List<string>();float low=999;
                foreach(string node in route.Distinct().Where((_,i)=>i%2==0))
                {
                    player.Position=site.Place[node]+Vector3.Up*.02f;cameraRig.Follow(player.Position,0,true);await Frames(8);ulong start=Time.GetTicksUsec();for(int i=0;i<40;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    float rate=40e6f/Math.Max(1,Time.GetTicksUsec()-start);low=MathF.Min(low,rate);rates.Add($"{node} {rate:F0}");
                }
                GD.Print($"ARRIVAL SPEED {name}: {GetViewport().GetVisibleRect().Size}, lowest {low:F0}; "+string.Join(", ",rates)+$"; draws {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)}, triangles {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)}");
            }
        }

        async Task<int> Walk(Vector3 at,Action? look=null)
        {
            int frame=0;
            for(;frame<2400;frame++)
            {
                var delta=at-player.Position;delta.Y=0;if(delta.Length()<.22f)break;
                cameraRig.Yaw=Mathf.LerpAngle(cameraRig.Yaw,MathF.Atan2(-delta.X,-delta.Z),.05f);MovePlayer(1/60f,delta.Normalized());cameraRig.Follow(player.Position,1/60f);
                if(frame%10==0){await Frames(1);look?.Invoke();}
            }
            for(int i=0;i<10;i++)MovePlayer(1/60f,Vector3.Zero);return frame;
        }

        // "name:x,y,z:x,y,z[:fov]" or "name:@Node:yaw:pitch:distance[:turn]" (the hero stands there), separated by ";".
        async Task Views(ArrivalSite site)
        {
            var culture=System.Globalization.CultureInfo.InvariantCulture;string list=System.Environment.GetEnvironmentVariable("MORI_ARRIVAL_VIEWS") ?? "";float N(string s)=>float.Parse(s,culture);Vector3 V(string s){var p=s.Split(',').Select(N).ToArray();return new(p[0],p[1],p[2]);}
            SetProcess(false);
            foreach(string line in list.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
            {
                var part=line.Split(':');
                if(part[1][0]=='@')
                {
                    var stand=part[1][1..];player.Position=(stand.Contains(',') ? V(stand) : site.Place[stand])+Vector3.Up*.02f;for(int i=0;i<20;i++)MovePlayer(1/60f,Vector3.Zero);
                    cameraRig.Yaw=N(part[2])*MathF.PI/180;cameraRig.Pitch=N(part[3]);cameraRig.Distance=N(part[4]);if(part.Length>5)player.Rotation=new(0,N(part[5])*MathF.PI/180,0);cameraRig.Follow(player.Position,0,true);
                }
                else{camera.GlobalPosition=V(part[1]);camera.LookAt(V(part[2]));camera.Fov=part.Length>3 ? N(part[3]) : 60;}
                for(int i=0;i<75;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                await Shot(part[0]);
            }
        }

        async Task Film(ArrivalSite site)
        {
            var route=ArrivalRoutes[zone];string folder=Path.Combine(output,"film-"+site.Place.Name);Directory.CreateDirectory(folder);int shot=0,tick=0;const int every=2;
            var line=route.Select(n=>site.Place[n]).ToArray();cameraRig.Distance=5.6f;cameraRig.Pitch=.18f;cameraRig.Yaw=MathF.Atan2(line[0].X-line[1].X,line[0].Z-line[1].Z)+.9f;cameraRig.Follow(player.Position,0,true);await Frames(30);
            async Task Step(Vector3 way,float turn)
            {
                cameraRig.Yaw=Mathf.LerpAngle(cameraRig.Yaw,turn,.022f);cameraRig.Pitch=Mathf.Lerp(cameraRig.Pitch,.20f+.05f*MathF.Sin(tick*.004f),.02f);MovePlayer(1/60f,way);cameraRig.Follow(player.Position,1/60f);tick++;
                if(tick%every==0){await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);using var image=GetViewport().GetTexture().GetImage();image.SaveJpg(Path.Combine(folder,$"{shot++:D5}.jpg"),.93f);}
            }
            for(int i=0;i<70;i++)await Step(Vector3.Zero,cameraRig.Yaw+.10f);
            for(int i=1;i<line.Length;i++)
            {
                for(int guard=0;guard<2400;guard++)
                {
                    var delta=line[i]-player.Position;delta.Y=0;if(delta.Length()<(i==line.Length-1 ? .3f : .8f))break;
                    var ahead=line[Math.Min(line.Length-1,i+(delta.Length()<4 ? 1 : 0))]-player.Position;await Step(delta.Normalized(),MathF.Atan2(-ahead.X,-ahead.Z));
                }
                if(route[i] is "Court" or "Hollow" or "Lookout" or "Exit")for(int k=0;k<80;k++)await Step(Vector3.Zero,cameraRig.Yaw+(route[i]=="Exit" ? -.25f : .5f));
            }
            GD.Print($"ARRIVAL FILM {site.Place.Name}: {shot} frames");
        }
        void Check(bool good,string what){if(!good)throw new InvalidOperationException(what);done++;GD.Print("ARRIVAL: "+what);}
        async Task Frames(int count){for(int i=0;i<count;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
        async Task Shot(string name){var felt=ArrivalSites.Of(zone)?.Place.Light(camera.GlobalPosition) ?? Colors.Black;GD.Print($"LIGHT {name} {felt.Luminance:0.000} {ArrivalSites.Of(zone)?.Exposure(felt):0.00}");for(int i=0;i<2;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);using var image=GetViewport().GetTexture().GetImage();if(image.SavePng(Path.Combine(output,name+".png"))!=Error.Ok)throw new IOException(name);}
    }
}
