using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool portalVisualReviewStarted;
    private async void RunPortalVisualReview()
    {
        if(portalVisualReviewStarted)return;
        portalVisualReviewStarted=true;
        try
        {
            if(string.IsNullOrWhiteSpace(OS.GetEnvironment("MORI_TEST_DIRECTORY")))
                throw new InvalidOperationException("Set MORI_TEST_DIRECTORY to an isolated visual-review profile.");
            foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Hide();
            var scenes=new (GardenZone Zone,string Name,Vector3 Eye,Vector3 Target)[]
            {
                (GardenZone.Lobby,"hub",new(1,4,10.9f),new(0,1.7f,-3)),
                (GardenZone.Lobby,"departures",new(0,3,-6.4f),new(0,1.9f,6)),
                (GardenZone.Lobby,"entrance",new(0,2.1f,-6.6f),new(5,1.8f,-4)),
                (GardenZone.Lobby,"garden-arch",new(2,2.4f,-5),new(0,1.95f,-10)),
                (GardenZone.Lobby,"academy-gate",new(-4.6f,2.3f,-.6f),new(-9,1.6f,-4)),
                (GardenZone.Academy,"academy-hall",new(.6f,2.3f,-8.6f),new(0,1.2f,-1)),
                (GardenZone.Academy,"academy-classroom",new(0,2.2f,.3f),new(0,.8f,7)),
                (GardenZone.Academy,"academy-side-rooms",new(0,2.1f,-2.4f),new(-4,1.4f,-5.6f)),
                (GardenZone.CoastalCove,"coastal",new(2.8f,2.4f,-12.5f),new(0,1.8f,-18)),
                (GardenZone.Stadium,"stadium",new(-2.4f,2.6f,-4.5f),new(0,1.85f,-10)),
                (GardenZone.Expedition,"meadow",new(2.5f,2.6f,20.5f),new(0,1.85f,27))
            };
            foreach(var shot in scenes)
            {
                if(zone!=shot.Zone)SwitchZone(shot.Zone,restoring:true);
                camera.GlobalPosition=shot.Eye;
                camera.LookAt(shot.Target);
                for(int i=0;i<16;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                string filename=Path.Combine(Path.GetDirectoryName(savePath)!,shot.Name+".png");
                if(GetViewport().GetTexture().GetImage().SavePng(filename)!=Error.Ok)
                    throw new IOException("Could not save "+filename);
            }
            SwitchZone(GardenZone.Lobby,restoring:true);
            player.Position=new(0,0,-7);
            cameraRig.Follow(player.Position,0,true);
            for(int i=0;i<16;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            if(GetViewport().GetTexture().GetImage().SavePng(Path.Combine(Path.GetDirectoryName(savePath)!,"player-camera.png"))!=Error.Ok)
                throw new IOException("Could not save the player camera.");
            GD.Print("PORTAL_VISUAL_REVIEW_OK");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }
}
