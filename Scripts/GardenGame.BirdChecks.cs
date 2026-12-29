using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --bird-check: a flock lands, pecks and flies up; one Pet runs at it, another steals up and gets a visit; --bird-review keeps pictures.
public partial class GardenGame
{
    private bool birdsStarted;
    private void RunBirdCheck(){if(birdsStarted)return;birdsStarted=true;CheckBirds();}
    private async void CheckBirds()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool drawn=DisplayServer.GetName()!="headless",review=drawn && OS.GetCmdlineUserArgs().Contains("--bird-review");
            GetWindow().Title="MoriGarden — Isolated bird check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("BIRD: "+description);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            TamagochiPersonality Someone(int lively){var p=new TamagochiPersonality();p.Validate();p.Energetic=lively;return p;}
            pet.GardenEggs.Clear();pet.GardenEggs.Add(new(){Id="bird-a",Hatched=true,Color="Yellow",Tamagochi=new(){Name="Fern",Personality=Someone(95)}});pet.GardenEggs.Add(new(){Id="bird-b",Hatched=true,Color="Blue",Tamagochi=new(){Name="Pip",Personality=Someone(-95)}});
            void Fresh(){foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!))){p.Run=600;p.Bond=90;p.Energy=95;p.Fullness=90;p.Fun=40;}}
            Fresh();pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();SwitchZone(GardenZone.Expedition);GD.Seed(4);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;var birds=team.Birds;team.Discoveries.AutoScan=false;team.Plays=false;MeadowWeather.Clear();MeadowWind.Still();
            if(review)foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Visible=false;
            void Clock(double seconds){pet.GardenSeconds=seconds;gardenSky.Advance(seconds,false);}Clock(60);
            var fern=team.Members.Single(m=>m.Pet.Id=="bird-a");var pip=team.Members.Single(m=>m.Pet.Id=="bird-b");bool slow=review;ExpeditionCompanion? free=null;
            async System.Threading.Tasks.Task<bool> Until(float seconds,Func<bool> done)
            {for(int i=0;i<seconds*60;i++){if(done())return true;if(free!=null && i%60==0)foreach(var m in team.Members)if(m!=free && !m.Busy)m.SetIntent(ExpeditionIntent.Observe,m.Body.Position,3); /* the others stay where they are */ team.Step(dt,player.Position,camera);if(i%(slow ? 1 : 6)==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}return done();}
            async System.Threading.Tasks.Task Shot(string name,Vector3 from,Vector3 to)
            {
                if(!review)return;camera.GlobalPosition=from;camera.LookAt(to);await Frames(2);camera.GlobalPosition=from;camera.LookAt(to);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.92f);
            }
            var home=nav.Nearest(new(1,0,20));var field=nav.Nearest(home+new Vector3(-1,0,-7.5f));
            void Gather(){Fresh();player.Position=home;team.Reposition(home);foreach(var (m,i) in team.Members.Select((m,i)=>(m,i)))m.Body.Position=nav.Nearest(home+new Vector3(-1.3f+1.3f*i,0,-.9f));}
            Check(MeadowBirds.Kinds.All(k=>MeadowFindArt.Has(k) && MeadowFindArt.Has(k+"-wing-l") && MeadowFindArt.Has(k+"-wing-r")),"Three kinds of birds with wings");
            Gather();Check(birds.Land(field) && birds.Flock.Count is >=5 and <=7 && birds.Flock.All(b=>b.At.Y>field.Y+4),"A flock comes from above");
            await Until(1.7f,()=>false);await Shot("1-coming",field+new Vector3(1.4f,.9f,2.6f),field+Vector3.Up*.9f);
            Check(await Until(6,()=>birds.Flock.All(b=>b.Mood==MeadowBirds.Mood.Ground)) && birds.Flock.All(b=>Mathf.Abs(b.At.Y-nav.Height(b.At.X,b.At.Z))<.06f),"They sit on the ground");
            float hopped=0;var was=birds.Flock.Select(b=>b.At).ToArray();await Until(6,()=>false);hopped=birds.Flock.Select((b,i)=>ExpeditionCompanion.Flat(b.At,was[i])).Max();
            Check(birds.Sitting && hopped is >.1f and <2.4f,$"They hop about: {hopped:0.00} m");await Shot("2-ground",field+new Vector3(.7f,.45f,1.6f),field+Vector3.Up*.05f);
            // The player walks up to them.
            player.Position=nav.Nearest(field+new Vector3(0,0,2.0f));Check(await Until(1,()=>birds.Flock.All(b=>b.Mood==MeadowBirds.Mood.Up)),"Too near: up they go");
            await Until(.75f,()=>false);await Shot("3-up",field+new Vector3(.6f,.6f,3.0f),field+new Vector3(0,1.0f,-1.2f));Check(await Until(8,()=>birds.Flock.Count==0),"And away");
            // A lively one runs right into them.
            Check(MeadowBirds.Wild("bird-a",fern.Pet.State)>MeadowBirds.Wild("bird-a",pip.Pet.State)+.3f,"A lively Pet is wilder than a quiet one");
            free=fern;Gather();Check(birds.Land(field) && await Until(8,()=>birds.Flock.All(b=>b.Mood==MeadowBirds.Mood.Ground)) && await Until(20,()=>fern.Play==null && birds.Join(fern,true)),"Fern has seen them");
            int startled=birds.Startled;float ran=0;bool flew=await Until(12,()=>{ran=Mathf.Max(ran,fern.MotionForCheck.GroundSpeed);return birds.Startled>startled;});Check(flew && ExpeditionCompanion.Flat(fern.Body.Position,birds.Spot)<2.2f,$"It runs at them (startled {flew}; {string.Join(", ",team.Members.Select(m=>$"{m.Pet.State.Name} {ExpeditionCompanion.Flat(m.Body.Position,birds.Spot):0.0} m {m.Play} {m.Intent}"))}; {string.Join(", ",birds.Runners.Select(r=>r.Stage+" "+r.Time))})");
            await Until(.45f,()=>false);await Shot("4-rush",field+new Vector3(2.0f,.8f,2.0f),field+new Vector3(0,.55f,-.2f));
            Check(await Until(9,()=>fern.Play==null) && fern.Pet.State.History.Events.Any(e=>e.Source=="birds-rush") && fern.Pet.State.Fun>44,"What fun!");await Until(8,()=>birds.Flock.Count==0);
            // A quiet one watches, and one bird comes nearer.
            free=pip;Gather();birds.BoldForCheck=true;Check(birds.Land(field) && await Until(8,()=>birds.Flock.All(b=>b.Mood==MeadowBirds.Mood.Ground)) && await Until(20,()=>pip.Play==null && birds.Join(pip,false)),"Pip has seen them too");
            startled=birds.Startled;float fastest=0;Check(await Until(18,()=>{if(birds.Runners.Any(r=>r.Pet==pip && r.Stage==MeadowPlay.Stage.Creep))fastest=Mathf.Max(fastest,pip.MotionForCheck.GroundSpeed);return birds.Runners.Any(r=>r.Pet==pip && r.Stage==MeadowPlay.Stage.Watch);}) && birds.Startled==startled,"It steals up and nobody flies away");
            Check(fastest>.3f && fastest<ran*.75f && !pip.Tiptoe,$"On tiptoe: {fastest:0.00} m/s, the other one ran {ran:0.00} m/s");await Until(1.2f,()=>false);
            var side=(field-pip.Body.Position) with{Y=0};side=side.Normalized().Rotated(Vector3.Up,1.2f);await Shot("5-watch",pip.Body.Position+side*1.5f+Vector3.Up*.5f,pip.Body.Position.Lerp(field,.3f)+Vector3.Up*.15f);
            Check(await Until(14,()=>birds.Friends==1),"One of them hops up to it");await Until(1.2f,()=>false);await Shot("6-friend",pip.Body.Position+side*1.15f+Vector3.Up*.38f,pip.Body.Position.Lerp(field,.15f)+Vector3.Up*.17f);
            Check(await Until(8,()=>pip.Play==null) && pip.Pet.State.History.Events.Any(e=>e.Source=="birds-friend"),"Pip will not forget it");
            // Night, rain and wind.
            slow=false;free=null;Clock(355);Check(await Until(12,()=>birds.Flock.Count==0),"They leave when it gets dark");birds.Enabled=true;Check(!await Until(100,()=>birds.Flock.Count>0),"No birds at night");
            Clock(60);Gather();Check(await Until(160,()=>birds.Flock.Count>0),"By day they come by themselves");
            Check(await Until(8,()=>birds.Sitting) || birds.Startled>startled,"And sit down");birds.End();Check(birds.Flock.Count==0 && team.Members.All(m=>!m.Tiptoe),"The end of a walk leaves nothing behind");
            GD.Print($"BIRD_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("BIRD_CHECK_FAILED: "+error);GD.Print("BIRD_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
