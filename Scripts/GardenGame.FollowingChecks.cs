using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --following-check: the team really goes after the player over the meadow: a slow child, a tired one and a quick one,
// up the mountain, with the way closed and opened again, told to wait, carried, and gathered before a change of place
// and a scene. Nobody jumps through space, runs on the spot or plans its way again and again.
public partial class GardenGame
{
    private bool followingCheckStarted;
    private void RunFollowingCheck(){if(followingCheckStarted)return;followingCheckStarted=true;CheckFollowing();}
    private async void CheckFollowing()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            bool pictures=DisplayServer.GetName()!="headless" && OS.GetEnvironment("MORI_PICTURES")=="1";GetWindow().Title="MoriGarden — Isolated following check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("FOLLOWING: "+description);}
            pet.GardenEggs.Clear();pet.Name="Mori";
            pet.GardenEggs.Add(new(){Id="follow-small",Hatched=true,Color="Yellow",Tamagochi=new(){Name="Pip",Personality=new(){Energetic=20}}});
            pet.GardenEggs.Add(new(){Id="follow-tired",Hatched=true,Color="Blue",Tamagochi=new(){Name="Fern",Personality=new(){Energetic=-60}}});
            foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!))){p.Bond=80;p.Energy=p.Fullness=95;p.Joy=p.Fun=70;p.Initiative=300;}
            pet.Run=900;
            pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();SwitchZone(GardenZone.Expedition,restoring:true);GD.Seed(9);
            for(int i=0;i<2;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;team.Discoveries.AutoScan=false;team.Plays=false;var quick=team.Members[0];var small=team.Members[1];var tired=team.Members[2];
            float jump=0;string jumped="";var last=team.Members.ToDictionary(m=>m,m=>m.Body.Position);
            async Task Run(float seconds,Func<bool>? until=null)
            {
                for(int i=0;i<seconds*60 && until?.Invoke()!=true;i++)
                {
                    UpdatePickupPose(dt);team.Step(dt,player.Position,camera);UpdateHeldCompanion();time+=dt;messageTime-=dt;AdvanceGathering();UpdateCompass(dt);
                    foreach(var m in team.Members){float d=m.Held ? 0 : last[m].DistanceTo(m.Body.Position);if(d>jump){jump=d;jumped=$"{m.Pet.State.Name} {last[m]} -> {m.Body.Position} {m.Intent}";}last[m]=m.Body.Position;}
                    if(i%(pictures ? 6 : 300)==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
            }
            void Place(Vector3 at)
            {
                player.Position=nav.Nearest(at);foreach(var (m,i) in team.Members.Select((m,i)=>(m,i))){m.ResetWaterTravel();m.Pet.State.Energy=m.Pet.State.Fullness=95;m.Body.Position=nav.Nearest(player.Position+new Vector3(-1.4f+1.4f*i,0,1.5f));m.Body.ResetPhysicsInterpolation();m.SetIntent(ExpeditionIntent.Observe,m.Body.Position,1);m.Follow.Reset();last[m]=m.Body.Position;}
                team.Command("Follow",player.Position);
            }
            async Task Go(Vector3[] road,float speed){foreach(var next in road)for(int i=0;i<4000 && FlatDistance(player.Position,next)>.08f;i++){player.Position=player.Position.MoveToward(next,speed*dt);await Run(dt);}}
            string Where()=>string.Join(", ",team.Members.Select(m=>$"{m.Pet.State.Name} {FlatDistance(m.Body.Position,player.Position):0.0} m {m.Follow.Stage} {m.Intent}"));

            // ---- A long quick walk ----
            Place(new(0,0,18));tired.Pet.State.Energy=11;await Run(1.5f);var road=nav.Path(player.Position,nav.Nearest(new(-44,0,18)));Check(road.Length>0,"There is a way of "+$"{FlatDistance(player.Position,road[^1]):0} m to go");
            var most=team.Members.ToDictionary(m=>m,_=>0f);var stages=team.Members.ToDictionary(m=>m,_=>new HashSet<FollowStage>());int signs=0;int calls=team.Members.Sum(m=>m.Follow.Calls);
            foreach(var next in road)for(int i=0;i<4000 && FlatDistance(player.Position,next)>.08f;i++)
            {
                player.Position=player.Position.MoveToward(next,3.6f*dt);await Run(dt);
                foreach(var m in team.Members){most[m]=Mathf.Max(most[m],m.Follow.Distance);stages[m].Add(m.Follow.Stage);}signs=Math.Max(signs,compass.Signs.Count(s=>s.Shown>.1f));
            }
            GD.Print("FOLLOWING_WALK "+string.Join(" | ",team.Members.Select(m=>$"{m.Pet.State.Name} farthest {most[m]:0.0} m, reach {ExpeditionFollowing.Reach(m.Pet.State)}, {string.Join("/",stages[m])}")));
            Check(most[small]>most[quick] && stages[small].Contains(FollowStage.Calling),$"The small one falls behind ({most[small]:0} m, the quick one {most[quick]:0} m) and calls");
            Check(signs>0 && team.Members.Sum(m=>m.Follow.Calls)>calls,$"{signs} sign(s) at the edge show where they are");
            if(pictures){cameraRig.Yaw=1.2f;cameraRig.Follow(player.Position,0,true);teamUi.Visible=true;for(int i=0;i<20;i++){UpdateCompass(.05f);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,"compass.jpg"),.92f);}
            float wait=time;await Run(240,()=>team.Members.All(m=>FlatDistance(m.Body.Position,player.Position)<9));GD.Print($"FOLLOWING_WAIT {time-wait:0} s");Check(team.Members.All(m=>FlatDistance(m.Body.Position,player.Position)<9),"When the player waits, everybody comes: "+Where());
            Check(team.Members.All(m=>m.Follow.Stage is FollowStage.Together or FollowStage.CatchingUp),"and nobody calls any more");

            // ---- Up the mountain ----
            Place(new(-50,0,-20));road=nav.Path(player.Position,nav.Nearest(new(-54,0,-48)));Check(road.Length>0,"The mountain can be climbed on foot");float low=player.Position.Y;
            await Go(road,1.4f);await Run(120,()=>team.Members.All(m=>FlatDistance(m.Body.Position,player.Position)<6 && Mathf.Abs(m.Body.Position.Y-player.Position.Y)<3));
            Check(player.Position.Y-low>4 && team.Members.All(m=>FlatDistance(m.Body.Position,player.Position)<9.5f && m.Body.Position.Y>low+2),$"Everybody is up, {player.Position.Y-low:0} m higher: "+Where());
            Check(jump<.35f,$"Nobody jumps through space: {jump:0.00} m in one step at most ({jumped})");

            // ---- On wings ----
            {
                var flier=quick;int run=flier.Pet.State.Run,fly=flier.Pet.State.Fly;flier.Pet.State.Run=120;flier.Pet.State.Fly=2600;var way=nav.Path(nav.Nearest(new(0,0,18)),nav.Nearest(new(-24,0,18)));
                async Task<float> Trip(){Place(new(0,0,18));player.Position=way[^1];float from=time;await Run(3);GD.Print($"WING {flier.LastWing} fly {flier.Pet.State.FlyAbility} {flier.Intent} {flier.Body.Position} {player.Position}");await Run(120,()=>FlatDistance(flier.Body.Position,player.Position)<6);return time-from;}
                float winged=await Trip();int flights=flier.Flights;flier.Pet.State.Fly=0;float afoot=await Trip();
                Check(flights>0 && flier.Flights==flights && winged<afoot*.7f,$"Who can fly ({flights} flights) is there after {winged:0} s, on its slow feet after {afoot:0} s");
                flier.Pet.State.Run=run;flier.Pet.State.Fly=fly;
            }
            // ---- Nobody is faster than its legs allow ----
            foreach(int points in new[]{0,60,120,200,300,420})
            {
                float walk=TamagochiWalkingPace.Evaluate(points,points,false),hurry=TamagochiWalkingPace.Evaluate(points,points,true);Check(hurry>=walk && hurry-walk<=1.26f && (points>120 || hurry<1.2f),$"Running with {points} points: {walk:0.00} m/s walking, {hurry:0.00} m/s in a hurry");
            }
            // ---- The way is lost ----
            Place(new(-7,0,15));await Run(2);var pen=new Node3D { Name="Pen" };world.AddChild(pen);var stay=small.Body.Position;
            foreach(var (side,turned) in new[]{(Vector3.Left,true),(Vector3.Right,true),(Vector3.Forward,false),(Vector3.Back,false)})
            {var wall=new StaticBody3D { Position=stay+side*.75f+Vector3.Up*.6f };wall.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=turned ? new(.12f,2.4f,1.62f) : new(1.62f,2.4f,.12f) } });pen.AddChild(wall);}
            for(int i=0;i<3;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            await Go(nav.Path(player.Position,nav.Nearest(new(-26,0,16))),2.2f);await Run(60,()=>small.Follow.Stage==FollowStage.Cut);
            Check(small.Follow.Stage==FollowStage.Cut,"A closed way is noticed: "+Where()+" "+small.RouteDebug);int plans=small.GoalUpdates,tries=small.Follow.Retries;float walked=0;var before=small.Body.Position;int cried=small.Follow.Calls;
            for(int s=0;s<60;s++){await Run(1);walked+=FlatDistance(small.Body.Position,before);before=small.Body.Position;}
            Check(FlatDistance(small.Body.Position,stay)<.75f && nav.Safe(small.Body.Position),"It stays where it is safe");
            Check(small.Follow.Retries-tries<=6 && small.GoalUpdates-plans<=260,$"In a minute it tries {small.Follow.Retries-tries} times, {small.GoalUpdates-plans} new goals, {walked:0.0} m to and fro");
            Check(small.Follow.Calls>cried && compass.Signs.Any(s=>s.Id==small.Pet.Id && s.Wanted),"It goes on calling and the sign shows it");
            bool gone=false,dropped=false;GatherTeam("To the next place",()=>gone=true,()=>dropped=true);await Run(3);Check(!gone && GatheringTeam && toast.Text.Contains("Pip"),"No change of place without it: "+toast.Text);
            // Going back for it: the player takes it up.
            player.Position=nav.Nearest(stay+new Vector3(1.4f,0,0));await Run(.5f);PickUpCompanion(small);await Run(3,()=>!pickingItem);Check(small.Held && dropped && !gone && !GatheringTeam,$"The player comes back and takes it on the arm; the change of place is off (held {small.Held}, dropped {dropped}, gone {gone}, gathering {GatheringTeam}; {toast.Text} {small.BusyWith} {FlatDistance(small.Body.Position,player.Position):0.0} m)");
            pen.QueueFree();await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);SetCompanionDown();await Run(3,()=>!small.Held && releasePose<=0);
            Check(!small.Held && small.Follow.Stage!=FollowStage.Cut,"Set down, it walks along again: "+small.Follow.Stage);

            // ---- The call from a place it can reach, and the order to wait ----
            foreach(var m in team.Members)last[m]=m.Body.Position;team.Command("Wait",player.Position);await Run(1);await Go(nav.Path(player.Position,nav.Nearest(player.Position+new Vector3(11,0,-2))),3);await Run(4);
            Check(team.Members.All(m=>m.Follow.Stage==FollowStage.Waiting) && team.Members.Any(m=>FlatDistance(m.Body.Position,player.Position)>9),"Told to wait, they wait: "+Where());
            GD.Print("FOLLOWING_CALL "+Where());team.Command("Call",player.Position);Check(team.Message.Contains("3/3"),"Everybody hears the call: "+team.Message);await Run(90,()=>team.Members.All(m=>FlatDistance(m.Body.Position,player.Position)<6));Check(team.Members.All(m=>FlatDistance(m.Body.Position,player.Position)<9),"Called, they come: "+Where());

            // ---- Gathering ----
            Place(new(2,0,20));small.Body.Position=last[small]=nav.Nearest(player.Position+new Vector3(-13,0,-2));tired.Body.Position=last[tired]=nav.Nearest(player.Position+new Vector3(-9,0,3));team.Command("Wait",player.Position);await Run(1);
            GatherTeam("To the plaza",()=>gone=true);Check(!gone && team.Gathering,"The way out waits for those who are behind");await Run(60,()=>gone);
            Check(gone && team.Members.All(m=>team.Assembled(m,player.Position)),"Everybody is there, then the way is open: "+Where());
            small.Body.Position=last[small]=nav.Nearest(player.Position+new Vector3(-12,0,1));bool shown=false;GatherTeam("A scene",()=>shown=true);Check(!shown,"A scene waits too");await Run(60,()=>shown);Check(shown && team.Assembled(small,player.Position),"and begins with everybody together");
            Check(jump<.35f,$"All this without one jump through space: {jump:0.00} m ({jumped})");
            GD.Print($"FOLLOWING_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("FOLLOWING_CHECK_FAILED: "+error);GD.Print("FOLLOWING_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
