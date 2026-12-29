using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool gardenDisplayStarted;

    private async void RunGardenDisplayChecks()
    {
        if(gardenDisplayStarted)return;
        gardenDisplayStarted=true;
        try
        {
            SetPhysicsProcess(false);
            var options=settingsPage.GetNode<OptionButton>("RenderDistance");
            bool reload=OS.GetCmdlineUserArgs().Contains("--display-reopen");
            if(reload)
            {
                if(renderDistance!=RenderDistance.Medium || options.Selected!=1 || camera.Far!=640)
                    throw new Exception("Restart did not restore Medium render distance");
                GD.Print("GARDEN_DISPLAY_RESTART_OK");
                GetTree().Quit();
                return;
            }
            if(renderDistance!=RenderDistance.High || camera.Far!=930)throw new Exception("High is not the default");
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var path=Path.GetDirectoryName(savePath)!;
            async Task Shot(string name)
            {
                if(DisplayServer.GetName()=="headless")return;
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(path,name+".png"));
            }
            void ViewAt(Vector3 at,Vector3 direction)
            {
                camera.GlobalPosition=at;
                camera.LookAt(at+direction);
                cameraRig.UpdateWaterPresentation(0,snap:true);
            }
            pet.GardenSeconds=60;
            gardenSky.Advance(pet.GardenSeconds,true);
            UpdateHorizon(1);
            var fences=world.GetChildren().OfType<StaticBody3D>().Where(b=>b.Name.ToString().StartsWith("GardenRimFence",StringComparison.Ordinal)).ToArray();
            if(fences.Length!=2 || fences.Any(f=>f.GetChildCount()<45))throw new Exception("Expected fence segments at both open rims");
            var horizon=world.GetNode<Node3D>("GardenHorizon");
            if(horizon.FindChildren("*","CollisionShape3D",true,false).Count!=0 || horizon.GetChildCount()!=4)
                throw new Exception("Distant scenery must be decorative only");
            foreach(float x in new[]{GardenArt.GardenMinX,GardenArt.GardenHalfWidth})
            {
                var outward=x<0 ? Vector3.Left : Vector3.Right;
                player.Position=new(x-outward.X*.75f,.02f,8);
                player.ResetPhysicsInterpolation();
                var playerHit=player.MoveAndCollide(outward,testOnly:true);
                var tamagochiBefore=friend.Position;
                friend.Position=new(x-outward.X*.50f,.02f,8);
                friend.ResetPhysicsInterpolation();
                var tamagochiHit=friend.MoveAndCollide(outward,testOnly:true);
                friend.Position=tamagochiBefore;
                friend.ResetPhysicsInterpolation();
                if(playerHit?.GetCollider() is not StaticBody3D a || tamagochiHit?.GetCollider() is not StaticBody3D b ||
                    !fences.Contains(a) || !fences.Contains(b))throw new Exception($"Fence at {x} did not stop both bodies");
                ViewAt(player.Position-outward*2.9f+Vector3.Up*2.2f-Vector3.Back*5,outward+Vector3.Back*.8f-Vector3.Up*.20f);
                await Shot(x<0 ? "garden-west-fence" : "garden-east-fence");
            }

            ViewAt(GardenArt.Pond+new Vector3(0,1.0f,5),new(.15f,-.33f,-1));
            await Shot("garden-pond-above");
            cameraRig.Yaw=0;
            cameraRig.Distance=4.5f;
            cameraRig.Pitch=-.33f;
            cameraRig.Follow(GardenArt.Pond+new Vector3(0,-.17f,0),.016f,true);
            if(cameraRig.UnderwaterAmount<.08f)throw new Exception("The ordinary water camera cannot enter the pond");
            ViewAt(GardenArt.Pond+new Vector3(0,-.18f,5),new(.24f,.065f,-1));
            if(cameraRig.UnderwaterAmount<.5f)throw new Exception("The garden pond did not tint a submerged camera");
            await Shot("garden-pond-below");
            camera.GlobalPosition=GardenArt.Pond+new Vector3(0,.04f,5);
            cameraRig.UpdateWaterPresentation(.02f);
            if(cameraRig.UnderwaterAmount<=0 || cameraRig.UnderwaterAmount>=1)throw new Exception("Emergence should blend across frames");
            cameraRig.UpdateWaterPresentation(1);
            if(cameraRig.UnderwaterAmount>.01f)throw new Exception("Tint did not clear above the pond");

            carrying=false;travel.ExpeditionArea=WorldCatalog.Meadow;
            SwitchZone(GardenZone.Expedition,restoring:true);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var batches=world.GetChildren().OfType<MultiMeshInstance3D>().ToArray();
            var detail=batches.First(b=>b.Name.ToString().StartsWith("MeadowDetailGrass",StringComparison.Ordinal));
            var meshId=detail.Multimesh.GetInstanceId();
            int candidates=world.GetMeta("mushroom_candidate_clusters").AsInt32();
            int clusters=batches.Where(b=>b.Name.ToString().StartsWith("MeadowDetailFungi",StringComparison.Ordinal)).Sum(b=>b.Multimesh.InstanceCount);
            if(candidates<30 || clusters!=Mathf.RoundToInt(candidates*.30f))throw new Exception("Incorrect mushroom coverage");
            var at=new Vector3(-62,ExpeditionArt.Height(-62,13),13);
            player.Position=at+.025f*Vector3.Up;
            player.ResetPhysicsInterpolation();
            float[] limits={46,92,278,0};
            for(int i=0;i<4;i++)
            {
                options.Select(i);
                options.EmitSignal(OptionButton.SignalName.ItemSelected,i);
                if(detail.Multimesh.GetInstanceId()!=meshId || detail.VisibilityRangeEnd!=limits[i])
                    throw new Exception("Changing distance replaced scenery or set an incorrect limit");
                ViewAt(at+new Vector3(2,2,6),new(-.21f,-.14f,-1));
                await Shot($"forest-{(RenderDistance)i}");
            }
            options.Select(2);
            options.EmitSignal(OptionButton.SignalName.ItemSelected,2);
            for(int i=0;i<130;i++)MovePlayer(1f/60,Vector3.Forward);
            ViewAt(player.Position+new Vector3(0,2,5),new(.12f,-.16f,-1));
            await Shot("forest-high-walk");
            ViewAt(new(48,WindfallMeadow.Water.LevelAt(new(48,-47))-.58f,-47),new(.5f,.22f,-1));
            if(cameraRig.UnderwaterAmount<.95f)throw new Exception("The lake did not use the common underwater effect");
            await Shot("lake-below");
            options.Select(1);
            options.EmitSignal(OptionButton.SignalName.ItemSelected,1);
            GD.Print($"GARDEN_DISPLAY_OK: two-sided fence contact, decorative horizon, four distances, fungi clusters {clusters}/{candidates}, garden/lake camera submersion");
            GetTree().Quit();
        }
        catch(Exception error)
        {
            GD.PushError("GARDEN_DISPLAY_FAILED: "+error);
            GetTree().Quit(1);
        }
    }
}
