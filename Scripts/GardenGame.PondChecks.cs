using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --pond-check: fish and dragonflies of the Mori Garden pond and the Tamagochi watching them, on a copied profile.
// Screenshots from the ordinary game camera are written next to the report.
public partial class GardenGame
{
    private bool pondStarted;
    private int pondFrames;
    private void RunPondChecks(){if(pondStarted || ++pondFrames<3)return;pondStarted=true;CheckPond();}

    private async void CheckPond()
    {
        try
        {
            SetPhysicsProcess(false);
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            string input=OS.GetEnvironment("MORI_POND_INPUT");
            if(!File.Exists(input))throw new Exception("An isolated copied save is required in MORI_POND_INPUT.");
            var failures=new List<string>();var reports=new List<object>();
            void Check(bool ok,string text){GD.Print($"POND: {(ok ? "PASS" : "FAIL")} {text}");if(!ok)failures.Add(text);}
            const float dt=1f/30;
            GardenPondLife Life()=>world.FindChild("GardenPondLife",true,false) as GardenPondLife ?? throw new Exception("No pond life in Mori Garden");
            int LifeNodes()=>GetTree().Root.FindChildren("GardenPondLife","",true,false).Count(n=>IsInstanceValid(n) && !n.IsQueuedForDeletion());
            void Rested(PetState st){st.Energy=95;st.Fullness=95;st.Fun=40;st.SocialNeed=0;st.Joy=70;st.CourtshipReadiness=0;}
            async Task Fixture()
            {
                casualSocial.Cancel();introductions.Cancel();ballGame.Cancel();musicGroup.Cancel();companionWalk.Cancel();sharedRest.Cancel();
                moriLeisure.Cancel(friendArt);moriRest.Cancel();moriInterests.Cancel(friend,friendArt);CanInGarden?.Cancel(friend);
                GD.Seed(47190);
                pet=SaveStore.Load(input,out _);pet.GardenSeconds+=9000;
                foreach(var st in new[]{pet}.Concat(pet.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!)))Rested(st);
                navigationWanderOnly=false;mainActivity=null;carrying=false;callTime=0;sleeping=false;swimmingTrip=leavingWater=false;moriInFlight=false;
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                Life().ManualClock=true;
                player.Position=new(40,0,30);friend.Visible=true;tamagochiMotion.Reset();
                foreach(var e in world.GetChildren().OfType<GardenEgg>())e.Position=new(60,0,40);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            async Task Shot(string name,Vector3 stand,float yaw,float distance)
            {
                player.Position=stand;cameraRig.Yaw=yaw;cameraRig.Distance=distance;
                for(int i=0;i<4;i++){cameraRig.Follow(player.Position,0,true);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));
            }
            float Radial(Vector3 p)=>new Vector2(p.X-GardenArt.Pond.X,p.Z-GardenArt.Pond.Z).Length();

            await Fixture();
            var life=Life();
            var firstFish=life.Schools[0].Fish[0];var firstFly=life.Dragonflies[0].Position;
            // ---- 1. What lives in the pond ----
            Check(LifeNodes()==1 && life.Schools.Count==GardenPondLife.SchoolCount && life.Schools.All(s=>s.Fish.Count==GardenPondLife.FishPerSchool) &&
                life.Dragonflies.Count==GardenPondLife.DragonflyCount && life.Perches.Count>=3,
                $"Mori Garden has {life.Schools.Count} fish schools of {GardenPondLife.FishPerSchool}, {life.Dragonflies.Count} dragonflies and {life.Perches.Count} reed perches");
            Check(life.GetChildren().OfType<Node>().SelectMany(n=>n.FindChildren("*","CollisionObject3D",true,false)).Count()==0,
                "the animals have no colliders: they cannot block Tamagochi or the swimming physics");

            // ---- 2. Fish swim on their own, inside the real water ----
            life.ManualClock=true;
            {
                var space=GetWorld3D().DirectSpaceState;
                int outside=0;float maxStep=0;var dist=new float[life.Schools.Count];var turns=new int[life.Schools.Count];
                var minSpeed=Enumerable.Repeat(9f,life.Schools.Count).ToArray();var maxSpeed=new float[life.Schools.Count];int strays=0;
                var prev=life.Schools.Select(s=>s.Fish.ToArray()).ToArray();var lastDir=life.Schools.Select(_=>Vector3.Zero).ToArray();var prevLead=life.Schools.Select(s=>s.Leader).ToArray();
                for(int f=0;f<90/dt;f++)
                {
                    life.Advance(dt);
                    for(int s=0;s<life.Schools.Count;s++)
                    {
                        var school=life.Schools[s];
                        for(int i=0;i<school.Fish.Count;i++)
                        {
                            var p=school.Fish[i];
                            if(!GardenPondLife.FishWater(p) || !GardenArt.IsPondWater(p))outside++;
                            maxStep=Math.Max(maxStep,GardenPondLife.Flat(p,prev[s][i]));prev[s][i]=p;
                        }
                        var move=school.Leader-prevLead[s];move.Y=0;dist[s]+=move.Length();prevLead[s]=school.Leader;
                        if(f%30==0)
                        {
                            if(lastDir[s]!=Vector3.Zero && move.LengthSquared()>1e-6f && lastDir[s].AngleTo(move.Normalized())>Mathf.DegToRad(50))turns[s]++;
                            if(move.LengthSquared()>1e-6f)lastDir[s]=move.Normalized();
                        }
                        if(f>60){minSpeed[s]=Math.Min(minSpeed[s],school.Speed);maxSpeed[s]=Math.Max(maxSpeed[s],school.Speed);}
                        if(school.StrayIndex>=0 && f%30==0)strays++;
                    }
                }
                var r=new{name="fish",outside,maxStep=Math.Round(maxStep,3),distance=dist.Select(d=>Math.Round(d,1)),turns,minSpeed=minSpeed.Select(v=>Math.Round(v,2)),maxSpeed=maxSpeed.Select(v=>Math.Round(v,2)),strays};
                GD.Print("POND_FISH: "+JsonSerializer.Serialize(r));reports.Add(r);
                Check(outside==0,"over 90 s no fish leaves the open water (bank, island, stepping stones and rocks avoided)");
                Check(dist.All(d=>d>15) && turns.All(t=>t>=2) && maxSpeed.Zip(minSpeed).All(v=>v.First-v.Second>.15f),
                    $"each school swims by itself, turns ({string.Join("/",turns)} turns) and changes pace");
                Check(strays>=1 && maxStep<.08f,$"a fish now and then leaves its school for a while; movement is smooth (max {maxStep:0.000} m per frame)");
            }

            // ---- 3. Dragonflies along the bank ----
            {
                var space=GetWorld3D().DirectSpaceState;
                int outBand=0,through=0;float maxStep=0;var prev=life.Dragonflies.Select(d=>d.Position).ToArray();var landings=life.Dragonflies.Select(d=>d.Landings).ToArray();
                for(int f=0;f<90/dt;f++)
                {
                    life.Advance(dt);
                    for(int i=0;i<life.Dragonflies.Count;i++)
                    {
                        var p=life.Dragonflies[i].Position;float r=Radial(p);
                        if(r<GardenArt.PondRadius-3.2f || r>GardenArt.PondRadius+3.8f || p.Y<.1f || p.Y>1.8f)outBand++;
                        if(p.DistanceTo(prev[i])>.001f && space.IntersectRay(PhysicsRayQueryParameters3D.Create(prev[i],p,1)).Count>0)through++;
                        maxStep=Math.Max(maxStep,p.DistanceTo(prev[i]));prev[i]=p;
                    }
                }
                var landed=life.Dragonflies.Select((d,i)=>d.Landings-landings[i]).ToArray();
                var r2=new{name="dragonflies",outBand,through,maxStep=Math.Round(maxStep,3),landed};
                GD.Print("POND_FLIES: "+JsonSerializer.Serialize(r2));reports.Add(r2);
                Check(outBand==0 && through==0,"dragonflies stay near the pond and reeds and never pass through rocks or trees");
                Check(landed.All(n=>n>=1) && maxStep<.1f,$"each dragonfly lands and takes off again ({string.Join("/",landed)} landings in 90 s), flight is smooth (max {maxStep:0.000} m per frame)");
            }

            // ---- 4. Seen from the ordinary game camera (screenshots) ----
            {
                life.ManualClock=false;
                var school=life.Schools.OrderBy(s=>s.Center.Z).Last();
                var toward=school.Center-GardenArt.Pond;toward.Y=0;var dir=toward.LengthSquared()>.01f ? toward.Normalized() : Vector3.Back;
                var stand=GardenArt.Pond+dir*(GardenArt.PondRadius+2.2f);
                friend.Position=stand+dir.Cross(Vector3.Up)*1.2f;
                float yaw=Mathf.Atan2(dir.X,dir.Z);
                await Shot("pond-fish-camera-night",stand,yaw,6.5f);
                double night=pet.GardenSeconds;pet.GardenSeconds=Math.Floor(pet.GardenSeconds/GardenDayCycle.Period)*GardenDayCycle.Period+60;gardenSky.Advance(pet.GardenSeconds,true);
                await Shot("pond-fish-camera",stand,yaw,6.5f);
                var cam=cameraRig.View;var center=school.Center;
                bool onScreen=!cam.IsPositionBehind(center) && GetViewport().GetVisibleRect().HasPoint(cam.UnprojectPosition(center));
                await Shot("pond-fish-close",stand+dir*(-1.0f),yaw,4.2f);
                var fly=life.Dragonflies.OrderBy(d=>Radial(d.Position)).Last();
                var flyDir=fly.Position-GardenArt.Pond;flyDir.Y=0;flyDir=flyDir.Normalized();
                var flyStand=fly.Position+flyDir*1.8f;flyStand.Y=0;await Shot("pond-dragonfly-camera",flyStand,Mathf.Atan2(flyDir.X,flyDir.Z),4.5f);
                pet.GardenSeconds=night;gardenSky.Advance(night,true);
                reports.Add(new{name="camera",onScreen,shots=new[]{"pond-fish-camera.png","pond-fish-camera-night.png","pond-fish-close.png","pond-dragonfly-camera.png"}});
                Check(onScreen,"from the ordinary camera on the bank the fish school is in view (screenshots saved)");
                life.ManualClock=true;
            }

            // ---- 5. Mori watches the fish ----
            string Rewards()=>JsonSerializer.Serialize(new{pet.History.Events.Count,stats=pet.Statistics,pet.ActivityHabits,pet.LearnedPreferences,pet.Personality});
            async Task<(bool began,bool done,float watching,float facing,bool wet,float moved,string reason,float turned)> Watch(GardenObservationKind kind,Vector3 at)
            {
                friend.Position=at;friend.Rotation=Vector3.Zero;tamagochiMotion.Reset();ImportedTamagochi.ClearActionPause(friendArt);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                pet.GardenSeconds+=400;MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);
                MainActivity.Coordinator.Adopt(TamagochiActivity.Leisure,"TamagochiLeisure",ActivityInterruptibility.LongOptional);
                int before=moriLeisure.Observation.Completed;bool began=moriLeisure.Observation.TryBegin(friend,friendArt,pet,kind);
                float watching=0,facing=1;bool wet=false;var start=friend.Position;float yaw0=friend.Rotation.Y,turned=0;
                for(int f=0;f<40/dt && moriLeisure.Active;f++)
                {
                    pet.GardenSeconds+=dt;life.Advance(dt);
                    if(!MainActivity.Allows(TamagochiActivity.Leisure))MainActivity.Coordinator.Adopt(TamagochiActivity.Leisure,"TamagochiLeisure",ActivityInterruptibility.LongOptional);
                    MoveFriend(dt);wet|=GardenArt.IsPondWater(friend.Position) || tamagochiMotion.IsSwimmingAt(friend);
                    if(moriLeisure.Observation.Watching)
                    {
                        watching+=dt;
                        var look=(moriLeisure.Observation.ActiveFocus ?? friend.Position)-friend.Position;look.Y=0;
                        if(watching>1.2f && look.LengthSquared()>.01f)facing=Math.Min(facing,friend.GlobalBasis.Z.Dot(look.Normalized()));
                        turned=Math.Max(turned,Math.Abs(Mathf.AngleDifference(yaw0,friend.Rotation.Y)));
                    }
                }
                bool done=moriLeisure.Observation.Completed==before+1;
                var r=new{name="watch-"+kind,began,done,watching=Math.Round(watching,1),facing=Math.Round(facing,2),wet,moved=Math.Round(friend.Position.DistanceTo(start),2),reason=moriLeisure.Observation.LastReason,admission=moriLeisure.Observation.LastAdmission,turned=Math.Round(Mathf.RadToDeg(turned))};
                GD.Print("POND_WATCH: "+JsonSerializer.Serialize(r));reports.Add(r);
                return (began,done,watching,facing,wet,friend.Position.DistanceTo(start),moriLeisure.Observation.LastReason,turned);
            }
            await Fixture();life=Life();life.ManualClock=true;
            for(int f=0;f<60;f++)life.Advance(dt);
            string rewards=Rewards();
            {
                var school=life.Schools[0];var toward=school.Center-GardenArt.Pond;toward.Y=0;var dir=toward.Normalized();
                var bank=GardenArt.Pond+dir*(GardenArt.PondRadius+3.5f);
                var fish=await Watch(GardenObservationKind.Fish,KeepInGarden(bank));
                Check(fish.began && fish.done && fish.watching>=3.9f && fish.facing>.5f,$"Mori walks to the bank, turns to the fish and follows them ({fish.watching:0.0} s, facing {fish.facing:0.00}, {fish.reason})");
                Check(!fish.wet,"watching the fish, Mori stays on dry land");
                Check(!moriLeisure.Observation.TryBegin(friend,friendArt,pet,GardenObservationKind.Fish) && moriLeisure.Observation.CooldownRemaining>=60,
                    "no endless repeats: the same Tamagochi does not start another watch right away");
            }
            // ---- 6. Mori watches a dragonfly ----
            {
                pet.GardenSeconds+=400;
                var fly=life.Dragonflies.OrderByDescending(d=>Radial(d.Position)).First();
                var outward=fly.Position-GardenArt.Pond;outward.Y=0;outward=outward.Normalized();
                var spot=KeepInGarden(GardenArt.Pond+outward*Math.Max(Radial(fly.Position)+2f,GardenArt.PondRadius+2.2f));spot.Y=0;
                var watch=await Watch(GardenObservationKind.Dragonfly,spot);
                Check(watch.began && watch.done && watch.watching>=1.9f,$"Mori stops and watches a dragonfly ({watch.watching:0.0} s, {watch.reason})");
                Check(!watch.wet && watch.moved<.6f,$"Mori does not chase the dragonfly, never into the water (moved {watch.moved:0.00} m, head and body turned up to {Mathf.RadToDeg(watch.turned):0}°)");
            }
            Check(Rewards()==rewards,"watching gives no statistics, memory, habit or preference reward");

