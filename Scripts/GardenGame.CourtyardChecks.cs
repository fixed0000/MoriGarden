using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --courtyard-check: where the Ruined Courtyard stands and how far Tamagochi walk to reach it.
// The complex is found from the scene (the parent of its paving), so the same check measures
// any build. Real walks from central starts give route length and time; a top-down image and
// a list of solid bodies around the plaza show the surroundings and any leftover colliders.
public partial class GardenGame
{
    private bool courtyardStarted;
    private int courtyardFrames;
    private void RunCourtyardChecks(){if(courtyardStarted || ++courtyardFrames<3)return;courtyardStarted=true;CheckCourtyard();}

    // The plaza in the complex's own coordinates: the paving surface (centre, half size).
    internal static readonly Vector3 CourtyardPlazaLocal=new(68,0,-1);
    internal static readonly Vector2 CourtyardPlazaHalf=new(14,10.5f);
    internal static readonly Vector3[] CourtyardStarts={new(14,0,9),new(0,0,6),new(6,0,14),new(20,0,2),new(-6,0,12)};

    private async void CheckCourtyard()
    {
        try
        {
            SetPhysicsProcess(false);
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            string input=OS.GetEnvironment("MORI_COURTYARD_INPUT");
            if(!File.Exists(input))throw new Exception("An isolated copied save is required in MORI_COURTYARD_INPUT.");
            bool assert=OS.GetEnvironment("MORI_COURTYARD_ASSERT")!="0";
            const float dt=1f/60;double clock=40000;
            var failures=new List<string>();
            void Check(bool ok,string text){GD.Print($"COURTYARD: {(ok ? "PASS" : "FAIL")} {text}");if(!ok)failures.Add(text);}
            string V(Vector3 v)=>$"{v.X:0.00},{v.Y:0.00},{v.Z:0.00}";

            Node3D complex=null!;Vector3 plaza=default;
            // The world is rebuilt by each fixture's zone switch: locate the complex again every time.
            void Locate()
            {
                var paving=world.FindChild("CourtyardPaving",true,false) as Node3D ?? throw new Exception("Courtyard paving not found");
                complex=(Node3D)paving.GetParent();plaza=complex.GlobalTransform*CourtyardPlazaLocal;plaza.Y=0;
            }
            bool OnPlaza(Vector3 at,float margin=0)=>Mathf.Abs(at.X-plaza.X)<CourtyardPlazaHalf.X+margin && Mathf.Abs(at.Z-plaza.Z)<CourtyardPlazaHalf.Y+margin;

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
                var residents=world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi is {CanAct:true}).OrderBy(e=>e.Data.Id,StringComparer.Ordinal).ToArray();
                for(int i=0;i<residents.Length;i++)residents[i].Position=new(-40+i*3,0,38);
                GD.Seed(4501);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                Locate();
            }
            await Fixture();

            // Every solid body near the plaza, inside or outside the complex: a collider left behind
            // by a move shows up as a body near the old site that is not a child of the complex.
            var bodies=new List<object>();
            foreach(var body in world.FindChildren("*","StaticBody3D",true,false).OfType<StaticBody3D>())
            {
                var at=body.GlobalPosition;
                bool inComplex=complex.IsAncestorOf(body);
                if(inComplex || OnPlaza(at,6) || OnPlaza(at-new Vector3(19,0,0),6))bodies.Add(new{name=body.Name.ToString(),parent=body.GetParent()?.Name.ToString(),
                    shape=string.Join("|",body.GetChildren().OfType<CollisionShape3D>().Select(s=>s.Shape?.GetType().Name+" "+s.Shape?.GetDebugMesh()?.GetAabb().Size)),at=V(at),inComplex,onPlaza=OnPlaza(at)});
            }
            // The garden floor slab (centred below the lawn) is not a stray body.
            var solids=world.FindChildren("*","StaticBody3D",true,false).OfType<StaticBody3D>().Where(b=>b.GlobalPosition.Y>-.1f).ToArray();
            int strayOnPlaza=solids.Count(b=>!complex.IsAncestorOf(b) && OnPlaza(b.GlobalPosition,-.5f));
            Check(strayOnPlaza==0,$"no solid body from outside the complex stands on the plaza ({strayOnPlaza})");
            // The U.4.4 site (plaza centre 56,-1): once the complex has moved, nothing solid is left there.
            var oldPlaza=new Vector3(56,0,-1);
            int leftAtOldSite=plaza.DistanceTo(oldPlaza)<1 ? 0 : solids.Count(b=>!complex.IsAncestorOf(b) && Mathf.Abs(b.GlobalPosition.X-oldPlaza.X)<CourtyardPlazaHalf.X && Mathf.Abs(b.GlobalPosition.Z-oldPlaza.Z)<CourtyardPlazaHalf.Y);
            var oldSite=solids.Where(b=>plaza.DistanceTo(oldPlaza)>=1 && !complex.IsAncestorOf(b) && Mathf.Abs(b.GlobalPosition.X-oldPlaza.X)<CourtyardPlazaHalf.X && Mathf.Abs(b.GlobalPosition.Z-oldPlaza.Z)<CourtyardPlazaHalf.Y)
                .Select(b=>$"{b.GetParent()?.Name}/{b.Name} {V(b.GlobalPosition)} {string.Join("|",b.GetChildren().OfType<CollisionShape3D>().Select(s=>s.Shape?.GetType().Name))}").ToArray();
            GD.Print("COURTYARD_OLD_SITE: "+string.Join("; ",oldSite));
            Check(leftAtOldSite==0,$"no collider is left at the former courtyard site ({leftAtOldSite}: {string.Join("; ",oldSite.Take(4))})");

