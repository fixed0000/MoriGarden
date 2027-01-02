using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --blocks-check: the building blocks toy on a copied profile (Mori, a resident, cancel, preferences,
// old saves) with screenshots from the ordinary game camera.
public partial class GardenGame
{
    private bool blocksStarted;
    private int blocksFrames;
    private void RunBlocksChecks(){if(blocksStarted || ++blocksFrames<3)return;blocksStarted=true;CheckBlocks();}

    private async void CheckBlocks()
    {
        try
        {
            SetPhysicsProcess(false);
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            string input=OS.GetEnvironment("MORI_BLOCKS_INPUT");
            if(!File.Exists(input))throw new Exception("An isolated copied save is required in MORI_BLOCKS_INPUT.");
            var failures=new List<string>();var reports=new List<object>();
            void Check(bool ok,string text){GD.Print($"BLOCKS: {(ok ? "PASS" : "FAIL")} {text}");if(!ok)failures.Add(text);}
            const float dt=1f/60;
            BuildingBlocks Kit()=>world.GetChildren().OfType<BuildingBlocks>().Single();
            float Ground(Vector3 p)
            {var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(p+Vector3.Up*.5f,p+Vector3.Down*2,1));return hit.Count>0 ? ((Vector3)hit["position"]).Y : -99;}
            bool OnGroundOrStack(BuildingBlocks kit)=>kit.BlockPositions.All(p=>
                Math.Abs(p.Y-BuildingBlocks.Size*.5f-Ground(p))<.02f || kit.BlockPositions.Any(o=>o!=p && new Vector2(o.X-p.X,o.Z-p.Z).Length()<BuildingBlocks.Size*.6f && Math.Abs(p.Y-o.Y-BuildingBlocks.Size)<.03f));
            async Task Fixture(int fun=25)
            {
                casualSocial.Cancel();introductions.Cancel();ballGame.Cancel();musicGroup.Cancel();companionWalk.Cancel();sharedRest.Cancel();
                moriLeisure.Cancel(friendArt);moriRest.Cancel();moriInterests.Cancel(friend,friendArt);CanInGarden?.Cancel(friend);
                pet=SaveStore.Load(input,out _);pet.GardenSeconds+=9000;
                foreach(var st in new[]{pet}.Concat(pet.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!))){st.Energy=95;st.Fullness=95;st.Fun=fun;st.SocialNeed=0;st.Joy=70;st.CourtshipReadiness=0;}
                navigationWanderOnly=false;mainActivity=null;carrying=false;callTime=0;sleeping=false;swimmingTrip=leavingWater=false;moriInFlight=false;
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                player.Position=new(40,0,30);friend.Visible=true;tamagochiMotion.Reset();
                foreach(var e in world.GetChildren().OfType<GardenEgg>())e.Position=new(60,0,40);
                // Only the blocks are within reach, so the ordinary Play choice can only mean them.
                foreach(var t in world.GetChildren().OfType<ToyCar>().Where(t=>t is not BuildingBlocks))t.Position=new(-40,0,30);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                for(int f=0;f<30;f++)Kit().Advance(dt);
            }
            async Task Shot(string name,Vector3 look,float yaw,float distance)
            {
                player.Position=look;cameraRig.Yaw=yaw;cameraRig.Distance=distance;
                for(int i=0;i<3;i++){cameraRig.Follow(player.Position,0,true);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));
            }
            void Day(){pet.GardenSeconds=Math.Floor(pet.GardenSeconds/GardenDayCycle.Period)*GardenDayCycle.Period+60;gardenSky.Advance(pet.GardenSeconds,true);}

            // ---- 1. Old save without the new toy: neutral, and the save still validates ----
            {
                var old=SaveStore.Load(input,out _);
                bool hadEntry=old.LearnedPreferences.ToyPreferences.ContainsKey(BuildingBlocks.Id);
                old.LearnedPreferences.Validate();
                float bias=old.LearnedPreferences.EffectiveBias(LearnedItemGroup.Toy,BuildingBlocks.Id,old.History.Seconds);
                Check(!hadEntry && bias==0 && old.LearnedPreferences.Multiplier(LearnedItemGroup.Toy,BuildingBlocks.Id,old.History.Seconds)==1,
                    "an old save without building blocks loads and means a neutral preference");
                Check(LearnedPreferenceIds.Known(LearnedItemGroup.Toy,"building-blocks") && TamagochiLearnedEditor.Keys.Contains(("toys","building-blocks")),
                    "building-blocks is a registered toy ID shown among the learned toy preferences of the Tamagochi Editor");
            }

            // ---- 2. The set in the garden ----
            await Fixture();
            var kit=Kit();
            Check(world.GetChildren().OfType<BuildingBlocks>().Count()==1 && kit.BlockPositions.Count==BuildingBlocks.Count && OnGroundOrStack(kit) && !kit.CanPickUp && kit.CollisionLayer==0,
                "one set of 6 blocks lies on the real ground; it has no blocking collision and the hero cannot carry it off");
            Day();var before=kit.BlockPositions.ToArray();
            await Shot("blocks-resting",BuildingBlocks.KitHome+new Vector3(.75f,0,1.0f),0,3.0f);

            // ---- 3. Mori chooses the blocks by itself and really builds ----
            friend.Position=BuildingBlocks.KitHome+new Vector3(1.6f,0,1.4f);friend.Rotation=Vector3.Zero;
            pet.Personality!.Skillful=60;pet.Dexterous=true;pet.Clumsy=false;
            MainActivity.Reset();
            bool started=false;float startedAt=-1;int maxHeight=0;bool shotTaken=false;float moved=0;var prev=kit.BlockPositions.ToArray();
            string prefBefore=JsonSerializer.Serialize(pet.LearnedPreferences.ToyPreferences.GetValueOrDefault(BuildingBlocks.Id));
            for(int f=0;f<90/dt;f++)
            {
                pet.GardenSeconds+=dt;MoveFriend(dt);foreach(var t in world.GetChildren().OfType<ToyCar>())t.Advance(dt);
                if(kit.PlayedBy(friend) && !started){started=true;startedAt=f*dt;}
                maxHeight=Math.Max(maxHeight,kit.TowerHeight);
                var now=kit.BlockPositions;moved+=now.Zip(prev).Sum(z=>z.First.DistanceTo(z.Second));prev=now.ToArray();
                if(!shotTaken && kit.TowerHeight>=3){shotTaken=true;await Shot("blocks-building",kit.Position+new Vector3(.75f,0,1.0f),0,3.0f);}
                if(started && !kit.Building)break;
                if(f%600==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            var r=new{name="mori",started,startedAt=Math.Round(startedAt,1),selected=pet.GardenActivity?.SelectedActivity?.ToString(),maxHeight,kit.Successes,kit.Falls,outcome=kit.LastOutcome,moved=Math.Round(moved,2)};
            GD.Print("BLOCKS_MORI: "+JsonSerializer.Serialize(r));reports.Add(r);
            Check(started,"Mori picks the blocks by itself through the ordinary activity coordinator (Play) and starts building");
            Check(maxHeight>=3 && moved>1,$"the blocks really move: Mori lifts them one at a time and stacks a tower (height up to {maxHeight}, blocks travelled {moved:0.0} m)");
            {
                await Shot("blocks-after",kit.Position+new Vector3(.75f,0,1.0f),0,3.0f);
                Check(!kit.Building && OnGroundOrStack(kit) && kit.BlockPositions.All(p=>p.DistanceTo(BuildingBlocks.KitHome)<3),"after the game the blocks are left on the ground (or as the tower), close to the set");
                string prefAfter=JsonSerializer.Serialize(pet.LearnedPreferences.ToyPreferences.GetValueOrDefault(BuildingBlocks.Id));
                reports.Add(new{name="preference",prefBefore,prefAfter});
                Check(kit.Successes>0 ? prefAfter!=prefBefore && pet.LearnedPreferences.EffectiveBias(LearnedItemGroup.Toy,BuildingBlocks.Id,pet.History.Seconds)>0 : prefAfter==prefBefore,
                    $"a finished tower strengthens the learned interest in building-blocks ({pet.LearnedPreferences.EffectiveBias(LearnedItemGroup.Toy,BuildingBlocks.Id,pet.History.Seconds):+0.000})");
                var editorRow=TamagochiLearnedEditor.Keys.Contains(("toys",BuildingBlocks.Id));
                Check(editorRow && pet.LearnedPreferences.ToyPreferences.ContainsKey(BuildingBlocks.Id)==(kit.Successes>0),"the Tamagochi Editor learned page reads the new entry from the same preferences");
            }

            // ---- 4. Success and falls depend on the hands, but nothing is fixed ----
            {
                (int ok,int fell,float height) Trials(bool clumsy,bool dexterous,int skillful,int n)
                {
                    int ok=0,fell=0;float height=0;
                    for(int k=0;k<n;k++)
                    {
                        var st=SaveStore.Load(input,out _);st.Fun=20;st.Energy=95;st.Clumsy=clumsy;st.Dexterous=dexterous;st.Personality!.Skillful=skillful;
                        kit.CancelPlay(friend);friend.Position=kit.Position+new Vector3(0,0,.35f);friend.Rotation=new(0,Mathf.Pi,0);
                        foreach(var t in Enumerable.Range(0,30))kit.Advance(dt);
                        for(int w=0;w<20 && !kit.BeginPlay(friend,st);w++)kit.Advance(1);
                        for(int f=0;f<80/dt && kit.Building;f++){kit.Advance(dt);kit.PlayPose(friend,friendArt);}
                        if(kit.Building)kit.CancelPlay(friend);
                        ok+=kit.Successes>0 ? 1 : 0;fell+=kit.Falls>0 ? 1 : 0;height+=kit.Successes;
                        for(int w=0;w<30;w++)kit.Advance(.5f);
                    }
                    return (ok,fell,height/n);
                }
                var careful=Trials(false,true,70,10);var clumsy=Trials(true,false,-40,10);
                reports.Add(new{name="hands",careful,clumsy});GD.Print("BLOCKS_HANDS: "+JsonSerializer.Serialize(new{careful=new{careful.ok,careful.fell},clumsy=new{clumsy.ok,clumsy.fell}}));
                Check(clumsy.fell>careful.fell && clumsy.ok>=1 && careful.ok>clumsy.ok-1,
                    $"clumsy Tamagochi knock the tower over more often ({clumsy.fell}/10 vs {careful.fell}/10) yet still build one sometimes ({clumsy.ok}/10 sessions with a tower)");
                reports.Add(new{name="after-falls",blocks=kit.BlockPositions.Select(p=>new{p=p.ToString(),ground=Ground(p)})});
                Check(OnGroundOrStack(kit),"fallen blocks land on the real ground (simple fall physics), never below it");
            }

            // ---- 5. Cancel: picked up mid-build ----
            {
                for(int w=0;w<30;w++)kit.Advance(.5f);
                // This fixture steps the blocks directly; advance the active clock too before starting the next build.
                pet.History.Advance(TamagochiToyAutonomy.ToyRepeatInterval);
                friend.Position=kit.Position+new Vector3(0,0,.35f);friend.Rotation=new(0,Mathf.Pi,0);pet.Fun=20;
                MainActivity.Reset();moriInterests.Cancel(friend,friendArt);
                // Started the way the game starts it: TamagochiInterests in its Play stage holds the set.
                pet.Fun=20;bool began=moriInterests.BeginSelected(TamagochiActivity.Play,friend,pet,Array.Empty<FruitTree>(),world.GetChildren().OfType<ToyCar>(),_=>true);
                for(int f=0;f<20/dt && !kit.PlayedBy(friend);f++){moriInterests.Step(friend,friendArt,pet,tamagochiMotion,dt,true,Array.Empty<FruitTree>(),world.GetChildren().OfType<ToyCar>(),out _);kit.Advance(dt);}
                began&=kit.PlayedBy(friend);string pref=JsonSerializer.Serialize(pet.LearnedPreferences);
                for(int f=0;f<150;f++){kit.Advance(dt);kit.PlayPose(friend,friendArt);}
                player.Position=friend.Position+Vector3.Back*.6f;player.Rotation=Vector3.Zero;Interact();
                bool released=!kit.Building && carrying && !moriInterests.Busy;
                for(int f=0;f<120;f++){kit.Advance(dt);MoveFriend(dt);}
                carrying=false;friend.Position=kit.Position+new Vector3(2,0,2);tamagochiMotion.Reset();
                for(int f=0;f<240;f++){pet.GardenSeconds+=dt;MoveFriend(dt);kit.Advance(dt);}
                // No lean left over from building, and the ordinary walk/crawl pose again (a crawling Tamagochi may tilt as usual).
                var pose=(friendArt as ImportedTamagochi)?.PoseKind;
                bool upright=pose is not (TamagochiPoseKind.Interaction or TamagochiPoseKind.Grip) && !kit.PlayedBy(friend) && friend.Position.DistanceTo(kit.Position+new Vector3(2,0,2))>.3f;
                reports.Add(new{name="cancel",began,released,upright,pose=(friendArt as ImportedTamagochi)?.PoseKind.ToString(),outcome=kit.LastOutcome});
                Check(began && released && kit.LastOutcome=="cancelled" && JsonSerializer.Serialize(pet.LearnedPreferences)==pref,
                    "picking Mori up cancels the build: the set is released and nothing is credited");
                Check(upright && OnGroundOrStack(kit),"after the cancel Mori is not stuck in the play pose and the blocks lie on the ground");
            }

            // ---- 6. A resident uses the freed set; no two Tamagochi at once ----
            {
                await Fixture();kit=Kit();
                var residents=world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi is {CanAct:true}).OrderBy(e=>e.Data.Id,StringComparer.Ordinal).ToArray();
                var egg=residents[0];foreach(var o in residents.Skip(1))o.Position=new(60,0,40);
                egg.Position=BuildingBlocks.KitHome+new Vector3(-1.4f,0,1.2f);egg.Tamagochi!.Fun=20;
                friend.Position=BuildingBlocks.KitHome+new Vector3(.4f,0,.3f);friend.Rotation=new(0,-2.3f,0);pet.Fun=20;
                bool moriBegan=kit.BeginPlay(friend,pet);
                MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);
                // While Mori builds, the resident cannot take the same set.
                egg.ActivityAdapter.Reset();egg.ActivityAdapter.Begin(0,egg.Tamagochi!,ActivityContext,false,false,false,false);
                bool residentBlocked=!kit.Available(egg,egg.Tamagochi!);
                int both=0;bool residentPlayed=false,switched=false;
                for(int f=0;f<240/dt;f++)
                {
                    pet.GardenSeconds+=dt;
                    if(kit.PlayedBy(friend))kit.PlayPose(friend,friendArt);else if(f%30==0)MoveFriend(dt);
                    UpdateEggs(dt);foreach(var t in world.GetChildren().OfType<ToyCar>())t.Advance(dt);
                    if(kit.PlayedBy(friend) && kit.PlayedBy(egg))both++;
                    residentPlayed|=kit.PlayedBy(egg);
                    // Mori is done: the resident is bored now, and its coordinator chooses again as usual.
                    if(!kit.Building && !residentPlayed && !switched)
                    {
                        egg.Tamagochi!.Fun=5;friend.Position=new(30,0,20);
                        // Every walk of the garden is open now, the longest takes three minutes: whoever set out on it is called back near the set.
                        if(egg.Position.DistanceTo(new(12.1f,egg.Position.Y,8))>8){egg.LeisureExecutor.Cancel(egg.Art);egg.Position=new(12.1f,0,8);egg.ResetPhysicsInterpolation();}
                        // Once the set is free again (after its short rest), the resident's coordinator chooses anew.
                        if(kit.Available(egg,egg.Tamagochi)){switched=true;egg.LeisureExecutor.Cancel(egg.Art);egg.ActivityAdapter.Coordinator.Suspend("");}
                    }
                    if(residentPlayed && !kit.Building)break;
                    if(f%600==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                reports.Add(new{name="turns",moriBegan,residentBlocked,residentPlayed,both,selected=egg.ActivityAdapter.Coordinator.SelectedActivity?.ToString(),outcome=kit.LastOutcome});
                GD.Print("BLOCKS_TURNS: "+JsonSerializer.Serialize(reports[^1]));
                Check(moriBegan && residentBlocked && both==0,"while Mori builds, the set is reserved: the resident cannot use it at the same time");
                Check(residentPlayed,"once Mori is done, a resident chooses the freed set by itself and plays with it");
            }

            File.WriteAllText(Path.Combine(directory,"blocks-check.json"),JsonSerializer.Serialize(new{passed=failures.Count==0,failures,reports},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print(failures.Count==0 ? "BLOCKS_OK" : "BLOCKS_FAILED: "+string.Join(" | ",failures));
            GetTree().Quit(failures.Count==0 ? 0 : 1);
        }
        catch(Exception ex){GD.PushError("BLOCKS_FAILED: "+ex);GetTree().Quit(1);}
    }
}
