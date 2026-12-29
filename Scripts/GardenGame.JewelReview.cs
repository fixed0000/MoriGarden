using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Pictures of the Jewel courses, taken from the running races: `--jewel-review [course…]`; with `--jewel-cards` the
// pictures of the courses for the stadium's menu; with `--jewel-film` at the pace of play, for Godot's --write-movie.
public partial class GardenGame
{
    private Queue<string>? jewelQueue;
    private string jewelNow="";
    private float jewelClock;
    private readonly HashSet<string> jewelShots=new();
    private int jewelCard=-1,jewelWait;
    private static string JewelFolder=>ProjectSettings.GlobalizePath("res://artifacts/jewel/");
    private void JewelShot(string name)
    {
        if(!jewelShots.Add(name) || OS.GetCmdlineUserArgs().Contains("--jewel-film"))return;System.IO.Directory.CreateDirectory(JewelFolder);
        GetViewport().GetTexture().GetImage().SavePng(JewelFolder+name+".png");GD.Print("JEWEL_SHOT: "+name);
    }
    // A garden that has won everything the Jewel courses ask for, with a Pet good enough to be worth watching.
    private void SetupJewelDemo(string course)
    {
        SetupStadiumDemo();int rating=SportsCatalog.Course(course)?.Ratings[2] ?? 160;var athlete=pet.GardenEggs[0].Tamagochi!;string special=SportsRivals.Special(course);
        var strong=new PetState{Run=rating,Swim=rating,Fly=(int)(rating*.86f),Power=rating,Stamina=rating,Luck=rating,Intelligence=rating};strong.EnsureStatistics();
        if(special!="All")foreach(string name in special=="Mind" ? new[]{"Intelligence","Luck"} : new[]{special})strong.Stat(name).Points=Math.Min(special=="Mind" ? 4000 : 3266,(int)(strong.Stat(name).Points*1.32f));
        athlete.Statistics=strong.Statistics;athlete.Stage=PetState.Adult;athlete.Specialization=special is "All" or "Mind" ? PetState.Normal : special;athlete.AlignmentValue=40;athlete.Energy=100;
        foreach(var info in SportsCatalog.Courses)for(int level=1;level<=info.Ratings.Length;level++)pet.Stadium.Won.Add("race-"+info.Id+"-"+level);
    }
    private void ReviewJewels(float delta)
    {
        var args=OS.GetCmdlineUserArgs();if(args.Contains("--jewel-menu")){ReviewJewelMenu();return;}
        if(jewelQueue==null)
        {
            var wanted=args.Where(a=>SportsCatalog.Course(a)!=null).ToArray();bool cards=args.Contains("--jewel-cards");if(cards)jewelCard=0;
            jewelQueue=new(wanted.Length>0 ? wanted : SportsCatalog.Courses.Where(c=>cards || c.Category==SportsCatalog.Jewel).Select(c=>c.Id));if(cards && wanted.Length==0)jewelQueue.Enqueue("karate");
        }
        if(stadium==null || !stadium.InCompetition)
        {
            if(jewelQueue.Count==0){GD.Print($"JEWEL_REVIEW_OK: {jewelShots.Count} pictures");GetTree().Quit();return;}
            jewelNow=jewelQueue.Dequeue();SetupJewelDemo(jewelNow);if(jewelNow=="karate"){jewelWait=0;stadium!.Start("stadium-fern","karate-beginner");return;}
            var time=Time.GetTicksMsec();stadium!.Start("stadium-fern","race-"+jewelNow+"-"+(SportsCatalog.Course(jewelNow)!.Category==SportsCatalog.Jewel ? 3 : 1));
            GD.Print($"JEWEL_BUILD: {jewelNow} {Time.GetTicksMsec()-time} ms, {stadium.Race!.Course.Length:0} m");jewelClock=0;jewelWait=0;return;
        }
        UpdateUi();if(fpsLabel!=null)fpsLabel.Hide();var session=stadium;if(session.Fight!=null){MatCard(session,delta);return;}
        var race=session.Race!;var me=race.Entrants[0];
        if(jewelCard>=0){CardOf(session,race);return;}
        for(int i=0;i<(race.Time<4 || session.ResultsReady || args.Contains("--jewel-film") ? 1 : 3);i++){session.Step(Mathf.Min(delta,.033f),camera);if(session.CanCheer && me.StaminaFraction>.45f)session.Cheer();}
        if(race.Countdown>0){if(race.Countdown<1)JewelShot(jewelNow+"-00-start");return;}
        int part=Math.Min(9,(int)(me.Distance/race.Course.Length*10));if(me.Distance>1 && race.Time>5.2f)JewelShot(jewelNow+$"-1{part}-way");
        if(me.Traversal.TaskIndex>=0 && me.Traversal.Progress>.3f){var kind=race.Course.Tasks[me.Traversal.TaskIndex].Kind;JewelShot(jewelNow+$"-2-{kind}-{me.Traversal.Phase}".ToLowerInvariant());}
        else if(me.Traversal.Phase is RaceObstaclePhase.Climb or RaceObstaclePhase.Glide or RaceObstaclePhase.Swim or RaceObstaclePhase.FailedFlight && race.Course.Sample(me.Distance).Fraction>.45f)JewelShot(jewelNow+"-3-"+me.Traversal.Phase.ToString().ToLowerInvariant());
        if(session.ResultsReady){jewelWait++;if(jewelWait==12)JewelShot(jewelNow+"-40-podium-near");if(jewelWait==70)JewelShot(jewelNow+"-41-podium");if(session.View!.CeremonyAge>5.5f){JewelShot(jewelNow+"-42-podium-far");session.Leave();}}
        else if(session.ResultsReady==false && me.FinishedAt>=0 && race.Entrants.Any(e=>e.FinishedAt<0))session.Watch(race.Entrants.FindIndex(e=>e.FinishedAt<0));
    }
    // The menu of the stadium: a garden at its beginning, one with everything, Karate, the coming categories.
    private void ReviewJewelMenu()
    {
        int step=jewelWait++/40;if(jewelWait%40==1)
        {
            if(step==0){SetupStadiumDemo();stadium!.Open();}
            if(step==1){SetupStadiumDemo();stadium!.Open();stadium.Ui.Choose(SportsCatalog.Jewel,"topaz",1);}
            if(step>=2 && step<6 && stadium?.Ui.MenuVisible!=true || step==2)
            {
                SetupJewelDemo("diamond");var fern=pet.GardenEggs[0].Tamagochi!;fern.Athletics.Results["race-onyx-5"]=new(){Entries=6,Wins=2,BestPlace=1,BestSeconds=81.42f};foreach(var medal in JewelMedals.All.Take(5))fern.Athletics.Medals.Add(medal.Id);
                fern.Athletics.Cups.Add("race-crab-pool-3");fern.Athletics.Cups.Add("karate-beginner");JewelMedals.Wear(fern,"jewel-onyx");fern.Athletics.Results["karate-beginner"]=new(){Entries=2,Wins=1,BestPlace=1,BestBouts=5};stadium!.Open();
            }
            if(step==2)stadium!.Ui.Choose(SportsCatalog.Jewel,"onyx",5);
            if(step==3)stadium!.Ui.Choose(SportsCatalog.Beginner,"mushroom-forest",3);
            if(step==4)stadium!.Ui.Choose("Challenge","",1);
            if(step==5)stadium!.Ui.Select("stadium-fern",SportMode.Karate);
            if(step==6)
            {
                stadium!.Leave();sportsCard.Show();sportsPetIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToArray();sportsPetPicker.Clear();foreach(var p in ExpeditionRoster.Available(pet))sportsPetPicker.AddItem(p.State.Name);
                sportsPetPicker.Select(Array.IndexOf(sportsPetIds,"stadium-fern"));RefreshSportsCard();
            }
            if(step==7){sportsCard.Hide();MedalWall();}
            if(step==8){GD.Print($"JEWEL_REVIEW_OK: {jewelShots.Count} pictures");GetTree().Quit();}
        }
        UpdateUi();if(step==7)gardenHudRoot.Hide();if(step==7)foreach(var art in medalWall){ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);}
        if(jewelWait%40==0)JewelShot("menu-"+step+"-"+new[]{"beginning","locked","jewel","beginner","challenge","karate","card","medals"}[Math.Min(step,7)]);
    }
    private readonly List<ImportedTamagochi> medalWall=new();
    // Six Pets with their medals on, and the medals by themselves above.
    private void MedalWall()
    {
        var root=new Node3D{Position=new(0,60,0),Rotation=new(0,Mathf.Pi,0)};world.AddChild(root);root.AddChild(new MeshInstance3D{Mesh=new PlaneMesh{Size=new(12,8)},MaterialOverride=new StandardMaterial3D{AlbedoColor=new("dfe3d2"),Roughness=.9f}});root.AddChild(new MeshInstance3D{Mesh=new BoxMesh{Size=new(12,5,.1f)},Position=new(0,2,-1.2f),MaterialOverride=new StandardMaterial3D{AlbedoColor=new("cdd8c6"),Roughness=.9f}});
        var looks=new[]{("Swim",40f,"Cyan"),("Fly",70f,"White"),("Run",0f,"Yellow"),("Power",-60f,"Red"),(PetState.Normal,0f,"Purple"),("Run",60f,"Blue")};
        for(int i=0;i<6;i++)
        {
            var (skill,alignment,coat)=looks[i];var state=new PetState{Name="Pet",IsEgg=false};state.EnsureStatistics();state.Stage=i==4 ? PetState.Child : PetState.Adult;state.Specialization=skill;state.AlignmentValue=alignment;
            string id=JewelMedals.All[i].Id;state.Athletics.Medals.Add(id);JewelMedals.Wear(state,id);var body=new Node3D{Position=new((i-2.5f)*.56f,0,0)};root.AddChild(body);
            var art=(ImportedTamagochi)GardenEgg.BuildTamagochiArt(body,state,coat);ImportedTamagochi.BindPresentation(art,state,false,"medal-"+i);TamagochiWear.Sync(art,state);medalWall.Add(art);
            var medal=JewelMedalArt.Build(id,4.2f);medal.Position=new((i-2.5f)*.56f,.92f,0);medal.Rotation=new(0,(i-2.5f)*.06f,0);root.AddChild(medal);
        }
        gardenHudRoot.Hide();camera.Fov=40;camera.GlobalPosition=root.ToGlobal(new(0,.72f,3.0f));camera.LookAt(root.GlobalPosition+new Vector3(0,.52f,0));
    }
    private void MatCard(StadiumSession session,float delta)
    {
        session.Step(Mathf.Min(delta,.03f),camera);session.Ui.HideAll();camera.Fov=52;var root=session.View!.Root;camera.GlobalPosition=root.ToGlobal(new(1.9f,1.5f,3.3f));camera.LookAt(root.ToGlobal(new(0,.32f,0)));
        if(++jewelWait>150){JewelShot("card-karate");session.Leave();}
    }
    // One picture of a course without racers or words, from where it looks best.
    private void CardOf(StadiumSession session,TamagochiRace race)
    {
        var course=race.Course;session.Ui.HideAll();foreach(var body in session.View!.Bodies)body.Hide();
        var (at,side,back,up,ahead)=jewelNow switch{"aquamarine"=>(.40f,5.5f,-7f,4.2f,9f),"topaz"=>(.02f,6.5f,-5f,4.6f,18f),"peridot"=>(.40f,-1.5f,-6f,3.4f,8f),"garnet"=>(.05f,1.6f,-4.2f,3.6f,10f),"onyx"=>(.15f,-1.2f,-3.4f,2.2f,9f),"diamond"=>(.74f,8f,-9f,6.5f,12f),
            "crab-pool"=>(.12f,5f,-7f,4f,12f),"stump-valley"=>(.12f,7f,-6f,4.6f,12f),"mushroom-forest"=>(.2f,4f,-7f,3.6f,10f),"block-canyon"=>(.12f,2f,-5f,3.4f,9f),_=>(.08f,5f,-8f,4.6f,10f)};
        float d=course.Length*at;var from=StadiumRaceArt.V(course.Position(d,0,null));var t=course.Tangent(d);float yaw=Mathf.Atan2(t.X,t.Z);var turn=new Basis(Vector3.Up,yaw);var look=StadiumRaceArt.V(course.Position(Mathf.Min(course.Length,d+ahead),0,null));
        var root=session.View.Root;camera.Fov=58;camera.GlobalPosition=root.ToGlobal(from+turn*new Vector3(side,up,back));camera.LookAt(root.ToGlobal(look));
        if(++jewelWait<8)return;JewelShot("card-"+jewelNow);session.Leave();
    }
}
