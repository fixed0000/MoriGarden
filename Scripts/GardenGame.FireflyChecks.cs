using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// `--firefly-check [--firefly-pictures]`: the garden by day and by night, and one firefly that visits a Pet.
public partial class GardenGame
{
    private bool fireflyCheckStarted;
    private void RunFireflyCheck(){if(fireflyCheckStarted)return;fireflyCheckStarted=true;CheckFireflies();}
    private void WakeFireflies()
    {
        if(zone is GardenZone.Garden or GardenZone.MarbleIsle)world.AddChild(new GardenFireflies { Name="GardenFireflies",Zone=zone,Hosts=()=>GardenTamagochi().Where(t=>t.Hatched && !t.Held && !t.Asleep && !t.InFlight).Select(t=>t.Art) });
    }
    private async void CheckFireflies()
    {
        try
        {
            SetPhysicsProcess(false);bool pictures=OS.GetCmdlineUserArgs().Contains("--firefly-pictures");string folder=ProjectSettings.GlobalizePath("res://artifacts/fireflies/");Directory.CreateDirectory(folder);int checks=0;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("FIREFLY: "+text);}
            async System.Threading.Tasks.Task Steps(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            async System.Threading.Tasks.Task Shot(string name){if(!pictures)return;await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(folder+name+".png");}
            petZone=GardenZone.Garden;pet.Run=400;pet.Energy=pet.Fullness=90;SwitchZone(GardenZone.Garden);friend.Visible=true;player.Visible=false;gardenHudRoot.Hide();fpsLabel?.Hide();
            void Clock(double seconds){pet.GardenSeconds=seconds;gardenSky.Advance(seconds,true);}
            var flies=world.GetNode<GardenFireflies>("GardenFireflies");var art=(ImportedTamagochi)MainLayer.Art;ImportedTamagochi.ApplyDevelopment(art,pet);friend.Position=new(4,.03f,6);friend.Rotation=new(0,0,0);
            void Look(Vector3 from,Vector3 to,float fov){camera.Fov=fov;camera.GlobalPosition=from;camera.LookAt(to);}
            Look(new(4.5f,.75f,8.1f),new(4,.3f,6),42);
            Clock(60);flies.Soon();await Steps(20);Check(flies.Lit==0 && flies.Stage==GardenFireflies.VisitStage.Away,"by day nobody shines and nobody visits");
            Clock(355);ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);flies.Soon();for(int i=0;i<40 && flies.Stage==GardenFireflies.VisitStage.Away;i++){flies.Soon();ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);await Steps(1);}
            Check(flies.Lit>40,$"at night {flies.Lit} fireflies are in the grass");Check(flies.Stage==GardenFireflies.VisitStage.Coming && flies.Host==art,$"one of them comes to a Pet at leisure ({art.PoseKind}, {string.Join('/',GardenTamagochi().Select(t=>$"{t.Hatched} {t.Held} {t.Asleep} {t.InFlight} {t.Body.Position}"))}, camera {camera.GlobalPosition}, dark {MeadowNight.Dark:0.00} rain {MeadowWeather.Rain:0.00})");
            float jump=0,near=99,most=0;var last=flies.GuestAt;var seen=new System.Collections.Generic.HashSet<GardenFireflies.VisitStage>();int frame=0;
            var head=(Node3D)art.FindChild("HeadPivot",true,false);
            while(flies.Stage!=GardenFireflies.VisitStage.Away && frame<60*30)
            {
                ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);await Steps(1);frame++;if(flies.Stage==GardenFireflies.VisitStage.Away)break;
                jump=Mathf.Max(jump,flies.GuestAt.DistanceTo(last));last=flies.GuestAt;seen.Add(flies.Stage);if(flies.Stage==GardenFireflies.VisitStage.Circling){near=Mathf.Min(near,flies.GuestAt.DistanceTo(art.VisualEyes));most=Mathf.Max(most,Mathf.Abs(head.Rotation.Y));}
                if(frame is 100 or 200 or 300 or 420 or 540 or 680 or 800 or 960)await Shot("visit-"+frame.ToString("000"));
            }
            Check(seen.Count==4 && flies.Rests==1,$"it circles, rests on the head and flies on ({frame/60f:0.0} s)");Check(jump<.12f,$"it never jumps ({jump:0.000} m a frame)");Check(near>.22f && most>.2f,$"it keeps {near:0.00} m from the face, and the head follows it ({most:0.00} rad)");
            // A Pet that begins to walk sends it away.
            flies.Soon();for(int i=0;i<60*6 && flies.Stage!=GardenFireflies.VisitStage.Circling;i++){ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);await Steps(1);}
            Check(flies.Stage==GardenFireflies.VisitStage.Circling,"another visit");for(int i=0;i<3;i++){ImportedTamagochi.Pose(art,TamagochiPoseKind.Thought);await Steps(1);};Check(flies.Stage==GardenFireflies.VisitStage.Leaving,"whoever has something to do is left in peace");
            await Steps(200);Check(flies.Stage==GardenFireflies.VisitStage.Away,"and it is gone");
            Look(new(9,2.4f,16),new(-4,.6f,-6),58);await Steps(60);await Shot("garden");SwitchZone(GardenZone.MarbleIsle);Clock(355);friend.Visible=false;Look(new(7,3,-9),new(-1,.8f,3),58);await Steps(60);Check(world.GetNode<GardenFireflies>("GardenFireflies").Lit>40,"Marble Isle has them too");await Shot("isle");
            SwitchZone(GardenZone.Lobby);Check(world.GetNodeOrNull("GardenFireflies")==null,"none under a roof");
            GD.Print($"FIREFLY_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("FIREFLY_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
}
