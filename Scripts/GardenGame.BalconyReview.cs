using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// `--balcony-review`: the way up the rocks and the balcony over the waterfall, from all sides, for before/after pictures.
public partial class GardenGame
{
    private bool balconyReviewStarted;
    private void RunBalconyReview(){if(balconyReviewStarted)return;balconyReviewStarted=true;ReviewBalcony();}
    private async void ReviewBalcony()
    {
        try
        {
            SetPhysicsProcess(false);string folder=ProjectSettings.GlobalizePath("res://artifacts/balconypics/");Directory.CreateDirectory(folder);Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);
            async System.Threading.Tasks.Task Shot(string name,Vector3 from,Vector3 to,float fov=50)
            {
                camera.Fov=fov;for(int i=0;i<4;i++){camera.GlobalPosition=from;camera.LookAt(to);gardenHudRoot.Hide();fpsLabel?.Hide();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(folder+name+".png");
            }
            SetupStadiumDemo();stadium?.Leave();petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden);friend.Visible=false;
            foreach(var egg in world.GetChildren().OfType<GardenEgg>())egg.SetPhysicsProcess(false);
            for(int i=0;i<3;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            pet.GardenSeconds=60;gardenSky.Advance(60,true);
            // On foot, without a single jump: the stair from the last ledge up to the rail and down again.
            var way=new System.Collections.Generic.List<Vector3>{GardenArt.BalconyRampStart,GardenArt.BalconyLandingTurn,GardenArt.BalconyEntry,GardenArt.Balcony};
            player.Position=GardenArt.BalconyRampStart+Vector3.Up*.05f;verticalSpeed=0;
            async System.Threading.Tasks.Task Walk(System.Collections.Generic.IEnumerable<Vector3> goals,string name)
            {
                int total=0;
                foreach(var goal in goals)
                {
                    int f=0;
                    for(;FlatDistance(player.Position,goal)>.12f;f++)
                    {
                        if(f>600)throw new Exception($"{name}: stuck at {player.Position} on the way to {goal}");
                        var before=player.Position;MovePlayer(1/60f,((goal-player.Position) with { Y=0 }).Normalized());total++;
                        if(player.Position.DistanceTo(before)>.32f)throw new Exception($"{name}: a jump cut {before} -> {player.Position}");
                        if(f%30==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                    }
                    for(int i=0;i<10;i++)MovePlayer(1/60f,Vector3.Zero);
                    if(goal.Y>.3f && Mathf.Abs(player.Position.Y-goal.Y)>.17f)throw new Exception($"{name}: at {player.Position} instead of {goal}");
                }
                GD.Print($"BALCONY: {name} walked without a jump in {total/60f:0.0} s");
            }
            await Walk(way,"up");way.Reverse();await Walk(way,"down");
            // Nobody walks off the balcony: straight at every guard.
            foreach(var push in new[]{Vector3.Back,Vector3.Right,Vector3.Left,(Vector3.Right+Vector3.Back).Normalized(),(Vector3.Left+Vector3.Back).Normalized()})
            {
                player.Position=GardenArt.Balcony+Vector3.Up*.02f;verticalSpeed=0;for(int i=0;i<150;i++)MovePlayer(1/60f,push);
                if(player.Position.Y<GardenArt.Balcony.Y-.1f)throw new Exception($"fell off the balcony going {push}: {player.Position}");
            }
            GD.Print("BALCONY: the guards hold");
            player.Position=new(.6f,0,-7.4f);
            await Shot("1-from-garden",new(3.5f,5.2f,-1.5f),new(-7,4.2f,-17.5f),56);
            await Shot("2-foot",new(1.8f,2.3f,-4.6f),new(-3.4f,2.2f,-15),56);
            await Shot("3-front",new(-9.5f,6.2f,-5.5f),new(-10.2f,5.8f,-18),52);
            await Shot("4-middle",new(-1.2f,6.6f,-12.6f),new(-7.4f,4.2f,-19.6f),56);
            player.Position=GardenArt.BalconyRampStart+Vector3.Up*.02f;
            await Shot("5-stairs",new(-6.3f,8.2f,-17.4f),new(-11.2f,6.7f,-19.7f),58);
            player.Position=GardenArt.Balcony+Vector3.Up*.02f;
            await Shot("6-balcony",new(-7.6f,10.4f,-14.6f),new(-12,7.3f,-18.5f),52);
            await Shot("7-balcony-side",new(-17.2f,9.6f,-13.6f),new(-11.6f,7.4f,-18.6f),52);
            await Shot("8-view",new(-12.6f,9.3f,-20.6f),new(-10.2f,7.4f,-14),66);
            await Shot("9-above",new(-6,16,-11),new(-8,5,-18),56);
            GD.Print("BALCONY_REVIEW_OK");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("BALCONY_REVIEW_FAILED: "+e);GetTree().Quit(1);}
    }
}
