using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --fish-check: a fish leaps out of the river and the Pets on the bank answer it; --fish-review keeps pictures.
public partial class GardenGame
{
    private bool fishStarted;
    private void RunFishCheck(){if(fishStarted)return;fishStarted=true;CheckFish();}
    private async void CheckFish()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool drawn=DisplayServer.GetName()!="headless",review=drawn && OS.GetCmdlineUserArgs().Contains("--fish-review");
            GetWindow().Title="MoriGarden — Isolated fish check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("FISH: "+description);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            PetState Someone(string name,int lively){var p=new TamagochiPersonality();p.Validate();p.Energetic=lively;return new(){Name=name,Personality=p};}
            pet.GardenEggs.Clear();pet.GardenEggs.Add(new(){Id="fish-a",Hatched=true,Color="Yellow",Tamagochi=Someone("Fern",95)});pet.GardenEggs.Add(new(){Id="fish-b",Hatched=true,Color="Blue",Tamagochi=Someone("Pip",-95)});
            void Fresh(){foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!))){p.Run=400;p.Bond=90;p.Energy=95;p.Fullness=90;p.Fun=40;}}
            Fresh();pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();SwitchZone(GardenZone.Expedition);GD.Seed(4);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;var fish=team.Fish;team.Discoveries.AutoScan=false;team.Plays=false;MeadowWeather.Clear();MeadowWind.Still();pet.GardenSeconds=60;gardenSky.Advance(60,false);
            if(review)foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Visible=false;
            var fern=team.Members.Single(m=>m.Pet.Id=="fish-a");var pip=team.Members.Single(m=>m.Pet.Id=="fish-b");bool slow=review;
            async System.Threading.Tasks.Task<bool> Until(float seconds,Func<bool> done)
            {for(int i=0;i<seconds*60;i++){if(done())return true;team.Step(dt,player.Position,camera);if(slow || i%60==0)await Frames(1);}return done();}
            async System.Threading.Tasks.Task Shot(string name,Vector3 from,Vector3 to)
            {
                if(!review)return;camera.GlobalPosition=from;camera.LookAt(to);await Frames(2);camera.GlobalPosition=from;camera.LookAt(to);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.92f);
            }
            // A dry place on the bank of the lake, close to deep water.
            Vector3 bank=default,lake=default;float best=99;
            for(float x=30;x<78;x+=1)for(float z=-68;z<30;z+=1)
            {
                if(WindfallMeadow.Water.Depth(new(x,z))<.45f)continue;
                for(int a=0;a<12;a++){var p=new Vector3(x,0,z)+Vector3.Right.Rotated(Vector3.Up,a*Mathf.Tau/12)*4;p.Y=nav.Height(p.X,p.Z);if(!WindfallMeadow.DryLand(new(p.X,p.Z)) || !nav.Safe(p))continue;float d=new Vector2(p.X,p.Z).DistanceTo(new(45,-40));if(d<best){best=d;bank=p;lake=new(x,WindfallMeadow.Water.LevelAt(new(x,z)),z);}}
            }
            Check(best<99,$"A bank at {bank.X:0}, {bank.Z:0}");var toward=(lake-bank) with{Y=0};toward=toward.Normalized();var side=toward.Cross(Vector3.Up);
            void Gather(){Fresh();player.Position=nav.Nearest(bank-toward*.6f+side*3.1f);team.Reposition(player.Position);foreach(var (m,i) in team.Members.Select((m,i)=>(m,i)))m.Body.Position=nav.Nearest(bank+side*(-1.1f+1.0f*i));}
            Check(MeadowFish.Kinds.All(MeadowFindArt.Has),"Two kinds of fish");Check(MeadowFish.Answer("fish-a",fern.Pet.State)==0 && MeadowFish.Answer("fish-b",pip.Pet.State)>0,"A lively Pet leaps, a quiet one does not");
            Check(!fish.Leap(new(-60,0,18)) && !fish.Leaping,"No fish on dry land");
            Gather();Check(await Until(12,()=>team.Members.All(m=>m.Play==null)),"Everybody is free");fish.Enabled=true;
            Check(fish.Leap(player.Position,toward) && !fish.Leap(player.Position,toward),"A fish leaps, one at a time");
            Check(WindfallMeadow.Water.Depth(new(fish.From.X,fish.From.Z))>.3f && WindfallMeadow.Water.Depth(new(fish.To.X,fish.To.Z))>.3f,"Out of deep water and back into it");
            float top=0;await Until(MeadowFish.Lasts*.42f,()=>{top=Mathf.Max(top,fish.At.Y-fish.From.Y);return false;});
            var across=(fish.To-fish.From).Normalized().Cross(Vector3.Up);if(across.Dot(bank-fish.From)<0)across=-across;await Shot("1-fish",fish.At+across*2.6f+Vector3.Up*.25f,fish.At-Vector3.Up*.12f);
            var behind=(fish.At-bank) with{Y=0};behind=behind.Normalized();await Shot("2-bank",bank-behind*2.7f+Vector3.Up*1.0f,fish.At-Vector3.Up*.5f);
            Check(await Until(2,()=>{top=Mathf.Max(top,fish.At.Y-fish.From.Y);return !fish.Leaping;}) && top is >.7f and <1f,$"It leaps {top:0.00} m high");await Until(.12f,()=>false);
            Check(fish.Runners.Count>=2,$"{fish.Runners.Count} Pets have seen it");await Shot("3-rings",bank-toward*2.6f+side*.4f+Vector3.Up*1.5f,fish.To);
            Check(await Until(6,()=>fish.Runners.Any(r=>r.Pet==pip && r.Stage is MeadowPlay.Stage.Tell or MeadowPlay.Stage.Miss && r.Time>.8f)),"Pip answers it");await Shot("4-answer",bank+toward*1.7f+Vector3.Up*.75f,bank+Vector3.Up*.3f);
            Check(await Until(8,()=>fish.Answers>=2 && team.Members.All(m=>m.Play==null)) && fern.Pet.State.History.Events.Any(e=>e.Source=="fish-leap") && ExpeditionJournal.Ways(fern.Pet.State.History).Contains("Leaps like a fish"),"Fern leaps like a fish and remembers it");
            Check(team.Members.All(m=>WindfallMeadow.Water.Depth(new(m.Body.Position.X,m.Body.Position.Z))<.05f),"Nobody has gone into the water for it");
            slow=false;int before=fish.Leaps;Check(await Until(90,()=>fish.Leaps>before+1),"By the water they leap by themselves");await Until(2,()=>!fish.Leaping);
            player.Position=nav.Nearest(new(-60,0,18));team.Reposition(player.Position);before=fish.Leaps;Check(!await Until(60,()=>fish.Leaps>before),"Far from the water nothing leaps");
            Gather();await Until(10,()=>team.Members.All(m=>m.Play==null));Check(fish.Leap(player.Position,toward),"Once more");await Until(.3f,()=>false);fish.End();await Frames(2);
            Check(!fish.Leaping && world.FindChild("LeapingFish",true,false)==null && fish.Runners.Count==0,"The end of a walk leaves nothing behind");
            GD.Print($"FISH_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("FISH_CHECK_FAILED: "+error);GD.Print("FISH_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
