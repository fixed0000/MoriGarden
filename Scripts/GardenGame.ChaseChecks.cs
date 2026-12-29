using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --chase-check: a butterfly by day and a firefly at night, the run after it, the leap and both ends of it, and every way
// to stop in the middle. --chase-review takes pictures of the moments.
public partial class GardenGame
{
    private bool chaseStarted;
    private void RunChaseCheck(){if(chaseStarted)return;chaseStarted=true;CheckChase();}
    private async void CheckChase()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool drawn=DisplayServer.GetName()!="headless",review=drawn && OS.GetCmdlineUserArgs().Contains("--chase-review");
            GetWindow().Title="MoriGarden — Isolated chase check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("CHASE: "+description);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            pet.GardenEggs.Clear();pet.GardenEggs.Add(new(){Id="run-a",Hatched=true,Color="Yellow",Tamagochi=new(){Name="Fern"}});pet.GardenEggs.Add(new(){Id="run-b",Hatched=true,Color="Blue",Tamagochi=new(){Name="Pip"}});
            var pets=new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!)).ToArray();
            void Fresh(){foreach(var p in pets){p.Run=600;p.Bond=90;p.Energy=p.Fullness=90;p.Joy=p.Fun=40;p.Curiosity=70;p.Initiative=500;}}
            Fresh();pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();SwitchZone(GardenZone.Expedition);GD.Seed(4);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;var chase=team.Chase;team.Discoveries.AutoScan=false;team.Gifts.Enabled=team.Birds.Enabled=team.Stars.Enabled=team.Fish.Enabled=false;
            void Clock(double seconds){pet.GardenSeconds=seconds;gardenSky.Advance(seconds,false);}
            void Gather(){player.Position=nav.Nearest(new(-3,0,11));team.Reposition(player.Position);}
            var fern=team.Members[1];
            GD.Print("CHASE_MOUTHS "+string.Join(", ",team.Members.Select(m=>$"{m.Pet.State.Name} born {ImportedTamagochi.MouthOf(m.Pet.Id,m.Pet.State)} has {((ImportedTamagochi)m.Art).Mouth} shown {((ImportedTamagochi)m.Art).MouthShown}")));
            async System.Threading.Tasks.Task<bool> Until(Func<bool> done,float seconds,Action? each=null)
            {for(int i=0;i<seconds*60;i++){team.Step(dt,player.Position,camera);each?.Invoke();if(done())return true;if(i%(drawn ? 1 : 90)==0)await Frames(1);}return false;}

            Check(MeadowChase.Playful(new PetState{Personality=new(){Energetic=80,Curious=60}})>MeadowChase.Playful(new PetState{Personality=new(){Energetic=-80,Curious=-60}})+.2f,"A lively Pet likes to chase much more than a calm one");
            Gather();Clock(262);Check(!await Until(()=>chase.Flyer!=null,70),"At dusk nothing flies by");
            Clock(60);Check(await Until(()=>chase.Flyer!=null,70) && !chase.Flyer!.Glows,"By day a butterfly comes by itself");
            Check(await Until(()=>chase.Runners.Count>0,40) || chase.Flyer==null,"Somebody may run after it, or it flies on");chase.End();

            // Whole chases, until both ends have been seen.
            var tired=team.Discoveries;int rounds=0,watched=0;float longest=0,run=0;double fun=0;bool ran=false,leapt=false;var walked=new List<float>();
            for(;rounds<14 && (chase.Caught==0 || chase.Missed==0 || watched==0);rounds++)
            {
                Fresh();Gather();await Until(()=>team.Members.All(m=>m.ReadyForDiscovery && !m.Busy),6);
                chase.AppearForCheck(player.Position);if(chase.Flyer==null)continue;
                chase.Join(fern);if(rounds%2==0)chase.Join(team.Members[2]);
                var before=fern.Body.Position;run=0;fun=fern.Pet.State.Fun;int ends=chase.Caught+chase.Missed;float time=0;
                bool over=await Until(()=>!team.Members.Any(m=>m.Play!=null),50,()=>{time+=dt;run+=ExpeditionCompanion.Flat(before,fern.Body.Position);before=fern.Body.Position;ran|=fern.MotionForCheck.GroundSpeed>2;leapt|=chase.Runners.Any(r=>r.Stage==MeadowChase.Stage.Leap);if(chase.Runners.Any(r=>r.Stage==MeadowChase.Stage.Watch))watched++;});
                if(!over)throw new Exception($"A chase never ended: {string.Join(", ",chase.Runners.Select(r=>r.Pet.Pet.State.Name+" "+r.Stage+" "+r.Pet.RouteDebug))}");
                longest=Mathf.Max(longest,time);walked.Add(run);GD.Print($"CHASE_ROUND {rounds}: {time:0.0} s, Fern ran {run:0.0} m, caught {chase.Caught}, missed {chase.Missed}, ends {chase.Caught+chase.Missed-ends}");
                await Until(()=>chase.Flyer==null,8);
            }
            Check(ran && leapt && walked.Max()>5,$"They run and leap: up to {walked.Max():0.0} m in {longest:0.0} s");
            Check(chase.Caught>0 && chase.Missed>0 && watched>0,$"Sometimes it sits down on the head and a friend watches ({chase.Caught}), sometimes it flies off ({chase.Missed})");
            Check(pets.Any(p=>p.History.Events.Count(e=>e.Source=="chase-butterfly")==1) && pets.All(p=>p.History.Events.Count(e=>e.Source=="chase-butterfly")<=1),"It is remembered, once for each Pet");
            Check(pets.Any(p=>p.Fun>42),"It was fun: "+string.Join(", ",pets.Select(p=>$"{p.Name} {p.Fun:0}")));
            Check(team.Members.All(m=>m.CancelConflicts==0 && m.PlanRefusals==0 && !ImportedTamagochi.ShowsFind(m.Art,m)),"No action is left behind");

            // Every way out in the middle of it.
            async System.Threading.Tasks.Task Start(){chase.End();Fresh();Gather();await Until(()=>team.Members.All(m=>m.ReadyForDiscovery && !m.Busy),6);for(int i=0;i<20 && chase.Flyer==null;i++)chase.AppearForCheck(player.Position);chase.Join(fern);await Until(()=>chase.Runners.Any(r=>r.Stage==MeadowChase.Stage.Run),4);}
            await Start();Check(fern.Play!=null && fern.Busy && fern.BusyWith=="chasing","A chasing Pet is busy");
            team.Command("Call",player.Position);await Until(()=>false,.1f);Check(fern.Play==null && fern.AnsweringCall && chase.Runners.Count==0,"The player's call ends the chase");
            await Start();team.Hold(fern);await Until(()=>false,.1f);Check(fern.Play==null && fern.Held && chase.Runners.All(r=>r.Pet!=fern),"A Pet that is picked up stops chasing; a friend may take over");fern.EndHeld(nav.Nearest(player.Position+Vector3.Right));
            await Start();fern.Pet.State.Energy=10;await Until(()=>false,.1f);Check(fern.Play==null,"A tired Pet gives up");
            await Start();player.Position=nav.Nearest(new(-30,0,14));await Until(()=>fern.Play==null,3);Check(fern.Play==null,"It does not lose the player over a butterfly");
            chase.End();Fresh();Gather();Clock(355);for(int i=0;i<20 && chase.Flyer==null;i++)chase.AppearForCheck(player.Position);Check(chase.Flyer!.Glows,"At night it is a firefly");
            if(review)
            {
                foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Visible=false;
                async System.Threading.Tasks.Task Shot(string name,Node3D at)
                {
                    player.Position=nav.Nearest(new(-3,0,11));
                    var middle=at.GlobalPosition+Vector3.Up*.32f;var side=at.GlobalBasis.Z.Normalized()*1.15f+at.GlobalBasis.X.Normalized()*.75f;camera.GlobalPosition=middle+side*(name.Contains("sit") ? .8f : 1)+Vector3.Up*.22f;camera.LookAt(middle+Vector3.Up*.06f);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.92f);
                }
                foreach(var (light,seconds) in new[]{("day",60d),("night",355d)})
                {
                    bool sat=false,flew=false;
                    for(int round=0;round<10 && !(sat && flew);round++)
                    {
                        chase.End();Fresh();Clock(seconds);Gather();await Until(()=>team.Members.All(m=>m.ReadyForDiscovery && !m.Busy),6);for(int i=0;i<20 && chase.Flyer==null;i++)chase.AppearForCheck(player.Position);
                        chase.Join(fern);chase.Join(team.Members[2]);
                        MeadowChase.Runner? Lead()=>chase.Runners.FirstOrDefault(r=>r.Stage is MeadowChase.Stage.Leap or MeadowChase.Stage.Hold or MeadowChase.Stage.Miss);
                        if(round==0){await Until(()=>chase.Runners.Any(r=>r.Stage==MeadowChase.Stage.Run && r.Time>1.6f),8);await Shot(light+"-1-run",fern.Art);}
                        await Until(()=>Lead() is {Stage:MeadowChase.Stage.Leap,Time:>.52f},40);if(round==0 && Lead() is {} up)await Shot(light+"-2-leap",up.Pet.Art);
                        await Until(()=>Lead() is {Stage:not MeadowChase.Stage.Leap},4);if(Lead() is not {} end)continue;
                        if(end.Stage==MeadowChase.Stage.Hold && !sat){sat=true;await Until(()=>end.Time>1.6f,3);await Shot(light+"-3-sit",end.Pet.Art);await Until(()=>end.Time>3.9f,3);await Shot(light+"-4-sit",end.Pet.Art);}
                        else if(end.Stage==MeadowChase.Stage.Miss && !flew){flew=true;await Until(()=>end.Time>2,3);await Shot(light+"-5-miss",end.Pet.Art);}
                    }
                }
            }
            GD.Print($"CHASE_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("CHASE_CHECK_FAILED: "+error);GD.Print("CHASE_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
