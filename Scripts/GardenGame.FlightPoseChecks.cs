using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --flight-pose-check: the shared guided-flight pose on real flights from the pillars, the
// balcony and the waterfall ledge (Mori and a resident), against a jump, a fall by a Tamagochi
// without the flight ability, a landing followed by walking, and the race flight decision.
// During steady flight the legs must hold still relative to the body and the wings must beat
// symmetrically about their rest transforms; after landing everything returns to rest.
public partial class GardenGame
{
    private bool flightPoseStarted;
    private int flightPoseFrames;
    private void RunFlightPoseChecks(){if(flightPoseStarted || ++flightPoseFrames<3)return;flightPoseStarted=true;CheckFlightPose();}

    private async void CheckFlightPose()
    {
        try
        {
            SetPhysicsProcess(false);
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            string input=OS.GetEnvironment("MORI_FLIGHT_INPUT");
            if(!File.Exists(input))throw new Exception("An isolated copied save is required in MORI_FLIGHT_INPUT.");
            const float dt=1f/60;double clock=40000;
            var failures=new List<string>();var reports=new List<object>();
            void Check(bool ok,string text){GD.Print($"FLIGHT_POSE: {(ok ? "PASS" : "FAIL")} {text}");if(!ok)failures.Add(text);}
            string V(Vector3 v)=>$"{v.X:0.000},{v.Y:0.000},{v.Z:0.000}";

            async Task Fixture()
            {
                casualSocial.Cancel();introductions.Cancel();ballGame.Cancel();musicGroup.Cancel();companionWalk.Cancel();sharedRest.Cancel();
                moriLeisure.Cancel(friendArt);moriRest.Cancel();moriInterests.Cancel(friend,friendArt);CanInGarden?.Cancel(friend);
                pet=SaveStore.Load(input,out _);clock+=600;pet.GardenSeconds=clock;
                foreach(var st in new[]{pet}.Concat(pet.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!)))
                {st.Energy=100;st.Fullness=100;st.Fun=100;st.SocialNeed=0;st.Joy=70;st.CourtshipReadiness=0;}
                navigationWanderOnly=true;mainActivity=null;carrying=false;callTime=0;sleeping=false;swimmingTrip=leavingWater=false;moriInFlight=false;
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                player.Position=new(40,0,30);friend.Visible=true;tamagochiMotion.Reset();
                var residents=world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi is {CanAct:true}).OrderBy(e=>e.Data.Id,StringComparer.Ordinal).ToArray();
                for(int i=0;i<residents.Length;i++){residents[i].Position=new(-40+i*3,0,38);residents[i].Motion.Reset();}
                GD.Seed(4504);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            GardenEgg Resident()=>world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi is {CanAct:true}).OrderBy(e=>e.Data.Id,StringComparer.Ordinal).First();

            // A limb's transform in the body's own frame (the soft body that carries the body meshes),
            // so neither travel nor the body's soft squash counts as leg movement.
            Transform3D Local(ImportedTamagochi art,string name)=>art.FindChild(name,true,false) is Node3D n ? n.Transform : Transform3D.Identity;
            float Diff(Transform3D a,Transform3D b)=>a.Origin.DistanceTo(b.Origin)+(a.Basis.X-b.Basis.X).Length()+(a.Basis.Y-b.Basis.Y).Length()+(a.Basis.Z-b.Basis.Z).Length();

