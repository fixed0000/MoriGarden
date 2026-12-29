using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --star-check: a star falls on a clear night, one Pet makes a wish and another one jumps to catch it; --star-review keeps pictures.
public partial class GardenGame
{
    private bool starsStarted;
    private void RunStarCheck(){if(starsStarted)return;starsStarted=true;CheckStars();}
    private async void CheckStars()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool drawn=DisplayServer.GetName()!="headless",review=drawn && OS.GetCmdlineUserArgs().Contains("--star-review");
            GetWindow().Title="MoriGarden — Isolated star check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("STAR: "+description);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            PetState Someone(string name,int lively){var p=new TamagochiPersonality();p.Validate();p.Energetic=lively;return new(){Name=name,Personality=p};}
            pet.GardenEggs.Clear();pet.GardenEggs.Add(new(){Id="star-a",Hatched=true,Color="Yellow",Tamagochi=Someone("Fern",95)});pet.GardenEggs.Add(new(){Id="star-b",Hatched=true,Color="Blue",Tamagochi=Someone("Pip",-95)});
            void Fresh(){foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!))){p.Run=400;p.Bond=90;p.Energy=95;p.Fullness=90;p.Fun=40;}}
            Fresh();pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();SwitchZone(GardenZone.Expedition);GD.Seed(4);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;var stars=team.Stars;team.Discoveries.AutoScan=false;team.Plays=false;MeadowWeather.Clear();MeadowWind.Still();
            if(review)foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Visible=false;
            void Clock(double seconds){pet.GardenSeconds=seconds;gardenSky.Advance(seconds,false);}
            var fern=team.Members.Single(m=>m.Pet.Id=="star-a");var pip=team.Members.Single(m=>m.Pet.Id=="star-b");bool slow=review;
            async System.Threading.Tasks.Task<bool> Until(float seconds,Func<bool> done)
            {for(int i=0;i<seconds*60;i++){if(done())return true;team.Step(dt,player.Position,camera);if(slow || i%60==0)await Frames(1);}return done();}
            async System.Threading.Tasks.Task Shot(string name,Vector3 from,Vector3 to)
            {
                if(!review)return;camera.GlobalPosition=from;camera.LookAt(to);await Frames(2);camera.GlobalPosition=from;camera.LookAt(to);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.92f);
            }
            var home=nav.Nearest(new(1,0,20));var north=new Vector3(.2f,0,-1).Normalized();
            void Gather(){Fresh();player.Position=home+new Vector3(3,0,1);team.Reposition(home);foreach(var (m,i) in team.Members.Select((m,i)=>(m,i)))m.Body.Position=nav.Nearest(home+new Vector3(-1.1f+1.1f*i,0,-.6f+.2f*(i%2)));}
            Check(MeadowStars.Dreams("star-b",pip.Pet.State) && !MeadowStars.Dreams("star-a",fern.Pet.State),"A quiet Pet dreams, a lively one does not");
            Clock(355);Gather();Check(MeadowStars.Clear && !stars.Falling,"A clear night");
            Check(await Until(12,()=>team.Members.All(m=>m.Play==null)),"Everybody is free");stars.Enabled=true;
            var eye=home+new Vector3(-.2f,.55f,3.4f);camera.GlobalPosition=eye;camera.LookAt(eye+north+Vector3.Up*.22f);
            Check(stars.Fall(player.Position,north) && stars.Falling && stars.Head.Y>40 && !stars.Fall(player.Position,north),"A star falls, one at a time");
            float high=stars.Head.Y;await Until(.72f,()=>false);Check(stars.Head.Y<high-8,$"It comes down: {high:0} m, {stars.Head.Y:0} m");await Shot("1-star",eye,eye+north+Vector3.Up*.22f);
            Check(stars.Runners.Count>=2 && team.Members.Count(m=>m.Play!=null)==stars.Runners.Count,$"{stars.Runners.Count} Pets look up");
            await Until(1.0f,()=>false);Check(!stars.Falling || world.FindChild("FallingStar",true,false)!=null,"It is a thing in the sky");
            Check(await Until(3,()=>stars.Runners.Any(r=>r.Pet==pip && r.Stage==MeadowPlay.Stage.Tell && r.Time>1.3f)),"Pip makes a wish");var look=pip.Body.Position;
            await Shot("2-wish",look+pip.Art.GlobalBasis.Z.Normalized()*1.3f+Vector3.Up*.5f+pip.Art.GlobalBasis.X.Normalized()*.35f,look+Vector3.Up*.33f);
            Check(await Until(8,()=>stars.Jumps>0) && await Until(6,()=>team.Members.All(m=>m.Play==null)),"Fern jumps and wonders where it went");
            Check(pip.Pet.State.History.Events.Any(e=>e.Source=="star-wish") && fern.Pet.State.History.Events.Any(e=>e.Source=="star-catch") && fern.Pet.State.Fun>40,"Both will remember it");
            Check(ExpeditionJournal.Ways(pip.Pet.State.History).Contains("Wishes on falling stars"),"The journal knows it");
            Check(await Until(3,()=>!stars.Falling),"The star has gone out");await Frames(2);Check(world.FindChild("FallingStar",true,false)==null,"Nothing is left of it");
            // By itself: only on a clear night.
            slow=false;int before=stars.Fallen;Check(await Until(100,()=>stars.Fallen>before),"On a clear night they fall by themselves");await Until(12,()=>!stars.Falling);
            Clock(60);before=stars.Fallen;Check(!await Until(120,()=>stars.Fallen>before),"Never by day");Clock(355);
            Gather();await Until(10,()=>team.Members.All(m=>m.Play==null));stars.Fall(player.Position,north);await Until(.8f,()=>false);stars.End();
            Check(!stars.Falling && stars.Runners.Count==0 && team.Members.All(m=>m.Play==null),"The end of a walk leaves nothing behind");
            GD.Print($"STAR_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("STAR_CHECK_FAILED: "+error);GD.Print("STAR_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