            // Top-down views: the whole eastern garden and the complex itself.
            async Task Shot(string name,Vector3 over,float height)
            {
                camera.Far=900;camera.LookAtFromPosition(over+Vector3.Up*height,over,Vector3.Forward);
                for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));
            }
            await Shot("courtyard-overview",new Vector3(28,0,4),95);
            await Shot("courtyard-closeup",plaza,40);
            await Shot("courtyard-former-site",new Vector3(56,0,-1),40);

            // Walks from central starts to the plaza: Mori's own Wander with ordinary speed.
            var walks=new List<object>();
            foreach(var start in OS.GetEnvironment("MORI_COURTYARD_WALKS")=="0" ? Array.Empty<Vector3>() : CourtyardStarts)
            {
                await Fixture();
                var goal=new Vector3(Mathf.Clamp(start.X,plaza.X-CourtyardPlazaHalf.X+1.5f,plaza.X+CourtyardPlazaHalf.X-1.5f),0,
                    Mathf.Clamp(start.Z,plaza.Z-CourtyardPlazaHalf.Y+3.2f,plaza.Z+CourtyardPlazaHalf.Y-3.2f));
                friend.Position=start;friend.Rotation=new(0,Mathf.Atan2(goal.X-start.X,goal.Z-start.Z),0);
                MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);
                MainActivity.Coordinator.Adopt(TamagochiActivity.Wander,"courtyard check",ActivityInterruptibility.LongOptional);
                MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);
                wanderTarget=goal;wanderTime=200;activity=0;navigationWanderOnly=true;
                var track=TrackMori();float t=0,travelled=0;var last=friend.Position;string outcome="Timed out";
                for(int f=0;t<180;f++,t+=dt)
                {
                    pet.GardenSeconds+=dt;MoveFriend(dt);ResolveTamagochiContacts();ObserveNavigation(track,t,dt,true);
                    var now=friend.Position;travelled+=new Vector2(now.X-last.X,now.Z-last.Z).Length();last=now;
                    if(OnPlaza(now)){outcome="Reached";break;}
                    if(wanderTarget.DistanceTo(goal)>.05f){wanderTarget=goal;wanderTime=200;}
                    if(f%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                navigationWanderOnly=false;
                float straight=new Vector2(goal.X-start.X,goal.Z-start.Z).Length();
                walks.Add(new{start=V(start),goal=V(goal),outcome,seconds=Math.Round(t,1),travelled=Math.Round(travelled,1),straight=Math.Round(straight,1),
                    trueStalls=track.Episodes,longestStall=Math.Round(track.Longest,1),track=track.Report()});
                GD.Print($"COURTYARD_WALK: {V(start)} -> {outcome} {travelled:0.0} m in {t:0.0} s");
                Check(outcome=="Reached" && track.Longest<2.5f,$"from {V(start)} Mori reaches the plaza without a lasting stall ({outcome})");
            }

            // Leisure route-0 ends beside the complex: every anchor keeps footing and is not inside a body.
            var routeChecks=new List<object>();
            foreach(var point in TamagochiLeisure.Routes[0])
            {
                var probe=TamagochiGroundNavigation.CheckPoint(friend,point,NavigationContext.Garden,0);
                routeChecks.Add(new{point=V(point),ok=probe.Ok,reason=probe.Reason.ToString(),toPlaza=Math.Round(Mathf.Max(0,Mathf.Max(Mathf.Abs(point.X-plaza.X)-CourtyardPlazaHalf.X,Mathf.Abs(point.Z-plaza.Z)-CourtyardPlazaHalf.Y)),1)});
                Check(probe.Ok,$"leisure route-0 anchor {V(point)} has footing");
            }
            var end=TamagochiLeisure.Routes[0][^1];
            Check(Mathf.Abs(end.X-plaza.X)<CourtyardPlazaHalf.X+6 && Mathf.Abs(end.Z-plaza.Z)<CourtyardPlazaHalf.Y+6,"leisure route-0 still ends beside the courtyard");

            File.WriteAllText(Path.Combine(directory,"courtyard-check.json"),JsonSerializer.Serialize(new{
                complex=V(complex.GlobalPosition),plaza=V(plaza),strayOnPlaza,leftAtOldSite,failures,walks,routeChecks,bodies},new JsonSerializerOptions{WriteIndented=true}));
            if(assert && failures.Count>0)throw new Exception($"{failures.Count} courtyard check(s) failed: "+string.Join("; ",failures.Take(6)));
            GD.Print($"COURTYARD_OK: plaza {V(plaza)}, {walks.Count} walks, failures={failures.Count}");
            GetTree().Quit(0);
        }
        catch(Exception error)
        {
            GD.PushError("COURTYARD_FAILED: "+error);
            GetTree().Quit(1);
        }
    }
}
