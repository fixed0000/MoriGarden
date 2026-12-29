using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --wind-check: the front of a gust, the shared curve, leaves, three characters in the wind; --wind-review keeps pictures.
public partial class GardenGame
{
    private bool windStarted;
    private void RunWindCheck(){if(windStarted)return;windStarted=true;CheckWind();}
    private async void CheckWind()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool drawn=DisplayServer.GetName()!="headless",review=drawn && OS.GetCmdlineUserArgs().Contains("--wind-review");
            GetWindow().Title="MoriGarden — Isolated wind check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("WIND: "+description);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            PetState Make(string name,int energetic,int fly)=>new(){Name=name,Personality=new(){Energetic=energetic},Fly=fly};
            string Id(PetState state,Func<float,bool> wanted){for(int i=0;;i++)if(wanted(MeadowWindPlay.Liking("wind-"+state.Name+i,state)))return "wind-"+state.Name+i;}
            var lover=Make("Fern",40,500);var hater=Make("Pip",-20,0);string loverId=Id(lover,l=>l>.45f),haterId=Id(hater,l=>l<-.35f);
            pet.GardenEggs.Clear();pet.GardenEggs.Add(new(){Id=loverId,Hatched=true,Color="Yellow",Tamagochi=lover});pet.GardenEggs.Add(new(){Id=haterId,Hatched=true,Color="Blue",Tamagochi=hater});
            var pets=new[]{pet,lover,hater};void Fresh(){foreach(var p in pets){p.Run=400;p.Bond=90;p.Energy=p.Fullness=90;p.Joy=p.Fun=45;p.Curiosity=60;p.Initiative=500;}}
            Fresh();pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();SwitchZone(GardenZone.Expedition);GD.Seed(4);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;var wind=team.Wind;team.Discoveries.AutoScan=false;team.Plays=false;var fern=team.Members[1];var pip=team.Members[2];MeadowWeather.Clear();
            var home=nav.Nearest(new(-7,0,15));void Gather(){player.Position=home;team.Reposition(player.Position);foreach(var (m,i) in team.Members.Select((m,i)=>(m,i))){m.Body.Position=nav.Nearest(home+new Vector3(-1.6f+1.6f*i,0,-1.6f));m.Body.ResetPhysicsInterpolation();}}
            void Clock(double seconds){pet.GardenSeconds=seconds;gardenSky.Advance(seconds,false);}
            var leaves=world.FindChild("MeadowLeaves",true,false) as MeadowLeaves;
            async System.Threading.Tasks.Task<bool> Until(Func<bool> done,float seconds,Action? each=null)
            {for(int i=0;i<seconds*60;i++){team.Step(dt,player.Position,camera);if(drawn)Clock(pet.GardenSeconds);each?.Invoke();if(done())return true;if(i%(drawn ? 1 : 90)==0)await Frames(1);}return false;}
            async System.Threading.Tasks.Task Shot(string name,Vector3 from,Vector3 to)
            {
                if(!review)return;camera.GlobalPosition=from;camera.LookAt(to);await Frames(1);camera.GlobalPosition=from;camera.LookAt(to);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.92f);
            }
            async System.Threading.Tasks.Task Close(string name,Node3D art,float far=1){var middle=art.GlobalPosition+Vector3.Up*.34f;await Shot(name,middle+(art.GlobalBasis.Z.Normalized()*1.5f+art.GlobalBasis.X.Normalized()*.9f)*far+Vector3.Up*.30f*far,middle);}
            if(review)foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Visible=false;
            var wide=home+new Vector3(4,2.6f,8);var view=home+new Vector3(-2,1.2f,-8);

            // The front by itself.
            Clock(60);Gather();MeadowWind.Still();Check(MeadowWind.GustAt(home)==0 && MeadowWind.Breeze>0,"A light breeze, no gust");await Until(()=>false,1);await Shot("1-calm",wide,view);
            MeadowWind.Blow(home);float first=MeadowWind.GustAt(home);bool ahead=false;float most=0;await Until(()=>!MeadowWind.Blowing,20,()=>{float near=MeadowWind.GustAt(home-MeadowWind.Along*15),far=MeadowWind.GustAt(home+MeadowWind.Along*15);if(near>.6f && far==0)ahead=true;most=Mathf.Max(most,MeadowWind.GustAt(home));});
            Check(first==0 && ahead && most>.9f && MeadowWind.GustAt(home)==0,"The gust crosses the meadow as a front and is over");
            Check(team.Members.All(m=>m.Play==null),"A scene with one task is left in peace");
            int likes=0;for(int i=0;i<300;i++)if(MeadowWindPlay.Liking("w"+i,new PetState{Personality=new(){Energetic=i%200-100}})>=.12f)likes++;Check(likes is >80 and <240,$"Tastes differ: {likes} of 300 Pets love the wind");

            // Three characters.
            wind.Enabled=true;Fresh();Gather();MeadowWind.Blow(home);int rides=wind.Rides;
            Check(await Until(()=>fern.Play=="riding the wind",12),"The gust reaches Fern: it spreads its arms");await Until(()=>false,1.5f);
            Check(wind.Runners.First(r=>r.Pet==fern).Stage==MeadowPlay.Stage.Ride && (!drawn || leaves!.Flying>20),$"{(drawn ? leaves!.Flying : 0)} leaves fly past");await Close("2-ride",fern.Art);await Shot("3-gust",wide,view);
            Check(await Until(()=>pip.Play=="holding on in the wind",3),"Pip makes itself small");await Until(()=>false,1.2f);await Close("4-brace",pip.Art);await Shot("5-crowns",home+new Vector3(6,1.6f,10),home+new Vector3(-6,3.2f,-4));
            var start=fern.Body.Position;bool ran=await Until(()=>wind.Runners.Any(r=>r.Pet==fern && r.Stage==MeadowPlay.Stage.Leap && r.Time>.4f),12);var way=fern.Body.Position-start;
            Check(ran && wind.Runs>0 && way.Length()>2.5f && way.Normalized().Dot(MeadowWind.Along)>.6f,$"Fern runs {way.Length():0.0} m with the leaves and leaps");await Close("6-leap",fern.Art,1.2f);
            Check(await Until(()=>team.Members.All(m=>m.Play==null),20) && lover.History.Events.Any(e=>e.Source=="wind-ride") && hater.History.Events.Any(e=>e.Source=="wind-brace") && pet.Expedition.Moments.ContainsKey("wind"),"They remember it, and the journal has a stamp");
            // Ways out.
            await Until(()=>!MeadowWind.Blowing,20);await Until(()=>false,95);Fresh();Gather();MeadowWind.Still();MeadowWind.Blow(home);Check(await Until(()=>fern.Play!=null,14),"Another gust");
            team.Command("Call",player.Position);await Until(()=>false,.1f);Check(team.Members.All(m=>m.Play==null) && fern.AnsweringCall,"The player's call goes before the wind");
            MeadowWind.Still();MeadowWind.Enter(false,3);Check(MeadowWind.At(home)==0,"Other places have no wind");MeadowWind.Enter(true,3);
            float waited=0;await Until(()=>MeadowWind.Blowing,60,()=>waited+=dt);Check(waited is >15 and <35,$"The first gust comes by itself after {waited:0} s");
            Check(team.Members.All(m=>m.CancelConflicts==0 && m.PlanRefusals==0),"No action is left behind");
            if(review)
            {
                // The flame leans with the gust.
                Clock(355);var fire=team.Discoveries.Fires[0];var at=fire.GlobalPosition;player.Position=nav.Nearest(at+new Vector3(3,0,2));fire.Light();MeadowWind.Still();await Until(()=>false,3);var beside=MeadowWind.Along.Rotated(Vector3.Up,Mathf.Pi/2);
                await Shot("7-fire",at+beside*2.6f+Vector3.Up*.9f,at+Vector3.Up*.45f);MeadowWind.Blow(at);await Until(()=>MeadowWind.GustAt(at)>.8f,20);await Until(()=>false,.8f);await Shot("8-fire-gust",at+beside*2.6f+Vector3.Up*.9f,at+Vector3.Up*.45f);
            }
            GD.Print($"WIND_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("WIND_CHECK_FAILED: "+error);GD.Print("WIND_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
