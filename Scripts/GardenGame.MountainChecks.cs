using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --mountain-check: climbing raised places and flying from them, by Mori and a resident on a
// copied profile. Rock steps (lake and summit routes) and southern pillars, strong and weak
// climbers and fliers, climbing down, a route around another pillar, a blocked route, the
// autonomous choice statistics and five minutes of ordinary garden life.
public partial class GardenGame
{
    private bool mountainStarted;
    private int mountainFrames;
    private void RunMountainChecks(){if(mountainStarted || ++mountainFrames<3)return;mountainStarted=true;CheckMountain();}

    private static void RaiseAbility(PetState state,string stat,int minimum)
    {
        var s=state.Stat(stat);
        for(int points=s.Points;Ability(state,stat)<minimum && points<200000;points+=50)s.Points=points;
    }
    private static void SetAbility(PetState state,string stat,int ability){state.Stat(stat).Points=0;if(ability>0)RaiseAbility(state,stat,ability);}
    private static int Ability(PetState state,string stat)=>stat switch{"Power"=>state.PowerAbility,"Fly"=>state.FlyAbility,"Stamina"=>state.StaminaAbility,_=>0};

    private async void CheckMountain()
    {
        try
        {
            SetPhysicsProcess(false);TamagochiMotion.TraceClimb=true;
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            string input=OS.GetEnvironment("MORI_MOUNTAIN_INPUT");
            if(!File.Exists(input))throw new Exception("An isolated copied save is required in MORI_MOUNTAIN_INPUT.");
            var failures=new List<string>();var reports=new List<object>();var temporary=new List<Node>();
            void Check(bool ok,string text){GD.Print($"MOUNTAIN: {(ok ? "PASS" : "FAIL")} {text}");if(!ok)failures.Add(text);}
            const float dt=1f/60;

            async Task Fixture()
            {
                foreach(var n in temporary)if(IsInstanceValid(n))n.Free();temporary.Clear();
                casualSocial.Cancel();introductions.Cancel();ballGame.Cancel();musicGroup.Cancel();
                moriLeisure.Cancel(friendArt);moriRest.Cancel();moriInterests.Cancel(friend,friendArt);CanInGarden?.Cancel(friend);
                moriPillar.Cancel();
                pet=SaveStore.Load(input,out _);pet.GardenSeconds+=9000;
                foreach(var st in new[]{pet}.Concat(pet.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!)))
                {st.Energy=100;st.Fullness=100;st.Fun=60;st.SocialNeed=0;st.Joy=70;st.CourtshipReadiness=0;}
                navigationWanderOnly=false;mainActivity=null;carrying=false;callTime=0;sleeping=false;swimmingTrip=leavingWater=false;moriInFlight=false;
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                player.Position=new(40,0,30);friend.Visible=true;tamagochiMotion.Reset();tamagochiMotion.StopCliffRoute();
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            GardenEgg[] Residents()=>world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi is {CanAct:true}).OrderBy(e=>e.Data.Id,StringComparer.Ordinal).ToArray();
            float LedgeTop(int i)=>GardenArt.Ledges[i].Center.Y+GardenArt.Ledges[i].Size.Y*.5f;

            // Inside stone: the body's own shape, shrunk and lifted a little, overlaps static geometry.
            bool InsideRock(CharacterBody3D body)
            {
                var shape=body.GetChildren().OfType<CollisionShape3D>().First();
                Shape3D probe=shape.Shape switch{CapsuleShape3D c=>new CapsuleShape3D{Radius=c.Radius*.6f,Height=c.Height*.6f},SphereShape3D s=>new SphereShape3D{Radius=s.Radius*.6f},_=>new SphereShape3D{Radius=.08f}};
                var query=new PhysicsShapeQueryParameters3D{Shape=probe,CollisionMask=1,Transform=new Transform3D(Basis.Identity,body.GlobalPosition+shape.Position+Vector3.Up*.03f),Exclude=new(){body.GetRid()}};
                return body.GetWorld3D().DirectSpaceState.IntersectShape(query,1).Count>0;
            }
            // Gap between the body and the floor under it (the collider's lowest point vs the floor).
            float FloorGap(CharacterBody3D body)
            {
                // Under the body's own footprint: a body resting on an edge is supported, not hanging.
                var at=body.GlobalPosition;float r=TamagochiMotion.BodyRadius(body)*.7f,best=9;
                foreach(var o in new[]{Vector3.Zero,Vector3.Left*r,Vector3.Right*r,Vector3.Forward*r,Vector3.Back*r})
                {
                    var hit=body.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+o+Vector3.Up*.3f,at+o+Vector3.Down*3,1,new(){body.GetRid()}));
                    if(hit.Count>0)best=Math.Min(best,at.Y-TamagochiMotion.StandOffset(body)-((Vector3)hit["position"]).Y);
                }
                return best;
            }
            // Gap between the body and the face it climbs (paws and feet on the face: a few centimetres).
            float WallGap(CharacterBody3D body,TamagochiMotion motion)
            {
                var from=body.GlobalPosition+Vector3.Up*.2f;var hit=body.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from,from-motion.WallNormal*1.2f,1,new(){body.GetRid()}));
                return hit.Count==0 ? 9 : from.DistanceTo((Vector3)hit["position"])-TamagochiMotion.BodyRadius(body);
            }

            // Follows one perch trip by the real executors until the Tamagochi has landed (or climbed
            // down) and been back to ordinary life for 4 s.
            async Task<object> Climb(string name,CharacterBody3D body,TamagochiMotion motion,TamagochiPillarVisit perch,Func<PetState> state,Action step,bool? balcony,float seconds,Func<string> activity,Node3D art)
            {
                var legs=new List<object>();int lastLeg=motion.CliffLeg,teleports=0,insideFrames=0,ledgeTooLow=0,floatFrames=0,wallFrames=0;
                float maxY=0,startedAt=-1,endedAt=-1,landedAt=-1,longestStill=0,still=0,climbSeconds=0,wallGapMin=9,wallGapMax=-9,flightDistance=0,flightSeconds=0;
                var trace=new List<string>();var jumps=new List<string>();bool airPrev=false,flyPrev=false;float jumpPeak=0,jumpStart=0;Vector3 flightFrom=default;var previous=body.GlobalPosition;
                var captured=new HashSet<string>();
                bool started=false,ended=false,glided=false,jumped=false,afterInWater=false,rebound=false;string afterActivity="";var oddFrames=new List<string>();float lastGap=0;var stages=new List<string>();
                bool Busy()=>motion.OnCliffRoute || perch.Active || perch.RouteRequested;
                for(int f=0;f<seconds/dt;f++)
                {
                    float t=f*dt;pet.GardenSeconds+=dt;step();
                    var at=body.GlobalPosition;
                    if(name=="mori-pillar-strong" && !rebound && motion.WallClimbing)
                    {
                        var phaseBefore=(perch.Active,perch.StageName,motion.CliffLeg,at);
                        var coordinator=pet.GardenActivity;
                        var edited=SaveStore.Snapshot(pet);
                        edited.Name="Edited climber";
                        edited.KeepCurrentRuntimeFrom(pet);
                        pet=edited;
                        RebindGardenExecutors("main",edited);
                        Check(ReferenceEquals(edited.GardenActivity,coordinator) && motion.WallClimbing &&
                            phaseBefore==(perch.Active,perch.StageName,motion.CliffLeg,body.GlobalPosition),
                            "Mori's active perch visit retains the phase and route when its state is replaced");
                        rebound=true;
                    }
                    if(OS.GetEnvironment("MORI_MOUNTAIN_CAPTURE")=="1" && motion.WallClimbing)
                    {
                        string moment=motion.MountProgress>=0 ? "mount" : "climb";
                        if(captured.Add(moment))
                            foreach(var (view,label) in new[]{(new Vector3(1.2f,.45f,-.8f),"side"),(new Vector3(-1.1f,.4f,-.8f),"other-side"),(new Vector3(0,.45f,-1.4f),"front")})
                            {
                                var offset=view.Rotated(Vector3.Up,body.Rotation.Y);
                                camera.GlobalPosition=at+offset;camera.LookAt(at+Vector3.Up*.18f);
                                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+"-"+moment+"-"+label+".png"));
                            }
                    }
                    if(at.DistanceTo(previous)>.45f)teleports++;
                    string Odd(string what)=>$"{what} t {t:0.00} at {at.X:0.00},{at.Y:0.00},{at.Z:0.00} {(perch.Active ? perch.StageName : "")} air {motion.Airborne} fly {motion.Flying} wall {motion.WallClimbing} gap {FloorGap(body):0.000}";
                    if(InsideRock(body)){insideFrames++;if(oddFrames.Count<12)oddFrames.Add(Odd("inside"));}
                    still=at.DistanceTo(previous)<.0005f && motion.OnCliffRoute && !motion.Airborne && !motion.WallClimbing ? still+dt : 0;longestStill=Math.Max(longestStill,still);
                    previous=at;maxY=Math.Max(maxY,at.Y);
                    if(perch.Active && (stages.Count==0 || stages[^1]!=perch.StageName))stages.Add(perch.StageName);
                    if(motion.WallClimbing)
                    {
                        climbSeconds+=dt;
                        if(motion.MountProgress<0){float gap=WallGap(body,motion);wallGapMin=Math.Min(wallGapMin,gap);wallGapMax=Math.Max(wallGapMax,gap);wallFrames++;}
                    }
                    else if(!motion.Airborne && !motion.IsSwimmingAt(at))
                    {
                        // Hanging: held above the floor without coming down (a step down off a ledge descends).
                        float gap=FloorGap(body);
                        if(gap>.06f && gap>=lastGap-.001f){floatFrames++;if(oddFrames.Count<12)oddFrames.Add(Odd("float"));}
                        lastGap=gap;
                    }
                    if(motion.Airborne && !airPrev){jumpStart=t;jumpPeak=at.Y;}
                    if(motion.Airborne)jumpPeak=Math.Max(jumpPeak,at.Y);
                    if(!motion.Airborne && airPrev && jumps.Count<40)jumps.Add($"{jumpStart:0.0}-{t:0.0} peak {jumpPeak:0.00} land {at.X:0.00},{at.Y:0.00},{at.Z:0.00} leg {motion.CliffLeg}");
                    if(motion.Flying && !flyPrev && at.Y>1.2f){flightFrom=at;flightSeconds=0;}
                    if(motion.Airborne && motion.Flying)flightSeconds+=dt;
                    if(!motion.Airborne && airPrev && flightFrom!=default && flightDistance==0){var d=at-flightFrom;d.Y=0;flightDistance=d.Length();}
                    airPrev=motion.Airborne;flyPrev=motion.Flying;
                    if(f%60==0 && trace.Count<200)trace.Add($"{t:0} leg {motion.CliffLeg} {(perch.Active ? perch.StageName : "")} at {at.X:0.00},{at.Y:0.00},{at.Z:0.00} air {motion.Airborne} wall {motion.WallClimbing} rot {body.Rotation.Y:0.00} | {motion.ClimbDebug}");
                    if(Busy() && !started){started=true;startedAt=t;}
                    if(motion.CliffLeg!=lastLeg && motion.CliffLeg>lastLeg && lastLeg>=1 && balcony is bool b)
                    {
                        int ledge=lastLeg-1;bool ledgeLeg=b ? ledge<GardenArt.Ledges.Length : ledge<4;
                        if(ledgeLeg){bool high=at.Y>=LedgeTop(ledge)-.2f;if(!high)ledgeTooLow++;legs.Add(new{leg=lastLeg,t=Math.Round(t,1),y=Math.Round(at.Y,2),top=Math.Round(LedgeTop(ledge),2),high});}
                        else legs.Add(new{leg=lastLeg,t=Math.Round(t,1),y=Math.Round(at.Y,2)});
                    }
                    lastLeg=motion.CliffLeg;
                    if(motion.Airborne && at.Y>1.2f){jumped=true;if(motion.Flying)glided=true;}
                    if(started && !Busy() && !ended){ended=true;endedAt=t;}
                    if(ended && !motion.Airborne && !motion.WallClimbing && at.Y<.6f && landedAt<0){landedAt=t;}
                    if(landedAt>=0 && t-landedAt>4){afterActivity=activity();afterInWater=motion.IsSwimmingAt(at) || motion.LeavingPond;break;}
                    if(f%600==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                if(name=="mori-pillar-strong")Check(rebound,"perch rebind was exercised during physical climbing");
                var report=new{name,balcony,started,startedAt=Math.Round(startedAt,1),ended,endedAt=Math.Round(endedAt,1),legs,maxY=Math.Round(maxY,2),jumped,glided,
                    landedAt=Math.Round(landedAt,1),finalY=Math.Round(body.GlobalPosition.Y,2),teleports,insideFrames,ledgeTooLow,floatFrames,longestStill=Math.Round(longestStill,1),
                    climbSeconds=Math.Round(climbSeconds,1),wallFrames,wallGapMin=Math.Round(wallGapMin,3),wallGapMax=Math.Round(wallGapMax,3),
                    flightDistance=Math.Round(flightDistance,2),flightSeconds=Math.Round(flightSeconds,2),flew=perch.Flew,climbedDown=perch.ClimbedDown,perchEnd=perch.LastEnd,stages,afterActivity,afterInWater,oddFrames,
                    power=state().PowerAbility,fly=state().FlyAbility,jumps,trace};
                GD.Print("MOUNTAIN_CLIMB: "+JsonSerializer.Serialize(report));reports.Add(report);return report;
            }

            bool Only(string n)=>OS.GetEnvironment("MORI_MOUNTAIN_ONLY") is not {Length:>0} only || only.Split(',').Any(o=>n.StartsWith(o,StringComparison.Ordinal));
            void Leisure(){if(!MainActivity.Allows(TamagochiActivity.Leisure))MainActivity.Coordinator.Adopt(TamagochiActivity.Leisure,"mountain check",ActivityInterruptibility.LongOptional);}
            async Task Mori(string name,PerchPlan plan,Vector3 start,int power,int fly,float flyRoll,float seconds,Action? setup=null)
            {
                if(!Only(name))return;
                await Fixture();foreach(var e in Residents())e.Position=new(60,0,40);
                SetAbility(pet,"Power",power);SetAbility(pet,"Fly",fly);if(power==0)SetAbility(pet,"Stamina",0);
                setup?.Invoke();await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                friend.Position=start;friend.Rotation=Vector3.Zero;
                MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);Leisure();
                moriPillar.Begin(friend,pet,tamagochiMotion,plan,()=>flyRoll);
                await Climb(name,friend,tamagochiMotion,moriPillar,()=>pet,()=>{if(!tamagochiMotion.OnCliffRoute && !moriPillar.Active)Leisure();MoveFriend(dt);},
                    plan.Kind==PerchKind.Pillar ? null : plan.Kind==PerchKind.Balcony,seconds,()=>MainActivity.Coordinator.SelectedActivity?.ToString() ?? "None",friendArt);
            }
            async Task Resident(string name,PerchPlan plan,Vector3 start,int power,int fly,float flyRoll,float seconds)
            {
                if(!Only(name))return;
                await Fixture();
                var residents=Residents();var egg=residents[0];foreach(var other in residents.Skip(1))other.Position=new(60,0,40);
                friend.Position=new(30,0,25);var st=egg.Tamagochi!;SetAbility(st,"Power",power);SetAbility(st,"Fly",fly);
                egg.Position=start;egg.Motion.Reset();egg.Perch.Cancel();
                egg.ActivityAdapter.Reset();egg.ActivityAdapter.Begin(0,st,ActivityContext,false,false,false,false);
                egg.ActivityAdapter.Coordinator.Adopt(TamagochiActivity.Leisure,"mountain check",ActivityInterruptibility.LongOptional);
                egg.Perch.Begin(egg,st,egg.Motion,plan,()=>flyRoll);
                await Climb(name,egg,egg.Motion,egg.Perch,()=>st,()=>{egg.PrepareActivityFrame(dt);egg.Advance(dt,FruitSlots(),null,null,null,null,null,Enumerable.Empty<ToyCar>());},
                    plan.Kind==PerchKind.Pillar ? null : plan.Kind==PerchKind.Balcony,seconds,()=>egg.ActivityAdapter.Coordinator.SelectedActivity?.ToString() ?? "None",egg.Visual);
            }
            var rockStart=new Vector3(4,0,-7.5f);
            var rocks=new PerchPlan(PerchKind.Rocks,-1,"check");var summit=new PerchPlan(PerchKind.Balcony,-1,"check");
            PerchPlan Pillar(int i)=>new(PerchKind.Pillar,i,"check");
            await Mori("mori-rocks-strong",rocks,rockStart,330,0,0,90);
            await Mori("mori-rocks-weak",rocks,rockStart,0,0,0,140);
            await Mori("mori-balcony-glider",summit,rockStart,330,450,0,160);
            await Mori("mori-balcony-weak-flier",summit,rockStart,330,0,0,160);
            await Resident("resident-balcony",summit,rockStart,330,200,0,170);
            // The weakest Pets climb slower, but they too get to the rail.
            await Mori("mori-balcony-frail",summit,rockStart,0,0,0,200);
            await Resident("resident-balcony-frail",summit,rockStart,0,0,0,200);
            await Mori("mori-pillar-strong",Pillar(2),new(11,0,29),400,450,0,90);
            await Mori("mori-pillar-weak",Pillar(0),new(18,0,24),0,0,0,90);
            await Mori("mori-pillar-around",Pillar(5),new(19,0,27.3f),200,150,.99f,140);
            await Resident("resident-pillar",Pillar(1),new(10,0,22),150,200,0,90);
            // From the middle of the garden to far pillars beyond the south terrace slabs.
            await Mori("mori-pillar-far",Pillar(4),new(4,0,9),200,200,0,120);
            await Resident("resident-pillar-far",Pillar(9),new(-2,0,6),200,200,0,120);
            if(OS.GetEnvironment("MORI_MOUNTAIN_ONLY")=="all-pillars")
                for(int i=0;i<GardenLandscape.SouthPillars.Length;i++)
                {
                    if(!TamagochiPerchChoice.Suitable(i))continue;
                    var t=GardenLandscape.SouthPillars[i];
                    await Mori("all-pillars-"+i,Pillar(i),new(t.X,0,t.Z+2),400,200,.99f,130);
                }
            if(Only("pose"))
            {
                await Fixture();var model=(ImportedTamagochi)friendArt;
                var top=GardenLandscape.SouthPillars[0];friend.Position=new(top.X, .6f,top.Z+.84f);friend.Rotation=new(0,Mathf.Pi,0);
                var limbs=new[]{"PaddleL","PaddleR","FootL","FootR"}.Select(n=>(Node3D)model.FindChild(n,true,false)).ToArray();
                foreach(float phase in new[]{0f,Mathf.Pi/2,Mathf.Pi,Mathf.Pi*1.5f})
                {
                    ImportedTamagochi.RaceClimb(model,phase);
                    var original=limbs.Select(l=>l.Transform).ToArray();
                    ImportedTamagochi.WallClimbPose(model,phase,-1,false);
                    Check(limbs.Select((l,i)=>l.Transform.IsEqualApprox(original[i])).All(b=>b),"garden and race climbing use identical limb transforms at phase "+phase);
                }
                ImportedTamagochi.RaceClimb(model,Mathf.Pi/2);
                Check(Mathf.Abs(limbs[2].Rotation.X-limbs[3].Rotation.X)>.4f,"climbing feet alternate rather than moving symmetrically");
                foreach(var (view,label) in new[]{(new Vector3(1,.4f,-.7f),"side"),(new Vector3(-1,.4f,-.7f),"other-side")})
                {
                    camera.GlobalPosition=friend.Position+view.Rotated(Vector3.Up,friend.Rotation.Y);camera.LookAt(friend.Position+Vector3.Up*.16f);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,"shared-race-garden-pose-"+label+".png"));
                }
            }
            if(Only("cancellation"))
            {
                await Fixture();var top=GardenLandscape.SouthPillars[0];
                friend.Position=new(top.X,0,top.Z+1);player.Position=friend.Position+Vector3.Back*.55f;
                tamagochiMotion.BeginWallClimb(friend,Vector3.Back,top.Y,new(top.X,top.Y+TamagochiMotion.StandOffset(friend),top.Z),pet);
                moriPillar.Begin(friend,pet,tamagochiMotion,Pillar(0),()=>0);
                Interact();
                Check(carrying && !tamagochiMotion.WallClimbing && !moriPillar.Active && !moriPillar.RouteRequested,"Mori pickup cancels the climb and releases its claim");
                Check(!TamagochiPerchChoice.Claimed("pillar0",Residents()[0]),"pickup releases a perch for another Tamagochi");
                await Fixture();var egg=Residents()[0];
                egg.Perch.Begin(egg,egg.Tamagochi!,egg.Motion,rocks,()=>0);
                egg.Hold(new(20,1,14),false,dt);
                Check(!egg.Perch.RouteRequested && !egg.Motion.WallClimbing && !egg.Motion.OnCliffRoute && !TamagochiPerchChoice.Claimed("rocks",friend),"resident pickup cancels a pending rock route without leaking its claim");
                await Fixture();
                var wall=new StaticBody3D{Position=new(20,1,14),CollisionLayer=1};
                wall.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=new(.4f,2,2)}});world.AddChild(wall);temporary.Add(wall);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                friend.Position=new(19,0,14);var before=friend.Position;
                bool moved=TamagochiMotion.MoveClimbingBody(friend,new(21,0,14));
                Check(!moved && friend.Position.X<20 && friend.Position.DistanceTo(before)<1,"climbing sweep stops at an unexpected solid obstruction");
            }
            // Blocked: a wall in front of the first rock; the route must end safely, not hang.
            await Mori("mori-blocked",rocks,rockStart,330,0,0,70,()=>{var wall=new StaticBody3D{Position=new(-2,1.5f,-7.9f),CollisionLayer=1};wall.SetMeta("unclimbable",true);
                wall.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=new(12,3,.3f)}});world.AddChild(wall);temporary.Add(wall);});

            JsonElement? R(string n){foreach(var r in reports){var e=JsonSerializer.SerializeToElement(r);if(e.GetProperty("name").GetString()==n)return e;}return null;}
            foreach(var r0 in reports)
            {
                var r=JsonSerializer.SerializeToElement(r0);string n=r.GetProperty("name").GetString()!;
                if(n=="mori-blocked")continue;
                Check(r.GetProperty("started").GetBoolean() && r.GetProperty("ended").GetBoolean(),$"{n}: the trip starts and ends");
                Check(r.GetProperty("ledgeTooLow").GetInt32()==0,$"{n}: every rock step counts only when the Tamagochi is up on it");
                Check(r.GetProperty("teleports").GetInt32()==0 && r.GetProperty("insideFrames").GetInt32()==0,$"{n}: no jump between points and no frame inside stone");
                Check(r.GetProperty("floatFrames").GetInt32()<=6,$"{n}: never hangs in the air while standing or walking ({r.GetProperty("floatFrames").GetInt32()} frames)");
                Check(r.GetProperty("wallFrames").GetInt32()>20,$"{n}: climbs a face (not a jump)");
                Check(r.GetProperty("wallGapMin").GetDouble()>-.02 && r.GetProperty("wallGapMax").GetDouble()<.1,$"{n}: body against the face while climbing (gap {r.GetProperty("wallGapMin").GetDouble():0.000}..{r.GetProperty("wallGapMax").GetDouble():0.000} m)");
                Check(r.GetProperty("landedAt").GetDouble()>=0 && r.GetProperty("finalY").GetDouble()<.6,$"{n}: back on the garden ground");
                Check(r.GetProperty("longestStill").GetDouble()<6,$"{n}: never frozen on the route for 6 s");
                // Landing in the pond: swimming back to the shore first is the ordinary behaviour.
                Check(r.GetProperty("afterActivity").GetString() is {Length:>0} a && (a!="None" || r.GetProperty("afterInWater").GetBoolean()),$"{n}: back to ordinary activities after landing ({r.GetProperty("afterActivity").GetString()}{(r.GetProperty("afterInWater").GetBoolean() ? ", swimming to the shore" : "")})");
            }
            if(R("mori-rocks-strong") is {} rs && R("mori-rocks-weak") is {} rw)
            {
                Check(rw.GetProperty("climbSeconds").GetDouble()>rs.GetProperty("climbSeconds").GetDouble()*1.5,$"a weak climber climbs the same rock steps more slowly ({rw.GetProperty("climbSeconds").GetDouble()} s vs {rs.GetProperty("climbSeconds").GetDouble()} s)");
                Check(rs.GetProperty("glided").GetBoolean() && rw.GetProperty("glided").GetBoolean(),"from the rock steps both try to fly, even without Fly");
            }
            if(R("mori-balcony-glider") is {} g && R("mori-balcony-weak-flier") is {} w)
            {
                Check(g.GetProperty("maxY").GetDouble()>7 && w.GetProperty("maxY").GetDouble()>7,"summit routes reach the top (above 7 m)");
                Check(g.GetProperty("glided").GetBoolean() && w.GetProperty("glided").GetBoolean(),"from the summit both spread their wings");
                Check(g.GetProperty("flightDistance").GetDouble()>w.GetProperty("flightDistance").GetDouble()+3,$"Fly decides the flight: {g.GetProperty("flightDistance").GetDouble()} m vs {w.GetProperty("flightDistance").GetDouble()} m");
            }
            if(R("resident-balcony") is {} rb)Check(rb.GetProperty("maxY").GetDouble()>7,"a resident reaches the summit by the same route");
            if(R("mori-pillar-strong") is {} ps)Check(ps.GetProperty("maxY").GetDouble()>=GardenLandscape.SouthPillars[2].Y-.05 && ps.GetProperty("flew").GetBoolean() && ps.GetProperty("flightDistance").GetDouble()>8,$"a strong flier climbs a 3.5 m pillar and flies far ({ps.GetProperty("flightDistance").GetDouble()} m)");
            if(R("mori-pillar-weak") is {} pw)
            {
                Check(pw.GetProperty("maxY").GetDouble()>=GardenLandscape.SouthPillars[0].Y-.05 && pw.GetProperty("flew").GetBoolean(),"a weak Tamagochi climbs a low pillar and still tries to fly");
                Check(pw.GetProperty("flightDistance").GetDouble()<6,$"without Fly the flight is short ({pw.GetProperty("flightDistance").GetDouble()} m)");
                if(R("mori-pillar-strong") is {} ps2)Check(pw.GetProperty("climbSeconds").GetDouble()/GardenLandscape.SouthPillars[0].Y>ps2.GetProperty("climbSeconds").GetDouble()/GardenLandscape.SouthPillars[2].Y*1.5,"Power sets the climbing speed");
            }
            if(R("mori-pillar-around") is {} pa)Check(pa.GetProperty("maxY").GetDouble()>=GardenLandscape.SouthPillars[5].Y-.05 && pa.GetProperty("climbedDown").GetBoolean() && !pa.GetProperty("flew").GetBoolean(),"routed around another pillar, climbed, then chose to climb back down");
            foreach(var far in new[]{"mori-pillar-far","resident-pillar-far"})
                if(R(far) is {} pf)Check(pf.GetProperty("perchEnd").GetString()=="landed after flying" && pf.GetProperty("startedAt").GetDouble()>=0,$"{far}: walks from the middle of the garden to a far pillar, climbs and flies ({pf.GetProperty("perchEnd").GetString()})");
            if(R("resident-pillar") is {} rp)Check(rp.GetProperty("maxY").GetDouble()>=GardenLandscape.SouthPillars[1].Y-.05 && rp.GetProperty("flew").GetBoolean(),"a resident climbs a pillar and flies off");
            if(R("mori-blocked") is {} bl)
            {
                Check(bl.GetProperty("ended").GetBoolean() || !bl.GetProperty("started").GetBoolean(),"blocked route ends safely instead of hanging");
                Check(bl.GetProperty("longestStill").GetDouble()<10,"blocked route is not frozen against the wall");
            }

            // Choice statistics (no physics): abilities and character shape how often and where.
            if(Only("choice"))
            {
                await Fixture();
                PetState Profile(int power,int fly,int energetic){var s=SaveStore.Load(input,out _);s.Energy=100;s.Fullness=100;s.Joy=70;SetAbility(s,"Power",power);SetAbility(s,"Fly",fly);SetAbility(s,"Stamina",0);if(s.Personality!=null){s.Personality.Energetic=energetic;s.Personality.Curious=0;s.Personality.Carefree=0;s.Personality.Skillful=0;s.Personality.Solitude=0;}return s;}
                var weak=Profile(0,0,0);var athlete=Profile(450,450,60);var lazy=Profile(0,0,-80);
                var rng=new Random(7);float R01()=>(float)rng.NextDouble();
                var at=new Vector3(6,0,18);
                double MeanHeight(PetState s,out int tooHigh,out int rockPicks){double sum=0;int n=0;tooHigh=0;rockPicks=0;for(int i=0;i<3000;i++){var p=TamagochiPerchChoice.Pick(s,at,R01,friend);if(p is not {} plan)continue;if(plan.Kind!=PerchKind.Pillar){rockPicks++;continue;}float h=GardenLandscape.SouthPillars[plan.Pillar].Y;sum+=h;n++;if(h>TamagochiTraversalProfile.ClimbReach(s))tooHigh++;}return n==0 ? 0 : sum/n;}
                double weakH=MeanHeight(weak,out int weakTooHigh,out _),athleteH=MeanHeight(athlete,out _,out _);
                float cw=TamagochiPerchChoice.Chance(weak),ca=TamagochiPerchChoice.Chance(athlete),cl=TamagochiPerchChoice.Chance(lazy);
                Check(weakTooHigh==0,"a weak climber never picks a pillar above its reach");
                Check(athleteH>weakH+.4,$"strong fliers prefer high takeoffs ({athleteH:0.00} m vs {weakH:0.00} m)");
                Check(ca>cw && cw>cl && cl>0 && ca<=.55f,$"chance at a stroll decision follows abilities and character (athlete {ca:0.000}, weak {cw:0.000}, lazy {cl:0.000})");
                var tired=Profile(450,450,60);tired.Energy=30;Check(TamagochiPerchChoice.Chance(tired)==0,"a tired Tamagochi does not go climbing");
                var occupied=TamagochiPerchChoice.Claim("pillar0",friend,Reservations)!;int taken=0;var egg=Residents()[0];for(int i=0;i<2000;i++)if(TamagochiPerchChoice.Pick(weak,at,R01,egg) is {Kind:PerchKind.Pillar,Pillar:0})taken++;
                Check(taken==0,"a pillar another Tamagochi is heading for is not chosen");Reservations.Release(occupied);
                int fliesWeak=0,fliesAthlete=0;for(int i=0;i<2000;i++){if(TamagochiPerchChoice.WantsToFly(weak,R01))fliesWeak++;if(TamagochiPerchChoice.WantsToFly(athlete,R01))fliesAthlete++;}
                Check(fliesWeak>600 && fliesWeak<1700 && fliesAthlete>fliesWeak,$"not every climb ends in a flight; weak fliers try too ({fliesWeak}/2000 vs {fliesAthlete}/2000)");
                reports.Add(new{name="choice",weakChance=cw,athleteChance=ca,lazyChance=cl,weakMeanHeight=weakH,athleteMeanHeight=athleteH,fliesWeak,fliesAthlete});
            }

            // Ten minutes of ordinary garden life: perches are chosen regularly but do not take over.
            if(Only("autonomy"))
            {
                await Fixture();SetPhysicsProcess(false);
                var actors=new List<(string Id,CharacterBody3D Body,TamagochiMotion Motion,TamagochiPillarVisit Perch,PetState State)>{("main",friend,tamagochiMotion,moriPillar,pet)};
                foreach(var e in Residents())actors.Add((e.Data.Id,e,e.Motion,e.Perch,e.Tamagochi!));
                if(OS.GetEnvironment("MORI_MOUNTAIN_TRAINED")=="1")
                    for(int i=0;i<actors.Count;i++)
                    {
                        SetAbility(actors[i].State,"Power",i%3==0 ? 0 : i%3==1 ? 180 : 450);
                        SetAbility(actors[i].State,"Fly",i%3==0 ? 0 : i%3==1 ? 120 : 450);
                        actors[i].State.Personality!.Energetic=(i%3-1)*60;
                        actors[i].State.Personality!.Curious=(i%3-1)*50;
                    }
                // Spread over the lawn (a saved position can be inside a rock; that is not this check's subject).
                var spots=new[]{new Vector3(6,0,12),new Vector3(-2,0,8),new Vector3(12,0,14),new Vector3(2,0,18),new Vector3(-6,0,16),new Vector3(16,0,8)};
                for(int i=0;i<actors.Count;i++){actors[i].Body.Position=spots[i%spots.Length];actors[i].Motion.Reset();}
                wanderTime=0;GD.Seed(20261207);
                var busy=actors.ToDictionary(a=>a.Id,_=>0);var starts=actors.ToDictionary(a=>a.Id,_=>new List<string>());var was=actors.ToDictionary(a=>a.Id,_=>false);
                int flights=0,climbDowns=0,frames=0;var flyWas=actors.ToDictionary(a=>a.Id,_=>false);var activities=new Dictionary<string,int>();
                const float step=1f/30;
                const float autonomySeconds=600;
                for(int f=0;f<autonomySeconds/step;f++)
                {
                    pet.GardenSeconds+=step;StepMoriPhysiology(step);_PhysicsProcess(step);frames++;
                    string act=MainActivity.Coordinator.SelectedActivity?.ToString() ?? "None";activities[act]=activities.GetValueOrDefault(act)+1;
                    foreach(var a in actors)
                    {
                        bool on=a.Perch.Active || a.Perch.RouteRequested || a.Motion.OnCliffRoute;
                        if(on)busy[a.Id]++;
                        if(on && !was[a.Id])starts[a.Id].Add($"{f*step:0}s "+(a.Perch.Active ? "pillar"+a.Perch.Pillar : "rocks"));
                        if(!on && was[a.Id]){if(a.Perch.ClimbedDown)climbDowns++;starts[a.Id].Add($"{f*step:0}s end: "+(a.Perch.LastEnd.Length>0 ? a.Perch.LastEnd : a.Motion.RouteFailure.Length>0 ? "rock route: "+a.Motion.RouteFailure : "rock route ended"));}
                        bool flying=on && a.Motion.Flying && a.Body.Position.Y>1;if(flying && !flyWas[a.Id])flights++;flyWas[a.Id]=flying;
                        was[a.Id]=on;
                    }
                    if(f%1800==0)GD.Print($"MOUNTAIN_PROGRESS: {f*step:0}/{autonomySeconds} active seconds");
                    if(f%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                var begun=starts.Values.SelectMany(s=>s).Where(s=>!s.Contains(" end: ")).ToArray();
                int total=begun.Length;var targets=begun.Select(s=>s.Split(' ')[1]).Distinct().Count();
                int unreachable=starts.Values.SelectMany(s=>s).Count(s=>s.Contains("no way") || s.Contains("no progress") || s.Contains("obstructed"));
                double maxShare=busy.Values.Max()/(double)frames;
                int decisions=actors.Sum(a=>a.Perch.Decisions);
                double expected=actors.Sum(a=>a.Perch.Decisions*TamagochiPerchChoice.Chance(a.State));
                var ends=starts.Values.SelectMany(s=>s).Where(s=>s.Contains(" end: ")).ToArray();
                Check(decisions>=8 && total>=1,$"in 10 minutes perches are offered at free-time choices and chosen ({decisions} choices, {expected:0.0} trips expected, {total} trips, {targets} places, {flights} flights, {climbDowns} climbs down)");
                Check(unreachable==0 && !ends.Any(e=>e.Contains("expired")),$"every chosen perch is reached ({string.Join("; ",ends)})");
                Check(maxShare<.6,$"climbing does not take over a Tamagochi's day (largest share {maxShare:P0})");
                reports.Add(new{name="autonomy",seconds=autonomySeconds,tamagochi=actors.Count,total,targets,flights,climbDowns,mainActivities=activities,decisions=actors.Select(a=>new{a.Id,run=a.State.Run,free=a.Perch.FreeFrames,a.Perch.Decisions,a.Perch.Chosen,chance=TamagochiPerchChoice.Chance(a.State),rest=a.Perch.Resting,pos=a.Body.Position.ToString()}),share=busy.ToDictionary(b=>b.Key,b=>Math.Round(b.Value/(double)frames,3)),starts});
                GD.Print("MOUNTAIN_AUTONOMY: "+JsonSerializer.Serialize(reports[^1]));
            }
            File.WriteAllText(Path.Combine(directory,"mountain-check.json"),JsonSerializer.Serialize(new{failures,reports},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"MOUNTAIN_SCENE_{(failures.Count==0 ? "OK" : "FAILED")}: {failures.Count} failures");GetTree().Quit(failures.Count==0 ? 0 : 1);
        }
        catch(Exception e){GD.PushError("MOUNTAIN_SCENE_FAILED: "+e);GetTree().Quit(1);}
    }
}
