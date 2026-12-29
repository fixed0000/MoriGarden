using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --grass-check: where the grass may stand, the setting, its price in milliseconds; --grass-review keeps pictures.
public partial class GardenGame
{
    private bool grassStarted;
    private void RunGrassCheck(){if(grassStarted)return;grassStarted=true;CheckGrass();}
    private async void CheckGrass()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool drawn=DisplayServer.GetName()!="headless",review=drawn && OS.GetCmdlineUserArgs().Contains("--grass-review");
            GetWindow().Title="MoriGarden — Isolated grass check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("GRASS: "+description);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            pet.GardenEggs.Clear();pet.GardenEggs.Add(new(){Id="grass-a",Hatched=true,Color="Yellow",Tamagochi=new(){Name="Fern"}});pet.GardenEggs.Add(new(){Id="grass-b",Hatched=true,Color="Blue",Tamagochi=new(){Name="Pip"}});
            pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();SwitchZone(GardenZone.Expedition);GD.Seed(4);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;team.Discoveries.AutoScan=false;team.Plays=false;MeadowWeather.Clear();MeadowWind.Still();
            var bare=MeadowGrass.Bare();byte At(Vector2 p)=>bare[(int)((p.Y+90)*4)*880+(int)((p.X+110)*4)];
            Check(Campfire.Places.All(c=>At(c.At)==255) && MeadowDiscoveries.All.Where(f=>f.Id.StartsWith("meadow/",StringComparison.Ordinal)).All(f=>At(MeadowDiscoveries.Spot(f))==255) && WindfallMeadow.Covers.All(c=>At(c.At)==255),"Fires, finds and trunks stay clear");
            float free=bare.Count(b=>b<20)/(float)bare.Length;Check(free>.90f,$"{free:P0} of the ground is left to the grass");
            var grass=world.FindChild("MeadowGrass",true,false) as MeadowGrass;Check(grass!=null,"The meadow has its grass");
            void Clock(double seconds){pet.GardenSeconds=seconds;gardenSky.Advance(seconds,false);}
            if(drawn)
            {
                async System.Threading.Tasks.Task Run(float seconds){for(int i=0;i<seconds*60;i++){team.Step(dt,player.Position,camera);Clock(pet.GardenSeconds);await Frames(1);}}
                async System.Threading.Tasks.Task Shot(string name,Vector3 from,Vector3 to)
                {if(!review)return;camera.GlobalPosition=from;camera.LookAt(to);await Frames(2);camera.GlobalPosition=from;camera.LookAt(to);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.92f);}
                foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Visible=false;
                void Place(Vector2 at){player.Position=nav.Nearest(new(at.X,0,at.Y));team.Reposition(player.Position);foreach(var (m,i) in team.Members.Select((m,i)=>(m,i))){m.Body.Position=nav.Nearest(player.Position+new Vector3(-1.2f+1.2f*i,0,1.3f));m.Body.Rotation=Vector3.Zero;m.Body.ResetPhysicsInterpolation();}}
                Clock(60);Place(new(-9,17));var home=player.Position;await Frames(20);
                MeadowGrass.Thickness(RenderDistance.Low);await Frames(2);int low=grass!.Standing;MeadowGrass.Thickness(RenderDistance.High);await Frames(2);Check(low<grass.Standing && grass.Standing==MeadowGrass.Tufts,$"The setting thins it out: {low} or {grass.Standing} tufts");
                // What it costs.
                camera.GlobalPosition=home+new Vector3(0,2.6f,6);camera.LookAt(home+Vector3.Up*.6f);
                var view=GetViewport().GetViewportRid();RenderingServer.ViewportSetMeasureRenderTime(view,true);
                async System.Threading.Tasks.Task<double> Cost(bool shown){grass.Shown=shown;await Frames(40);double sum=0;for(int i=0;i<80;i++){await Frames(1);sum+=RenderingServer.ViewportGetMeasuredRenderTimeGpu(view);}return sum/80;}
                double without=await Cost(false),with=await Cost(true);RenderingServer.ViewportSetMeasureRenderTime(view,false);GD.Print($"GRASS_COST without {without:0.00} ms, with {with:0.00} ms, fps {Engine.GetFramesPerSecond()}");
                Check(with-without<4,$"It costs {with-without:0.00} ms of a picture");
                await Shot("1-day",home+new Vector3(3.4f,1.7f,5.4f),home+new Vector3(-1.5f,.5f,-3));await Shot("2-close",home+new Vector3(.8f,.75f,3.6f),home+new Vector3(0,.35f,0));
                MeadowWind.Blow(home);await Run((MeadowWind.Reach+6)/MeadowWind.Speed);await Shot("3-gust",home+new Vector3(3.4f,1.7f,5.4f),home+new Vector3(-1.5f,.5f,-3));await Shot("4-far",home+new Vector3(3,4.5f,9),home+new Vector3(-4,0,-9));
                MeadowWind.Still();Clock(262);await Shot("5-evening",home+new Vector3(-4,1.4f,5),home+new Vector3(3,.8f,-4));Clock(60);
                await Shot("6-above",home+new Vector3(0,22,14),home);Place(new(-30,2));home=player.Position;await Shot("7-wood",home+new Vector3(3.4f,1.7f,5.4f),home+new Vector3(-1.5f,.5f,-3));
                Place(new(22,-4));home=player.Position;await Shot("8-river",home+new Vector3(-3,2.2f,6),home+new Vector3(6,0,-4));
            }
            GD.Print($"GRASS_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("GRASS_CHECK_FAILED: "+error);GD.Print("GRASS_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
