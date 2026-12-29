using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool staircaseCheckStarted;
    private async void RunStaircaseChecks()
    {
        if(staircaseCheckStarted)return;staircaseCheckStarted=true;
        try
        {
            SetPhysicsProcess(false);
            string input=OS.GetEnvironment("MORI_STAIR_INPUT");
            if(!File.Exists(input))throw new Exception("A copied garden is required");
            string dir=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(dir);
            pet=SaveStore.Load(input,out _);SwitchZone(GardenZone.Garden,restoring:true);
            player.Position=new(40,0,30);friend.Position=new(43,0,30);
            foreach(var egg in world.GetChildren().OfType<GardenEgg>()){egg.SetPhysicsProcess(false);egg.Position=new(45,0,30);}
            async Task Frame(){await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            await Frame();await Frame();
            pet.GardenSeconds=60;gardenSky.Advance(60,true);
            bool before=OS.GetEnvironment("MORI_STAIR_BEFORE")=="1";
            camera.GlobalPosition=new(-7.8f,10.4f,-15.8f);camera.LookAt(new(-11.55f,7.2f,-19.1f));
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(dir,before ? "before.png" : "after.png"));
            if(before){GD.Print("STAIRCASE_BEFORE_OK");GetTree().Quit();return;}
            await CheckStaircasePassage(dir,Frame);
            GD.Print("STAIRCASE_OK");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("STAIRCASE_FAILED: "+error);GetTree().Quit(1);}
    }
    private async Task CheckStaircasePassage(string dir,Func<Task> frame)
    {
        const float dt=1f/60;int checks=0;
        void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("STAIRCASE: "+text);}
        Vector3 Floor(Vector3 at)
        {
            var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(new(at.X,10.5f,at.Z),new(at.X,4.9f,at.Z),1));
            if(hit.Count==0)throw new Exception("No support at "+at);
            return (Vector3)hit["position"];
        }
        var floorErrors=new List<string>();
        foreach(float x in new[]{-13.1f,-12.6f,-12.05f})foreach(float z in new[]{-20.30f,-19.8f,-19.3f,-18.8f})
        {
            var p=Floor(new(x,7.49f,z));if(Math.Abs(p.Y-GardenArt.Balcony.Y)>.015f)floorErrors.Add(p.ToString());
        }
        Check(floorErrors.Count==0,"12 landing support probes are level and unobstructed: "+string.Join(";",floorErrors));
        Check(GardenArt.BalconyLandingSize.X>2.2f && GardenArt.BalconyLandingSize.Z>3.2f,"enlarged landing gives a full-width return into the balcony");
        var axis=GardenArt.BalconyRampEnd-GardenArt.BalconyRampStart;
        Check(Math.Abs(axis.Y-2.03f)<.001f && Math.Abs(Math.Abs(axis.X)-2.8f)<.001f,"incline endpoints and lower stair proportions remain unchanged");
        foreach(float z in new[]{-20.08f,-19.67f,-19.2f})
            for(int i=0;i<=16;i++)
            {
                float x=Mathf.Lerp(-11.78f,-11.40f,i/16f);float expected=x<=-11.7f ? 7.49f : 7.49f-(x+11.7f)*2.03f/2.8f;
                Check(Math.Abs(Floor(new(x,7.49f,z)).Y-expected)<.025f,$"continuous ramp/landing joint at {x:0.00},{z:0.00}");
            }
        async Task PlayerPath(IEnumerable<Vector3> goals)
        {
            foreach(var goal in goals)
            {
                int f=0;
                while(FlatDistance(player.Position,goal)>.10f && f++<600)
                {
                    var delta=goal-player.Position;cameraRig.Yaw=Mathf.Atan2(-delta.X,-delta.Z);
                    Input.ParseInputEvent(new InputEventKey {PhysicalKeycode=Key.W,Keycode=Key.W,Pressed=true});Input.FlushBufferedEvents();
                    var previous=player.Position;MovePlayer(dt);
                    if(player.Position.DistanceTo(previous)>.13f)throw new Exception("Player discontinuity: "+player.Position);
                    if(f%60==0)await frame();
                }
                Input.ParseInputEvent(new InputEventKey {PhysicalKeycode=Key.W,Keycode=Key.W,Pressed=false});Input.FlushBufferedEvents();
                for(int i=0;i<12;i++)MovePlayer(dt);
                Check(FlatDistance(player.Position,goal)<.15f && Math.Abs(player.Position.Y-goal.Y)<.10f,"player reaches "+goal+" (actual "+player.Position+")");
            }
        }
        Vector3[] up={GardenArt.BalconyLandingTurn,GardenArt.BalconyEntry,GardenArt.Balcony};
        player.Position=GardenArt.BalconyRampStart+Vector3.Up*.012f;verticalSpeed=0;await frame();
        await PlayerPath(up);
        await PlayerPath(new[]{GardenArt.BalconyEntry,GardenArt.BalconyLandingTurn,GardenArt.BalconyRampEnd+Vector3.Left*.05f,GardenArt.BalconyRampStart+Vector3.Right*.45f});
        // The whole player route from the foot of the rocks: ordinary walking and the ordinary Space jump only.
        {
            var route=GardenArt.Ledges.Select(l=>l.Center+Vector3.Up*l.Size.Y/2).Append(GardenArt.BalconyRampStart).ToArray();
            player.Position=new(-2,0,-7.2f);verticalSpeed=0;await frame();int jumps=0;
            foreach(var goal in route)
            {
                int f=0;
                while((FlatDistance(player.Position,goal)>.30f || player.Position.Y<goal.Y-.10f) && f++<900)
                {
                    var delta=goal-player.Position;cameraRig.Yaw=Mathf.Atan2(-delta.X,-delta.Z);
                    Input.ParseInputEvent(new InputEventKey {PhysicalKeycode=Key.W,Keycode=Key.W,Pressed=true});Input.FlushBufferedEvents();
                    var previous=player.Position;MovePlayer(dt);
                    // The ordinary TryStepUp mantle moves .43 m up and over an edge in one frame; anything larger is a jump cut.
                    if(player.Position.DistanceTo(previous)>.6f)throw new Exception($"Player discontinuity on the rocks: {previous} -> {player.Position}, vertical {verticalSpeed}, goal {goal}");
                    if(goal.Y-player.Position.Y>.3f && FlatDistance(player.Position,previous)<.01f && verticalSpeed==0)
                    {_UnhandledKeyInput(new InputEventKey {PhysicalKeycode=Key.Space,Pressed=true});if(verticalSpeed>0)jumps++;}
                    if(f%60==0)await frame();
                }
                Input.ParseInputEvent(new InputEventKey {PhysicalKeycode=Key.W,Keycode=Key.W,Pressed=false});Input.FlushBufferedEvents();
                for(int i=0;i<120 && (i<12 || verticalSpeed!=0);i++)MovePlayer(dt);
                // The top ledge's centre lies under the foot of the ramp: compare with the real surface there.
                var surface=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(new(player.Position.X,goal.Y+2,player.Position.Z),new(player.Position.X,goal.Y-1,player.Position.Z),1));
                float floorY=surface.Count>0 ? ((Vector3)surface["position"]).Y : float.NaN;
                Check(FlatDistance(player.Position,goal)<.45f && Math.Abs(player.Position.Y-floorY)<.06f && floorY>=goal.Y-.02f,$"player walks and jumps from the foot of the rocks onto {goal} (actual {player.Position}, floor {floorY:0.00})");
            }
            await PlayerPath(up);
            Check(jumps>=route.Length-2 && jumps<=3*route.Length,$"player climb uses the ordinary jump for each rock step ({jumps} jumps)");
        }
        player.Position=new(40,0,30);
        var residents=world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi?.CanAct==true).ToArray();
        Check(residents.Length>=2,"safe copied garden has multiple real Tamagochi models");
        async Task TamagochiPath(string id,CharacterBody3D actor,Node3D art,PetState state,float lane)
        {
            var motion=new TamagochiMotion();var walk=new TamagochiWander();state=SaveStore.Snapshot(state);state.Run=300;
            actor.Position=GardenArt.BalconyRampStart+new Vector3(0,.015f,lane);await frame();
            foreach(var goal in up)
            {
                var aim=goal+new Vector3(0,0,lane);int f=0;
                while(FlatDistance(actor.Position,aim)>.22f && f++<2400)
                {
                    var next=walk.Next(actor,aim);var delta=next-actor.Position;delta.Y=0;
                    delta=walk.Steer(actor,delta,dt);delta=TamagochiMotion.AvoidNeighbors(actor,delta);
                    motion.Step(actor,delta,state,false,false,dt,true,out _);
                    ImportedTamagochi.Gait(art,f*dt*8,true,false);
                    if(actor.Position.Y<5.25f)throw new Exception(id+" fell from the stair approach");
                    if(f%90==0)await frame();
                }
                Check(FlatDistance(actor.Position,aim)<.25f && actor.Position.Y>7.40f,id+" autonomously walks up to "+aim+" without path loops");
                walk.ClearRoute();
            }
            int descent=0;var lower=GardenArt.WaterfallExit;
            while(FlatDistance(actor.Position,GardenArt.WaterfallExit)>.45f && descent++<3600)
            {
                var goal=motion.RouteOffUpperPlatform(actor.Position,lower);
                var delta=walk.Next(actor,goal,authoredLeg:true)-actor.Position;delta.Y=0;delta=walk.Steer(actor,delta,dt);
                var before=actor.Position;motion.Step(actor,TamagochiMotion.AvoidNeighbors(actor,delta),state,false,false,dt,true,out _);
                ImportedTamagochi.Gait(art,descent*dt*8,true,false);
                if(actor.Position.DistanceTo(before)>.18f || actor.Position.Y<5.25f)throw new Exception(id+" left stair surface during descent: "+actor.Position);
                if(descent%90==0)await frame();
            }
            Check(FlatDistance(actor.Position,GardenArt.WaterfallExit)<.48f && actor.Position.Y<5.65f,id+" autonomously returns through the landing and down the ramp ("+actor.Position+")");
            actor.Position=new(43,0,30);await frame();
        }
        await TamagochiPath("Mori",friend,friendArt,pet,-.25f);
        await TamagochiPath(residents[0].Data.Id,residents[0],residents[0].GetChildren().OfType<ImportedTamagochi>().First(),residents[0].Tamagochi!,+.25f);
        // Opposing autonomous goals, with each walker retaining its own navigation state.
        var bodies=new CharacterBody3D[]{friend,residents[0]};
        var states=new[]{SaveStore.Snapshot(pet),SaveStore.Snapshot(residents[0].Tamagochi!)};
        var motions=new[]{new TamagochiMotion(),new TamagochiMotion()};var walks=new[]{new TamagochiWander(),new TamagochiWander()};
        foreach(var state in states)state.Run=300;
        bodies[0].Position=GardenArt.BalconyRampStart+new Vector3(0,.015f,-.30f);
        bodies[1].Position=GardenArt.BalconyEntry+new Vector3(0,.015f,.30f);await frame();
        var paths=new[]{new[]{GardenArt.BalconyLandingTurn+Vector3.Forward*.30f,GardenArt.BalconyEntry+Vector3.Forward*.30f,GardenArt.Balcony+Vector3.Right*.40f},
            new[]{GardenArt.BalconyLandingTurn+Vector3.Back*.30f,GardenArt.BalconyRampEnd+new Vector3(-.05f,0,.30f),GardenArt.BalconyRampExit+Vector3.Back*.30f}};
        int[] legs={0,0};float closest=float.MaxValue;
        for(int f=0;f<3600 && (legs[0]<3 || legs[1]<3);f++)
        {
            for(int i=0;i<2;i++)
            {
                if(legs[i]>=3)continue;var body=bodies[i];var goal=paths[i][legs[i]];
                if(FlatDistance(body.Position,goal)<.23f){legs[i]++;walks[i].ClearRoute();continue;}
                var delta=walks[i].Next(body,goal,authoredLeg:true)-body.Position;delta.Y=0;
                delta=TamagochiMotion.AvoidNeighbors(body,walks[i].Steer(body,delta,dt));
                motions[i].Step(body,delta,states[i],false,false,dt,false,out _);
            }
            if(Math.Abs(bodies[0].Position.Y-bodies[1].Position.Y)<.35f)closest=Math.Min(closest,FlatDistance(bodies[0].Position,bodies[1].Position));
            if(f%90==0)await frame();
        }
        Check(legs.All(l=>l==3),"two Tamagochi with opposing goals pass the ramp and landing without waiting forever: "+string.Join(",",legs));
        Check(closest>=.26f,"existing neighbor avoidance keeps opposing Tamagochi apart (minimum "+closest.ToString("0.000")+" m)");
        residents[0].Position=new(45,0,30);friend.Position=new(1.6f,0,-9.4f);await frame();
        var summitMotion=new TamagochiMotion();var climber=new PetState {Run=120,Fly=20,Power=130};
        bool rail=false,jumped=false;float peak=0;
        for(int f=0;f<4800 && !jumped;f++)
        {
            var goal=summitMotion.CliffTarget(friend.Position,dt,f==0);if(goal==null)break;
            var delta=goal.Value-friend.Position;delta.Y=0;summitMotion.Step(friend,delta,climber,false,false,dt,true,out _);
            peak=Math.Max(peak,friend.Position.Y);
            if(friend.Position.Y>=GardenArt.BalconyRail.Y-.12f && FlatDistance(friend.Position,GardenArt.BalconyRail)<.40f)rail=true;
            jumped=rail && friend.Position.Z>GardenArt.BalconyRail.Z+.45f && summitMotion.Airborne;
            if(f%120==0)await frame();
        }
        Check(rail && jumped,"original full cliff route still reaches the railing and keeps its takeoff (peak "+peak.ToString("0.00")+" m)");
        player.Position=new(-12.02f,7.50f,-19.2f);verticalSpeed=0;
        friend.Position=new(-12.89f,7.50f,-19.7f);residents[0].Position=new(-12.89f,7.50f,-18.75f);
        await frame();
        foreach(var actor in new[]{(CharacterBody3D)player,friend,residents[0]})
            Check(TamagochiGroundNavigation.CheckPoint(actor,actor.Position,NavigationContext.Garden,7.49f).Ok,"player and two Tamagochi fit on the landing: "+actor.Position);
        camera.GlobalPosition=new(-9.0f,10.6f,-15.6f);camera.LookAt(GardenArt.BalconyLanding);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(dir,"shared-landing.png"));
        File.WriteAllText(Path.Combine(dir,"staircase-check.json"),JsonSerializer.Serialize(new {checks,landing=GardenArt.BalconyLandingSize.ToString(),residents=pet.GardenEggs.Select(e=>e.Id).ToArray()}));
    }
}
