using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --mountain-check: real cliff/balcony climbs by Mori and a resident on a copied profile,
// recording ledge arrivals with their height, the summit jump, landing and return to the
// ordinary activities, plus an under-powered Chao and a blocked route.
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
    private static int Ability(PetState state,string stat)=>stat switch{"Power"=>state.PowerAbility,"Fly"=>state.FlyAbility,_=>0};

    private async void CheckMountain()
    {
        try
        {
            SetPhysicsProcess(false);ChaoMotion.TraceClimb=true;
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
                pet=SaveStore.Load(input,out _);pet.GardenSeconds+=9000;
                foreach(var st in new[]{pet}.Concat(pet.GardenEggs.Where(e=>e.Chao!=null).Select(e=>e.Chao!)))
                {st.Energy=100;st.Fullness=100;st.Fun=60;st.SocialNeed=0;st.Joy=70;st.CourtshipReadiness=0;}
                navigationWanderOnly=false;mainActivity=null;carrying=false;callTime=0;sleeping=false;swimmingTrip=leavingWater=false;moriInFlight=false;
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                player.Position=new(40,0,30);friend.Visible=true;chaoMotion.Reset();chaoMotion.StopCliffRoute();
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            GardenEgg[] Residents()=>world.GetChildren().OfType<GardenEgg>().Where(e=>e.Chao is {CanAct:true}).OrderBy(e=>e.Data.Id,StringComparer.Ordinal).ToArray();
            float LedgeTop(int i)=>GardenArt.Ledges[i].Center.Y+GardenArt.Ledges[i].Size.Y*.5f;

            // Inside a rock: the body's own shape, slightly shrunk and lifted, overlaps static geometry.
            bool InsideRock(CharacterBody3D body)
            {
                var shape=body.GetChildren().OfType<CollisionShape3D>().First();
                if(shape.Shape is not CapsuleShape3D capsule)return false;
                var probe=new CapsuleShape3D{Radius=capsule.Radius*.6f,Height=capsule.Height*.6f};
                var query=new PhysicsShapeQueryParameters3D{Shape=probe,CollisionMask=1,Transform=new Transform3D(Basis.Identity,body.GlobalPosition+shape.Position+Vector3.Up*.03f),Exclude=new(){body.GetRid()}};
                return body.GetWorld3D().DirectSpaceState.IntersectShape(query,1).Count>0;
            }

            // Follows one climb by the real executor until the route ends and the Chao lands.
            async Task<object> Climb(string name,CharacterBody3D body,ChaoMotion motion,Func<PetState> state,Action step,bool balcony,float seconds,Func<string> activity)
            {
                var legs=new List<object>();int lastLeg=motion.CliffLeg,teleports=0,insideFrames=0,ledgeTooLow=0;float maxY=0,startedAt=-1,endedAt=-1,landedAt=-1,longestStill=0,still=0;
                var trace=new List<string>();var jumps=new List<string>();bool airPrev=false;float jumpPeak=0,jumpStart=0;var previous=body.GlobalPosition;bool started=false,ended=false,wasAirborne=false,glided=false,jumped=false;string afterActivity="";
                for(int f=0;f<seconds/dt;f++)
                {
                    float t=f*dt;pet.GardenSeconds+=dt;step();
                    var at=body.GlobalPosition;
                    if(at.DistanceTo(previous)>.45f)teleports++;
                    if(InsideRock(body))insideFrames++;
                    still=at.DistanceTo(previous)<.0005f && motion.OnCliffRoute && !motion.Airborne ? still+dt : 0;longestStill=Math.Max(longestStill,still);
                    previous=at;maxY=Math.Max(maxY,at.Y);
                    if(motion.Airborne && !airPrev){jumpStart=t;jumpPeak=at.Y;}
                    if(motion.Airborne)jumpPeak=Math.Max(jumpPeak,at.Y);
                    if(!motion.Airborne && airPrev && jumps.Count<40)jumps.Add($"{jumpStart:0.0}-{t:0.0} peak {jumpPeak:0.00} land {at.X:0.00},{at.Y:0.00},{at.Z:0.00} leg {motion.CliffLeg}");
                    airPrev=motion.Airborne;
                    if(f%60==0 && trace.Count<160)trace.Add($"{t:0} leg {motion.CliffLeg} at {at.X:0.00},{at.Y:0.00},{at.Z:0.00} air {motion.Airborne} req {motion.LastRequest.X:0.00},{motion.LastRequest.Z:0.00} rot {body.Rotation.Y:0.00} | {motion.ClimbDebug}");
                    if(motion.OnCliffRoute && !started){started=true;startedAt=t;}
                    if(motion.CliffLeg!=lastLeg && motion.CliffLeg>lastLeg && lastLeg>=1)
                    {
                        // Leaving a ledge leg: the Chao must actually be up on that ledge.
                        int ledge=lastLeg-1;bool ledgeLeg=balcony ? ledge<GardenArt.Ledges.Length : ledge<4;
                        if(ledgeLeg){bool high=at.Y>=LedgeTop(ledge)-.2f;if(!high)ledgeTooLow++;legs.Add(new{leg=lastLeg,t=Math.Round(t,1),y=Math.Round(at.Y,2),top=Math.Round(LedgeTop(ledge),2),high});}
                        else legs.Add(new{leg=lastLeg,t=Math.Round(t,1),y=Math.Round(at.Y,2)});
                    }
                    lastLeg=motion.CliffLeg;
                    if(motion.Airborne && at.Y>1.5f){jumped=true;if(motion.Flying)glided=true;}
                    if(started && !motion.OnCliffRoute && !ended){ended=true;endedAt=t;}
                    if(ended && !motion.Airborne && at.Y<.6f && landedAt<0){landedAt=t;}
                    wasAirborne=motion.Airborne;
                    if(landedAt>=0 && t-landedAt>4){afterActivity=activity();break;}
                    if(f%600==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                var report=new{name,balcony,started,startedAt=Math.Round(startedAt,1),ended,endedAt=Math.Round(endedAt,1),legs,maxY=Math.Round(maxY,2),jumped,glided,
                    landedAt=Math.Round(landedAt,1),finalY=Math.Round(body.GlobalPosition.Y,2),teleports,insideFrames,ledgeTooLow,longestStill=Math.Round(longestStill,1),afterActivity,
                    power=state().PowerAbility,fly=state().FlyAbility,jumps,trace};
                GD.Print("MOUNTAIN_CLIMB: "+JsonSerializer.Serialize(report));reports.Add(report);return report;
            }

            bool Only(string n)=>OS.GetEnvironment("MORI_MOUNTAIN_ONLY") is not {Length:>0} only || only.Split(',').Contains(n);
            async Task Mori(string name,bool balcony,bool flier,float seconds,Action? setup=null,int power=120)
            {
                await Fixture();foreach(var e in Residents())e.Position=new(60,0,40);
                RaiseAbility(pet,"Power",power);if(flier)RaiseAbility(pet,"Fly",130);
                setup?.Invoke();await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                friend.Position=new(4,0,-7.5f);friend.Rotation=Vector3.Zero;balconyDelay=0;chaoMotion.ChooseNextTrip(balcony);
                MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);
                MainActivity.Coordinator.Adopt(ChaoActivity.Leisure,"mountain check",ActivityInterruptibility.LongOptional);
                await Climb(name,friend,chaoMotion,()=>pet,()=>{if(!chaoMotion.OnCliffRoute && chaoMotion.CliffLeg<0 && balconyDelay<=0 && !MainActivity.Allows(ChaoActivity.Leisure))
                    MainActivity.Coordinator.Adopt(ChaoActivity.Leisure,"mountain check",ActivityInterruptibility.LongOptional);MoveFriend(dt);},balcony,seconds,
                    ()=>MainActivity.Coordinator.SelectedActivity?.ToString() ?? "None");
            }

            bool residentOnly=OS.GetEnvironment("MORI_MOUNTAIN_ONLY")=="resident";
            if(!residentOnly){
            await Mori("mori-ledges",false,false,90);
            await Mori("mori-balcony-glider",true,true,150);
            await Mori("mori-balcony-faller",true,false,150);}
            // Resident through GardenEgg.Advance.
            await Fixture();
            {
                var residents=Residents();var egg=residents[0];foreach(var other in residents.Skip(1))other.Position=new(60,0,40);
                friend.Position=new(30,0,25);var st=egg.Chao!;RaiseAbility(st,"Power",120);
                egg.Position=new(4,0,-7.5f);egg.AllowCliffNow();egg.Motion.ChooseNextTrip(true);
                egg.ActivityAdapter.Reset();egg.ActivityAdapter.Begin(0,st,ActivityContext,false,false,false,false);
                egg.ActivityAdapter.Coordinator.Adopt(ChaoActivity.Leisure,"mountain check",ActivityInterruptibility.LongOptional);
                await Climb("resident-balcony",egg,egg.Motion,()=>st,()=>egg.Advance(dt,FruitSlots(),null,null,null,null,null,Enumerable.Empty<ToyCar>()),true,150,
                    ()=>egg.ActivityAdapter.Coordinator.SelectedActivity?.ToString() ?? "None");
            }
            if(residentOnly){File.WriteAllText(Path.Combine(directory,"mountain-check.json"),JsonSerializer.Serialize(new{failures,reports},new JsonSerializerOptions{WriteIndented=true}));GetTree().Quit();return;}
            // Under-powered: must not start the route.
            await Fixture();
            {
                foreach(var e in Residents())e.Position=new(60,0,40);
                var s=pet.Stat("Power");s.Points=0;
                friend.Position=new(4,0,-7.5f);balconyDelay=0;
                MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);
                MainActivity.Coordinator.Adopt(ChaoActivity.Leisure,"mountain check",ActivityInterruptibility.LongOptional);
                bool startedWeak=false;for(int f=0;f<20/dt;f++){MoveFriend(dt);if(chaoMotion.OnCliffRoute)startedWeak=true;}
                Check(!startedWeak && pet.PowerAbility<100,$"a Chao below Power 100 never starts the climb (Power ability {pet.PowerAbility})");
            }
            // Blocked: a wall in front of the first ledge; the route must end safely, not hang.
            await Mori("mori-blocked",false,false,70,()=>{var wall=new StaticBody3D{Position=new(-2,1.5f,-7.9f),CollisionLayer=1};wall.SetMeta("unclimbable",true);
                wall.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=new(12,3,.3f)}});world.AddChild(wall);temporary.Add(wall);});

            JsonElement R(int i)=>JsonSerializer.SerializeToElement(reports[i]);
            foreach(int i in new[]{0,1,2,3})
            {
                var r=R(i);string n=r.GetProperty("name").GetString()!;
                Check(r.GetProperty("started").GetBoolean() && r.GetProperty("ended").GetBoolean(),$"{n}: the route starts by itself and ends");
                Check(r.GetProperty("ledgeTooLow").GetInt32()==0,$"{n}: every ledge counts as reached only when the Chao is up on it");
                Check(r.GetProperty("teleports").GetInt32()==0 && r.GetProperty("insideFrames").GetInt32()==0,$"{n}: no teleport and no frames inside rock");
                Check(r.GetProperty("landedAt").GetDouble()>=0 && r.GetProperty("finalY").GetDouble()<.6,$"{n}: lands back on the garden ground");
                Check(r.GetProperty("longestStill").GetDouble()<6,$"{n}: never frozen on the route for 6 s");
            }
            Check(R(1).GetProperty("glided").GetBoolean(),"mori-balcony-glider: a Chao with enough Fly glides from the summit");
            Check(!R(2).GetProperty("glided").GetBoolean() && R(2).GetProperty("jumped").GetBoolean(),"mori-balcony-faller: without Fly the Chao jumps and falls");
            Check(R(1).GetProperty("maxY").GetDouble()>7 && R(2).GetProperty("maxY").GetDouble()>7 && R(3).GetProperty("maxY").GetDouble()>7,"balcony routes of Mori and the resident reach the summit (above 7 m)");
            var b=R(4);Check(b.GetProperty("ended").GetBoolean() || !b.GetProperty("started").GetBoolean(),"blocked route ends safely instead of hanging");
            Check(b.GetProperty("longestStill").GetDouble()<10,"blocked route is not frozen against the wall");
            File.WriteAllText(Path.Combine(directory,"mountain-check.json"),JsonSerializer.Serialize(new{failures,reports},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"MOUNTAIN_SCENE_{(failures.Count==0 ? "OK" : "FAILED")}: {failures.Count} failures");GetTree().Quit(failures.Count==0 ? 0 : 1);
        }
        catch(Exception e){GD.PushError("MOUNTAIN_SCENE_FAILED: "+e);GetTree().Quit(1);}
    }
}
