using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --garden-navigation-check: reproducible garden navigation scenarios plus a long
// four-Tamagochi autonomy run. The observer below only reads runtime state, so the same
// harness measures the navigation before and after a change under equal conditions.
public partial class GardenGame
{
    private bool navCheckStarted;
    private int navCheckFrames;
    private void RunNavigationChecks(){if(navCheckStarted || ++navCheckFrames<3)return;navCheckStarted=true;CheckGardenNavigation();}

    private sealed class NavTrack
    {
        public string Id="";
        public CharacterBody3D Body=null!;
        public Func<TamagochiMotion> Motion=null!;
        public Func<Vector3> Goal=null!;
        public Func<string> Activity=null!;
        public Func<string> Perch=()=>"";
        public Func<string> Executor=()=>"";
        public Func<int> Replans=()=>0;
        public Func<bool> IntendedWater=null!;
        public Func<TamagochiLeisure> Leisure=null!;
        public int LastSteps=-1, Episodes, Goals, Reached, WaterEntries, InvalidWater, UnsupportedFrames, Frames, LeisureStartOk, LeisureStartFail;
        public float Intent, Stalled, Current, Longest, Travelled, Slow, SlowCurrent, SlowLongest;
        public int SlowEpisodes;
        // Stall outcomes: resumed with no replan, replanned (walker side step/detour or a new goal), executor stopped;
        // wander goals reached or abandoned after a stall, and goals that stalled more than once.
        public int StallsResumed, StallsReplanned, StallsStopped, GoalStalls, GoalsReachedAfterStall, GoalsAbandonedAfterStall, RepeatedStallGoals;
        public Vector3 StallGoal=new(float.NaN,0,0); public float StallEnded=-1; public int ReplanMark;
        public bool WasWater, InStall, InSlow;
        public readonly Queue<(float T,Vector3 P)> SlowWindow=new();
        public Vector3 LastGoal=new(float.NaN,0,0), LastPosition=new(float.NaN,0,0);
        public float MinGoal=float.MaxValue;
        public readonly Queue<(float T,Vector3 P,float Yaw)> Window=new();
        public readonly Dictionary<string,float> StallByActivity=new();
        public readonly List<string> StallLog=new();
        public object Report() => new
        {
            id=Id, frames=Frames, intentSeconds=Math.Round(Intent,1), travelled=Math.Round(Travelled,1),
            trueStalls=Episodes, stalledSeconds=Math.Round(Stalled,1), longestStall=Math.Round(Longest,1),
            slowProgressEpisodes=SlowEpisodes, slowProgressSeconds=Math.Round(Slow,1), longestSlowProgress=Math.Round(SlowLongest,1),
            stallByActivity=StallByActivity.ToDictionary(p=>p.Key,p=>Math.Round(p.Value,1)),
            wanderGoals=Goals, wanderReached=Reached, waterEntries=WaterEntries, invalidWaterEntries=InvalidWater,
            unsupportedFrames=UnsupportedFrames, stallLog=StallLog,
            stallOutcomes=new{resumedSameGoal=StallsResumed,replanned=StallsReplanned,executorStopped=StallsStopped,goalsReachedAfterStall=GoalsReachedAfterStall,
                goalsAbandonedAfterStall=GoalsAbandonedAfterStall,repeatedStallGoals=RepeatedStallGoals,openGoalStalls=GoalStalls}, leisureSucceeded=Leisure().Completions-LeisureStartOk, leisureFailed=Leisure().Failures-LeisureStartFail,
        };
    }

    private NavTrack TrackMori() => new()
    {
        Id="main", Body=friend, Motion=()=>tamagochiMotion, Goal=()=>wanderTarget, Leisure=()=>moriLeisure,
        Activity=()=>MainActivity.Coordinator.SelectedActivity?.ToString() ?? "None", Executor=()=>MainActivity.Coordinator.CurrentExecutor, Replans=()=>moriWander.ReplanTotal+moriLeisure.ReplanTotal,
        Perch=()=>moriPillar.Active ? " perch "+moriPillar.StageName : tamagochiMotion.OnCliffRoute ? " rock route" : "",
        IntendedWater=()=>swimmingTrip || tamagochiMotion.LeavingPond || moriIslandNap.IsVisiting || tamagochiMotion.OnCliffRoute || MainActivity.Coordinator.SelectedActivity!=TamagochiActivity.Wander,
    };

    private NavTrack TrackResident(GardenEgg egg) => new()
    {
        Id=egg.Data.Id, Body=egg, Motion=()=>egg.Motion, Goal=()=>egg.WanderGoal, Leisure=()=>egg.LeisureExecutor,
        Activity=()=>egg.ActivityAdapter.Coordinator.SelectedActivity?.ToString() ?? "None", Executor=()=>egg.ActivityAdapter.Coordinator.CurrentExecutor, Replans=()=>egg.Wander.ReplanTotal+egg.LeisureExecutor.ReplanTotal,
        Perch=()=>egg.Perch.Active ? " perch "+egg.Perch.StageName : egg.Motion.OnCliffRoute ? " rock route" : "",
        IntendedWater=()=>egg.CalledByPlayer || egg.Motion.OnCliffRoute || egg.ActivityAdapter.Coordinator.SelectedActivity!=TamagochiActivity.Wander,
    };

