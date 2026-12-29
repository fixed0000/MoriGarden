using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --puddle-check: puddles grow and dry up in the hollows of the trails, Pets that like the wet jump in them, a friend
// comes along, and the running player splashes whoever stands beside. --puddle-review takes pictures.
public partial class GardenGame
{
    private bool puddlesStarted;
    private void RunPuddleCheck(){if(puddlesStarted)return;puddlesStarted=true;CheckPuddles();}
    private async void CheckPuddles()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool drawn=DisplayServer.GetName()!="headless",review=drawn && OS.GetCmdlineUserArgs().Contains("--puddle-review");
            GetWindow().Title="MoriGarden — Isolated puddle check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("PUDDLE: "+description);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            PetState Make(string name,int energetic,int swim)=>new(){Name=name,Personality=new(){Energetic=energetic},Swim=swim};
            string Id(PetState state,Func<float,bool> wanted){for(int i=0;;i++)if(wanted(MeadowRain.Liking("pool-"+state.Name+i,state)))return "pool-"+state.Name+i;}
            var lover=Make("Fern",40,500);var hater=Make("Pip",-20,0);string loverId=Id(lover,l=>l>.45f),haterId=Id(hater,l=>l<-.5f);
            pet.GardenEggs.Clear();pet.GardenEggs.Add(new(){Id=loverId,Hatched=true,Color="Yellow",Tamagochi=lover});pet.GardenEggs.Add(new(){Id=haterId,Hatched=true,Color="Blue",Tamagochi=hater});
            var pets=new[]{pet,lover,hater};void Fresh(){foreach(var p in pets){p.Run=400;p.Bond=90;p.Energy=p.Fullness=90;p.Joy=p.Fun=45;p.Curiosity=60;p.Initiative=500;}}
            Fresh();pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();SwitchZone(GardenZone.Expedition);GD.Seed(4);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;var play=team.Puddles;team.Discoveries.AutoScan=false;team.Chase.Enabled=team.Rain.Enabled=team.Gifts.Enabled=team.Birds.Enabled=team.Stars.Enabled=team.Fish.Enabled=false;var fern=team.Members[1];var pip=team.Members[2];
            void Clock(double seconds){pet.GardenSeconds=seconds;gardenSky.Advance(seconds,false);}
            async System.Threading.Tasks.Task<bool> Until(Func<bool> done,float seconds)
            {for(int i=0;i<seconds*60;i++){team.Step(dt,player.Position,camera);if(drawn)Clock(pet.GardenSeconds);if(done())return true;if(i%(drawn ? 1 : 90)==0)await Frames(1);}return false;}
            async System.Threading.Tasks.Task Shot(string name,Vector3 from,Vector3 to)
            {
                if(!review)return;camera.GlobalPosition=from;camera.LookAt(to);await Frames(2);camera.GlobalPosition=from;camera.LookAt(to);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.92f);
            }
            if(review)foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Visible=false;
            Clock(60);MeadowWeather.Clear();

            var places=MeadowPuddles.Places;Check(places.Count is >=18 and <=110 && places.All(p=>WindfallMeadow.RouteDistance(p.At)<1.2f && WindfallMeadow.Water.Depth(p.At)<=0),$"{places.Count} hollows, all on the trails and none in the river");
            Vector3 On(MeadowPuddles.Puddle p)=>new(p.At.X,WindfallMeadow.Height(p.At.X,p.At.Y),p.At.Y);
            Check(places.All(p=>MeadowPuddles.Size(p)==0 && MeadowPuddles.Under(On(p))==null),"They are dry in fine weather");
            float before=0;bool grows=true;MeadowWeather.Turn(MeadowWeather.Phase.Rain,60);for(int i=0;i<60*50;i++){MeadowWeather.Advance(dt);float size=MeadowPuddles.Size(places[0]);grows&=size>=before-.0001f;before=size;}
            Check(grows && places.All(p=>Mathf.Abs(MeadowPuddles.Size(p)-p.Radius)<.02f && MeadowPuddles.Under(On(p))!=null),"The rain fills them");
            // A big one near the entrance trail with room around it.
            var pool=places.Where(p=>p.At.DistanceTo(new(-4,10))<26 && nav.Safe(On(p))).OrderByDescending(p=>p.Radius).First();var home=On(pool);
            void Gather(){player.Position=nav.Nearest(home+new Vector3(1.6f,0,2.6f));team.Reposition(player.Position);}
            Gather();MeadowWeather.Turn(MeadowWeather.Phase.Clear,400);
            Check(MeadowPuddlePlay.Wish(loverId,lover)>.45f && MeadowPuddlePlay.Wish(haterId,hater)==0,$"Fern wants to ({MeadowPuddlePlay.Wish(loverId,lover):0.00}), Pip does not ({MeadowPuddlePlay.Wish(haterId,hater):0.00})");
            Check(await Until(()=>play.Runners.Any(r=>r.Pet==fern && r.Stage==MeadowPlay.Stage.Leap && r.Look>=1 && r.Time is >.45f and <.55f),70) && MeadowPuddles.Under(fern.Body.Position)!=null,"Fern runs to a puddle by itself and jumps in it");
            {var at=fern.Body.Position;await Shot("1-jump",at+fern.Body.GlobalBasis.Z.Normalized()*1.7f+fern.Body.GlobalBasis.X.Normalized()*.7f+Vector3.Up*.75f,at+Vector3.Up*.25f);}
            await Until(()=>play.Runners.Any(r=>r.Pet==fern && r.Stage==MeadowPlay.Stage.Leap && r.Time is >.74f and <.82f),4);{var at=fern.Body.Position;await Shot("2-splash",at+fern.Body.GlobalBasis.Z.Normalized()*1.7f+fern.Body.GlobalBasis.X.Normalized()*.7f+Vector3.Up*.75f,at+Vector3.Up*.25f);}
            await Shot("3-puddles",home+new Vector3(3.4f,2.3f,5),home);
            Check(await Until(()=>lover.History.Events.Any(e=>e.Source=="puddle-jump") && fern.Play==null,12) && play.Jumps>=3 && MeadowPuddles.Splashes>=play.Jumps,$"{play.Jumps} jumps, shakes itself and remembers it");
            Check(!hater.History.Events.Any(e=>e.Source=="puddle-jump"),"Pip keeps its feet dry");

            // Splashed by the player.
            play.Enabled=false;await Until(()=>team.Members.All(m=>m.Play==null),4);play.Enabled=true;
            async System.Threading.Tasks.Task<bool> Soak(ExpeditionCompanion who,string expected)
            {
                Fresh();if(!await Until(()=>!who.Busy && who.ReadyForDiscovery,40))return false; // it may be having a rest
                foreach(var other in team.Members.Where(m=>m!=who)){other.Body.Position=nav.Nearest(player.Position+new Vector3(other==pip ? .9f : -.9f,0,.6f));other.SetIntent(ExpeditionIntent.Observe,other.Body.Position,60);}
                who.Body.Position=Enumerable.Range(0,16).Select(i=>home+Vector3.Right.Rotated(Vector3.Up,i*Mathf.Tau/16)*.8f).Select(p=>new Vector3(p.X,nav.Height(p.X,p.Z),p.Z)).First(p=>nav.Safe(p));who.SetIntent(ExpeditionIntent.Observe,who.Body.Position,60);
                int soaked=play.Soaked;play.Splashed(home,null);return play.Soaked>soaked && await Until(()=>who.Play==expected,1);
            }
            Check(await Soak(pip,"shaking off water"),"Pip is splashed and shakes itself");await Until(()=>play.Runners.Any(r=>r.Pet==pip && r.Time>.8f),2);{var at=pip.Body.Position;await Shot("4-soaked",at+pip.Body.GlobalBasis.Z.Normalized()*1.6f+Vector3.Up*.7f,at+Vector3.Up*.25f);}
            await Until(()=>pip.Play==null,5);play.Enabled=false;await Until(()=>false,13);play.Enabled=true;Check(await Soak(fern,"laughing"),"Fern laughs about it");await Until(()=>fern.Play==null,5);

            // The player's own feet.
            Fresh();foreach(var m in team.Members)m.Body.Position=nav.Nearest(home+new Vector3(-3+m.Body.GetIndex()%3,0,-3.5f));int steps=MeadowPuddles.Splashes;player.Position=home+Vector3.Back*1.8f+Vector3.Up*.05f;
            for(int i=0;i<80;i++){MovePlayer(dt,Vector3.Forward);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);if(i==28)await Shot("5-player",home+new Vector3(2.4f,1.1f,1.6f),home+Vector3.Up*.5f);}
            Check(!drawn || MeadowPuddles.Splashes>steps,$"The player's steps splash too: {MeadowPuddles.Splashes-steps}");

            // Ways out.
            Fresh();Gather();for(int i=0;i<60*30;i++)MeadowWeather.Advance(dt);await Until(()=>play.Send(fern),12);Check(fern.Play!=null && fern.Busy,"Sent to a puddle again");
            team.Command("Call",player.Position);await Until(()=>false,.1f);Check(fern.Play==null && fern.AnsweringCall,"The player's call goes first");
            await Until(()=>play.Send(fern),20);player.Position=nav.Nearest(home+new Vector3(0,0,24));Check(await Until(()=>fern.Play==null,4),"It does not stay behind");
            Check(team.Members.All(m=>m.CancelConflicts==0 && m.PlanRefusals==0),"No action is left behind");
            for(int i=0;i<60*220;i++)MeadowWeather.Advance(dt);Check(places.All(p=>MeadowPuddles.Size(p)==0),"The sun dries them up");
            GD.Print($"PUDDLE_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("PUDDLE_CHECK_FAILED: "+error);GD.Print("PUDDLE_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
