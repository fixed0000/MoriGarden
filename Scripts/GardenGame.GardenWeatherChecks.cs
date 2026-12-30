using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --garden-weather-check: tastes for weather and seasons, their effect on the mood, and what the garden's own Pets do in
// rain, fog, wind and storm. --garden-weather-review (with a window) takes the pictures.
public partial class GardenGame
{
    private bool gardenWeatherCheckStarted;
    private void RunGardenWeatherCheck(){if(gardenWeatherCheckStarted)return;gardenWeatherCheckStarted=true;CheckGardenWeather();}
    private async void CheckGardenWeather()
    {
        try
        {
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool drawn=DisplayServer.GetName()!="headless" && OS.GetCmdlineUserArgs().Contains("--garden-weather-review");
            int checks=0;void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("GARDEN_WEATHER: "+text);}
            var loved=new Dictionary<SkyKind,int>();var hated=new Dictionary<SkyKind,int>();var seasons=new Dictionary<SeasonKind,int>();
            for(int i=0;i<300;i++)
            {
                var r=new Random(i);int T()=>r.Next(-90,91);var s=new PetState{Personality=new(){Energetic=T(),Carefree=T(),Kindness=T(),Solitude=T(),Curious=T(),Vitality=T(),BigEater=T()},Aggressiveness=T(),Swim=r.Next(0,900)};
                var t=WeatherTaste.For("sky-"+i,s);if(t.Loved==t.Disliked || t.LovedSeason==t.DislikedSeason)throw new Exception("The loved is the disliked");
                loved[t.Loved]=loved.GetValueOrDefault(t.Loved)+1;hated[t.Disliked]=hated.GetValueOrDefault(t.Disliked)+1;seasons[t.LovedSeason]=seasons.GetValueOrDefault(t.LovedSeason)+1;
            }
            string Text<K>(Dictionary<K,int> d) where K:notnull=>string.Join(", ",d.OrderByDescending(p=>p.Value).Select(p=>p.Key+" "+p.Value));
            Check(loved.Count==6 && hated.Count==6 && loved.Values.Min()>=6,"Every weather has its friends ("+Text(loved)+") and its enemies ("+Text(hated)+")");
            Check(seasons.Count==4 && seasons.Values.Min()>=30,"Every season is somebody's favourite: "+Text(seasons));
            var summer=Enumerable.Range(0,300).Select(i=>"sun-"+i).First(i=>WeatherTaste.For(i,new PetState()) is {LovedSeason:SeasonKind.Summer,DislikedSeason:SeasonKind.Autumn});var t0=WeatherTaste.For(summer,new PetState());
            float Hour(string area,SkyKind? sky){float joy=60;for(int i=0;i<300;i++)joy=WeatherTaste.Drift(joy,t0.Feeling(area,sky),1);return joy;}
            Check(Hour("coastal-cove",t0.Loved)>72 && Hour(WorldCatalog.Meadow,t0.Disliked)<48 && MathF.Abs(Hour("plaza",null)-60)<.01f,$"Five minutes on the beach in its favourite weather: joy 60 → {Hour("coastal-cove",t0.Loved):0}; in the autumn woods in weather it dislikes → {Hour(WorldCatalog.Meadow,t0.Disliked):0}");

            pet.GardenEggs.Clear();
            string Who(string name,Func<WeatherTaste,bool> fits,PetState s){for(int i=0;i<3000;i++)if(fits(WeatherTaste.For(name+i,s)))return name+i;throw new Exception("Nobody like "+name);}
            void Add(string name,string color,TamagochiPersonality p,int bold,Func<WeatherTaste,bool> fits){var s=new PetState{Name=name,Personality=p,Aggressiveness=bold,Run=300};pet.GardenEggs.Add(new(){Id=Who(name,fits,s),Hatched=true,Color=color,Tamagochi=s});}
            Add("Reed","Blue",new(){Energetic=60,Carefree=50},0,t=>t.Loved==SkyKind.Rain && t.Weather[SkyKind.Rain]>.5f);
            Add("Fern","Yellow",new(){Energetic=-80},-60,t=>t.Weather[SkyKind.Rain]<-.45f && t.Weather[SkyKind.Storm]<-.5f);
            Add("Pip","Pink",new(){Curious=40},0,t=>MathF.Abs(t.Weather[SkyKind.Rain])<.12f && t.Loved!=SkyKind.Rain && t.Disliked!=SkyKind.Rain);
            foreach(var s in pet.GardenEggs.Select(e=>e.Tamagochi!)){s.Energy=s.Fullness=90;s.Joy=s.Fun=60;s.Bond=60;}
            pet.GardenSeconds=60;SwitchZone(GardenZone.Lobby);SwitchZone(GardenZone.Garden);friend.Visible=false;MainLayer.ParkAt(new(60,0,44));
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            GardenEgg Node(string name)=>GardenResidents.Single(e=>e.Tamagochi?.Name==name);TamagochiWeatherPlay Play(string name)=>Node(name).Layer.Autonomy.Leisure.Weather;
            var tree=GardenTrees.First(t=>!t.IsFeeder && !t.IsBranchSlot);var names=new[]{"Reed","Fern","Pip"};int n=0;
            foreach(var name in names){var e=Node(name);var at=tree.Position+new Vector3(4.2f+(n%2)*1.2f,0,-1.6f+1.6f*n++);var probe=TamagochiGroundNavigation.CheckPoint(e,at,LeisureAreas.Context("garden"),0);if(probe.Ok)e.Position=probe.Floor;e.ResetPhysicsInterpolation();}
            player.Position=Node("Pip").Position+new Vector3(3.2f,0,3.4f);cameraRig.Yaw=.75f;cameraRig.Follow(player.Position,0,true);
            Check(MeadowWeather.OverGarden,"The garden has weather");MeadowWeather.Clear();
            async System.Threading.Tasks.Task Seconds(float s,Func<bool>? until=null)
            {
                for(int i=0;i<s*60 && until?.Invoke()!=true;i++)
                {
                    pet.GardenSeconds+=1/60d;AdvanceGardenWeather(1/60f);
                    if(!drawn || i%2==0){gardenSky.Advance(pet.GardenSeconds,true);UpdateHorizon(1/30f);cameraRig.Follow(player.Position,1/30f);}
                    await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                }
            }
            async System.Threading.Tasks.Task Shot(string file){if(!drawn)return;await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,file+".jpg"),.92f);}
            int fast=drawn ? 3 : 10;Engine.MaxFps=0;Engine.PhysicsTicksPerSecond=60*fast;Engine.TimeScale=fast;Engine.MaxPhysicsStepsPerFrame=16;await Seconds(2);await Shot("sunny");
            MeadowWeather.Turn(MeadowWeather.Phase.Gathering,4);await Seconds(60,()=>MeadowWeather.Raining);Check(MeadowWeather.Rain>.3f,"It rains in the garden");
            await Seconds(60,()=>Play("Reed").Dances>0 && Play("Fern").Shelters>0);await Shot("rain");
            string All()=>string.Join(" | ",names.Select(x=>$"{x} {Play(x).Now} active {Play(x).Active} feels {Play(x).Feels:0.00} dances {Play(x).Dances} shelters {Play(x).Shelters} done {Play(x).Completed} {Play(x).LastReason} at {Node(x).Position} doing {Node(x).ActivityAdapter.Coordinator.SelectedActivity} action {Node(x).ActivityAdapter.Coordinator.Lifecycle!.Current?.Type ?? "-"}/{Node(x).ActivityAdapter.Coordinator.Lifecycle!.Current?.Outcome?.ToString() ?? "open"} {Node(x).ActivityAdapter.Coordinator.Lifecycle!.Current?.Phase} since {Node(x).ActivityAdapter.Coordinator.Lifecycle!.Current?.Phase} pose {(Node(x).Art as ImportedTamagochi)?.PoseKind} place {Node(x).Layer.Autonomy.Leisure.CurrentDestinationId} calls {Play(x).Calls} {Node(x).Layer.Autonomy.Leisure.LastFailureReason} sky {MeadowWeather.Sky} turns {MeadowWeather.Turns}"));
            Check(Play("Reed").Dances>0,"Who loves rain dances: "+All());
            Check(Play("Fern").Shelters>0 && TamagochiWeatherPlay.Roofs(world).Any(r=>new Vector2(r.X-Node("Fern").Position.X,r.Z-Node("Fern").Position.Z).Length()<1.9f),"Who hates rain waits under a tree");
            RainCover.Gather(world);Check(RainCover.Over(Node("Fern").Position+Vector3.Up*.3f) && !RainCover.Over(new(0,.3f,14)),$"There it is dry, in the open it is not ({RainCover.All.Count} covers)");
            Check(Play("Pip").Dances==0 && Play("Pip").Shelters==0,"Who does not mind only looks up");
            await Seconds(5);await Shot("rain-2");MeadowWeather.Turn(MeadowWeather.Phase.Clearing,6);bool Looking()=>names.Any(x=>Play(x).Active && Play(x).Now==TamagochiWeatherPlay.Part.Look && Play(x).AtRainbow);bool looked=false;await Seconds(95,()=>looked|=Looking());await Seconds(drawn ? 1.2f : 0);
            Check(looked,"After the rain there is a rainbow, and somebody looks at it: "+All());await Shot("rainbow");
            MeadowWeather.Clear();MeadowWeather.Turn(MeadowWeather.Phase.Fog,60);await Seconds(40,()=>MeadowWeather.Sky==SkyKind.Fog);await Seconds(6);Check(MeadowWeather.Sky==SkyKind.Fog && MeadowWeather.Mist>.5f,"Fog lies over the garden");await Shot("fog");
            MeadowWeather.Clear();MeadowWeather.Turn(MeadowWeather.Phase.Windy,60);await Seconds(40,()=>MeadowWeather.Sky==SkyKind.Wind);await Seconds(6);Check(MeadowWeather.Sky==SkyKind.Wind,"Wind blows");await Shot("wind");
            showStats=true;UpdateUi();Check(weatherLabel.Text.Contains("Loves") && weatherLabel.Text.Contains("Dislikes"),"The card tells it: "+weatherLabel.Text.Replace("\n"," / "));await Seconds(.5f);await Shot("card");
            Engine.TimeScale=1;GD.Print($"GARDEN_WEATHER_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){Engine.TimeScale=1;GD.PushError("GARDEN_WEATHER_CHECK_FAILED: "+error);GD.Print("GARDEN_WEATHER_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
