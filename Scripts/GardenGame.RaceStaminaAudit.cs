using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --race-stamina-audit: short controlled races in the real window (ordinary race camera and HUD) that
// compare the Stamina bar, the OUT OF ENERGY state and the tired pose with the simulation.
// Generated athletes on the MORI_TEST_DIRECTORY profile only.
public partial class GardenGame
{
    private bool raceStaminaAuditStarted;
    private int raceStaminaAuditFrames;
    private void RunRaceStaminaAudit(){if(raceStaminaAuditStarted || ++raceStaminaAuditFrames<3)return;raceStaminaAuditStarted=true;AuditRaceStamina();}

    private async void AuditRaceStamina()
    {
        try
        {
            SetPhysicsProcess(false);
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            var log=new StringBuilder();int failures=0;
            void Line(string text){GD.Print("RACE_STAMINA_AUDIT: "+text);log.AppendLine(text);}
            void Check(bool ok,string text){Line((ok ? "PASS " : "FAIL ")+text);if(!ok)failures++;}
            async Task Frames(int count,StadiumSession session,bool advance=true)
            {
                for(int i=0;i<count;i++){if(advance)session.Step(1f/60,camera);UpdateUi();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            }
            async Task Shot(string name)
            {
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));
            }
            // Advances the simulation without drawing, as long as a condition holds (still the real session and view).
            void FastForward(StadiumSession session,Func<bool> until,float limit){for(float t=0;t<limit && !until() && !session.ResultsReady;t+=.1f)session.Step(.1f,camera);}
            ImportedChao Art(StadiumSession session)=>session.View!.Bodies[0].GetChildren().OfType<ImportedChao>().Single();
            string Stats(PetState p)=>$"{p.RunAbility}/{p.SwimAbility}/{p.FlyAbility}/{p.PowerAbility}/{p.StaminaAbility}/{p.LuckAbility}/{p.IntelligenceAbility}";

            // ---- 1. Untrained Chao, low garden Energy: full bar, steady drain, cheer, empty, crawl home ----
            {
                SetupStadiumDemo();
                pet.GardenEggs.Add(new(){Id="stadium-baby",Color="White",Hatched=true,Chao=new(){Name="Bean",Energy=40}});
                var baby=pet.GardenEggs.Single(e=>e.Id=="stadium-baby").Chao!;string before=Stats(baby);
                var session=stadium!;session.Start("stadium-baby","race-mushroom-forest-1");var race=session.Race!;var me=race.Entrants[0];
                Check(race!=null && me.Fatigue==me.Capacity && me.StaminaFraction==1,$"race starts with a full bar ({me.Fatigue:0.0}/{me.Capacity:0.0}) although garden Energy is {baby.Energy:0}");
                await Frames(90,session);await Shot("stamina-1-countdown");
                Check(race.Countdown>0 && me.Fatigue==me.Capacity,"no Stamina is spent during the countdown");
                await Frames(150,session);
                float last=me.Fatigue;bool monotonic=true;int tiredFrames=0,movingTired=0;
                FastForward(session,()=>me.StaminaFraction<.55f,200);await Frames(20,session);await Shot("stamina-2-half");
                Check(me.StaminaFraction is >.4f and <.56f && !me.OutOfEnergy,$"HUD bar shows the real share mid-race ({me.StaminaFraction:P0})");
                FastForward(session,()=>session.CanCheer,5);
                float paid=me.Fatigue;bool cheered=session.CanCheer;session.Cheer();
                Check(cheered && Math.Abs(paid-ChaoRace.CheerCost-me.Fatigue)<1e-3f && me.BoostRemaining>0,$"cheer spends {ChaoRace.CheerCost} Stamina at once and boosts ({paid:0.0} -> {me.Fatigue:0.0})");
                float calm=me.Speed;await Frames(24,session);await Shot("stamina-3-cheer");
                Check(me.Speed>calm*1.2f,$"the boost speeds up the current section pace ({calm:0.00} -> {me.Speed:0.00} m/s)");
                last=me.Fatigue;
                FastForward(session,()=>me.Winded,200);
                Check(me.Winded && me.Fatigue==0 && me.OutOfEnergy && me.BoostRemaining==0,$"the bar empties at {race.Time-3:0.0}s, {me.Distance/race.Course.Length:P0} of the course");
                float exhaustedPace=ChaoRace.Pace(me.Pet,RaceSurface.Run,0)*1.05f;
                for(int i=0;i<180;i++)
                {
                    await Frames(1,session);monotonic&=me.Fatigue<=last;last=me.Fatigue;
                    if(me.OutOfEnergy)tiredFrames++;
                    if(me.Action==RaceAction.Move && me.Traversal.Phase==RaceObstaclePhase.Run && !me.Traversal.OwnsMovement){movingTired++;var art=Art(session);if(i==120){var tangent=race.Course.Tangent(me.Distance);float slope=-Mathf.Atan2(tangent.Y,new Vector2(tangent.X,tangent.Z).Length());Check(Mathf.Abs(art.Rotation.X-slope-.24f)<.02f,$"the tired pose shows while exhausted (lean {art.Rotation.X-slope:0.00} rad over the slope)");}}
                }
                await Shot("stamina-4-empty");
                Check(monotonic && tiredFrames==180 && movingTired>0 && me.Fatigue==0 && me.Speed<=exhaustedPace && me.Speed>0,$"empty bar, OUT OF ENERGY and the exhausted pace hold every frame ({me.Speed:0.000} m/s)");
                float paidNow=me.Fatigue;session.Cheer();
                Check(!session.CanCheer && me.Fatigue==paidNow && me.BoostRemaining==0,"cheering an exhausted Chao does nothing");
                FastForward(session,()=>false,120);await Frames(30,session);await Shot("stamina-5-still-empty");
                Check(me.Winded && me.Fatigue==0 && me.Speed<=exhaustedPace,$"two minutes later the bar is still empty and the pace has not come back ({race.Time-3:0}s, {me.Distance/race.Course.Length:P0})");
                FastForward(session,()=>me.FinishedAt>=0,race.TimeLimit+10);
                Check(me.FinishedAt>0 && me.FinishedAt<race.TimeLimit && me.Fatigue==0,$"it crawls home with a real time {me.FinishedAt:0.0}s (limit {race.TimeLimit:0}s), place {me.Place}");
                FastForward(session,()=>session.ResultsReady,race.TimeLimit);await Frames(40,session);await Shot("stamina-6-results");
                var record=baby.Athletics.Results.GetValueOrDefault("race-mushroom-forest-1");
                Check(session.ResultsReady && record?.Entries==1 && Math.Abs((record?.BestSeconds ?? 0)-me.FinishedAt)<.01f,$"the result records the real finish time ({record?.BestSeconds:0.0}s)");
                Check(Stats(baby)==before,$"permanent stats unchanged ({before})");
                session.Leave();
            }
            // ---- 2. Trained Chao in water: cheer uses the swim pace; nothing changes after the finish ----
            {
                SetupStadiumDemo();var fern=pet.GardenEggs.Single(e=>e.Id=="stadium-fern").Chao!;string before=Stats(fern);
                var session=stadium!;session.Start("stadium-fern","race-crab-pool-1");var race=session.Race!;var me=race.Entrants[0];
                await Frames(10,session);FastForward(session,()=>me.Traversal.Phase==RaceObstaclePhase.Swim && !me.Traversal.OwnsMovement && session.CanCheer && me.Speed>.9f*ChaoRace.Pace(me.Pet,RaceSurface.Swim,me.StaminaFraction),40);
                float calm=me.Speed,paid=me.Fatigue;session.Cheer();await Frames(20,session);await Shot("stamina-7-swim-cheer");
                Check(me.Fatigue<paid-ChaoRace.CheerCost+1e-3f && me.Speed>calm*1.25f,$"cheer while swimming: {calm:0.00} -> {me.Speed:0.00} m/s on the swim pace, bar {paid:0.0} -> {me.Fatigue:0.0}");
                float last=me.Fatigue;bool monotonic=true;
                while(me.FinishedAt<0 && race.Time<120){session.Step(1f/60,camera);monotonic&=me.Fatigue<=last;last=me.Fatigue;}
                float kept=me.Fatigue;await Frames(120,session);await Shot("stamina-8-after-finish");
                Check(monotonic && me.FinishedAt>0 && me.Fatigue==kept && !me.OutOfEnergy,$"the bar only fell during the race and stays at {kept/me.Capacity:P0} after the finish");
                Check(Stats(fern)==before,"permanent stats unchanged");
                session.Leave();
            }
            // ---- 3. Medium Chao with a forced fall: falling, lying and getting up do not refill ----
            {
                SetupStadiumDemo();var session=stadium!;session.Start("stadium-pip","race-stump-valley-1");var race=session.Race!;var me=race.Entrants[0];
                FastForward(session,()=>race.Countdown<=0 && me.Distance>race.Course.Length*.1f && me.Traversal.Phase==RaceObstaclePhase.Run && !me.Traversal.OwnsMovement,60);
                race.Trip(me);float last=me.Fatigue;bool monotonic=true;
                for(int i=0;i<150;i++){await Frames(1,session);monotonic&=me.Fatigue<=last;last=me.Fatigue;if(i==70)await Shot("stamina-9-fall");}
                Check(monotonic && me.Action is RaceAction.Move or RaceAction.Rise,"a fall, lying and getting up spend but never refill Stamina");
                FastForward(session,()=>session.ResultsReady,race.TimeLimit);
                Check(race.Finished && race.Standings.Select(e=>e.Place).SequenceEqual(Enumerable.Range(1,8)),$"Pip: place {me.Place}, {me.FinishedAt:0.0}s, bar {(me.Winded ? "emptied" : (me.StaminaFraction).ToString("P0")+" left")}");
                session.Leave();
            }
            Line(failures==0 ? "RACE_STAMINA_AUDIT_OK" : "RACE_STAMINA_AUDIT_FAILED "+failures);
            File.WriteAllText(Path.Combine(directory,"race-stamina-audit.txt"),log.ToString());
            GetTree().Quit(failures==0 ? 0 : 1);
        }
        catch(Exception error){GD.PushError("RACE_STAMINA_AUDIT_FAILED: "+error);GetTree().Quit(1);}
    }
}