    // A true stall: the executor keeps asking for movement for 2.5 s, yet the body neither
    // moves 0.10 m nor turns. Turning in place and slow detours are not stalls.
    // Resumed with no replan: a temporary block that cleared. Intent ended: the executor stopped asking.
    private static void EndStall(NavTrack track,float t,bool moving)
    {
        track.StallEnded=t;
        // Replanned: the walker chose a side step or detour, or the owner picked a new goal.
        if(track.Replans()>track.ReplanMark || track.Goal().DistanceTo(track.StallGoal)>.05f)track.StallsReplanned++;
        else if(moving)track.StallsResumed++;
        else track.StallsStopped++;
    }

    private static void ObserveNavigation(NavTrack track,float t,float dt,bool pondWater)
    {
        var motion=track.Motion();var body=track.Body;
        bool stepped=motion.StepCount!=track.LastSteps;track.LastSteps=motion.StepCount;
        var flat=new Vector3(body.Position.X,0,body.Position.Z);
        if(!float.IsNaN(track.LastPosition.X))track.Travelled+=flat.DistanceTo(track.LastPosition);
        track.LastPosition=flat;track.Frames++;
        // Climbing a face moves the body up, not across: like a jump, it is not walking intent.
        bool intent=stepped && !motion.Airborne && !motion.WallClimbing && motion.LastRequest.Length()>.4f && body.IsVisibleInTree();
        if(intent)
        {
            track.Intent+=dt;track.Window.Enqueue((t,flat,body.Rotation.Y));
            while(track.Window.Count>1 && t-track.Window.Peek().T>2.5f)track.Window.Dequeue();
            var first=track.Window.Peek();
            bool stalled=t-first.T>=2.45f && first.P.DistanceTo(flat)<.10f && Mathf.Abs(Mathf.AngleDifference(first.Yaw,body.Rotation.Y))<.35f;
            if(stalled)
            {
                if(!track.InStall){track.InStall=true;track.Episodes++;track.Current=2.5f;track.Stalled+=2.5f;track.GoalStalls++;track.StallGoal=track.Goal();track.ReplanMark=track.Replans();
                    if(track.StallLog.Count<6)track.StallLog.Add($"t={t:F1} at {flat.X:F2},{flat.Z:F2} yaw {body.Rotation.Y:F2} request {motion.LastRequest.X:F2},{motion.LastRequest.Z:F2} goal {track.Goal().X:F1},{track.Goal().Z:F1} {track.Activity()}/{track.Executor()}{track.Perch()} y {body.Position.Y:F2} speed {motion.GroundSpeed:F2} leg {motion.CliffLeg} {motion.ClimbDebug}"+
                        (track.Leisure().Active ? " leisure "+JsonSerializer.Serialize(track.Leisure().Diagnostic()) : ""));}
                track.Current+=dt;track.Stalled+=dt;track.Longest=Math.Max(track.Longest,track.Current);
                string key=track.Activity();track.StallByActivity[key]=track.StallByActivity.GetValueOrDefault(key)+dt;
            }
            else {if(track.InStall)EndStall(track,t,true);track.InStall=false;track.Current=0;}
            // Pressing into an obstacle while sliding a little: < 0.4 m net in 5 s of walking intent.
            track.SlowWindow.Enqueue((t,flat));
            while(track.SlowWindow.Count>1 && t-track.SlowWindow.Peek().T>5f)track.SlowWindow.Dequeue();
            var oldest=track.SlowWindow.Peek();
            if(t-oldest.T>=4.95f && oldest.P.DistanceTo(flat)<.4f)
            {
                if(!track.InSlow){track.InSlow=true;track.SlowEpisodes++;track.SlowCurrent=5;track.Slow+=5;}
                track.SlowCurrent+=dt;track.Slow+=dt;track.SlowLongest=Math.Max(track.SlowLongest,track.SlowCurrent);
            }
            else {track.InSlow=false;track.SlowCurrent=0;}
        }
        else {if(track.InStall)EndStall(track,t,false);track.Window.Clear();track.InStall=false;track.Current=0;track.SlowWindow.Clear();track.InSlow=false;track.SlowCurrent=0;}
        var goal=track.Goal();
        if(float.IsNaN(track.LastGoal.X) || goal.DistanceTo(track.LastGoal)>.05f)
        {
            if(!float.IsNaN(track.LastGoal.X) && track.MinGoal<.55f)track.Reached++;
            if(track.GoalStalls>0)
            {
                if(track.MinGoal<.55f)track.GoalsReachedAfterStall++;else track.GoalsAbandonedAfterStall++;
                if(track.GoalStalls>1)track.RepeatedStallGoals++;
                track.GoalStalls=0;
            }
            if(!float.IsNaN(track.LastGoal.X))track.Goals++;
            track.LastGoal=goal;track.MinGoal=float.MaxValue;
        }
        track.MinGoal=Math.Min(track.MinGoal,flat.DistanceTo(new Vector3(goal.X,0,goal.Z)));
        bool water=pondWater && !motion.Airborne && GardenArt.IsPondWater(body.Position);
        if(water && !track.WasWater){track.WaterEntries++;if(!track.IntendedWater()){track.InvalidWater++;if(track.StallLog.Count<6)track.StallLog.Add($"water t={t:F1} at {body.Position.X:F2},{body.Position.Y:F2},{body.Position.Z:F2} {track.Activity()}{track.Perch()} leg {motion.CliffLeg}");}}
        track.WasWater=water;
        // Climbing a face holds on to it, not the floor, and a rock route's summit drop steps off the
        // edge on purpose; both are covered by --mountain-check (no hanging, no frame inside stone).
        if(stepped && !motion.Airborne && !motion.WallClimbing && !motion.OnCliffRoute && !water)
        {
            var hit=body.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(body.GlobalPosition+Vector3.Up*.4f,body.GlobalPosition-Vector3.Up*.8f,1));
            if(hit.Count==0){track.UnsupportedFrames++;if(track.StallLog.Count<6)track.StallLog.Add($"unsupported t={t:F1} at {body.Position.X:F2},{body.Position.Y:F2},{body.Position.Z:F2} {track.Activity()}{track.Perch()} leg {motion.CliffLeg}");}
        }
    }

    private async void CheckGardenNavigation()
    {
        try
        {
            SetPhysicsProcess(false);TamagochiMotion.TraceClimb=true; // route detail in the stall log
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            string input=OS.GetEnvironment("MORI_NAV_INPUT");
            if(!File.Exists(input))throw new Exception("An isolated copied save is required in MORI_NAV_INPUT.");
            string label=OS.GetEnvironment("MORI_NAV_LABEL") is {Length:>0} l ? l : "run";
            float autonomySeconds=float.TryParse(OS.GetEnvironment("MORI_NAV_SECONDS"),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var s) ? s : 600;
            ulong seed=ulong.TryParse(OS.GetEnvironment("MORI_NAV_SEED"),out var sd) ? sd : 31;
            const float dt=.05f;double clock=30000;
            var temporary=new List<Node>();
            var scenarios=new List<object>();
            var results=new Dictionary<string,(string Outcome,int InvalidWater,float LongestSlow,bool Learned)>();
            var longestStalls=new Dictionary<string,float>();

            async Task Fixture()
            {
                foreach(var n in temporary)if(IsInstanceValid(n))n.Free();temporary.Clear();
                casualSocial.Cancel();introductions.Cancel();ballGame.Cancel();musicGroup.Cancel();
                moriLeisure.Cancel(friendArt);moriRest.Cancel();moriInterests.Cancel(friend,friendArt);CanInGarden?.Cancel(friend);
                pet=SaveStore.Load(input,out _);clock+=600;pet.GardenSeconds=clock;
                foreach(var st in new[]{pet}.Concat(pet.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!)))
                {st.Energy=85;st.Fullness=85;st.Fun=70;st.SocialNeed=40;st.Joy=65;st.CourtshipReadiness=0;}
                navigationWanderOnly=false;mainActivity=null;carrying=false;callTime=0;sleeping=false;swimmingTrip=leavingWater=false;moriInFlight=false;
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                player.Position=new(40,0,30);friend.Visible=true;tamagochiMotion.Reset();
                GD.Seed(seed);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            GardenEgg[] Residents()=>world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi is {CanAct:true}).OrderBy(e=>e.Data.Id,StringComparer.Ordinal).ToArray();
            StaticBody3D Wall(Vector3 center,Vector3 size)
            {
                var wall=new StaticBody3D{Name="NavigationCheckWall",Position=center,CollisionLayer=1};
                wall.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=size}});world.AddChild(wall);temporary.Add(wall);return wall;
            }
            void Calm(PetState st){st.Energy=100;st.Fullness=100;st.Fun=100;st.SocialNeed=0;}
            void HoldWander(GardenActivityAdapter adapter,PetState st)
            {
                adapter.Reset();adapter.Begin(0,st,ActivityContext,false,false,false,false);
                adapter.Coordinator.Adopt(TamagochiActivity.Wander,"navigation check",ActivityInterruptibility.LongOptional);
                adapter.Begin(0,st,ActivityContext,false,false,false,false);
            }

            // ---- Scripted Mori scenarios; residents are parked far away and not advanced. ----
            async Task Scenario(string name,Vector3 start,Vector3 goal,float seconds,Action? setup=null,int residentsMoving=0,Func<GardenEgg[],(Vector3 Start,Vector3 Goal)[]>? residentRoutes=null)
            {
                await Fixture();
                var residents=Residents();
                for(int i=0;i<residents.Length;i++)residents[i].Position=new(60+i*3,0,40);
                setup?.Invoke();
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                friend.Position=start;friend.Rotation=new(0,Mathf.Atan2(goal.X-start.X,goal.Z-start.Z),0);
                Calm(pet);HoldWander(MainActivity,pet);wanderTarget=goal;wanderTime=seconds+10;activity=0;navigationWanderOnly=true;
                var tracks=new List<NavTrack>{TrackMori()};
                var moving=new List<GardenEgg>();
                if(residentRoutes!=null)
                {
                    var routes=residentRoutes(residents);
                    for(int i=0;i<routes.Length && i<residents.Length;i++)
                    {
                        var egg=residents[i];egg.Position=routes[i].Start;egg.Rotation=new(0,Mathf.Atan2(routes[i].Goal.X-routes[i].Start.X,routes[i].Goal.Z-routes[i].Start.Z),0);
                        Calm(egg.Tamagochi!);HoldWander(egg.ActivityAdapter,egg.Tamagochi!);egg.SetWanderGoal(routes[i].Goal,seconds+10);
                        moving.Add(egg);tracks.Add(TrackResident(egg));
                    }
                }
                float t=0,startDistance=FlatDistance(start,goal);string outcome="Timed out";int replans=0;var current=goal;float firstReplan=-1;
                var activities=new HashSet<string>();
                for(int f=0;t<seconds;f++,t+=dt)
                {
                    pet.GardenSeconds+=dt;
                    MoveFriend(dt);
                    foreach(var egg in moving)egg.Advance(dt,FruitSlots(),null,null,null,null,null,Enumerable.Empty<ToyCar>());
                    ResolveTamagochiContacts();
                    foreach(var tr in tracks)ObserveNavigation(tr,t,dt,true);
                    activities.Add(tracks[0].Activity());
                    if(wanderTarget.DistanceTo(current)>.05f){replans++;current=wanderTarget;if(firstReplan<0)firstReplan=t;}
                    if(replans==0 && FlatDistance(friend.Position,goal)<.5f && moving.All(e=>FlatDistance(e.Position,e.WanderGoal)<.6f)){outcome="Reached";break;}
                    if(f%400==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                navigationWanderOnly=false;
                if(outcome!="Reached" && replans>0)outcome=firstReplan<seconds ? "Replanned" : outcome;
                var report=new{name,outcome,seconds=Math.Round(t,1),firstReplan=Math.Round(firstReplan,1),replans,startDistance=Math.Round(startDistance,2),
                    endDistance=Math.Round(FlatDistance(friend.Position,goal),2),activities,tracks=tracks.Select(tr=>tr.Report()).ToArray()};
                scenarios.Add(report);GD.Print("NAV_SCENARIO: "+JsonSerializer.Serialize(report));
                results[name]=(outcome,tracks.Sum(tr=>tr.InvalidWater),tracks.Max(tr=>tr.SlowLongest),false);longestStalls[name]=tracks.Max(tr=>tr.Longest);
            }

            async Task LeisureScenario(string name,int routeIndex,float seconds,Action? setup=null)
            {
                await Fixture();
                var residents=Residents();for(int i=0;i<residents.Length;i++)residents[i].Position=new(60+i*3,0,40);
                setup?.Invoke();await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                var first=TamagochiLeisure.Routes[routeIndex][0];
                friend.Position=first+new Vector3(-2.5f,0,1.5f);friend.Rotation=Vector3.Zero;Calm(pet);pet.Fun=20;
                MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);
                MainActivity.Coordinator.Adopt(TamagochiActivity.Leisure,"TamagochiLeisure",ActivityInterruptibility.LongOptional);
                moriLeisure.BindContext(pet,LeisureDestinationCatalog.Area,"main");
                var track=TrackMori();int okBefore=moriLeisure.Completions,failBefore=moriLeisure.Failures;
                string history=JsonSerializer.Serialize(new{pet.History,pet.ActivityHabits});
                moriLeisure.BeginRoute(routeIndex);
                var routeAction=MainActivity.Coordinator.Lifecycle!.Current;
                if(routeAction is not {Type:"Leisure route",Phase:TamagochiActionPhase.Approaching})
                    throw new InvalidOperationException("Leisure itinerary did not acquire its runtime action");
                float t=0;int maxWaypoint=0;Vector3? lastAim=null;
                for(int f=0;t<seconds && moriLeisure.Active;f++,t+=dt)
                {
                    pet.GardenSeconds+=dt;
                    if(!MainActivity.Allows(TamagochiActivity.Leisure))MainActivity.Coordinator.Adopt(TamagochiActivity.Leisure,"TamagochiLeisure",ActivityInterruptibility.LongOptional);
                    lastAim=moriLeisure.CurrentWaypointForReport ?? lastAim;
                    MoveFriend(dt);ObserveNavigation(track,t,dt,true);maxWaypoint=Math.Max(maxWaypoint,moriLeisure.WaypointIndex);
                    if(f%400==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                bool succeeded=moriLeisure.Completions>okBefore,failed=moriLeisure.Failures>failBefore;
                if(succeeded && (routeAction.Outcome!=TamagochiActionOutcome.Success || moriLeisure.Completions!=okBefore+1) ||
                    failed && routeAction.Outcome!=TamagochiActionOutcome.ExecutionFailed)
                    throw new InvalidOperationException("Leisure executor and runtime history disagree");
                bool learned=history!=JsonSerializer.Serialize(new{pet.History,pet.ActivityHabits});
                var endAt=friend.Position;var endAim=lastAim;string blocker="none";
                if(endAim is Vector3 aimPoint)
                {
                    var probe=friend.GlobalTransform;probe.Origin+=Vector3.Up*.065f;var toward=aimPoint-friend.Position;toward.Y=0;var hit=new KinematicCollision3D();
                    if(friend.TestMove(probe,toward.LimitLength(1.5f),hit) && hit.GetCollider() is Node3D body)
                    {
                        var owner=body.GetParent() as Node3D;string mesh=owner is MeshInstance3D mi ? mi.Mesh?.GetType().Name+" "+mi.Scale : owner?.GetType().Name ?? "";
                        blocker=$"{owner?.GetParent()?.Name}/{owner?.Name}/{body.Name} [{mesh}] at {owner?.GlobalPosition} contact {hit.GetPosition()} normal {hit.GetNormal()}";
                    }
                }
                var report=new{name,route=routeIndex,end=$"{endAt.X:F2},{endAt.Y:F2},{endAt.Z:F2}",endWaypoint=endAim is Vector3 ew ? $"{ew.X:F1},{ew.Z:F1}" : "none",
                    endWaypointDistance=endAim is Vector3 ew2 ? Math.Round(FlatDistance(endAt,ew2),2) : -1,blocker,outcome=succeeded ? "Reached" : failed ? "Cancelled safely" : moriLeisure.Active ? "Timed out" : "Interrupted",
                    seconds=Math.Round(t,1),maxWaypoint,lastFailure=moriLeisure.LastFailureReason,learned,leisureOutcome=pet.LeisureSelection?.Outcome,track=track.Report()};
                scenarios.Add(report);GD.Print("NAV_SCENARIO: "+JsonSerializer.Serialize(report));
                results[name]=(report.outcome,track.InvalidWater,track.SlowLongest,learned);
                moriLeisure.Cancel(friendArt);
            }

            // ---- A–I, M: ground checks against real colliders and Mori's real CollisionShape3D. ----
            var probes=new List<object>();var probeFailures=new List<string>();
            void Probe(string name,bool ok,object detail){probes.Add(new{name,ok,detail=detail.ToString()});if(!ok)probeFailures.Add(name);GD.Print($"NAV_PROBE: {(ok ? "PASS" : "FAIL")} {name} ({detail})");}
            await Fixture();
            {
                foreach(var egg in Residents())egg.Position=new(60,0,40);
                friend.Position=new(18,0,14);
                var garden=NavigationContext.Garden;
                StaticBody3D Tilted(Vector3 at,float degrees)
                {var ramp=Wall(at,new(4,.2f,4));ramp.Rotation=new(Mathf.DegToRad(degrees),0,0);return ramp;}
                Wall(new(22,.6f,30),new(1,1.2f,1));
                Wall(new(30,.6f,14-.1f-3),new(.3f,1.2f,6));Wall(new(30,.6f,14+.1f+3),new(.3f,1.2f,6));
                Wall(new(36,.6f,14-.6f-3),new(.3f,1.2f,6));Wall(new(36,.6f,14+.6f+3),new(.3f,1.2f,6));
                Tilted(new(44,.35f,25),20);Tilted(new(52,.9f,25),55);Wall(new(44,0,33),new(2,2,2));
                Wall(new(22,.6f,20),new(.3f,1.2f,3));
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                ulong q0=TamagochiGroundNavigation.Queries;
                var a=TamagochiGroundNavigation.CheckPoint(friend,new(20,0,16),garden,0);Probe("A safe point",a.Ok,a.Reason);
                var b=TamagochiGroundNavigation.CheckPoint(friend,new(300,0,300),NavigationContext.Open,0);Probe("B missing support",!b.Ok && b.Reason==GroundRejection.NoSupport,b.Reason);
                var c=TamagochiGroundNavigation.CheckPoint(friend,new(22,0,30),garden,0);Probe("C obstacle",!c.Ok,c.Reason);
                var d=TamagochiGroundNavigation.CheckSegment(friend,new(28,0,14),new(32,0,14),garden);Probe("D narrow passage (0.2 m < body)",d!=GroundRejection.None,d);
                var e=TamagochiGroundNavigation.CheckSegment(friend,new(34,0,14),new(38,0,14),garden);Probe("E safe passage (1.2 m)",e==GroundRejection.None,e);
                var f=TamagochiGroundNavigation.CheckSegment(friend,new(-23.8f,0,-9),new(3.8f,0,-9),garden);Probe("F pond is not dry land",f==GroundRejection.Water,f);
                float rampY(float degrees,Vector3 at)=>at.Y+.1f/Mathf.Cos(Mathf.DegToRad(degrees));
                var g=TamagochiGroundNavigation.CheckPoint(friend,new(44,0,25),garden,rampY(20,new(44,.35f,25)),.3f,checkBody:false);Probe("G supported slope",g.Ok,g.Reason);
                var h=TamagochiGroundNavigation.CheckPoint(friend,new(52,0,25),garden,rampY(55,new(52,.9f,25)),.3f,checkBody:false);Probe("H steep slope",!h.Ok && h.Reason==GroundRejection.SteepSlope,h.Reason);
                var i=TamagochiGroundNavigation.CheckPoint(friend,new(44,0,33),garden,0);Probe("I height difference",!i.Ok && i.Reason==GroundRejection.HeightStep,i.Reason);
                var m=TamagochiGroundNavigation.FindDetour(friend,new(19,0,20),new(25,0,20),garden);
                Probe("M detour uses checked points",m is Vector3 via && TamagochiGroundNavigation.CheckSegment(friend,new(19,0,20),via,garden)==GroundRejection.None &&
                    TamagochiGroundNavigation.CheckSegment(friend,via,new(25,0,20),garden)==GroundRejection.None,m?.ToString() ?? "none");
                Probe("Physics query budget for A–M",TamagochiGroundNavigation.Queries-q0<400,TamagochiGroundNavigation.Queries-q0);
            }

            await Fixture();
            var tree=world.GetChildren().OfType<FruitTree>().Where(t=>!t.IsFeeder).OrderBy(t=>t.Position.Length()).First().Position;tree.Y=0;
            await Scenario("open-ground",new(20,0,14),new(24.5f,0,17.5f),20);
            await Scenario("tree",tree+new Vector3(-2.6f,0,0),tree+new Vector3(2.6f,0,0),25);
            await Scenario("feeding-area",new(-8.3f,0,4),new(-1.7f,0,4),25);
            await Scenario("bed",new(1.9f,0,4),new(8.1f,0,4),25);
            await Scenario("pond-boundary",new(-23.8f,0,-9),new(3.8f,0,-9),40);
            await Scenario("narrow-gap",new(18,0,14),new(26,0,14),25,()=>{Wall(new(22,.6f,14-.09f-15),new(.3f,1.2f,30));Wall(new(22,.6f,14+.09f+15),new(.3f,1.2f,30));});
            await Scenario("wide-gap",new(18,0,14),new(26,0,14),25,()=>{Wall(new(22,.6f,14-.6f-3),new(.3f,1.2f,6));Wall(new(22,.6f,14+.6f+3),new(.3f,1.2f,6));});
            await Scenario("short-wall-detour",new(18,0,14),new(26,0,14),25,()=>Wall(new(22,.6f,14),new(.3f,1.2f,3)));
            await Scenario("enclosed-goal",new(18,0,14),new(26,0,14),25,()=>
            {Wall(new(24.5f,.6f,14),new(.3f,1.2f,3.3f));Wall(new(27.5f,.6f,14),new(.3f,1.2f,3.3f));Wall(new(26,.6f,12.5f),new(3.3f,1.2f,.3f));Wall(new(26,.6f,15.5f),new(3.3f,1.2f,.3f));});
            await Scenario("two-tamagochi-head-on",new(18,0,14),new(25,0,14),25,residentRoutes:r=>new[]{(new Vector3(25,0,14),new Vector3(18,0,14))});
            await Scenario("three-tamagochi-crossing",new(18,0,14),new(25,0,14),25,residentRoutes:r=>new[]{(new Vector3(21.5f,0,10.5f),new Vector3(21.5f,0,17.5f)),(new Vector3(25,0,14.2f),new Vector3(18,0,14.2f))});
            await Scenario("standing-tamagochi-ahead",new(18,0,14),new(25,0,14),25,setup:()=>{var r=Residents();if(r.Length>0){r[0].Position=new(21.5f,0,14);r[0].Rotation=Vector3.Zero;}});
            await LeisureScenario("leisure-route-0",0,240);
            await LeisureScenario("leisure-route-2",2,240);
            await LeisureScenario("leisure-detour",0,240,()=>Wall(new(20.5f,.6f,12),new(.4f,1.2f,6)));
            await LeisureScenario("leisure-blocked",0,240,()=>Wall(new(20.5f,.6f,10),new(.4f,1.2f,80)));

            // ---- Coastal Cove: Mori only, ordinary autonomy near the shoreline and rocks. ----
            await Fixture();
            carrying=true;SwitchZone(GardenZone.CoastalCove);carrying=false;friend.Position=CoastalCove.LandPoint(new(-4,0,2));
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            {
                var track=TrackMori();int deep=0,frames=0;float maxDepth=0;
                for(int f=0;f<2400;f++)
                {
                    pet.GardenSeconds+=dt;MoveFriend(dt);ObserveNavigation(track,f*dt,dt,false);
                    float depth=CoastalCove.Water.Depth(new(friend.Position.X,friend.Position.Z));maxDepth=Math.Max(maxDepth,depth);
                    if(depth>CoastalCove.MaxWadingDepth)deep++;frames++;
                    if(f%400==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                var report=new{name="coastal-cove-autonomy",seconds=frames*dt,deepWaterFrames=deep,maxDepth=Math.Round(maxDepth,2),track=track.Report()};
                scenarios.Add(report);GD.Print("NAV_SCENARIO: "+JsonSerializer.Serialize(report));
            }
            carrying=true;SwitchZone(GardenZone.Garden);carrying=false;

            // ---- Integration: route availability, pickup, zone change and editor rebind. ----
            var integration=new List<object>();
            void Integration(string name,bool ok,string detail){integration.Add(new{name,ok,detail});if(!ok)probeFailures.Add(name);GD.Print($"NAV_INTEGRATION: {(ok ? "PASS" : "FAIL")} {name} ({detail})");}
            await Fixture();
            {
                var resident=Residents()[0];
                var state=resident.Tamagochi!;
                var adapter=resident.ActivityAdapter;
                Calm(state);
                adapter.Begin(0,state,ActivityContext,false,false,false,false);
                adapter.Coordinator.Adopt(TamagochiActivity.Wander,"TamagochiWander",ActivityInterruptibility.LongOptional);
                adapter.Begin(0,state,ActivityContext,false,false,false,false);
                var wanderAction=adapter.Coordinator.Lifecycle!.Current;
                adapter.Begin(5.1f,state,ActivityContext,false,false,false,false);
                adapter.Select(true);
                Integration("Resident can finish a Wander period without arriving",
                    wanderAction?.Outcome==TamagochiActionOutcome.PeriodElapsed && wanderAction.Navigation!="Arrived",
                    wanderAction?.Outcome.ToString() ?? "No runtime action");

                adapter.Reset();
                adapter.Begin(0,state,ActivityContext,false,false,false,false);
                adapter.Coordinator.Adopt(TamagochiActivity.Leisure,"TamagochiLeisure",ActivityInterruptibility.LongOptional);
                resident.LeisureExecutor.BeginRoute(0);
                var routeAction=adapter.Coordinator.Lifecycle.Current;
                string before=JsonSerializer.Serialize(new{state.History,state.ActivityHabits});
                resident.Hold(resident.Position+Vector3.Up,false,0);
                Integration("Resident pickup cancels the itinerary without visit credit",
                    routeAction is {Outcome:TamagochiActionOutcome.Cancelled,Cleanup:"Released"} &&
                    before==JsonSerializer.Serialize(new{state.History,state.ActivityHabits}),
                    routeAction?.EndReason ?? "No runtime action");
                resident.Release(Vector3.Zero,false);
            }
            await Fixture();
            {
                foreach(var egg in Residents())egg.Position=new(60,0,40);
                friend.Position=new(20,0,14);
                var box=new[]{Wall(new(20,.6f,13.4f),new(1.5f,1.2f,.2f)),Wall(new(20,.6f,14.6f),new(1.5f,1.2f,.2f)),Wall(new(19.4f,.6f,14),new(.2f,1.2f,1.5f)),Wall(new(20.6f,.6f,14),new(.2f,1.2f,1.5f))};
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                TamagochiLeisure.ForgetReachability();moriLeisure.BindContext(pet,LeisureDestinationCatalog.Area,"main");
                int enclosed=moriLeisure.InspectTargets(friend);
                Integration("Route C unreachable first waypoint is not offered although waypoints have floor",enclosed==0,$"{enclosed} available");
                foreach(var w in box)w.Free();temporary.RemoveAll(n=>!IsInstanceValid(n));
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                TamagochiLeisure.ForgetReachability();int open=moriLeisure.InspectTargets(friend);
                Integration("Route F availability returns after the obstruction is removed",open>0,$"{open} available");
            }
            async Task<float> Walk(float seconds){float moved=0;for(float t=0;t<seconds;t+=dt){var b=friend.Position;pet.GardenSeconds+=dt;MoveFriend(dt);moved+=FlatDistance(b,friend.Position);}await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);return moved;}
            async Task StartWalk(Vector3 from,Vector3 to)
            {
                await Fixture();foreach(var egg in Residents())egg.Position=new(60,0,40);
                friend.Position=from;Calm(pet);HoldWander(MainActivity,pet);navigationWanderOnly=true;wanderTarget=to;wanderTime=60;
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            await StartWalk(new(18,0,14),new(28,0,18));
            {
                float before=await Walk(2);carrying=true;for(int i=0;i<20;i++)MoveFriend(dt);carrying=false;
                friend.Position=new(22,0,18);wanderTarget=friend.Position;wanderTime=3;MoveFriend(dt);
                bool fresh=moriWander.CurrentGoal is Vector3 g && FlatDistance(g,friend.Position)<.1f && moriWander.RemainingWaypoints<=1;
                float after=await Walk(8);
                Integration("Player pickup releases the walk; no stale route after being set down",before>.3f && fresh && after>.3f,$"moved {before:F1} / {after:F1} m, fresh {fresh}");
            }
            await StartWalk(new(18,0,14),new(28,0,18));
            {
                await Walk(2);carrying=true;SwitchZone(GardenZone.CoastalCove);carrying=false;
                bool cleared=moriWander.CurrentGoal==null && moriWander.RemainingWaypoints==0;
                carrying=true;SwitchZone(GardenZone.Garden);carrying=false;
                Integration("Garden transition drops the runtime route",cleared,$"goal {moriWander.CurrentGoal?.ToString() ?? "none"}");
            }
            await StartWalk(new(18,0,14),new(28,0,18));
            {
                await Walk(2);var goalBefore=moriWander.CurrentGoal;
                var runtimeBefore=MainActivity.Coordinator.Lifecycle!.Current;
                var old=pet;
                var roster=new Dictionary<string,PetState>{{"main",old}};
                var editorDirectory=Path.Combine(directory,"navigation-editor-rebind");
                var bridge=new TamagochiEditorBridge(editorDirectory);
                bridge.Poll(roster,true);
                var snapshot=System.Text.Json.Nodes.JsonNode.Parse(
                    File.ReadAllText(Path.Combine(editorDirectory,"tamagochi-editor-state.json")))!;
                var request=new System.Text.Json.Nodes.JsonObject{
                    ["session"]=snapshot["session"]!.DeepClone(),["id"]="navigation-name-edit",["target"]="main",
                    ["patch"]=new System.Text.Json.Nodes.JsonObject{["Name"]="Navigation rebind"}};
                File.WriteAllText(Path.Combine(editorDirectory,"tamagochi-editor-request.json"),request.ToJsonString());
                pet=bridge.Poll(roster,true) ?? throw new Exception("Editor did not apply navigation fixture edit");
                navigationWanderOnly=false;
                RebindGardenExecutors("main",pet);
                navigationWanderOnly=true;
                Integration("Editor edit retains runtime clock and activity",pet.Name=="Navigation rebind" &&
                    pet.GardenSeconds==old.GardenSeconds && ReferenceEquals(old.GardenActivity,pet.GardenActivity) &&
                    runtimeBefore is {Type:"Wander"} && ReferenceEquals(runtimeBefore,pet.GardenActivity?.Lifecycle?.Current),
                    $"clock {old.GardenSeconds:F1} -> {pet.GardenSeconds:F1}");
                float moved=await Walk(4);
                Integration("Editor rebind keeps the executor walking with the new PetState",moved>.8f && moriWander.CurrentGoal==goalBefore,$"moved {moved:F1} m");
            }
            navigationWanderOnly=false;

            // ---- Long four-Tamagochi autonomy through the normal _PhysicsProcess. ----
            int autoStalls=0,autoInvalidWater=0,autoUnsupported=0,autoLeisureOk=0;
            await Fixture();
            {
                var residents=Residents();
                Vector3[] at={new(4,0,8),new(-3,0,9),new(12,0,6),new(8,0,14)};
                friend.Position=at[0];for(int i=0;i<residents.Length && i<3;i++)residents[i].Position=at[i+1];
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                var tracks=new List<NavTrack>{TrackMori()};tracks.AddRange(residents.Select(TrackResident));
                foreach(var tr in tracks){tr.LeisureStartOk=tr.Leisure().Completions;tr.LeisureStartFail=tr.Leisure().Failures;}
                var watch=System.Diagnostics.Stopwatch.StartNew();
                int frames=(int)(autonomySeconds/dt);
                for(int f=0;f<frames;f++)
                {
                    pet.GardenSeconds+=dt;StepMoriPhysiology(dt);_PhysicsProcess(dt);
                    foreach(var tr in tracks)ObserveNavigation(tr,f*dt,dt,true);
                    if(f%200==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    if(f%2400==0)GD.Print($"NAV_AUTONOMY_PROGRESS: {f*dt:F0}s stalls {tracks.Sum(t=>t.Episodes)}");
                }
                var totals=new
                {
                    seconds=autonomySeconds, wallSeconds=Math.Round(watch.Elapsed.TotalSeconds,1),
                    slowProgressEpisodes=tracks.Sum(t=>t.SlowEpisodes), slowProgressSeconds=Math.Round(tracks.Sum(t=>t.Slow),1), longestSlowProgress=Math.Round(tracks.Max(t=>t.SlowLongest),1),
                    navigationGoals=tracks.Sum(t=>t.Goals), reached=tracks.Sum(t=>t.Reached), trueStalls=tracks.Sum(t=>t.Episodes),
                    stalledSeconds=Math.Round(tracks.Sum(t=>t.Stalled),1), longestStall=Math.Round(tracks.Max(t=>t.Longest),1),
                    invalidWaterEntries=tracks.Sum(t=>t.InvalidWater), waterEntries=tracks.Sum(t=>t.WaterEntries), unsupportedFrames=tracks.Sum(t=>t.UnsupportedFrames),
                    travelled=Math.Round(tracks.Sum(t=>t.Travelled),1),
                    leisureSucceeded=tracks.Sum(t=>t.Leisure().Completions-t.LeisureStartOk), leisureFailed=tracks.Sum(t=>t.Leisure().Failures-t.LeisureStartFail),
                    stallsResumedSameGoal=tracks.Sum(t=>t.StallsResumed), stallsReplanned=tracks.Sum(t=>t.StallsReplanned), stallsExecutorStopped=tracks.Sum(t=>t.StallsStopped),
                    goalsReachedAfterStall=tracks.Sum(t=>t.GoalsReachedAfterStall), goalsAbandonedAfterStall=tracks.Sum(t=>t.GoalsAbandonedAfterStall),
                    repeatedStallGoals=tracks.Sum(t=>t.RepeatedStallGoals), seed,
                };
                autoStalls=totals.trueStalls;autoInvalidWater=totals.invalidWaterEntries;autoUnsupported=totals.unsupportedFrames;autoLeisureOk=totals.leisureSucceeded;
                var report=new{name="four-tamagochi-autonomy",totals,actors=tracks.Select(t=>t.Report()).ToArray()};
                scenarios.Add(report);GD.Print("NAV_AUTONOMY: "+JsonSerializer.Serialize(report));
            }
            foreach(var n in temporary)if(IsInstanceValid(n))n.Free();
            // ---- Acceptance criteria for stage 3.1 (reported always; enforced with MORI_NAV_ASSERT=1). ----
            var assertions=new List<object>();
            void Criterion(string name,bool ok){assertions.Add(new{name,ok});if(!ok)probeFailures.Add(name);GD.Print($"NAV_CRITERION: {(ok ? "PASS" : "FAIL")} {name}");}
            foreach(var n in new[]{"open-ground","tree","feeding-area","bed","wide-gap","short-wall-detour","standing-tamagochi-ahead"})
                Criterion($"{n}: reachable goal is reached",results[n].Outcome=="Reached");
            foreach(var n in new[]{"narrow-gap","enclosed-goal"})
                Criterion($"{n}: unreachable goal is replaced quickly, no long pressing",results[n].Outcome!="Timed out" && results[n].LongestSlow<8);
            foreach(var n in new[]{"two-tamagochi-head-on","three-tamagochi-crossing","standing-tamagochi-ahead"})
                Criterion($"{n}: no long mutual blocking (stall < 4 s)",longestStalls[n]<4);
            Criterion("pond-boundary: dry Wander never enters the pond",results["pond-boundary"].InvalidWater==0);
            Criterion("leisure-route-0: full four-point route completes and records experience",results["leisure-route-0"].Outcome=="Reached" && results["leisure-route-0"].Learned);
            Criterion("leisure-detour: a passable obstacle is bypassed, the route completes",results["leisure-detour"].Outcome=="Reached");
            Criterion("leisure-blocked: impassable route cancels safely without experience",results["leisure-blocked"].Outcome=="Cancelled safely" && !results["leisure-blocked"].Learned);
            Criterion("autonomy: no true stalls, no invalid water, no unsupported frames, leisure still completes",autoStalls==0 && autoInvalidWater==0 && autoUnsupported==0 && autoLeisureOk>0);
            var all=new{label,seed,probes,integration,assertions,probeFailures,scenarios};
            File.WriteAllText(Path.Combine(directory,$"navigation-{label}.json"),JsonSerializer.Serialize(all,new JsonSerializerOptions{WriteIndented=true}));
            if(OS.GetEnvironment("MORI_NAV_ASSERT")=="1" && probeFailures.Count>0)throw new Exception("Navigation criteria failed: "+string.Join("; ",probeFailures));
            GD.Print($"NAV_SCENE_OK: {label}, failures {probeFailures.Count}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("NAV_SCENE_FAILED: "+e);GetTree().Quit(1);}
    }
}
