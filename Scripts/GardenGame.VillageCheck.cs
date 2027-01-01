using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool villageCheckStarted;

    private async void RunVillageCheck()
    {
        if(villageCheckStarted)return;
        villageCheckStarted=true;
        SetPhysicsProcess(false);
        try
        {
            var directory=Path.GetDirectoryName(savePath)!;
            Directory.CreateDirectory(directory);
            const float dt=1f/60;
            pet.GardenSeconds=125;
            void Check(bool yes,string description)
            {
                if(!yes)throw new InvalidOperationException(description);
                GD.Print("VILLAGE: "+description);
            }
            async Task Frames(int frames)
            {
                for(int i=0;i<frames;i++)
                    await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            async Task Shot(string name,Vector3 eye,Vector3 target,bool hud)
            {
                if(DisplayServer.GetName()=="headless")return;
                camera.Fov=58;
                gardenHudRoot.Visible=hud;
                fpsLabel.Hide();
                for(int i=0;i<3;i++)
                {
                    camera.GlobalPosition=eye;
                    camera.LookAt(target);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                }
                using var image=GetViewport().GetTexture().GetImage();
                if(image.SavePng(Path.Combine(directory,name+".png"))!=Error.Ok)
                    throw new IOException("Could not save village screenshot");
            }
            async Task Travel(string routeId)
            {
                var gate=WorldCatalog.Default.Routes.Single(route=>route.Id==routeId);
                portalCooldown=0;
                player.Position=WorldTravel.Point(gate.Entrance)-Vector3.Right*2.7f;
                CheckPortals();
                player.Position=WorldTravel.Point(gate.Entrance);
                CheckPortals();
                Check(transition>=0,"The player can trigger "+routeId);
                AdvanceTransition(.36f);
                AdvanceTransition(.40f);
                await Frames(3);
                Check(zone==WorldTravel.Zone(gate.To) && player.Position.DistanceTo(WorldTravel.Point(gate.Arrival))<.02f,
                    "Arrives outside the destination trigger");
            }

            SwitchZone(GardenZone.Lobby,restoring:true);
            await Frames(3);
            int playerEggs=pet.GardenEggs.Count;
            await Travel("plaza-village");
            Check(!WorldCatalog.Flat.Areas.ContainsKey(WorldCatalog.Village),"Village belongs only to the 3D world");
            Check(!GardenArt.IsPondWater(GardenArt.Pond),"The garden pond coordinates are dry in the village");
            Check(GardenResidents.Length==4 && GardenResidents.All(local=>TamagochiVillage.Owns(local.Data.Id)) &&
                pet.GardenEggs.Count==playerEggs,"Four village residents keep permanent IDs outside the player's egg slots");
            Check(world.GetNode<Node3D>("TamagochiVillage").GetChildren().OfType<VillageCaretaker>().Count()==1 &&
                world.GetNodeOrNull<VillageCaretaker>("TamagochiVillage/VillageCaretaker")!=null,
                "There is a human caretaker at the workshop");
            var keeper=world.GetNode<VillageCaretaker>("TamagochiVillage/VillageCaretaker");
            player.Position=keeper.GlobalPosition+Vector3.Back*1.9f;
            Check(ContextActions().Contains("Talk to the caretaker"),"Caretaker interaction is available at walking distance");
            Interact();
            Check(keeper.Speak(player.Position).Contains("in grass and leaves") &&
                keeper.Speak(player.Position).Contains("much later"),
                "The caretaker tells the order: the Pets came first, the people helped later");

            // Every way outside, through every door and into every shelter, for a child and for a grown Pet.
            var map=GroundMap.For(WorldCatalog.Village)!;
            var walker=GardenResidents.First(local=>local.Data.Id=="village-fern");
            foreach(var local in GardenResidents)if(local!=walker)local.Position=VillagePlan.On(-27,2+3*System.Array.IndexOf(GardenResidents,local));
            player.Position=VillagePlan.Arrival;
            await Frames(2);
            foreach(bool grown in new[]{false,true})
            {
                if(grown){walker.Tamagochi!.Stage=PetState.Adult;ImportedTamagochi.ApplyDevelopment(walker.Art,walker.Tamagochi);await Frames(3);}
                string Name(int node)=>map.Names.First(pair=>pair.Value==node).Key;
                var closed=map.Ways.Where(way=>TamagochiGroundNavigation.CheckSegment(walker,map.Nodes[way.A],map.Nodes[way.B],VillagePlan.Ground)!=GroundRejection.None ||
                        TamagochiGroundNavigation.CheckSegment(walker,map.Nodes[way.B],map.Nodes[way.A],VillagePlan.Ground)!=GroundRejection.None)
                    .Select(way=>$"{Name(way.A)} - {Name(way.B)} ({TamagochiGroundNavigation.CheckSegment(walker,map.Nodes[way.A],map.Nodes[way.B],VillagePlan.Ground)})")
                    .Concat(map.Places.Where(place=>TamagochiGroundNavigation.CheckSegment(walker,map.Nodes[place.Node],place.Spot,VillagePlan.Ground)!=GroundRejection.None)
                    .Select(place=>$"{place.Id} ({TamagochiGroundNavigation.CheckSegment(walker,map.Nodes[place.Node],place.Spot,VillagePlan.Ground)})")).ToArray();
                Check(closed.Length==0,$"A {(grown ? "grown" : "young")} Pet has a way through all {map.Ways.Length} paths and into all {map.Places.Length} resting places"+(closed.Length>0 ? ": closed "+string.Join("; ",closed) : ""));
                walker.Position=map.Nodes[map.Names["middle"]];
                int reached=map.Reach(walker,VillagePlan.Ground,_=>true,99).Count();
                Check(reached==map.Places.Length,$"From the square it knows the way to {reached} of {map.Places.Length} places");
                var far=LeisureDestinationCatalog.Village.Where(d=>map.Way(walker,LeisureAreas.Ground(WorldCatalog.Village,d.Points[0]),VillagePlan.Ground)==null).Select(d=>d.Id).ToArray();
                Check(far.Length==0,"Every walk and seat of the village can be reached"+string.Join(", ",far));
            }

            // The player walks into every building through its door; the camera keeps its distance inside.
            bool Walk(Vector3 to,float seconds=9)
            {
                for(float t=0;t<seconds;t+=dt)
                {
                    var way=to-player.Position;way.Y=0;if(way.Length()<.22f)return true;
                    MovePlayer(dt,way.Normalized());
                }
                GD.Print($"VILLAGE_STOPPED at {player.Position} on the way to {to}");return false;
            }
            walker.Position=VillagePlan.On(-27,-3);
            foreach(var (name,path) in new (string,Vector3[])[]
            {
                ("the long hall",new[]{VillagePlan.On(-1.6f,-8.6f),VillagePlan.On(-1.6f,-13.1f),VillagePlan.On(1.6f,-13.2f),VillagePlan.On(1.4f,-17.8f),VillagePlan.On(5.2f,-18.6f),VillagePlan.On(-3.4f,-20.4f)}),
                ("the round house",new[]{VillagePlan.Round(0,6.2f),VillagePlan.Round(0,1.0f),VillagePlan.Round(2.4f,2.0f)}),
                ("the half mended house",new[]{VillagePlan.In(VillagePlan.Half,-1.6f,5),VillagePlan.In(VillagePlan.Half,-1.6f,.6f),VillagePlan.In(VillagePlan.Half,2.6f,.9f),VillagePlan.In(VillagePlan.Half,2.6f,5)}),
                ("the room without a front",new[]{VillagePlan.In(VillagePlan.Ruin,0,4.4f),VillagePlan.In(VillagePlan.Ruin,-.6f,.9f)}),
                ("the timber yard",new[]{VillagePlan.In(VillagePlan.Workshop,1.2f,3.8f),VillagePlan.In(VillagePlan.Workshop,1.2f,.6f)}),
                ("the arch in the south",new[]{new Vector3(23.6f,0,15.5f),new(25.6f,0,15.5f)})
            })
            {
                player.Position=path[0];await Frames(2);bool inside=path.Skip(1).All(at=>Walk(at));
                Check(inside,"The player can walk through "+name);
                if(name.Contains("arch"))continue;
                float near=99;
                if(name.Contains("hall"))player.Position=VillagePlan.On(1.4f,-18.2f);else if(name.Contains("round"))player.Position=VillagePlan.Tower;else if(name.Contains("half"))player.Position=VillagePlan.In(VillagePlan.Half,-1.6f,.3f);
                for(int i=0;i<12;i++){cameraRig.Yaw=i*MathF.Tau/12;cameraRig.Follow(player.Position,0,true);near=MathF.Min(near,camera.GlobalPosition.DistanceTo(player.Position+Vector3.Up*1.2f));}
                Check(near>(name.Contains("without") || name.Contains("yard") ? .8f : 1.3f),$"The camera has room in {name}: never nearer than {near:0.0} m");
            }
            bool Blocked(Vector3 from,Vector3 to){player.Position=from;for(int i=0;i<200;i++){var way=to-player.Position;way.Y=0;if(way.Length()<.3f)return false;MovePlayer(dt,way.Normalized());}return true;}
            Check(Blocked(VillagePlan.On(-3,-19),VillagePlan.On(-3,-27)) && Blocked(VillagePlan.Tower,VillagePlan.Tower+Vector3.Back*7),"Walls are solid from inside");
            Check(Blocked(new(20,0,20),new(40,0,40)) && Blocked(new(-20,0,-20),new(-40,0,-40)),"Nobody leaves the valley between the rocks");

            walker.Tamagochi!.Stage=PetState.Child;
            var savedLocal=GardenResidents.First(local=>local.Data.Id=="village-fern").Tamagochi!;
            savedLocal.Fun=41.125f;
            Save();
            var loaded=SaveStore.Load(savePath,out _);
            Check(loaded.VillageResidents!.Single(local=>local.Id=="village-fern").Tamagochi!.Fun==41.125f,
                "The village resident retains its state after save and load");
            await Travel("village-plaza");
            Check(GardenResidents.Length==0,"Village residents stay in their own location");
            await Travel("plaza-village");
            Check(GardenResidents.Length==4 && GardenResidents.First(local=>local.Data.Id=="village-fern").Tamagochi!.Fun==41.125f,
                "Returning rebinds the same four persistent residents");
            GD.Print("VILLAGE_CHECK_OK");
            GetTree().Quit();
        }
        catch(Exception error)
        {
            GD.PushError("VILLAGE_CHECK_FAILED: "+error);
            GetTree().Quit(1);
        }
    }
}
