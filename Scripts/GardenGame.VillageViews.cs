using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool villageViewsStarted;
    // Pictures for looking over the village: "name:eye:target:time of day;..." in MORI_VILLAGE_VIEWS.
    private async void RunVillageViews()
    {
        if(villageViewsStarted)return;villageViewsStarted=true;SetPhysicsProcess(false);
        try
        {
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            pet.GardenSeconds=125;var clock=System.Diagnostics.Stopwatch.StartNew();SwitchZone(GardenZone.Village,restoring:true);gardenSky.Advance(pet.GardenSeconds,true);gardenHudRoot.Hide();fpsLabel.Hide();player.Visible=false;friend.Visible=false;GD.Print($"VILLAGE_VIEWS built in {clock.ElapsedMilliseconds} ms");
            for(int i=0;i<8;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            static Vector3 V(string s){var p=s.Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();return new(p[0],p[1],p[2]);}
            foreach(string view in System.Environment.GetEnvironmentVariable("MORI_VILLAGE_VIEWS")!.Split(';',StringSplitOptions.RemoveEmptyEntries))
            {
                var p=view.Split(':');pet.GardenSeconds=p.Length>3 ? double.Parse(p[3],CultureInfo.InvariantCulture) : 125;gardenSky.Advance(pet.GardenSeconds,true);
                for(int i=0;i<22;i++){camera.Fov=62;camera.GlobalPosition=V(p[1]);camera.LookAt(V(p[2]));await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
                using var image=GetViewport().GetTexture().GetImage();image.SavePng(Path.Combine(directory,p[0]+".png"));
            }
            camera.GlobalPosition=new(0,3,24);camera.LookAt(new(0,1,0));Engine.MaxFps=0;DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);clock.Restart();for(int i=0;i<120;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);GD.Print($"VILLAGE_VIEWS {120000f/clock.ElapsedMilliseconds:0} frames a second, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} calls, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)/1000}k triangles");
            GD.Print("VILLAGE_VIEWS_OK");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("VILLAGE_VIEWS_FAILED: "+error);GetTree().Quit(1);}
    }
}
