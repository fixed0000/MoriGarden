using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --south-terrace-check: walking across and along the South Terrace slabs on a copied profile.
// Every contact with the terrace records what the walker wanted, what blocked it and how the
// route reacted, so a stall can be attributed to geometry, support, routing or replanning.
public partial class GardenGame
{
    private bool terraceStarted;
    private int terraceFrames;
    private void RunSouthTerraceChecks(){if(terraceStarted || ++terraceFrames<3)return;terraceStarted=true;CheckSouthTerrace();}

    // The nine slabs of GardenLandscape: centre, visual height and yaw.
    internal static (Vector3 Center,float Height,float Yaw)[] TerraceSlabs()=>Enumerable.Range(0,9).Select(i=>
        (new Vector3(1+i*1.1f,0,18+i*.82f),.16f+(i%4)*.075f,Mathf.DegToRad(i*9))).ToArray();
    private static (int Index,float Distance) NearestSlab(Vector3 at)
    {
        var slabs=TerraceSlabs();int best=0;float distance=float.MaxValue;
        for(int i=0;i<slabs.Length;i++){float d=FlatDistance(at,slabs[i].Center);if(d<distance){distance=d;best=i;}}
        return (best,distance);
    }

    private async void CheckSouthTerrace()
    {
        try
        {
            SetPhysicsProcess(false);
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            string input=OS.GetEnvironment("MORI_TERRACE_INPUT");
            if(!File.Exists(input))throw new Exception("An isolated copied save is required in MORI_TERRACE_INPUT.");
            bool assert=OS.GetEnvironment("MORI_TERRACE_ASSERT")!="0";
            string only=OS.GetEnvironment("MORI_TERRACE_ONLY");
            int repeats=int.TryParse(OS.GetEnvironment("MORI_TERRACE_REPEATS"),out var r) ? Math.Max(1,r) : 1;
            const float dt=1f/60;double clock=40000;
            var failures=new List<string>();var reports=new List<object>();
            void Check(bool ok,string text){GD.Print($"TERRACE: {(ok ? "PASS" : "FAIL")} {text}");if(!ok)failures.Add(text);}

            async Task Fixture()
            {
                casualSocial.Cancel();introductions.Cancel();ballGame.Cancel();musicGroup.Cancel();companionWalk.Cancel();sharedRest.Cancel();
                moriLeisure.Cancel(friendArt);moriRest.Cancel();moriInterests.Cancel(friend,friendArt);CanInGarden?.Cancel(friend);
                pet=SaveStore.Load(input,out _);clock+=600;pet.GardenSeconds=clock;
                foreach(var st in new[]{pet}.Concat(pet.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!)))
                {st.Energy=100;st.Fullness=100;st.Fun=100;st.SocialNeed=0;st.Joy=70;st.CourtshipReadiness=0;}
                navigationWanderOnly=false;mainActivity=null;carrying=false;callTime=0;sleeping=false;swimmingTrip=leavingWater=false;moriInFlight=false;
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                player.Position=new(40,0,30);friend.Visible=true;tamagochiMotion.Reset();
                GD.Seed(77);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            GardenEgg[] Residents()=>world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi is {CanAct:true}).OrderBy(e=>e.Data.Id,StringComparer.Ordinal).ToArray();
            void Park(){var rs=Residents();for(int i=0;i<rs.Length;i++)rs[i].Position=new(60+i*3,0,40);}
            void HoldWander(GardenActivityAdapter adapter,PetState st)
            {
                adapter.Reset();adapter.Begin(0,st,ActivityContext,false,false,false,false);
                adapter.Coordinator.Adopt(TamagochiActivity.Wander,"terrace check",ActivityInterruptibility.LongOptional);
                adapter.Begin(0,st,ActivityContext,false,false,false,false);
            }

            // Everything the walker and the world say at one contact or stall.
            object Diagnose(CharacterBody3D body,TamagochiMotion motion,TamagochiWander wander,PetState st,Vector3 goal,string label,float t)
            {
                var forward=new Vector3(Mathf.Sin(body.Rotation.Y),0,Mathf.Cos(body.Rotation.Y));
                var request=motion.LastRequest;var heading=request.LengthSquared()>.0001f ? new Vector3(request.X,0,request.Z).Normalized() : forward;
                using var collision=new KinematicCollision3D();
                bool blocked=body.TestMove(body.GlobalTransform,heading*.30f,collision,.001f);
                string obstacle="";Vector3 normal=Vector3.Zero,contact=Vector3.Zero;bool stone=false;
                if(blocked)
                {
                    var collider=collision.GetCollider() as Node;normal=collision.GetNormal();contact=collision.GetPosition();
                    obstacle=collider==null ? "?" : collider.GetParent()?.Name+"/"+collider.Name;stone=collider?.HasMeta("stone")==true;
                }
                var space=body.GetWorld3D().DirectSpaceState;
                float FloorAt(Vector3 p){var hit=space.IntersectRay(PhysicsRayQueryParameters3D.Create(p+Vector3.Up*1.2f,p+Vector3.Down*.6f,1,new Godot.Collections.Array<Rid>{body.GetRid()}));return hit.Count==0 ? float.NaN : ((Vector3)hit["position"]).Y;}
                var ahead=body.Position+heading*.45f;
                var support=TamagochiGroundNavigation.CheckPoint(body,ahead,NavigationContext.Garden,body.Position.Y);
                var aim=wander.CurrentWaypoint ?? goal;
                var segment=TamagochiGroundNavigation.CheckSegment(body,body.Position,aim,NavigationContext.Garden);
                var slab=NearestSlab(contact==Vector3.Zero ? body.Position : contact);var slabs=TerraceSlabs();
                return new
                {
                    label,t=Math.Round(t,2),position=V(body.Position),goal=V(goal),waypoint=V(aim),direction=V(heading),
                    requestedSpeed=Math.Round(TamagochiWalkingPace.Evaluate(st.Run,st.RunAbility,false),2),actualSpeed=Math.Round(motion.GroundSpeed,3),blockedTime=Math.Round(motion.BlockedTime,2),
                    obstacle,stoneMeta=stone,normal=V(normal),contact=V(contact),contactHeight=Math.Round(contact.Y,3),
                    floorHere=Math.Round(FloorAt(body.Position),3),floorAhead=Math.Round(FloorAt(ahead),3),
                    supportAhead=support.Ok ? "ok" : support.Reason.ToString(),segmentToAim=segment.ToString(),
                    slab=slab.Index,slabHeight=Math.Round(slabs[slab.Index].Height,3),slabDistance=Math.Round(slab.Distance,2),
                    replans=wander.ReplanTotal,repeatsAvoided=wander.RepeatsAvoided,detours=wander.DetoursChosen,retries=wander.Replans,stallTime=Math.Round(wander.StallTime,2),
                    remaining=wander.RemainingWaypoints,lastFailure=wander.LastFailure,lastPick=wander.LastPick
                };
            }
            static string V(Vector3 v)=>$"{v.X:0.00},{v.Y:0.00},{v.Z:0.00}";

            // One walker crossing or skirting the terrace under its ordinary owner.
            async Task Walk(string name,string mode,Vector3 start,Vector3 goal,float seconds,int run,bool residentWalker=false,bool neighbour=false)
            {
                if(only.Length>0 && !name.Contains(only))return;
                await Fixture();Park();
                var residents=Residents();
                GardenEgg? egg=residentWalker ? residents[0] : null;
                CharacterBody3D body=egg!=null ? egg : friend;
                var st=egg?.Tamagochi ?? pet;st.Run=run;
                if(neighbour && residents.Length>1)
                {
                    var other=residents[1];var mid=(start+goal)*.5f;var across=(goal-start).Cross(Vector3.Up).Normalized();
                    other.Position=mid+across*.9f;other.Tamagochi!.Energy=100;
                }
                // Mori stands clear of a resident's route (the previous walk may have ended on its goal).
                if(egg!=null)friend.Position=new(52,0,40);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                body.Position=start;body.Rotation=new(0,Mathf.Atan2(goal.X-start.X,goal.Z-start.Z),0);
                var motion=egg?.Motion ?? tamagochiMotion;var wander=egg?.Wander ?? moriWander;motion.Reset();
                if(egg!=null){navigationWanderOnly=true;HoldWander(egg.ActivityAdapter,st);egg.SetWanderGoal(goal,seconds+10);}
                else if(mode=="Leisure")
                {
                    MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);
                    MainActivity.Coordinator.Adopt(TamagochiActivity.Leisure,"TamagochiLeisure",ActivityInterruptibility.LongOptional);
                    moriLeisure.BindContext(pet,LeisureDestinationCatalog.Area,"main");moriLeisure.BeginRoute(0);
                }
                else{HoldWander(MainActivity,pet);wanderTarget=goal;wanderTime=seconds+10;activity=0;navigationWanderOnly=true;}
                var track=egg!=null ? TrackResident(egg) : TrackMori();
                var contacts=new List<object>();var stalls=new List<object>();
                float t=0,contactTime=0;bool inContact=false;int slabContacts=0,episodes=0,slowAtTerrace=0;string outcome="Timed out";float minGoal=float.MaxValue;
                var sameSlabAttempts=new Dictionary<int,int>();var path=new List<string>();
                for(int f=0;t<seconds;f++,t+=dt)
                {
                    pet.GardenSeconds+=dt;
                    if(mode=="Leisure" && !MainActivity.Allows(TamagochiActivity.Leisure))MainActivity.Coordinator.Adopt(TamagochiActivity.Leisure,"TamagochiLeisure",ActivityInterruptibility.LongOptional);
                    if(egg!=null)
                    {
                        // The resident's own ordinary-walk steps (GardenEgg: Next, Steer, AvoidNeighbors,
                        // Step, Track) without its decision layer, which may otherwise pick Leisure mid-test.
                        var aimAt=egg.Wander.Next(egg,goal,.05f);var offset=aimAt-egg.Position;offset.Y=0;bool wants=!offset.IsZeroApprox();
                        offset=egg.Wander.Steer(egg,offset,dt);offset=TamagochiMotion.AvoidNeighbors(egg,offset);
                        egg.Motion.Step(egg,offset,st,false,false,dt,true,out _);
                        if(egg.Wander.Track(egg,aimAt,wants,dt,TamagochiWalkingPace.Evaluate(st.Run,st.RunAbility,false))==WanderStatus.Failed)egg.Wander.ClearRoute("terrace check retry");
                    }
                    else MoveFriend(dt);
                    ResolveTamagochiContacts();
                    int before=track.Episodes,slowBefore=track.SlowEpisodes;ObserveNavigation(track,t,dt,true);
                    // Pressing into the terrace while sliding a little (< 0.4 m in 5 s of walking intent).
                    if(track.SlowEpisodes>slowBefore && NearestSlab(body.Position).Distance<3.2f)
                    {
                        slowAtTerrace++;
                        if(contacts.Count<8)contacts.Add(Diagnose(body,motion,wander,st,egg?.WanderGoal ?? (mode=="Leisure" ? moriLeisure.CurrentWaypointForReport ?? goal : wanderTarget),"pressing",t));
                    }
                    if(track.Episodes>before)
                    {
                        episodes++;var d=Diagnose(body,motion,wander,st,egg?.WanderGoal ?? (mode=="Leisure" ? moriLeisure.CurrentWaypointForReport ?? goal : wanderTarget),"stall",t);
                        if(stalls.Count<6)stalls.Add(d);
                    }
                    // A contact: the walker asks to move yet barely advances for 0.4 s near the terrace.
                    bool near=NearestSlab(body.Position).Distance<2.6f;
                    if(motion.BlockedTime>.4f && near && !inContact)
                    {
                        inContact=true;slabContacts++;contactTime=t;
                        int slab=NearestSlab(body.Position).Index;sameSlabAttempts[slab]=sameSlabAttempts.GetValueOrDefault(slab)+1;
                        if(contacts.Count<8)contacts.Add(Diagnose(body,motion,wander,st,egg?.WanderGoal ?? (mode=="Leisure" ? moriLeisure.CurrentWaypointForReport ?? goal : wanderTarget),"contact",t));
                    }
                    if(motion.BlockedTime<.05f)inContact=false;
                    if(f%120==0)path.Add($"{t:0} {V(body.Position)} {track.Activity()} aim {V(egg!=null ? egg.Wander.CurrentGoal ?? goal : goal)}");
                    var target=mode=="Leisure" ? TamagochiLeisure.Routes[0][0] : goal;
                    minGoal=Math.Min(minGoal,FlatDistance(body.Position,target));
                    if(FlatDistance(body.Position,target)<.6f){outcome="Reached";break;}
                    if(f%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                navigationWanderOnly=false;moriLeisure.Cancel(friendArt);
                var report=new{name,mode,run,crawler=TamagochiWalkingPace.Crawls(run),outcome,seconds=Math.Round(t,1),minGoal=Math.Round(minGoal,2),end=V(body.Position),finalGoal=V(egg?.WanderGoal ?? wanderTarget),
                    trueStalls=episodes,longestStall=Math.Round(track.Longest,1),slabContacts,slowAtTerrace,sameSlabRepeats=sameSlabAttempts.Values.DefaultIfEmpty(0).Max(),
                    replans=wander.ReplanTotal,repeatsAvoided=wander.RepeatsAvoided,contacts,stalls,path,track=track.Report()};
                reports.Add(report);GD.Print("TERRACE_WALK: "+JsonSerializer.Serialize(report));
                Check(outcome=="Reached" && episodes==0 && track.Longest<2.5f && slowAtTerrace==0,$"{name}: reaches its goal without stalling or pressing into the terrace");
            }

            // Shared walk: the companion route crosses the band.
            async Task SharedWalk(string name,Vector3 start,Vector3 goal,float seconds)
            {
                if(only.Length>0 && !name.Contains(only))return;
                await Fixture();Park();var residents=Residents();
                var partner=residents[0];
                friend.Position=start;partner.Position=start+new Vector3(.9f,0,.3f);pet.Run=70;partner.Tamagochi!.Run=70;
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                var a=new TamagochiIntroductions.Candidate("main",friend,friendArt,pet);var b=new TamagochiIntroductions.Candidate(partner.Data.Id,partner,partner.Art,partner.Tamagochi!);
                // The same social preconditions as the companion-walk check: rested, sociable, introduced.
                foreach(var p in new[]{pet,partner.Tamagochi!}){p.Fullness=p.Energy=85;p.Fun=100;p.SocialNeed=90;p.CourtshipReadiness=0;p.BloomRemaining=0;}
                var link=pet.SocialLink(a.Id,b.Id,true)!;link.Met=link.Introduced=true;link.SetScoreFrom(a.Id,0);link.SetScoreFrom(b.Id,0);
                foreach(var c in new[]{a,b}){AdapterFor(c.Actor).Begin(0,c.Pet,ActivityContext,false,false,false,false);AdapterFor(c.Actor).Coordinator.Suspend("");ImportedTamagochi.ClearActionPause(c.Art);}
                int completedBefore=companionWalk.Completed;bool started=companionWalk.TryStart(pet,a,b,tamagochiMotion,partner.Motion,CasualReady(a,initiator:true),CasualReady(b),goal);
                string refusal=started ? "" : $"canStart={companionWalk.CanStart(pet,a,b,CasualReady(a,initiator:true),CasualReady(b))}";
                var track=TrackMori();var other=TrackResident(partner);float t=0;int episodes=0;string outcome=started ? "Timed out" : "Not started";
                var stalls=new List<object>();
                for(int f=0;started && t<seconds && companionWalk.Active;f++,t+=dt)
                {
                    pet.GardenSeconds+=dt;
                    companionWalk.Advance(dt,pet,c=>true);
                    MoveFriend(dt);partner.Advance(dt,FruitSlots(),null,null,null,null,null,Enumerable.Empty<ToyCar>());ResolveTamagochiContacts();
                    int before=track.Episodes+other.Episodes;ObserveNavigation(track,t,dt,true);ObserveNavigation(other,t,dt,true);
                    if(track.Episodes+other.Episodes>before){episodes++;if(stalls.Count<6)stalls.Add(Diagnose(friend,tamagochiMotion,moriWander,pet,goal,"stall",t));}
                    if(f%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                if(started && !companionWalk.Active)outcome=companionWalk.Completed>completedBefore ? "Completed" : "Ended: "+companionWalk.LastCancellationReason;
                companionWalk.Cancel();
                var report=new{name,mode="CompanionWalk",outcome,refusal,seconds=Math.Round(t,1),trueStalls=episodes,longestStall=Math.Round(Math.Max(track.Longest,other.Longest),1),
                    end=V(friend.Position),stalls,tracks=new[]{track.Report(),other.Report()}};
                reports.Add(report);GD.Print("TERRACE_WALK: "+JsonSerializer.Serialize(report));
                Check(outcome=="Completed" && episodes==0 && Math.Max(track.Longest,other.Longest)<2.5f,$"{name}: the shared walk crosses the terrace without a lasting stall ({outcome})");
            }

            // Band centre and directions (the slabs run along `along`; `across` is perpendicular).
            var center=new Vector3(5.4f,0,21.3f);var along=new Vector3(.8f,0,.6f);var across=new Vector3(-.6f,0,.8f);
            for(int rep=0;rep<repeats;rep++)
            {
                foreach(int run in new[]{30,55,80,100})
                {
                    await Walk($"r{rep} across SE->NW run {run}","Wander",center-across*3.4f,center+across*3.4f,40,run);
                    await Walk($"r{rep} across NW->SE run {run}","Wander",center+across*3.4f,center-across*3.4f,40,run);
                }
                await Walk($"r{rep} diagonal","Wander",center+across*3f-along*3.5f,center-across*3f+along*3.5f,45,80);
                await Walk($"r{rep} from garden centre","Wander",new Vector3(14,0,9),new Vector3(1.5f,0,26),60,80);
                await Walk($"r{rep} along the south edge","Wander",center-across*2.1f-along*6f,center-across*2.1f+along*6f,50,80);
                await Walk($"r{rep} along the north edge","Wander",center+across*2.1f+along*6f,center+across*2.1f-along*6f,50,80);
                await Walk($"r{rep} with a Tamagochi nearby","Wander",center-across*3.4f,center+across*3.4f,45,80,neighbour:true);
                await Walk($"r{rep} resident crawler across","Wander",center+across*3.4f,center-across*3.4f,60,30,residentWalker:true);
                await Walk($"r{rep} resident across","Wander",center-across*3.4f,center+across*3.4f,40,80,residentWalker:true);
                await Walk($"r{rep} leisure approach over the terrace","Leisure",center+across*3.6f+along*.5f,TamagochiLeisure.Routes[0][0],60,80);
                await SharedWalk($"r{rep} companion walk over the terrace",center+across*3.6f,center-across*4.5f+along*1.5f,60);
            }
            File.WriteAllText(Path.Combine(directory,"south-terrace-check.json"),JsonSerializer.Serialize(new{failures,reports},new JsonSerializerOptions{WriteIndented=true}));
            if(assert && failures.Count>0)throw new Exception($"{failures.Count} terrace scenario(s) failed: "+string.Join("; ",failures.Take(6)));
            GD.Print($"SOUTH_TERRACE_OK: {reports.Count} walks, failures={failures.Count}");
            GetTree().Quit(0);
        }
        catch(Exception error)
        {
            GD.PushError("SOUTH_TERRACE_FAILED: "+error);
            GetTree().Quit(1);
        }
    }
}