            // ---- 7. Several Tamagochi at once ----
            {
                await Fixture();life=Life();life.ManualClock=true;for(int f=0;f<30;f++)life.Advance(dt);
                var residents=world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi is {CanAct:true}).OrderBy(e=>e.Data.Id,StringComparer.Ordinal).ToArray();
                var watchers=new List<(CharacterBody3D actor,TamagochiGardenObservation obs)>();
                for(int i=0;i<residents.Length;i++)
                {
                    var e=residents[i];var school=life.Schools[i%life.Schools.Count];var toward=school.Center-GardenArt.Pond;toward.Y=0;
                    e.Position=KeepInGarden(GardenArt.Pond+toward.Normalized().Rotated(Vector3.Up,.25f*(i-1))*(GardenArt.PondRadius+3.2f));e.Motion.Reset();
                }
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                int begun=0;
                foreach(var e in residents)
                {
                    // The first bind of an observation starts its initial 10–30 s pause; bind again once it is over.
                    e.ActivityAdapter.Reset();e.ActivityAdapter.Begin(0,e.Tamagochi!,ActivityContext,false,false,false,false);
                    pet.GardenSeconds+=60;e.ActivityAdapter.Begin(0,e.Tamagochi!,ActivityContext,false,false,false,false);
                    e.ActivityAdapter.Coordinator.Adopt(TamagochiActivity.Leisure,"pond check",ActivityInterruptibility.LongOptional);
                    if(e.LeisureExecutor.Observation.TryBegin(e,e.Art,e.Tamagochi!,GardenObservationKind.Fish) || e.LeisureExecutor.Observation.TryBegin(e,e.Art,e.Tamagochi!,GardenObservationKind.Dragonfly))begun++;
                }
                var done=residents.Select(e=>e.LeisureExecutor.Observation.Completed).ToArray();int wet=0;
                for(int f=0;f<35/dt;f++)
                {
                    pet.GardenSeconds+=dt;life.Advance(dt);
                    foreach(var e in residents)if(!e.ActivityAdapter.Allows(TamagochiActivity.Leisure) && e.LeisureExecutor.Observation.Active)e.ActivityAdapter.Coordinator.Adopt(TamagochiActivity.Leisure,"pond check",ActivityInterruptibility.LongOptional);
                    UpdateEggs(dt);MoveFriend(dt);
                    wet+=residents.Count(e=>GardenArt.IsPondWater(e.Position) && !e.SwimOuting.Active);
                    if(f%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                int completed=residents.Select((e,i)=>e.LeisureExecutor.Observation.Completed-done[i]).Sum();
                var r=new{name="several",residents=residents.Length,begun,completed,wet,reasons=residents.Select(e=>e.LeisureExecutor.Observation.LastReason)};
                GD.Print("POND_SEVERAL: "+JsonSerializer.Serialize(r));reports.Add(r);
                Check(begun>=2 && completed>=2 && wet==0,$"several residents watch the pond animals each on their own ({completed}/{begun} watches completed, none walked into the water)");
            }

            // ---- 8. Leaving and coming back: no duplicates, same reproducible start ----
            {
                carrying=true;SwitchZone(GardenZone.Lobby);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                int inPlaza=LifeNodes();
                SwitchZone(GardenZone.CoastalCove);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);int inCove=LifeNodes();
                SwitchZone(GardenZone.Lobby);SwitchZone(GardenZone.Garden);
                var again=Life();var fish0=again.Schools[0].Fish[0];var fly0=again.Dragonflies[0].Position;
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                int back=LifeNodes();carrying=false;
                reports.Add(new{name="travel",inPlaza,inCove,back,sameStart=fish0.IsEqualApprox(firstFish) && fly0.IsEqualApprox(firstFly)});
                Check(inPlaza==0 && inCove==0 && back==1 && again.Schools.Sum(s=>s.Fish.Count)==GardenPondLife.SchoolCount*GardenPondLife.FishPerSchool,
                    $"the pond animals are removed with the garden and come back once, without duplicates (plaza {inPlaza}, cove {inCove}, garden {back})");
                Check(fish0.IsEqualApprox(firstFish) && fly0.IsEqualApprox(firstFly),"the pond is rebuilt the same way each visit (reproducible start, nothing saved)");
            }

            File.WriteAllText(Path.Combine(directory,"pond-check.json"),JsonSerializer.Serialize(new{passed=failures.Count==0,failures,reports},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print(failures.Count==0 ? "POND_OK" : "POND_FAILED: "+string.Join(" | ",failures));
            GetTree().Quit(failures.Count==0 ? 0 : 1);
        }
        catch(Exception ex){GD.PushError("POND_FAILED: "+ex);GetTree().Quit(1);}
    }
}
