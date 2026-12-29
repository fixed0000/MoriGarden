using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --jewel-check: the six Jewel courses as they stand in the stadium: ground, water, obstacles, camera, the way from the
// menu over the race to the medal on the chest.
public partial class GardenGame
{
    private bool jewelCheckStarted;
    private void RunJewelCheck(){if(jewelCheckStarted)return;jewelCheckStarted=true;CheckJewels();}
    private async void CheckJewels()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);int checks=0;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("JEWEL: "+text);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            // ---- The menu. ----
            SetupStadiumDemo();var session=stadium!;var fern=pet.GardenEggs[0].Tamagochi!;await Frames(2);session.Open();var ui=session.Ui;
            T? Find<T>(string name) where T:Node=>ui.FindChild(name,true,false) as T;void Press(string name)=>Find<Button>(name)!.EmitSignal(BaseButton.SignalName.Pressed);
            ui.Select("stadium-fern",SportMode.Race);Check(ui.Category==SportsCatalog.Beginner && ui.Chosen?.Id=="race-crab-pool-1","the desk opens at the first Beginner race");
            Check(SportsCatalog.In(SportsCatalog.Beginner).All(c=>StadiumPictures.Get(c.Id)!=null && Find<StadiumCard>("Card-"+c.Id)?.Open==true) && StadiumPictures.Get("karate-super")!=null,"every Beginner course stands there with its picture");
            Press("Level2");Check(ui.Chosen?.Id=="race-crab-pool-2","a closed level can be looked at");session.Start("stadium-fern","race-crab-pool-2");Check(!session.InCompetition && ui.MenuVisible,"but not entered");
            Press("CategoryJewel");Check(ui.Category==SportsCatalog.Jewel && SportsCatalog.In(SportsCatalog.Jewel).All(c=>StadiumPictures.Get(c.Id)!=null && Find<StadiumCard>("Card-"+c.Id) is {Open:false}),"the six Jewel courses are shown closed, each with its own picture");
            Press("CategoryChallenge");Check(ui.Chosen==null,"the coming categories offer no race");
            var pip=pet.GardenEggs[1].Tamagochi!;foreach(var c in SportsCatalog.In(SportsCatalog.Beginner))(c.Id=="crab-pool" ? pip : fern).Athletics.Results["race-"+c.Id+"-3"]=new(){Entries=1,Wins=1,BestPlace=1};
            pet.Validate();session.Open();ui.Choose(SportsCatalog.Jewel,"garnet",1);Check(Find<StadiumCard>("Card-garnet")!.Open && ui.Chosen?.Id=="race-garnet-1" && ui.FindChildren("Level*","Button",true,false).Count==5,"four third levels of two Pets open Jewel for both");
            session.Leave();
            // ---- Every course, with a racer that knows it and rivals of all kinds. ----
            foreach(var info in SportsCatalog.In(SportsCatalog.Jewel))
            {
                SetupJewelDemo(info.Id);fern=pet.GardenEggs[0].Tamagochi!;session=stadium!;var e=SportsCatalog.Find("race-"+info.Id+"-3")!;session.Start("stadium-fern",e.Id);await Frames(2);
                var race=session.Race!;var course=race.Course;var view=session.View!;var land=view.Jewel!;string name=info.Title+": ";Check(land!=null && view.Bodies.Count==8,name+"eight racers on a course of its own");
                bool above=true,held=true;string where="";int blind=0,frames=0;var seen=new HashSet<RaceObstaclePhase>();var space=view.Root.GetWorld3D().DirectSpaceState;
                for(int i=0;i<60*400 && !session.ResultsReady;i++)
                {
                    session.Step(1/30f,camera);if(i%90==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);if(race.Countdown>0 || session.ResultsReady)continue;
                    foreach(var racer in race.Entrants)
                    {
                        seen.Add(racer.Traversal.Phase);if(racer.FinishedAt>=0)continue;var at=racer.Traversal.Position;float over=at.Y-land!.Height(at.X,at.Z);var surface=course.TravelSurface(racer.Distance,racer.Pet,racer.Lane);
                        if(surface is not (RaceSurface.Swim or RaceSurface.Power) && over<-.10f){above=false;where=$"{racer.Pet.Name} {racer.Traversal.Phase} {surface} at {racer.Distance:0.0}: {over:0.00}";}
                        if(surface==RaceSurface.Swim && racer.Traversal.Phase==RaceObstaclePhase.Swim && (at.Y>StadiumRaceArt.PoolLevel+.05f || over<-.07f)){held=false;where=$"{racer.Pet.Name} swims at {at.Y:0.00}, {over:0.00} above the bed, at {racer.Distance:0.0} lane {racer.Lane:0.0}";}
                    }
                    // From the camera the watched Pet is to be seen most of the time.
                    if(i%10==0)
                    {
                        frames++;var chest=view.Bodies[0].GlobalPosition+Vector3.Up*.3f;using var ray=PhysicsRayQueryParameters3D.Create(camera.GlobalPosition,chest,1);var hit=space.IntersectRay(ray);
                        if(hit.Count>0 && ((Vector3)hit["position"]).DistanceTo(chest)>.45f)blind++;
                    }
                }
                Check(session.ResultsReady && race.Entrants.All(r=>r.FinishedAt>0),name+"everybody arrives");Check(above,name+"nobody goes below the ground"+(above ? "" : " "+where));Check(held,name+"swimmers stay between surface and bed"+(held ? "" : " "+where));
                Check(blind<frames*.08f,name+$"the camera sees its Pet ({blind} of {frames} looks were blocked)");
                foreach(var kind in course.Tasks.Select(t=>t.Kind).Distinct())
                {
                    var phase=kind switch{RaceTaskKind.Hop=>RaceObstaclePhase.Hop,RaceTaskKind.Push=>RaceObstaclePhase.Push,RaceTaskKind.Trap=>RaceObstaclePhase.PitFall,_=>RaceObstaclePhase.Think};Check(seen.Contains(phase),name+kind+" was met and done");
                }
                if(course.Tasks.Any(t=>t.Kind==RaceTaskKind.Push))Check(race.Entrants.All(r=>course.Tasks.Select((t,i)=>(t,i)).Where(p=>p.t.Kind==RaceTaskKind.Push).All(p=>r.Traversal.Tasks[p.i].Moved>.99f)),name+"every block was pushed out of the way by its own racer");
                if(info.Id is "topaz" or "diamond"){bool weak=race.Entrants.Any(r=>!course.Crosses(r.Pet));Check(seen.Contains(RaceObstaclePhase.FailedFlight)==weak && (weak || info.Id!="topaz"),name+"those who cannot fly across go below, and only they");}
                if(info.Id=="garnet")Check(seen.Contains(RaceObstaclePhase.Climb),name+"the walls are climbed");
                if(course.Tasks.Any(t=>t.Kind==RaceTaskKind.Push))Check(land!.BlockGap()<.12f,name+$"the blocks lie on the road, also on a slope ({land!.BlockGap():0.00} m)");
                // The ceremony: three on the podium, five in front of it.
                for(int i=0;i<200;i++)session.Step(1/30f,camera);var top=race.Standings.ToArray();float Y(int place)=>view.Bodies[race.Entrants.IndexOf(top[place-1])].Position.Y;
                Check(Y(1)>Y(2)+.2f && Y(2)>Y(3)+.1f && Y(3)>Y(4)+.1f,name+"the best three stand on the podium");
                using(var look=PhysicsRayQueryParameters3D.Create(camera.GlobalPosition,view.Bodies[race.Entrants.IndexOf(top[0])].GlobalPosition+Vector3.Up*.3f,1)){var hit=space.IntersectRay(look);Check(hit.Count==0 || ((Vector3)hit["position"]).DistanceTo(view.Bodies[race.Entrants.IndexOf(top[0])].GlobalPosition)<.7f,name+"nothing stands between the camera and the winner");}
                session.Leave();Check(!session.InCompetition && !session.Ui.MenuVisible,name+"and back in the stadium");
            }
            // ---- A won fifth level: medal, its place on the chest, saving. ----
            SetupJewelDemo("onyx");session=stadium!;fern=pet.GardenEggs[0].Tamagochi!;fern.Statistics=JewelChampion().Statistics;pet.Stadium.Won.RemoveWhere(id=>id=="race-onyx-5");
            SportsPrize? prize=null;int tries=0;while(prize?.Medal.Length is null or 0 && tries++<8){fern.Energy=100;session.Start("stadium-fern","race-onyx-5");for(int i=0;i<60*400 && !session.ResultsReady;i++)session.Step(.1f,camera);prize=session.Prize;for(int i=0;i<20;i++)session.Step(.1f,camera);if(prize?.Medal.Length>0)Check(session.View!.Root.FindChild("WonMedal",true,false)!=null,"the won medal is shown over the podium");session.Leave();}
            Check(prize?.Medal=="Onyx Medal" && fern.Athletics.Medals.Contains("jewel-onyx") && pet.Stadium.Won.Contains("race-onyx-5"),"a champion brings home the Onyx Medal");
            session.Open();ui=session.Ui;ui.Select("stadium-fern",SportMode.Race);Press("jewel-onyx");Check(fern.Athletics.WornMedal=="jewel-onyx","a click in the menu puts it on");Check(Find<Button>("jewel-topaz")!.Disabled,"a medal that was not won cannot be chosen");session.Leave();
            Save();var read=SaveStore.LoadSlot(savePath);Check(read?.GardenEggs.Single(x=>x.Id=="stadium-fern").Tamagochi!.Athletics.WornMedal=="jewel-onyx" && read.Stadium.Won.Contains("race-onyx-5"),"medal and progress are saved");
            SwitchZone(GardenZone.Garden,restoring:true);await Frames(6);SyncEggShells();
            Node3D? OnChest()=>GetTree().Root.FindChildren("JewelMedal","Node3D",true,false).OfType<Node3D>().FirstOrDefault(n=>n.GetParent().Name.ToString()=="Body_1" && n.IsVisibleInTree());
            Check(OnChest()!=null && OnChest()!.GetMeta("medal").AsString()=="jewel-onyx","in the garden it hangs on the chest");
            JewelMedals.Wear(fern,"");SyncEggShells();await Frames(2);Check(OnChest()==null,"and is taken off again");
            foreach(var medal in JewelMedals.All){var shown=JewelMedalArt.Build(medal.Id);Check(shown.FindChildren("*","MeshInstance3D",true,false).Count>=4,medal.Title+" Medal has a stone, a setting and a ribbon");shown.Free();}
            GD.Print($"JEWEL_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception ex){GD.PushError("JEWEL_CHECK_FAILED: "+ex);GD.Print("JEWEL_CHECK_FAILED: "+ex.Message);GetTree().Quit(1);}
    }
    private static PetState JewelChampion(){var best=new PetState{Run=900,Swim=900,Fly=900,Power=900,Stamina=980,Luck=980,Intelligence=980};best.EnsureStatistics();return best;}
}
