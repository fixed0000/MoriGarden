using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --rain-check: the weather goes round, a Pet that loves rain dances in it and one that hates it waits under a tree,
// thunder frightens the timid, and the rainbow is looked at by all. --rain-review takes pictures.
public partial class GardenGame
{
    private bool rainStarted;
    private void RunRainCheck(){if(rainStarted)return;rainStarted=true;CheckRain();}
    private async void CheckRain()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool drawn=DisplayServer.GetName()!="headless",review=drawn && OS.GetCmdlineUserArgs().Contains("--rain-review");
            GetWindow().Title="MoriGarden — Isolated rain check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("RAIN: "+description);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            // Three characters: one for the rain, one against it, one that is afraid of thunder.
            PetState Make(string name,int energetic,int swim)=>new(){Name=name,Personality=new(){Energetic=energetic},Swim=swim};
            string Id(PetState state,Func<float,bool> wanted){for(int i=0;;i++)if(wanted(MeadowRain.Liking("rain-"+state.Name+i,state)))return "rain-"+state.Name+i;}
            var lover=Make("Fern",40,500);var hater=Make("Pip",-20,0);string loverId=Id(lover,l=>l>.45f),haterId=Id(hater,l=>l<-.35f);
            pet.GardenEggs.Clear();pet.GardenEggs.Add(new(){Id=loverId,Hatched=true,Color="Yellow",Tamagochi=lover});pet.GardenEggs.Add(new(){Id=haterId,Hatched=true,Color="Blue",Tamagochi=hater});
            var pets=new[]{pet,lover,hater};void Fresh(){foreach(var p in pets){p.Run=400;p.Bond=90;p.Energy=p.Fullness=90;p.Joy=p.Fun=45;p.Curiosity=60;p.Initiative=500;}}
            Fresh();pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();SwitchZone(GardenZone.Expedition);GD.Seed(4);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;var rain=team.Rain;team.Discoveries.AutoScan=false;team.Gifts.Enabled=team.Birds.Enabled=team.Stars.Enabled=team.Fish.Enabled=false;var fern=team.Members[1];var pip=team.Members[2];
            void Clock(double seconds){pet.GardenSeconds=seconds;gardenSky.Advance(seconds,false);}
            // An open place near the forest with trees within reach.
            var home=Vector3.Zero;float worth=0;
            for(float x=-40;x<=-14;x+=2)for(float z=-6;z<=22;z+=2){var at=new Vector2(x,z);int near=WindfallMeadow.Trees.Count(t=>t.At.DistanceTo(at)<7);float gap=WindfallMeadow.Trees.Min(t=>t.At.DistanceTo(at));if(gap>3 && near>=2 && near+gap>worth && nav.Safe(new(x,nav.Height(x,z),z))){worth=near+gap;home=nav.Nearest(new(x,0,z));}}
            GD.Print($"RAIN_HOME {home} worth {worth}");
            void Gather(){player.Position=home;team.Reposition(player.Position);}
            async System.Threading.Tasks.Task<bool> Until(Func<bool> done,float seconds,Action? each=null)
            {for(int i=0;i<seconds*60;i++){team.Step(dt,player.Position,camera);if(drawn)Clock(pet.GardenSeconds);each?.Invoke();if(done())return true;if(i%(drawn ? 1 : 90)==0)await Frames(1);}return false;}
            async System.Threading.Tasks.Task Shot(string name,Vector3 from,Vector3 to)
            {
                if(!review)return;camera.GlobalPosition=from;camera.LookAt(to);await Frames(2);camera.GlobalPosition=from;camera.LookAt(to);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.92f);
            }
            async System.Threading.Tasks.Task Close(string name,Node3D art,float far=1){var middle=art.GlobalPosition+Vector3.Up*.34f;await Shot(name,middle+(art.GlobalBasis.Z.Normalized()*1.5f+art.GlobalBasis.X.Normalized()*.8f)*far+Vector3.Up*.30f*far,middle);}
            if(review)foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Visible=false;

            // The weather by itself.
            Clock(60);MeadowWeather.Clear();var seen=new HashSet<MeadowWeather.Phase>();float most=0,arch=0,wettest=0;MeadowWeather.Turn(MeadowWeather.Phase.Clear,1);
            for(int i=0;i<60*400;i++){MeadowWeather.Advance(dt);seen.Add(MeadowWeather.Now);most=Mathf.Max(most,MeadowWeather.Rain);arch=Mathf.Max(arch,MeadowWeather.Rainbow);wettest=Mathf.Max(wettest,MeadowWeather.Wet);}
            Check(seen.Count==4 && most==1 && wettest==1 && arch==1 && MeadowWeather.Rain==0 && MeadowWeather.Rainbow==0,"Clear, clouds, a shower, a rainbow, and clear again");
            int likes=0;for(int i=0;i<300;i++)if(MeadowRain.Liking("r"+i,new PetState{Personality=new(){Energetic=i%200-100}})>=0)likes++;Check(likes is >90 and <240,$"Tastes differ: {likes} of 300 Pets like the rain");

            // A shower with all three.
            MeadowWeather.Clear();Gather();await Shot("1-clear",home+new Vector3(4,2.4f,7),home+new Vector3(-2,1.6f,-6));MeadowWeather.Turn(MeadowWeather.Phase.Gathering,8);
            await Until(()=>MeadowWeather.Now==MeadowWeather.Phase.Rain,20);await Shot("2-clouds",home+new Vector3(4,2.4f,7),home+new Vector3(-2,1.6f,-6));MeadowWeather.Turn(MeadowWeather.Phase.Rain,75);
            bool danced=await Until(()=>rain.Runners.Any(r=>r.Pet==fern && r.Stage==MeadowPlay.Stage.Dance && r.Time>.75f),25);Check(danced,"Fern looks up and dances in the rain");await Close("3-dance",fern.Art);
            bool dry=await Until(()=>rain.Runners.Any(r=>r.Pet==pip && r.Stage==MeadowPlay.Stage.Shelter && r.Time>2),30);float trunk=WindfallMeadow.Trees.Min(t=>t.At.DistanceTo(new(pip.Body.Position.X,pip.Body.Position.Z)));
            Check(dry && trunk<1.6f,$"Pip waits {trunk:0.0} m from a trunk");await Close("4-shelter",pip.Art,1.5f);
            await Shot("5-rain",player.Position+new Vector3(2.5f,2.2f,6),player.Position+new Vector3(-1,.4f,-2));await Shot("6-puddles",new(-2,1.7f,16),new(-6,0,8));
            Check(team.Chase.Flyer==null,"No butterfly flies in the rain");
            pet.Personality=new(){Energetic=-60};pet.Bond=20;pet.Aggressiveness=-80;bool scared=TamagochiFindReactions.Temper(pet).Timid>.30f;await Until(()=>team.Members[0].Play==null,20);
            for(int i=0;i<4 && !rain.Runners.Any(r=>r.Stage==MeadowPlay.Stage.Fright);i++){MeadowWeather.Thunder();await Until(()=>rain.Runners.Any(r=>r.Stage==MeadowPlay.Stage.Fright && r.Time>1.4f),2);}
            Check(!scared || rain.Runners.Any(r=>r.Stage==MeadowPlay.Stage.Fright),$"Thunder frightens the timid: {string.Join(", ",rain.Runners.Where(r=>r.Stage==MeadowPlay.Stage.Fright).Select(r=>r.Pet.Pet.State.Name))}");
            if(rain.Runners.FirstOrDefault(r=>r.Stage==MeadowPlay.Stage.Fright) is {} fright)await Close("7-thunder",fright.Pet.Art);
            // It stops.
            await Until(()=>rain.Runners.Any(r=>r.Pet==pip && r.Stage==MeadowPlay.Stage.Shelter),30);MeadowWeather.Turn(MeadowWeather.Phase.Clearing,18);
            Check(await Until(()=>pip.Play!="sheltering",25),"Pip comes out when it is over");
            Check(await Until(()=>rain.Runners.Any(r=>r.Stage==MeadowPlay.Stage.Rainbow && r.Time>2),30),"They look at the rainbow");
            {var way=GardenSky.RainbowDirection(GardenSky.SunDirection);var who=rain.Runners.First(r=>r.Stage==MeadowPlay.Stage.Rainbow).Pet.Art.GlobalPosition;var flat=new Vector3(way.X,0,way.Z).Normalized();await Shot("8-rainbow",who-flat*3.2f+Vector3.Up*.9f,who+flat*6+Vector3.Up*2.6f);await Shot("9-rainbow-wide",(home+Vector3.Up*3)-flat*4,(home+Vector3.Up*3)+flat*10+Vector3.Up*4.6f);}
            await Until(()=>team.Members.All(m=>m.Play==null),20);
            Check(pets.Count(p=>p.History.Events.Any(e=>e.Source=="rainbow"))>=2 && lover.History.Events.Any(e=>e.Source=="rain-dance") && hater.History.Events.Any(e=>e.Source=="rain-shelter"),$"They remember it; {rain.Dances} dances, {rain.Shelters} shelters, {rain.Arches} looked at the rainbow");
            Check(team.Members.All(m=>m.CancelConflicts==0 && m.PlanRefusals==0),"No action is left behind");

            // Where it is dry.
            RainCover.Gather(world);Check(WindfallMeadow.Trees.All(t=>RainCover.Over(new(t.At.X,WindfallMeadow.Height(t.At.X,t.At.Y)+.3f,t.At.Y))),$"Under every tree the drops stop ({RainCover.All.Count} covers)");
            Check(team.Discoveries.Fires.Length>=3 && team.Discoveries.Fires.All(f=>RainCover.Over(f.GlobalPosition+Vector3.Up*.6f) && f.FindChild("CampCloth",true,false)!=null),"Every fire burns under a cloth");
            Check(!RainCover.Over(new(0,1,14)) && !RainCover.Over(team.Discoveries.Fires[0].GlobalPosition+Vector3.Up*4),"In the open it rains, and it rains on the cloth");
            // Every way out.
            Fresh();Gather();MeadowWeather.Clear();MeadowWeather.Turn(MeadowWeather.Phase.Rain,200);await Until(()=>fern.Play!=null && pip.Play!=null,40);
            Check(fern.Play=="enjoying the rain" && pip.Play=="sheltering" && pip.Busy,"A new shower starts it again");
            team.Command("Call",player.Position);await Until(()=>false,.1f);Check(fern.Play==null && pip.Play==null && pip.AnsweringCall,"The player's call goes before the rain");
            await Until(()=>pip.Play!=null,40);player.Position=nav.Nearest(new(-5,0,10));Check(await Until(()=>pip.Play==null,3),"Nobody stays behind under a tree");
            if(review){Fresh();player.Position=nav.Nearest(new(-7,0,15));team.Reposition(player.Position);MeadowWeather.Clear();Clock(355);MeadowWeather.Turn(MeadowWeather.Phase.Rain,200);foreach(var fire in team.Discoveries.Fires)fire.Light();await Until(()=>MeadowWeather.Rain==1 && fern.Play!=null,25);await Shot("a-night",new(-5,1.9f,20.5f),new(-10,.4f,15));Clock(60);}
            SwitchZone(GardenZone.Lobby);Check(MeadowWeather.Rain==0 && MeadowWeather.Cloud==0 && MeadowWeather.Wet==0,"It rains only on the meadow");
            GD.Print($"RAIN_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("RAIN_CHECK_FAILED: "+error);GD.Print("RAIN_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
