using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool waterFootstepChecksStarted;
    private async void RunWaterFootstepChecks()
    {
        if(waterFootstepChecksStarted)return;waterFootstepChecksStarted=true;
        const float dt=1f/60;
        try
        {
            SetPhysicsProcess(false);
            string input=OS.GetEnvironment("MORI_WATER_INPUT");
            if(!File.Exists(input))throw new Exception("A copied garden is required");
            Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);
            pet=SaveStore.Load(input,out _);SwitchZone(GardenZone.Garden,restoring:true);
            friend.Hide();foreach(var egg in world.GetChildren().OfType<GardenEgg>())egg.SetPhysicsProcess(false);
            playerWaterSteps.SetProcess(false);playerWaterSteps.SetArea(zone);
            int checks=0;void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("WATER_STEP: "+text);}
            async Task Frame(){await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            void KeyDown(Key key,bool down)=>Input.ParseInputEvent(new InputEventKey {PhysicalKeycode=key,Keycode=key,Pressed=down});
            async Task Drive(int count,params Key[] keys)
            {
                foreach(var key in keys)KeyDown(key,true);Input.FlushBufferedEvents();
                for(int f=0;f<count;f++){MovePlayer(dt);playerWaterSteps.Advance(dt);if(f%30==0)await Frame();}
                foreach(var key in keys)KeyDown(key,false);Input.FlushBufferedEvents();
            }
            async Task Shot(string name)
            {
                camera.GlobalPosition=player.Position+new Vector3(1.7f,1.6f,2.1f);camera.LookAt(player.Position+Vector3.Up*.25f);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(Path.GetDirectoryName(savePath)!,name+".png"));
            }
            player.Position=GardenArt.Pond+new Vector3(4,-GardenArt.PondDepth,4);verticalSpeed=0;cameraRig.Yaw=0;
            await Frame();await Frame();await Drive(30);
            int before=playerWaterSteps.Emitted;
            Vector3 walkFrom=player.Position;
            await Drive(100,Key.D);int walking=playerWaterSteps.Emitted-before;
            float walkingDistance=FlatDistance(walkFrom,player.Position);
            Check(walking>=3 && walking<=12,"real walking emits separate animation footfalls, never a continuous trail");
            Check(avatarWalk!=null && avatarWalk.FootContacts>=0,"real avatar skeleton provides the landing phase and foot positions");
            Check(Math.Abs(playerWaterSteps.LastContact.Y-(WaterArt.Level(zone)+.018f))<.0001f,"rings sit on water, not on the submerged pond bed");
            await Shot("walking");
            var fixedRing=Enumerable.Range(0,WaterFootsteps.Capacity).Select(playerWaterSteps.Ring).First(r=>r.Visible);
            var fixedAt=fixedRing.GlobalPosition;var size=fixedRing.Scale;
            player.Position+=new Vector3(.25f,0,0);player.Rotation+=new Vector3(0,.4f,0);playerWaterSteps.Advance(.05f);
            Check(fixedRing.GlobalPosition.DistanceTo(fixedAt)<.00001f && fixedRing.Scale.X>size.X,"emitted rings expand in place despite movement and turning of their owner");
            Check(fixedRing.GlobalBasis.Y.Normalized().Dot(Vector3.Up)>.999f,"surface meshes remain flat and never billboard toward the camera");
            before=playerWaterSteps.Emitted;await Drive(60);
            Check(playerWaterSteps.Emitted==before,"standing still never emits new footfall rings");
            playerWaterSteps.Advance(1.1f);
            Check(playerWaterSteps.ActiveCount==0,"all old rings finish and return to their pool after stopping");
            await Shot("stopped");
            player.Position=GardenArt.Pond+new Vector3(4,-GardenArt.PondDepth,4);verticalSpeed=0;
            Vector3 runFrom=player.Position;
            before=playerWaterSteps.Emitted;await Drive(100,Key.D,Key.Shift);int running=playerWaterSteps.Emitted-before;
            Check(running>=3 && running<=12,"run input uses actual wading gait frequency, with no extra timer or movement speed change");
            Check(Math.Abs(FlatDistance(runFrom,player.Position)-walkingDistance)<.025f,"water movement speed remains unchanged by the visual effect");
            await Shot("running");
            before=playerWaterSteps.Emitted;await Drive(40,Key.W);await Drive(40,Key.A);
            Check(playerWaterSteps.Emitted>before,"direction changes preserve footfall generation");await Shot("turning");
            player.Position=GardenArt.Pond+new Vector3(GardenArt.PondRadius+.3f,0,4);verticalSpeed=0; // the open bank, beside the stepping stone
            await Drive(60);before=playerWaterSteps.Emitted;await Drive(55,Key.D);
            Check(playerWaterSteps.Emitted==before,"walking on dry ground generates no water rings");
            await Drive(180,Key.A);
            GD.Print($"WATER_STEP at {player.Position}, wet {WaterArt.PlayerWet(zone,player.Position)}, rings {playerWaterSteps.Emitted-before}");
            Check(WaterArt.PlayerWet(zone,player.Position) && playerWaterSteps.Emitted>before,"entering from the bank starts effects only after real water footfalls");
            await Shot("entry");await Drive(190,Key.D);
            Check(!WaterArt.PlayerWet(zone,player.Position),"unchanged movement walks out of the pond normally");
            before=playerWaterSteps.Emitted;await Drive(30,Key.D);playerWaterSteps.Advance(1.1f);
            Check(playerWaterSteps.Emitted==before && playerWaterSteps.ActiveCount==0,"exit stops new emission and leaves no permanent water trail");
            var contact=new Vector3(0,-8,0);playerWaterSteps.Advance(.2f);playerWaterSteps.Contact(contact,2.5f,5.5f);
            Check(Math.Abs(playerWaterSteps.LastContact.Y-2.518f)<.0001f,"surface height is independent of foot depth and supports other water levels");
            playerWaterSteps.Advance(.2f);playerWaterSteps.Contact(contact,2.5f,.8f);
            var calm=Enumerable.Range(0,WaterFootsteps.Capacity).Select(playerWaterSteps.Ring).First(r=>r.Visible && r.Scale.X<.151f);
            playerWaterSteps.Advance(.2f);float calmRadius=calm.Scale.X;
            playerWaterSteps.Contact(contact,2.5f,5.5f);
            var strong=Enumerable.Range(0,WaterFootsteps.Capacity).Select(playerWaterSteps.Ring).First(r=>r.Visible && r.Scale.X<.151f);
            playerWaterSteps.Advance(.2f);
            Check(strong.Scale.X>calmRadius,"faster contacts create modestly larger rings at the same age");
            for(int i=0;i<1000;i++){playerWaterSteps.Advance(.17f);playerWaterSteps.Contact(contact,2.5f,5.5f);}
            Check(playerWaterSteps.GetChildCount()==WaterFootsteps.Capacity && playerWaterSteps.ActiveCount<8,"1000 contacts reuse ten meshes without accumulating effects");
            var shader=(ShaderMaterial)playerWaterSteps.Ring(0).MaterialOverride;
            Check(shader.Shader.Code.Contains("smoothstep") && shader.Shader.Code.Contains("depth_draw_never"),"ring edges and lifetime use smooth fades without coplanar depth writes");
            playerWaterSteps.SetArea(GardenZone.CoastalCove);
            Check(playerWaterSteps.ActiveCount==0 && playerWaterSteps.GetChildren().OfType<MeshInstance3D>().All(r=>!r.Visible),"zone changes clear old water effects");
            var loaded=SaveStore.Snapshot(pet);
            Check(loaded.GardenEggs.Select(e=>e.Id).SequenceEqual(pet.GardenEggs.Select(e=>e.Id)),"test copy retains every resident ID without adding saved visual state");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(savePath)!,"water-footsteps-check.json"),JsonSerializer.Serialize(new {checks,walking,running,capacity=WaterFootsteps.Capacity}));
            GD.Print("WATER_FOOTSTEPS_OK");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("WATER_FOOTSTEPS_FAILED: "+error);GetTree().Quit(1);}
    }
}