            async Task<Dictionary<string,object>> Fly(string name,CharacterBody3D body,TamagochiMotion motion,ImportedTamagochi art,PetState st,int fly,Vector3 perch,Vector3 heading,
                string launch,bool expectFlight,bool walkAfter=false,bool shots=false)
            {
                SetAbility(st,"Fly",fly);
                art.SetPhysicsProcess(false);
                body.Position=perch;body.Rotation=new(0,Mathf.Atan2(heading.X,heading.Z),0);motion.Reset();
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                if(launch=="glide")motion.GlideFromPerch(body,heading,st);
                else if(!motion.LaunchWaterJump(body,heading,st,false))throw new Exception(name+": jump did not launch");
                var phases=new List<string>();float steadyFrames=0,maxWeight=0,maxBeat=0,asym=0,footDrift=0,footTrailError=0,headPitch=0,bodyPitch=0;
                Transform3D? footL0=null,footR0=null;float gait=0;bool shot=false,sameStepStable=true;int t=0;
                for(;t<60*20;t++)
                {
                    // As every owner does: a hard landing plays its recovery before ordinary poses resume.
                    if(motion.Recovering)motion.Recover(art,dt);
                    else
                    {
                        motion.Step(body,Vector3.Zero,st,false,false,dt,true,out _);
                        gait+=dt*8;ImportedTamagochi.MovePose(art,gait,false,false,false,false,motion.Airborne,motion.GuidedFlight);
                        float weight=art.FlightWeight,beat=art.WingBeatAngle;
                        ImportedTamagochi.MovePose(art,gait,false,false,false,false,motion.Airborne,motion.GuidedFlight);
                        sameStepStable &= art.FlightWeight==weight && art.WingBeatAngle==beat;
                    }
                    // Drive presentation once for each simulated physics step. Rendering the review
                    // camera must not advance the animation of a paused simulation.
                    art._PhysicsProcess(dt);
                    bool synced=t%4==0;if(synced)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    string phase=motion.AirPhase.ToString();if(phases.Count==0 || phases[^1]!=phase)phases.Add(phase);
                    maxWeight=Mathf.Max(maxWeight,art.FlightWeight);
                    if(synced && motion.AirPhase==TamagochiAirPhase.GuidedFlight && art.FlightWeight>=1)
                    {
                        steadyFrames+=4;
                        var l=Local(art,"FootL");var r=Local(art,"FootR");
                        footL0??=l;footR0??=r;footDrift=Mathf.Max(footDrift,Mathf.Max(Diff(l,footL0.Value),Diff(r,footR0.Value)));
                        if(art.FindChild("FootL",true,false) is Node3D fl)footTrailError=Mathf.Max(footTrailError,Mathf.Abs(fl.Rotation.X-ImportedTamagochi.FlightLegTrail));
                        if(art.FindChild("WingL",true,false) is Node3D wl && art.FindChild("WingR",true,false) is Node3D wr &&
                            art.WingRestTransform("WingL") is Transform3D restL && art.WingRestTransform("WingR") is Transform3D restR)
                        {
                            // Angle about each root's forward axis relative to rest: mirrored, equal size.
                            float aL=(restL.Basis.Inverse()*wl.Transform.Basis).GetEuler().Z,aR=(restR.Basis.Inverse()*wr.Transform.Basis).GetEuler().Z;
                            asym=Mathf.Max(asym,Mathf.Abs(aL+aR));maxBeat=Mathf.Max(maxBeat,Mathf.Abs(aR));
                        }
                        bodyPitch=art.RotationDegrees.X;
                        if(art.FindChild("HeadPivot",true,false) is Node3D head)headPitch=head.RotationDegrees.X;
                        if(shots && !shot && steadyFrames>=40)
                        {
                            shot=true;
                            foreach(var (view,offset) in new[]{("side",body.Basis.X*1.5f),("front",body.Basis.Z*1.5f),("back",-body.Basis.Z*1.5f)})
                            {
                                camera.LookAtFromPosition(body.GlobalPosition+offset+Vector3.Up*.25f,body.GlobalPosition+Vector3.Up*.22f,Vector3.Up);
                                for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,$"flight-{name}-{view}.png"));
                            }
                        }
                    }
                    if(!motion.Airborne && motion.AirPhase==TamagochiAirPhase.None && t>20)break;
                }
                // After landing: wings exactly back at rest, flight weight gone.
                Check(sameStepStable,name+": duplicate pose requests preserve the flight clock and wing phase");
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                float wingRestError=0;
                foreach(string wing in new[]{"WingL","WingR"})
                    if(art.FindChild(wing,true,false) is Node3D w && art.WingRestTransform(wing) is Transform3D rest)wingRestError=Mathf.Max(wingRestError,Diff(w.Transform,rest));
                float walkFootTravel=0;
                if(walkAfter)
                {
                    var start=Local(art,"FootL");var forward=body.Basis.Z;forward.Y=0;forward=forward.Normalized();
                    for(int i=0;i<120;i++)
                    {
                        bool moving=motion.Step(body,forward*2,st,false,false,dt,true,out _);
                        gait+=dt*Mathf.Clamp(motion.GroundSpeed*9,4,19);ImportedTamagochi.MovePose(art,gait,moving,false,false,false,motion.Airborne,motion.GuidedFlight);
                        if(i%4==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        walkFootTravel=Mathf.Max(walkFootTravel,Diff(Local(art,"FootL"),start));
                    }
                }
                var report=new Dictionary<string,object>{["name"]=name,["fly"]=fly,["flyAbility"]=st.FlyAbility,["predicate"]=TamagochiTraversalProfile.CanConsiderCrossingFlight(st),
                    ["phases"]=phases,["frames"]=t,["steadyFrames"]=steadyFrames,["maxFlightWeight"]=Math.Round(maxWeight,3),["footDrift"]=Math.Round(footDrift,6),
                    ["footTrailError"]=Math.Round(footTrailError,5),["wingBeatMax"]=Math.Round(maxBeat,4),["wingAsymmetry"]=Math.Round(asym,6),
                    ["bodyPitch"]=Math.Round(bodyPitch,1),["headPitch"]=Math.Round(headPitch,1),["wingRestErrorAfterLanding"]=Math.Round(wingRestError,7),
                    ["flightWeightAfter"]=Math.Round(art.FlightWeight,3),["walkFootTravel"]=Math.Round(walkFootTravel,4),["end"]=V(body.Position)};
                reports.Add(report);GD.Print("FLIGHT_POSE_RUN: "+JsonSerializer.Serialize(report));
                if(expectFlight)
                {
                    Check(phases.Contains("Takeoff") && phases.Contains("GuidedFlight") && phases.Contains("Landing"),$"{name}: takeoff, guided flight and landing are distinct phases ({string.Join(">",phases)})");
                    Check(steadyFrames>=30,$"{name}: a steady guided flight is posed ({steadyFrames} frames)");
                    Check(footDrift<1e-4f,$"{name}: both legs hold still relative to the body in steady flight (drift {footDrift:0.000000})");
                    Check(footTrailError<1e-3f,$"{name}: the legs trail back at the flight angle");
                    Check(asym<1e-4f && maxBeat>ImportedTamagochi.WingBeatRadians*.8f && maxBeat<=ImportedTamagochi.WingBeatRadians+1e-4f,$"{name}: the wings beat symmetrically in small strokes (max {maxBeat:0.000}, asymmetry {asym:0.000000})");
                    Check(bodyPitch>ImportedTamagochi.FlightBodyPitchDegrees-1 && bodyPitch<ImportedTamagochi.FlightBodyPitchDegrees+1,$"{name}: the body leans slightly forward ({bodyPitch:0.0}°)");
                    Check(headPitch<-ImportedTamagochi.FlightBodyPitchDegrees+1,$"{name}: the head counters the lean and lifts the face ({headPitch:0.0}°)");
                }
                else
                {
                    Check(maxWeight==0 && !phases.Contains("GuidedFlight") && !phases.Contains("Takeoff"),$"{name}: no flight pose without guided flight ({string.Join(">",phases)})");
                    Check(phases.Contains("Jump") || phases.Contains("Fall"),$"{name}: posed as a jump or a fall");
                }
                Check(wingRestError<1e-5f && art.FlightWeight==0,$"{name}: after landing the wings are exactly at rest (error {wingRestError:0.0000000})");
                if(walkAfter)Check(walkFootTravel>.01f,$"{name}: walking after the landing animates the legs again ({walkFootTravel:0.000})");
                return report;
            }

            var art=(ImportedTamagochi)friendArt;
            Check(art.FindChild("WingL",true,false) is Node3D && art.FindChild("WingR",true,false) is Node3D && art.FindChild("Wings",true,false)==null &&
                art.FindChild("WingsL",true,false) is MeshInstance3D {MaterialOverride:null} && art.FindChild("WingsR",true,false) is MeshInstance3D {MaterialOverride:null},
                "the supplied wing mesh is split into two real wing joints with the original material");
            var pillar=GardenLandscape.SouthPillars[0];var outward=(pillar-new Vector3(6,pillar.Y,27)).Normalized();
            await Fixture();await Fly("mori-pillar",friend,tamagochiMotion,art,pet,450,pillar+Vector3.Up*.03f,outward,"glide",true,walkAfter:true,shots:true);
            await Fixture();await Fly("mori-balcony",friend,tamagochiMotion,art,pet,120,GardenArt.BalconyRail+Vector3.Up*.03f,Vector3.Back,"glide",true);
            // A rock step of the mountain route (3.2 m), gliding out over the open lawn to the east.
            var ledge=GardenArt.Ledges[3];var ledgeTop=ledge.Center+Vector3.Up*(ledge.Size.Y*.5f+.03f);
            await Fixture();await Fly("mori-rock-ledge",friend,tamagochiMotion,art,pet,450,ledgeTop,new Vector3(1,0,1).Normalized(),"glide",true);
            await Fixture();await Fly("mori-pillar-no-flight-ability",friend,tamagochiMotion,art,pet,0,pillar+Vector3.Up*.03f,outward,"glide",false);
            await Fixture();await Fly("mori-jump",friend,tamagochiMotion,art,pet,450,new Vector3(14,0,9),Vector3.Right,"jump",false);
            await Fixture();var resident=Resident();
            await Fly("resident-pillar",resident,resident.Motion,(ImportedTamagochi)resident.Art,resident.Tamagochi!,450,GardenLandscape.SouthPillars[9]+Vector3.Up*.03f,
                (GardenLandscape.SouthPillars[9]-new Vector3(6,GardenLandscape.SouthPillars[9].Y,27)).Normalized(),"glide",true,walkAfter:true);

            // Race flight segments use the same layer; the decision follows the same predicate.
            var capable=new PetState();capable.EnsureStatisticsTree();SetAbility(capable,"Fly",450);
            var weak=new PetState();weak.EnsureStatisticsTree();SetAbility(weak,"Fly",0);
            Check(ImportedTamagochi.RaceGuidedFlight(capable,RaceObstaclePhase.Run) && !ImportedTamagochi.RaceGuidedFlight(capable,RaceObstaclePhase.FailedFlight) &&
                !ImportedTamagochi.RaceGuidedFlight(weak,RaceObstaclePhase.Run),"race flight segments pose guided flight only for a capable racer that is not failing");

            // Every age with the low, middle and high Fly levels, from the pillar and from the east rim
            // of the same rock step (a launch from its middle lets a weaker glider settle back on it).
            // The developmental collider is the one in use (ball while young, capsule once grown),
            // so a wider body must still leave its own perch and only land with support beneath it.
            foreach(var (age,form,adultSeconds) in new[]{("young","seed",0f),("adult","tide",0f),("second","tide",PetState.SecondEvolutionSeconds*1.2f)})
            foreach(int level in new[]{60,250,450})
            foreach(var (site,perch,heading) in new[]{("pillar",pillar+Vector3.Up*.03f,outward),("rock-edge",new Vector3(ledge.Center.X+ledge.Size.X*.5f-.3f,ledgeTop.Y,ledge.Center.Z),Vector3.Right)})
            {
                await Fixture();pet.Form=form;pet.AdultSeconds=adultSeconds;pet.EvolutionFoodSeconds=0;ImportedTamagochi.ApplyDevelopment(art,pet);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                var shape=TamagochiBody.Collider(friend)?.Shape;
                Check(form=="seed" ? shape is SphereShape3D : shape is CapsuleShape3D,$"{age}-{site}-fly{level}: the developmental collider is in use ({shape?.GetType().Name})");
                await Fly($"{age}-{site}-fly{level}",friend,tamagochiMotion,art,pet,level,perch,heading,"glide",level>=100);
            }
            await Fixture();ImportedTamagochi.ApplyDevelopment(art,pet);

            File.WriteAllText(Path.Combine(directory,"flight-pose-check.json"),JsonSerializer.Serialize(new{failures,reports},new JsonSerializerOptions{WriteIndented=true}));
            if(failures.Count>0)throw new Exception($"{failures.Count} flight pose check(s) failed: "+string.Join("; ",failures.Take(6)));
            GD.Print($"FLIGHT_POSE_OK: {reports.Count} flights");
            GetTree().Quit(0);
        }
        catch(Exception error)
        {
            GD.PushError("FLIGHT_POSE_FAILED: "+error);
            GetTree().Quit(1);
        }
    }
}
