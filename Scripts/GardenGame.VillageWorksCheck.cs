using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool villageWorksStarted;
    // The building sites of the village: the Pets find, carry and help by themselves, nothing is lost or doubled, every plan can be finished and walked round.
    private async void RunVillageWorksCheck()
    {
        if(villageWorksStarted)return;villageWorksStarted=true;bool drawn=DisplayServer.GetName()!="headless";
        try
        {
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);int checks=0;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("VILLAGE_WORKS: "+text);}
            int fast=drawn ? 3 : 8;Engine.MaxFps=0;Engine.PhysicsTicksPerSecond=60*fast;Engine.TimeScale=fast;Engine.MaxPhysicsStepsPerFrame=16;
            pet.GardenSeconds=125;SwitchZone(GardenZone.Village);friend.Visible=false;player.Position=VillagePlan.On(4,26);gardenSky.Advance(pet.GardenSeconds,true);MeadowWeather.Clear();
            async Task Frames(float seconds,Func<bool>? until=null){for(int i=0;i<seconds*60 && until?.Invoke()!=true;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            async Task Shot(string name,Vector3 eye,Vector3 target)
            {
                if(!drawn)return;gardenHudRoot.Hide();fpsLabel.Hide();player.Visible=false;double scale=Engine.TimeScale;Engine.TimeScale=.05f;
                for(int i=0;i<3;i++){camera.Fov=52;camera.GlobalPosition=eye;camera.LookAt(target);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
                using var image=GetViewport().GetTexture().GetImage();image.SavePng(Path.Combine(directory,name+".png"));Engine.TimeScale=scale;player.Visible=true;
            }
            await Frames(1);GD.Print($"VILLAGE_WORKS_WIRED {VillageWorks.Here?.Clock()} {pet.GardenSeconds} process {IsProcessing()}");AdvanceSupplies(0);var works=VillageWorks.Here!;var book=Supplies;Check(works!=null && !works.Open.Any(),"The village stands, and nothing is being built yet");
            // Free ground: no site stands in a wall, on a way through a door or in the water.
            foreach(var p in VillageProjects.All)
            {
                var at=VillageWorks.At(p);Check(VillagePlan.Ground.Water?.Invoke(at)!=true && at.Length()<VillagePlan.Radius,$"{p.Title}: one can stand beside it");
                // Only what is laid flat on the ground or stands over the water may touch the old walls' clear space.
                float far=VillageArt.Built(new(p.X,p.Z)),need=p.Id switch { "awning" or "paths" or "bridge"=>-1,"fountain"=>1.2f,"green"=>2,"store"=>2.3f,_=>3.3f };Check(far>need,$"{p.Title}: {far:0.0} m to the nearest wall");
            }
            var bad=VillageProjects.Sources.Where(s=>VillageArt.Built(new(s.X,s.Z))<=.3f || VillagePlan.Ground.Water?.Invoke(VillageWorks.Spot(s))==true).Select(s=>$"{s.Id} {VillageArt.Built(new(s.X,s.Z)):0.0}").ToList();Check(bad.Count==0,"Everything that can be gathered lies on free ground "+string.Join(", ",bad));
            // The plans at the board: one press begins, the next brings what is there.
            player.Position=GardenGame.PlansBoard+(VillagePlan.Centre.Basis*new Vector3(0,0,1.1f));await Frames(.3f);Check(NearPlans(),"The board can be reached");Interact();Check(plansUi is {Visible:true},"E opens the plans");
            plansUi!.Choose(3);plansUi.Press();Check(works.Open.Any(p=>p.Id=="fountain"),"A plan is begun");book.Carried.Add(ResourceKind.Stone,4,ResourceKit.Carried);int total=book.Carried.Total;plansUi.Press();var fountain=book.Project("fountain");Check(fountain.Delivered.Count(ResourceKind.Stone)==4 && book.Carried.Total==total-4,"Carried stones are at the site, and only there");
            if(drawn){gardenHudRoot.Hide();await Frames(.3f);using var image=GetViewport().GetTexture().GetImage();image.SavePng(Path.Combine(directory,"0-plans.png"));}
            plansUi.Shut();
            // The Pets by themselves.
            var all=GardenResidents.Where(r=>TamagochiVillage.Owns(r.Data.Id)).ToList();foreach(var r in all){r.Tamagochi!.Energy=95;r.Tamagochi.Fullness=95;r.Tamagochi.Fun=60;}
            book.Project("awning").Begun=true;works.Refresh();int Pieces()=>VillageProjects.Sources.Sum(s=>book.Left(s,pet.GardenSeconds))+book.Village.Total+book.Projects.Values.Sum(r=>r.Delivered.Total);int before=Pieces(),most=0;player.Position=VillagePlan.On(4,26);
            bool shot=false;await Frames(drawn ? 90 : 200,()=>{most=Math.Max(most,works.Carrying);foreach(var r in all){r.Tamagochi!.Energy=Math.Max(60,r.Tamagochi.Energy);r.Tamagochi.Fullness=Math.Max(60,r.Tamagochi.Fullness);}if(drawn && !shot && works.Carrying>0)return shot=true;return works.Delivered>=6 && works.Strokes>=2;});
            if(drawn && shot){var bearer=all.First(r=>works.Loaded(r.Data.Id));await Shot("1-carry",bearer.Position+new Vector3(1.3f,1.0f,1.6f),bearer.Position+Vector3.Up*.3f);await Frames(100,()=>works.Delivered>=3 && works.Strokes>=1);}
            Check(works.Delivered>0 && works.Strokes>0,$"The Pets carried {works.Delivered} pieces to the sites and worked {works.Strokes} times, up to {most} of them on the way at once");
            var workers=all.Where(r=>r.Tamagochi!.Work is {Loads:>0}).ToList();Check(workers.Count>0 && workers.All(r=>r.Tamagochi!.GatheringLevel>=0 && book.Projects.Values.Any(p=>p.Helpers.ContainsKey(r.Data.Id))),"Who helped is written down: "+string.Join(", ",workers.Select(r=>$"{r.Tamagochi!.Name} {r.Tamagochi.Work!.Loads}")));
            Check(Pieces()<=before+6,$"Nothing is doubled: {before} pieces before, {Pieces()} now, {works.Carrying} on the way");
            // Hands and heads: the hero works, and the work goes no further than the material.
            player.Position=VillageWorks.At(VillageProjects.Find("fountain")!);await Frames(.3f);
            fountain.Progress=0;fountain.Done=false;fountain.Delivered.Items=new(){["Stone"]=4};foreach(var r in all){r.Layer.Autonomy.Leisure.Cancel(r.Art,"Checks");r.Position=VillagePlan.On(-12,-4);r.Tamagochi!.Energy=10;}
            for(int i=0;i<40;i++)VillageProjects.Work(VillageProjects.Find("fountain")!,fountain,"hero/x",.9f);Check(Mathf.Abs(fountain.Progress-4/13f)<.01f,$"With a third of the material a third is built: {fountain.Progress:0.00}");
            // Every plan to its end, step by step.
            foreach(var p in VillageProjects.All)
            {
                var r=book.Project(p.Id);r.Begun=true;r.Done=false;r.Progress=0;r.Delivered=new();foreach(var (kind,count) in p.Cost.Parts())r.Delivered.Add(kind,count,99);int seen=0;
                for(int i=0;i<200 && !r.Done;i++){VillageProjects.Work(p,r,"hero/x",.9f);int stage=VillageProjects.Stage(r);if(stage==seen)continue;seen=stage;works.Refresh();int parts=works.SiteOf(p.Id)!.GetChildren().Count(c=>c.Name.ToString().StartsWith("Stage"));if(parts!=stage)throw new Exception($"{p.Title}: {parts} parts at stage {stage}");}
                Check(r.Done && seen==4,$"{p.Title}: four visible steps, and done");
            }
            await Frames(.5f);
            foreach(var p in VillageProjects.All){var side=p.Id=="home" ? new Vector3(5.4f,2.4f,-3.0f) : p.Id=="store" ? new Vector3(6.4f,3.0f,3.6f) : p.Id=="bridge" ? new Vector3(-7.5f,3.0f,-5.5f) : p.Id=="green" ? new Vector3(-3.4f,3.2f,8.5f) : new Vector3(3.6f,2.3f,4.6f);var at=new Vector3(p.Id=="green" ? 0 : p.X,0,p.Z);await Shot("2-"+p.Id,at+side,at+Vector3.Up*.7f);}
            // Over the bridge with dry feet.
            player.Position=new(16.5f,.3f,2.6f);player.Velocity=Vector3.Zero;float low=9,high=0;for(int i=0;i<600 && player.Position.Z<13.4f;i++){MovePlayer(1/60f,Vector3.Back);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);if(player.Position.Z is >4.2f and <11.8f){low=Mathf.Min(low,player.Position.Y);high=Mathf.Max(high,player.Position.Y);}}
            Check(player.Position.Z>=13.2f && low>.05f && high>.3f,$"The hero walks over the spring: {low:0.00} to {high:0.00} m up, and arrives at {player.Position.Z:0.0}");
            // The save.
            CaptureGardenState();string file=Path.Combine(directory,"works.json");SaveStore.Save(file,pet);var again=SaveStore.Load(file,out string warning);var b2=again.Expedition.Resources!;
            Check(warning.Length==0 && b2.Projects.Count==book.Projects.Count && b2.Projects.Values.All(r=>r.Done) && b2.Village.Total==book.Village.Total && b2.Carried.Total==book.Carried.Total,"The village, its store and its helpers come back from the save");
            SwitchZone(GardenZone.Garden);await Frames(.3f);SwitchZone(GardenZone.Village);await Frames(.8f);AdvanceSupplies(0);Check(VillageWorks.Here!=works && VillageWorks.Here!.SiteOf("home")!=null,"After a journey everything still stands");
            GD.Print("VILLAGE_WORKS_CHECK_OK: "+checks+" checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("VILLAGE_WORKS_CHECK_FAILED: "+error);GetTree().Quit(1);}
    }
}
