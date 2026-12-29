using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --water-check: Tamagochi of different Swim levels in the garden pond on a copied profile.
public partial class GardenGame
{
    private bool waterStarted;
    private int waterFrames;
    private void RunWaterChecks(){if(waterStarted || ++waterFrames<3)return;waterStarted=true;CheckWater();}

    private async void CheckWater()
    {
        try
        {
            SetPhysicsProcess(false);
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            string input=OS.GetEnvironment("MORI_WATER_INPUT");
            if(!File.Exists(input))throw new Exception("An isolated copied save is required in MORI_WATER_INPUT.");
            var failures=new List<string>();var reports=new List<object>();
            void Check(bool ok,string text){GD.Print($"WATER: {(ok ? "PASS" : "FAIL")} {text}");if(!ok)failures.Add(text);}
            const float dt=1f/60;
            async Task Fixture(bool wanderOnly=true)
            {
                casualSocial.Cancel();introductions.Cancel();ballGame.Cancel();musicGroup.Cancel();
                moriLeisure.Cancel(friendArt);moriRest.Cancel();moriInterests.Cancel(friend,friendArt);CanInGarden?.Cancel(friend);
                pet=SaveStore.Load(input,out _);pet.GardenSeconds+=9000;
                foreach(var st in new[]{pet}.Concat(pet.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!)))
                {st.Energy=90;st.Fullness=90;st.Fun=60;st.SocialNeed=0;st.Joy=70;st.CourtshipReadiness=0;}
                navigationWanderOnly=wanderOnly;mainActivity=null;carrying=false;callTime=0;sleeping=false;swimmingTrip=leavingWater=false;moriInFlight=false;
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                player.Position=new(40,0,30);friend.Visible=true;tamagochiMotion.Reset();
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            GardenEgg[] Residents()=>world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi is {CanAct:true}).OrderBy(e=>e.Data.Id,StringComparer.Ordinal).ToArray();

            // Follow a Tamagochi that starts in the pond: when does it reach land, does it stall, sink or loop?
            async Task<(float exit,float stillMax,float minY,float meanSpeed,bool dryAfter)> Drop(string name,CharacterBody3D body,TamagochiMotion motion,Action step,Vector3 at,float seconds)
            {
                body.Position=at;await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                float exit=-1,still=0,stillMax=0,minY=float.MaxValue,speedSum=0;int speedFrames=0;var previous=body.Position;bool dryAfter=true;
                for(int f=0;f<seconds/dt;f++)
                {
                    float t=f*dt;pet.GardenSeconds+=dt;step();
                    var p=body.Position;bool wet=GardenArt.IsPondWater(p);minY=Math.Min(minY,p.Y);
                    float moved=new Vector2(p.X-previous.X,p.Z-previous.Z).Length();previous=p;
                    if(wet){speedSum+=moved/dt;speedFrames++;still=moved<.0008f && !motion.Airborne ? still+dt : 0;stillMax=Math.Max(stillMax,still);}
                    if(exit<0 && !wet && !motion.Airborne && t>.2f)exit=t;
                    if(exit>=0 && t>exit+1 && wet)dryAfter=false;
                    if(exit>=0 && t>exit+6)break;
                    if(f%600==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                var r=new{name,exit=Math.Round(exit,1),stillMax=Math.Round(stillMax,1),minY=Math.Round(minY,2),meanWaterSpeed=Math.Round(speedFrames>0 ? speedSum/speedFrames : 0,2),dryAfter};
                GD.Print("WATER_RUN: "+JsonSerializer.Serialize(r));reports.Add(r);
                return (exit,stillMax,minY,speedFrames>0 ? speedSum/speedFrames : 0,dryAfter);
            }
            Vector3 middle=GardenArt.Pond+new Vector3(4,0,4);

            await Fixture();foreach(var e in Residents())e.Position=new(60,0,40);
            pet.Swim=0;wanderTarget=new(12,0,8);wanderTime=60;
            var weak=await Drop("mori-swim-0",friend,tamagochiMotion,()=>MoveFriend(dt),middle,45);
            Check(weak.exit>0 && weak.exit<25,$"a non-swimmer reaches the shore by itself ({weak.exit:0.0} s)");
            Check(weak.stillMax<4 && weak.minY>-.6f,"the non-swimmer neither freezes in the water nor sinks through the ground");
            Check(weak.dryAfter,"after leaving, the non-swimmer stays on land");

            await Fixture();foreach(var e in Residents())e.Position=new(60,0,40);
            pet.Swim=600;wanderTarget=new(12,0,8);wanderTime=60;
            var strong=await Drop("mori-swim-600",friend,tamagochiMotion,()=>MoveFriend(dt),middle,45);
            Check(strong.exit>0 && strong.stillMax<4 && strong.minY>-.6f,$"an experienced swimmer leaves the pond cleanly ({strong.exit:0.0} s)");
            Check(strong.meanSpeed>weak.meanSpeed*1.4f,$"experienced swimmers are clearly faster in the water ({strong.meanSpeed:0.00} vs {weak.meanSpeed:0.00} m/s)");

            // Speed continuity around Swim 100.
            float SpeedAt(int swim)
            {
                var m=new TamagochiMotion();var body=new CharacterBody3D{CollisionLayer=0};body.AddChild(new CollisionShape3D{Shape=new SphereShape3D{Radius=.17f},Position=new(0,.18f,0)});
                world.AddChild(body);body.Position=middle;var s=new PetState{Energy=90};s.EnsureStatistics();s.Swim=swim;
                float sum=0;int n=0;var prev=body.Position;
                for(int f=0;f<120;f++){m.Step(body,Vector3.Right*2,s,false,true,dt,false,out _,directIsland:true);var p=body.Position;if(f>40){sum+=new Vector2(p.X-prev.X,p.Z-prev.Z).Length()/dt;n++;}prev=p;}
                body.Free();return sum/Math.Max(1,n);
            }
            float s95=SpeedAt(95),s105=SpeedAt(105),s400=SpeedAt(400);
            reports.Add(new{name="speed",s95,s105,s400});GD.Print($"WATER_SPEED: 95 {s95:0.00} 105 {s105:0.00} 400 {s400:0.00}");
            Check(s105/Math.Max(.01f,s95)<1.15f,$"no speed jump at Swim 100 ({s95:0.00} -> {s105:0.00} m/s)");
            Check(s400>s105,"speed keeps growing with Swim");

            await Fixture();
            {
                var residents=Residents();var egg=residents[0];foreach(var o in residents.Skip(1))o.Position=new(60,0,40);friend.Position=new(30,0,25);
                egg.Tamagochi!.Swim=0;egg.SetWanderGoal(new(12,0,8),60);
                var res=await Drop("resident-swim-0",egg,egg.Motion,()=>egg.Advance(dt,FruitSlots(),null,null,null,null,null,Enumerable.Empty<ToyCar>()),middle,45);
                Check(res.exit>0 && res.exit<25 && res.stillMax<4,$"a resident non-swimmer also reaches the shore ({res.exit:0.0} s)");
            }

            await Fixture();
            var resident=Residents()[0];
            var raceArt=ImportedTamagochi.Build(world,pet.Form);
            foreach(int points in new[]{0,50,99,100,101,200,250,400,600,666,667,668,3266})
            {
                bool expected=points>=100;
                pet.Swim=resident.Tamagochi!.Swim=points;
                friend.Position=middle;
                resident.Position=middle+Vector3.Right;
                tamagochiMotion.Reset();
                resident.Motion.Reset();
                wanderTarget=middle+Vector3.Right*2;
                wanderTime=60;
                resident.SetWanderGoal(wanderTarget,60);
                MoveFriend(dt);
                resident.Advance(dt,FruitSlots(),null,null,null,null,null,Enumerable.Empty<ToyCar>());
                Check(tamagochiMotion.IsSwimmingAt(friend) && (friendArt.Position.Y>0)==expected,
                    $"Mori water pose at Swim {points}");
                Check(resident.Motion.IsSwimmingAt(resident) && (resident.Visual.Position.Y>0)==expected,
                    $"resident water pose at Swim {points}");
                var racer=new RaceEntrant("swim-boundary","Blue",pet,42) { Action=RaceAction.Move };
                for(int i=0;i<20;i++)ImportedTamagochi.RacingPose(raceArt,racer,RaceSurface.Swim,i*dt,dt);
                Check((raceArt.Position.Y>0)==expected,$"race water pose at Swim {points}");
                var outing=new TamagochiSwimOuting();
                var dice=new Random(11);
                Check(outing.TryStart(pet,()=> (float)dice.NextDouble(),force:true)==expected,
                    $"leisure swim eligibility at Swim {points}");
            }
            raceArt.Free();

            // ---- Leisure swims (TamagochiSwimOuting) ----
            var rng=new Random(11);Func<float> rnd=()=>(float)rng.NextDouble();
            async Task<(float entered,float exit,float finished,float duration,float speed,float stillMax,bool resumed)> MoriSwim(string name,int swim,float energy,Action<float>? during=null,float seconds=90,bool rebind=false,bool managed=false)
            {
                await Fixture(wanderOnly:!managed);foreach(var e in Residents())e.Position=new(60,0,40);
                pet.Swim=swim;pet.Energy=energy;friend.Position=GardenArt.SwimExit+new Vector3(1.5f,0,1.5f);wanderTarget=friend.Position;wanderTime=200;
                TamagochiAction? swimAction=null;
                if(managed)
                {
                    MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);
                    bool firstRoll=true;
                    float VoluntaryRoll(){if(!firstRoll)return rnd();firstRoll=false;return 0;}
                    if(!moriSwim.TryStart(pet,VoluntaryRoll,binding:MainActivity.Individual))
                        throw new Exception("voluntary swim did not start");
                    swimAction=MainActivity.Coordinator.Lifecycle!.Current;
                }
                else if(!moriSwim.TryStart(pet,rnd,force:true))throw new Exception("swim did not start");
                swimmingTrip=true;leavingWater=false;
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                float entered=-1,exit=-1,finished=-1,still=0,stillMax=0,sum=0;int n=0;var prev=friend.Position;bool resumed=false;Vector3 at0=default;
                for(int f=0;f<seconds/dt;f++)
                {
                    float t=f*dt;pet.GardenSeconds+=dt;during?.Invoke(t);MoveFriend(dt);
                    var p=friend.Position;bool wet=GardenArt.IsPondWater(p);float moved=new Vector2(p.X-prev.X,p.Z-prev.Z).Length();prev=p;
                    if(rebind && wet && entered<0)
                    {
                        var before=(moriSwim.Elapsed,moriSwim.Duration,moriSwim.Waypoints,friend.Position);
                        var edited=SaveStore.Snapshot(pet);
                        edited.Name="Edited swimmer";
                        edited.KeepCurrentRuntimeFrom(pet);
                        pet=edited;
                        RebindGardenExecutors("main",edited);
                        Check(moriSwim.Active && swimmingTrip &&
                            (!managed || swimAction is {Type:"Swim outing"} && ReferenceEquals(swimAction,edited.GardenActivity?.Lifecycle?.Current)) &&
                            before==(moriSwim.Elapsed,moriSwim.Duration,moriSwim.Waypoints,friend.Position),
                            "Mori's live swim retains the active route and timer after state replacement");
                    }
                    if(wet){if(entered<0)entered=t;sum+=moved/dt;n++;still=moved<.0008f ? still+dt : 0;stillMax=Math.Max(stillMax,still);}
                    if(entered>=0 && exit<0 && !wet && !tamagochiMotion.Airborne)exit=t;
                    if(finished<0 && !swimmingTrip){finished=t;at0=p;wanderTime=0;}
                    if(finished>=0 && t>finished+6){resumed=p.DistanceTo(at0)>.5f && !GardenArt.IsPondWater(p);break;}
                    if(f%600==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                var r=new{name,swim,entered=Math.Round(entered,1),exit=Math.Round(exit,1),finished=Math.Round(finished,1),planned=Math.Round(moriSwim.Duration,1),waypoints=moriSwim.Waypoints,
                    speed=Math.Round(n>0 ? sum/n : 0,2),stillMax=Math.Round(stillMax,1),resumed,end=moriSwim.LastEnd};
                GD.Print("WATER_SWIM: "+JsonSerializer.Serialize(r));reports.Add(r);
                if(managed)Check(swimAction is {Outcome:TamagochiActionOutcome.Success} && exit>0,
                    "voluntary swim reports success only after reaching shore");
                return (entered,exit,finished,(float)moriSwim.Duration,n>0 ? sum/n : 0,stillMax,resumed);
            }
            var beginner=await MoriSwim("mori-outing-swim-130",130,90);
            Check(beginner.entered>=0 && beginner.exit>0 && beginner.finished>0,$"a beginner swims and returns to the shore by itself (in {beginner.entered:0.0} s, out {beginner.exit:0.0} s)");
            Check(beginner.stillMax<4 && beginner.resumed,"the beginner does not freeze in the water and walks on afterwards");
            var expert=await MoriSwim("mori-outing-swim-600",600,90,rebind:true);
            Check(expert.exit>0 && expert.finished>0 && expert.resumed,"an experienced swimmer returns to the shore and walks on");
            Check(expert.duration>beginner.duration && expert.exit-expert.entered>beginner.exit-beginner.entered,$"experienced swimmers stay longer ({expert.exit-expert.entered:0.0} vs {beginner.exit-beginner.entered:0.0} s)");
            Check(expert.speed>beginner.speed,$"experienced swimmers swim faster ({expert.speed:0.00} vs {beginner.speed:0.00} m/s)");
            await MoriSwim("mori-managed-voluntary-swim",600,90,rebind:true,managed:true);
            float tiredAt=-1;
            var tired=await MoriSwim("mori-outing-critical-fatigue",600,90,t=>{if(tiredAt<0 && GardenArt.IsPondWater(friend.Position) && t>14){tiredAt=t;pet.Energy=12;}});
            Check(tiredAt>0 && tired.exit>tiredAt && tired.exit-tiredAt<18,$"critical fatigue in the water sends the swimmer out ({tired.exit-tiredAt:0.0} s after)");
            // Pickup during a swim (the same flags the real pickup sets), then normal life again.
            await Fixture();foreach(var e in Residents())e.Position=new(60,0,40);
            {
                pet.Swim=300;friend.Position=GardenArt.SwimExit+new Vector3(1.5f,0,1.5f);wanderTime=200;moriSwim.TryStart(pet,rnd,force:true);swimmingTrip=true;leavingWater=false;
                for(int f=0;f<1500 && !GardenArt.IsPondWater(friend.Position);f++)MoveFriend(dt);
                for(int f=0;f<120;f++)MoveFriend(dt);
                bool wasWet=GardenArt.IsPondWater(friend.Position);
                swimmingTrip=false;carrying=true;for(int f=0;f<30;f++)MoveFriend(dt);carrying=false;
                friend.Position=new(4,0,8);wanderTarget=friend.Position;wanderTime=0;var start=friend.Position;
                for(int f=0;f<360;f++)MoveFriend(dt);
                Check(wasWet && !moriSwim.Active && moriSwim.LastEnd=="interrupted" && friend.Position.DistanceTo(start)>.5f,"a swim interrupted by pickup is released and ordinary walking resumes");
            }
            // Resident swim through GardenEgg.Advance with Leisure allowed by its coordinator.
            await Fixture(wanderOnly:false);
            {
                var residents=Residents();var egg=residents[0];foreach(var o in residents.Skip(1))o.Position=new(60,0,40);friend.Position=new(30,0,25);
                var st=egg.Tamagochi!;st.Swim=300;egg.Position=GardenArt.SwimExit+new Vector3(1.5f,0,1.5f);
                egg.ActivityAdapter.Reset();egg.ActivityAdapter.Begin(0,st,ActivityContext,false,false,false,false);
                egg.ActivityAdapter.Coordinator.Adopt(TamagochiActivity.Leisure,"water check",ActivityInterruptibility.LongOptional);
                egg.SwimOuting.TryStart(st,rnd,force:true);
                float entered=-1,exit=-1;bool finished=false;
                for(int f=0;f<90/dt;f++)
                {
                    if(!egg.ActivityAdapter.Allows(TamagochiActivity.Leisure))egg.ActivityAdapter.Coordinator.Adopt(TamagochiActivity.Leisure,"water check",ActivityInterruptibility.LongOptional);
                    egg.Advance(dt,FruitSlots(),null,null,null,null,null,Enumerable.Empty<ToyCar>());
                    bool wet=GardenArt.IsPondWater(egg.Position);if(wet && entered<0)entered=f*dt;if(entered>=0 && !wet && exit<0)exit=f*dt;
                    if(!egg.SwimOuting.Active){finished=true;break;}
                    if(f%600==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                reports.Add(new{name="resident-outing",entered,exit,finished,end=egg.SwimOuting.LastEnd});
                Check(entered>=0 && exit>entered && finished && !GardenArt.IsPondWater(egg.Position),$"a resident swims and comes back on land by itself (in {entered:0.0} s, out {exit:0.0} s)");
            }
            // Not every Tamagochi swims equally often.
            {
                PetState Who(int swim,int energetic,int solitude){var s=new PetState{Energy=90,Fullness=90,Joy=70,Personality=new(){Energetic=energetic,Solitude=solitude},PersonalitySchemaVersion=1};s.EnsureStatistics();s.Swim=swim;return s;}
                float none=TamagochiSwimOuting.Chance(Who(40,80,0)),shy=TamagochiSwimOuting.Chance(Who(120,-60,80)),keen=TamagochiSwimOuting.Chance(Who(600,80,-40));
                reports.Add(new{name="chance",none,shy,keen});
                Check(none==0 && shy>0 && keen>shy*2,$"swim frequency depends on skill and character (non-swimmer {none:0.00}, shy beginner {shy:0.00}, keen expert {keen:0.00})");
            }
            // Coastal Cove keeps its own shallow-water rules; no pond swim there.
            await Fixture();
            {
                pet.Swim=600;carrying=true;SwitchZone(GardenZone.CoastalCove);carrying=false;friend.Position=CoastalCove.LandPoint(new(-4,0,2));wanderTime=0;
                int deep=0;bool started=false;
                for(int f=0;f<1200;f++){MoveFriend(dt);if(CoastalCove.Water.Depth(new(friend.Position.X,friend.Position.Z))>CoastalCove.MaxWadingDepth)deep++;started|=moriSwim.Active;}
                Check(!tamagochiMotion.GardenPond && !started && deep==0,"Coastal Cove: no pond rules or pond swims, no deep sea water");
                carrying=true;SwitchZone(GardenZone.Garden);carrying=false;
            }
            File.WriteAllText(Path.Combine(directory,"water-check.json"),JsonSerializer.Serialize(new{failures,reports},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"WATER_SCENE_{(failures.Count==0 ? "OK" : "FAILED")}: {failures.Count} failures");GetTree().Quit(failures.Count==0 ? 0 : 1);
        }
        catch(Exception e){GD.PushError("WATER_SCENE_FAILED: "+e);GetTree().Quit(1);}
    }
}
