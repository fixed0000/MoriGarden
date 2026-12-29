using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// `--cinema-check [area…]`: every short scene plays through, sees something, and gives the camera back; `--cinema-pictures` keeps frames.
public partial class GardenGame
{
    private bool cinemaCheckStarted;
    private void RunCinemaCheck(){if(cinemaCheckStarted)return;cinemaCheckStarted=true;CheckCinema();}
    private async void CheckCinema()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);var args=OS.GetCmdlineUserArgs();bool pictures=args.Contains("--cinema-pictures");
            int checks=0;void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("CINEMA: "+text);}
            string folder=ProjectSettings.GlobalizePath("res://artifacts/cinema/");Directory.CreateDirectory(folder);
            async Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            async Task Picture(string name){await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(folder+name+".png");}
            // Runs one scene to its end and looks at every take: something to see, and never from inside of a thing.
            async Task<int> Watch(string name)
            {
                int takes=0,buried=0;float seconds=0;var space=cinema.Lens.GetWorld3D().DirectSpaceState;int shot=-1;float shotAt=0;bool early=false,late=false;
                for(int f=0;f<1500 && cinema.Active;f++)
                {
                    AdvanceCinema(1/30f);seconds+=1/30f;if(!cinema.Active)break;
                    if(cinema.Shot!=shot){shot=cinema.Shot;shotAt=cinema.Age;takes++;early=late=false;}
                    float since=cinema.Age-shotAt;bool now=!early && since>.9f || !late && since>2.15f;
                    if(now)
                    {
                        if(!early)early=true;else late=true;await Frames(2);
                        using var ball=new SphereShape3D{Radius=.10f};using var query=new PhysicsShapeQueryParameters3D{Shape=ball,CollisionMask=1,Transform=new(Basis.Identity,cinema.Lens.GlobalPosition)};
                        if(space.IntersectShape(query,1).Count>0){buried++;GD.Print($"CINEMA_BURIED {name} take {takes} at {cinema.Lens.GlobalPosition}");}
                        if(pictures)await Picture($"{name}-{takes}{(late ? "b" : "a")}");
                    }
                    else if(f%6==0)await Frames(1);
                }
                Check(!cinema.Active && buried==0 && camera.Current && !cinema.Visible,$"{name}: {takes} takes in {seconds:0.0} s, nothing in the way, the camera comes back");return takes;
            }
            SetupStadiumDemo();stadium?.Leave();cinemaAsked=true;petZone=GardenZone.Garden;pet.GardenSeconds=60;
            var wanted=Arrivals.Keys.Where(args.Contains).ToArray();if(wanted.Length==0 && !args.Contains("life") && !args.Contains("race"))wanted=Arrivals.Keys.ToArray();
            foreach(string area in wanted)
            {
                var next=WorldTravel.Zone(area);if(WorldCatalog.Default.IsExpedition(area))travel.ExpeditionArea=area;
                pet.Expedition.SeenPlaces.Clear();SwitchZone(next);await Frames(3);
                Check(cinema.Active && cinema.Title==Arrivals[area].Title && !gardenHudRoot.Visible,area+": the first arrival is shown");
                Check(await Watch(area)==Arrivals[area].Shots.Length,area+": every take is seen");Check(gardenHudRoot.Visible || StadiumBlocking,area+": the hints are back");
                SwitchZone(next);Check(!cinema.Active,area+": and only once");
            }
            bool all=wanted.Length==Arrivals.Count;
            if(all)
            {
                pet.Expedition.SeenPlaces.Clear();SwitchZone(GardenZone.Lobby);Check(cinema.Active,"the plaza again, for a skip");
                _UnhandledKeyInput(new InputEventKey{PhysicalKeycode=Key.E,Pressed=true});for(int i=0;i<40 && cinema.Active;i++)AdvanceCinema(1/30f);Check(!cinema.Active && camera.Current,"a key ends it within a second");
                Save();var loaded=SaveStore.Load(savePath,out _);Check(loaded.Expedition.SeenPlaces.Contains("plaza"),"what has been shown is remembered");
                cinemaAsked=null;pet.Expedition.SeenPlaces.Clear();SwitchZone(GardenZone.Garden);SwitchZone(GardenZone.Lobby);Check(!cinema.Active && pet.Expedition.SeenPlaces.Count==0,"no scenes in the other checks");cinemaAsked=true;
            }
            if(all || args.Contains("life"))
            {
                SwitchZone(GardenZone.Garden);await Frames(3);friend.Visible=true;friend.Position=new(20,0,14);player.Position=new(20.6f,0,17);cameraRig.Yaw=0;cameraRig.Follow(player.Position,0,true);await Frames(2);
                foreach(var (name,hatched,make) in new (string,bool,Action)[]{("hatch",true,()=>{}),("hero",false,()=>{pet.Stage=PetState.Adult;pet.Specialization="Fly";pet.AlignmentValue=80;}),("dark",false,()=>{pet.AlignmentValue=-80;pet.Specialization="Power";})})
                {
                    make();friendArt.QueueFree();friendArt=BuildLifeArt();cinemaQuiet=0;await Frames(2);ShowLifeMoment(pet,friend,hatched);Check(cinema.Active && cinema.Title==LifeTitle(pet,hatched),name+": the moment is shown: "+cinema.Title);await Watch(name);
                }
                ShowLifeMoment(pet,friend,false);Check(!cinema.Active,"a second one does not follow at once");cinemaQuiet=0;player.Position=new(0,0,-9);ShowLifeMoment(pet,friend,false);Check(!cinema.Active,"nor one far away");
            }
            if(all || args.Contains("race"))
            {
                SwitchZone(GardenZone.Stadium);cinema.Close();foreach(string won in new[]{"crab-pool","stump-valley","mushroom-forest","block-canyon"})for(int l=1;l<=3;l++)pet.Stadium.Won.Add($"race-{won}-{l}");
                foreach(string id in SportsCatalog.Courses.Where(c=>c.Category!="Legacy").Select(c=>$"race-{c.Id}-1").Append("karate-beginner").Where(id=>SportsCatalog.Find(id)!=null))
                {
                    var entrant=ExpeditionRoster.Free(pet).First();entrant.State.Energy=90;stadium!.Start(entrant.Id,id);Check(stadium.InCompetition && cinema.Active,id+": the look round is shown");
                    float before=stadium.Race?.Time ?? 0;UpdateRace(1);await Frames(2);Check((stadium.Race?.Time ?? 0)==before,id+": nobody starts meanwhile");await Watch(id);
                    UpdateRace(1/60f);Check(stadium.Race==null || stadium.Race.Countdown>0,id+": then the countdown");stadium.Leave();await Frames(1);
                }
            }
            cinemaAsked=null;GD.Print($"CINEMA_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("CINEMA_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
}
