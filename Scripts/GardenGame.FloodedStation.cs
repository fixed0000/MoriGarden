using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private Vector3 stationSafePosition;
    private bool stationChecking;
    private static string FloodedStationTitle() => Words.In(WorldCatalog.Default.Areas[WorldCatalog.Station].Title);

    private void EnterStationPreview()
    {
        pet.GardenSeconds=86;
        SwitchZone(GardenZone.FloodedStation,restoring:true);
        cameraRig.SetWaterPresentation(zone);
        cameraRig.Yaw=.14f;
        cameraRig.Follow(player.Position,0,true);
    }

    private bool RecoverAtStation(bool grounded)
    {
        if(grounded && player.Position.Y>FloodedStation.SeaLevel+.35f &&
           player.MoveAndCollide(Vector3.Up*.22f,testOnly:true)==null)
            stationSafePosition=player.Position;
        if(player.Position.Y>FloodedStation.SeaLevel-1.35f)return false;
        player.Position=stationSafePosition;
        verticalSpeed=0;
        groundHold=0;
        avatarWalk?.ClearSupport();
        player.ResetPhysicsInterpolation();
        cameraRig.Follow(player.Position,0,true);
        return true;
    }

    private async void RunStationCheck()
    {
        if(stationChecking)return;
        stationChecking=true;
        SetPhysicsProcess(false);
        try
        {
            const float step=1f/60;
            EnterStationPreview();
            var root=world.GetNode<Node3D>("FloodedStation/Markers");
            Check(WorldTravel.Zone(WorldCatalog.Station)==zone &&
                !WorldCatalog.Flat.Areas.ContainsKey(WorldCatalog.Station) &&
                !WorldCatalog.Default.Exits(WorldCatalog.Station,pet.Expedition).Any(), "Dedicated 3D area without a future story transition");
            Check(root.GetNode<Marker3D>("HeroArrival").Position==player.Position &&
                root.GetNode<Node3D>("FlightRoute").GetChildCount()==5, "Named arrival and flight markers");
            Check(WaterArt.Body(zone)==FloodedStation.Water &&
                WaterArt.PlayerWet(zone,new(9,-2.5f,-7)) &&
                FloodedStation.Water.Depth(new(52,-7))>FloodedStation.Water.Depth(new(8,-7)),
                "Flooded undercroft and depth gradient");
            Words.Speak("ja");
            Check(FloodedStationTitle()=="水没駅","Japanese area title");
            Words.Speak("en");

            bool graphical=DisplayServer.GetName()!="headless";
            string output=ProjectSettings.GlobalizePath("res://artifacts/station/views");
            if(graphical)Directory.CreateDirectory(output);
            gardenHudRoot.Hide();
            fpsLabel.Hide();
            await Frames(4);
            foreach(var stage in new[]{PetState.Child,PetState.Adult})
            {
                var walker=new CharacterBody3D { CollisionLayer=0,CollisionMask=1,Position=FloodedStation.Arrival };
                walker.AddChild(TamagochiBodyShape.For(new PetState { Stage=stage },Vector3.One).Collider());
                world.AddChild(walker);
                await Frames(2);
                foreach(var (a,b) in FloodedStation.Map.Ways)
                {
                    var from=FloodedStation.Map.Nodes[a];
                    var to=FloodedStation.Map.Nodes[b];
                    var rejection=TamagochiGroundNavigation.CheckSegment(walker,from,to,FloodedStation.GroundContext);
                    Check(rejection==GroundRejection.None,$"{stage} navigates {FloodedStation.Ground[b].Name}: {rejection}");
                }
                walker.QueueFree();
            }
            foreach(var (name,at) in FloodedStation.Ground)
            {
                int frame=await Walk(at);
                Check(frame<660 && Mathf.Abs(player.Position.Y-at.Y)<.23f,
                    $"Player reaches {name} at physical height {player.Position.Y:F2} in {frame} steps; actual {player.Position}");
                if(graphical && name is "ArrivalPlatform" or "EncounterCourt" or "TidalBridge" or "CoastExit")
                {
                    cameraRig.Yaw=name=="ArrivalPlatform" ? .26f : name=="EncounterCourt" ? -.45f : .10f;
                    cameraRig.Follow(player.Position,0,true);
                    await Shot("route-"+name);
                }
            }
            Vector3 safe=stationSafePosition;
            Vector3 intoWater=new(37,FloodedStation.SeaLevel-1.5f,-5);
            player.Position=intoWater;
            MovePlayer(step,Vector3.Zero);
            Check(player.Position.IsEqualApprox(safe) && verticalSpeed==0,"Fall returns to last supported position");

            Vector3 upper=new(7.1f,0,8);
            Vector3 flooded=new(7.1f,-2.65f,-7);
            player.Position=upper;
            cameraRig.Follow(upper,0,true);
            await Frames(2);
            Check(await Walk(flooded)<660 && WaterArt.PlayerWet(zone,player.Position),"Player wades into the lower station");
            Check(await Walk(upper)<660 && !WaterArt.PlayerWet(zone,player.Position) && Mathf.Abs(player.Position.Y)<.06f,
                "Player walks back up the same ramp");
            if(graphical)
            {
                var studies=root.GetNode<Node3D>("CameraStudies");
                camera.GlobalTransform=studies.GetNode<Marker3D>("StationOverview").GlobalTransform;
                const int samples=48;
                await Frames(10);
                ulong start=Time.GetTicksUsec();
                for(int i=0;i<samples;i++)
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                float rate=samples*1_000_000f/Math.Max(1,Time.GetTicksUsec()-start);
                GD.Print($"STATION RENDER: {GetViewport().GetTexture().GetSize()}, stable overview fps={rate:F1}, draws={Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)}");
                foreach(var marker in studies.GetChildren().OfType<Marker3D>())
                {
                    camera.GlobalTransform=marker.GlobalTransform;
                    camera.Fov=58;
                    await Shot(marker.Name.ToString());
                }
            }
            GD.Print("FLOODED STATION: PASS");
            GetTree().Quit();
            return;

            async Task<int> Walk(Vector3 at)
            {
                Vector3 previous=player.Position;
                cameraRig.Yaw=Mathf.Atan2(previous.X-at.X,previous.Z-at.Z);
                int frame=0;
                for(;frame<660;frame++)
                {
                    Vector3 delta=at-player.Position;
                    delta.Y=0;
                    if(delta.Length()<.20f)break;
                    MovePlayer(step,delta.Normalized());
                    cameraRig.Follow(player.Position,step);
                    if(frame%12==0)await Frames(1);
                }
                for(int i=0;i<14;i++)MovePlayer(step,Vector3.Zero);
                return frame;
            }

            void Check(bool result,string description)
            {
                if(!result)throw new InvalidOperationException(description);
                GD.Print("STATION: "+description);
            }
            async Task Frames(int count)
            {
                for(int i=0;i<count;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            async Task Shot(string name)
            {
                for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=GetViewport().GetTexture().GetImage();
                if(image.SavePng(Path.Combine(output,name+".png"))!=Error.Ok)throw new IOException(name);
            }
        }
        catch(Exception error)
        {
            GD.PushError("FLOODED STATION: "+error);
            GetTree().Quit(1);
        }
    }
}
