using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --night-check: after sunset the shining finds light up, bees and butterflies are gone, the Pets notice what shines and
// the timid ones stay close. --night-review takes the same places at noon, at dusk and at night.
public partial class GardenGame
{
    private bool nightStarted;
    private void RunNightCheck(){if(nightStarted)return;nightStarted=true;CheckNight();}
    private async void CheckNight()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool drawn=DisplayServer.GetName()!="headless",review=drawn && OS.GetCmdlineUserArgs().Contains("--night-review");
            GetWindow().Title="MoriGarden — Isolated night check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("NIGHT: "+description);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            pet.GardenEggs.Clear();pet.GardenEggs.Add(new(){Id="night-a",Hatched=true,Color="Yellow",Tamagochi=new(){Name="Fern"}});pet.GardenEggs.Add(new(){Id="night-b",Hatched=true,Color="Blue",Tamagochi=new(){Name="Pip"}});
            foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!))){p.Run=400;p.Bond=90;p.Energy=p.Fullness=90;p.Joy=p.Fun=70;p.Curiosity=70;p.Initiative=500;}
            pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();SwitchZone(GardenZone.Expedition);GD.Seed(4);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var finds=team.Discoveries;var nav=team.Navigation;finds.AutoScan=false;
            void Clock(double seconds){pet.GardenSeconds=seconds;gardenSky.Advance(seconds,false);}
            // 60 s is midday, 262 s sunset, 355 s the middle of the night.
            Clock(60);Check(MeadowNight.Dark==0 && !MeadowNight.IsNight,"Noon is bright");
            Clock(355);Check(MeadowNight.Dark==1 && MeadowNight.IsNight,"Midnight is dark");
            var shining=finds.Perception.Interests.Where(i=>i.Shines).ToArray();
            Check(shining.Length==4 && shining.All(i=>i.FindChild("NightLamp",true,false) is OmniLight3D),"Four finds shine by themselves: "+string.Join(", ",shining.Select(i=>DiscoveryPresentation.Title(i))));
            await Frames(3);Check(shining.All(i=>i.FindChild("NightLamp",true,false) is OmniLight3D {Visible:true,LightEnergy:>.5f}),"They are lit at night");
            if(drawn){player.Position=nav.Nearest(new(-60,0,18));camera.GlobalPosition=new(-60,4,20);await Frames(2);var bees=(Node3D)finds.Perception.Interests.First(i=>i.Definition.Id=="meadow/buzzing-hive").FindChild("FindLife",true,false);Check(!bees.Visible,"The bees sleep");Clock(60);await Frames(2);Clock(60);}
            Clock(60);await Frames(3);Check(shining.All(i=>i.FindChild("NightLamp",true,false) is OmniLight3D {Visible:false}),"By day the lamps are out");
            // The same Pet and the same find by day and by night.
            var lantern=shining.First(i=>i.Definition.Id=="meadow/lantern-plant");int Wow(bool wonder){int n=0;for(int i=0;i<200;i++)if(TamagochiFindReactions.Plan("p"+i,pet,lantern.Definition,null,new Random(i),wonder).Feeling is TamagochiFindFeeling.Loves or TamagochiFindFeeling.Amazed)n++;return n;}
            int day=Wow(false),night=Wow(true);Check(night>day+40 && night<200,$"Out of 200 Pets the lantern plant enchants {day} by day and {night} at night");
            var timid=new PetState{Personality=new(){Energetic=-60},Bond=20,Aggressiveness=-80};var bold=new PetState{Personality=new(){Energetic=80},Bond=90,Aggressiveness=60};
            Clock(355);GD.Print($"NIGHT_CLOSER timid {MeadowNight.Closer(timid):0.00} bold {MeadowNight.Closer(bold):0.00}");Check(MeadowNight.Closer(timid)<MeadowNight.Closer(bold) && MeadowNight.Closer(timid)>=.55f,"Timid Pets stay closer in the dark");
            // A visit after dark.
            var fern=team.Members[1];player.Position=nav.Nearest(lantern.GlobalPosition+new Vector3(1.6f,0,2.2f));team.Reposition(player.Position);fern.Body.Position=nav.Nearest(lantern.GlobalPosition+new Vector3(-.6f,0,2.4f));fern.SetIntent(ExpeditionIntent.Observe,fern.Body.Position,1);
            Clock(355);for(int i=0;i<30;i++)team.Step(dt,player.Position,camera);
            Check(finds.Start(fern,lantern,new(DiscoveryChoice.Approach,.5f,false,false),true),"A Pet goes to the lantern plant");
            for(int i=0;i<60*40 && finds.Sessions.Any(s=>s.Pet==fern);i++){team.Step(dt,player.Position,camera);if(i%120==0)await Frames(1);}
            Check(pet.Expedition.Memory(fern.Pet.Id).Find("meadow/lantern-plant") is {Visits:1},"It has examined it: "+finds.Notes.LastOrDefault().Text?.Replace("\n"," /"));
            if(drawn)foreach(var (name,sound) in new (string,AudioStreamWav)[]{("wind",MeadowSounds.Wind),("river",MeadowSounds.River),("crickets",MeadowSounds.Crickets),("bird0",MeadowSounds.Birds[0]),("bird2",MeadowSounds.Birds[2]),("owl",MeadowSounds.Owl),("frog",MeadowSounds.Frog),("fire",TamagochiSounds.FireLoop)})sound.SaveToWav(Path.Combine(directory,name+".wav"));
            if(review)
            {
                teamUi.Visible=false;foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Visible=false;
                var places=new (string Name,Vector2 At,Vector3 From)[]{("gate",new(0,14),new(-3,2.4f,7)),("lantern",new(18.5f,-32),new(-1.6f,1.1f,2.6f)),("crystal",new(-55.5f,-48),new(1.6f,1.2f,2.8f)),("mushrooms",new(-44.5f,-8),new(1.2f,1.0f,2.2f)),("pond",new(9,5),new(-6,2.2f,4)),("camp",new(-9.5f,17),new(1.8f,1.3f,3.2f)),("river",new(44,4),new(-9,3.5f,5))};
                foreach(var fire in finds.Fires)fire.Light();
                foreach(var (name,at,from) in places)foreach(var (time,seconds) in new[]{("day",60d),("dusk",262d),("night",355d)})
                {
                    Clock(seconds);var target=new Vector3(at.X,WindfallMeadow.Height(at.X,at.Y),at.Y);player.Position=nav.Nearest(target+from*1.4f+new Vector3(3,0,0));
                    if(name=="camp"){foreach(var fire in finds.Fires)fire.Light();team.Reposition(player.Position);for(int k=0;k<3;k++){team.Members[k].Body.Position=nav.Nearest(target+new Vector3(-1.6f+k*1.6f,0,2.2f));}for(int i=0;i<60*14;i++)team.Step(dt,nav.Nearest(target+new Vector3(-2.6f,0,1)),camera);}
                    camera.GlobalPosition=target+from;camera.GlobalPosition=new(camera.GlobalPosition.X,Mathf.Max(camera.GlobalPosition.Y,WindfallMeadow.Height(camera.GlobalPosition.X,camera.GlobalPosition.Z)+.8f),camera.GlobalPosition.Z);
                    for(int i=0;i<40;i++){camera.LookAt(target+Vector3.Up*.45f);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,$"{name}-{time}.jpg"),.92f);
                }
            }
            GD.Print($"NIGHT_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("NIGHT_CHECK_FAILED: "+error);GD.Print("NIGHT_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
