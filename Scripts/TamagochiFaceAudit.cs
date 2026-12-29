using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Mori;

// G.5A measurement (read-only for the game rules): what six Tamagochi of different characters really show on
// their faces during a long stretch of ordinary garden life, and why. It reads the drawn eyes (the lid
// shader's own opening and slant), not the intention, so a picture that only looks cross is counted too.
// Like AutonomyTwinProbe it is a separate class that steps the existing loop on simulated time.
//
// Environment: MORI_FACE_PROFILE=healthy|neglected|hungry, MORI_FACE_SEED, MORI_FACE_SECONDS.
internal static class TamagochiFaceAudit
{
    private static bool started;
    internal static bool Run(GardenGame game){if(!started){started=true;_=Execute(game);}return true;}

    // An open eye whose upper lid is lowered this far reads as displeased, whatever it was meant to be.
    internal const float LoweredLid=.06f;

    private sealed class Tally
    {
        internal int Frames,Lowered,Annoyed,Layers;
        internal readonly Dictionary<string,int> Faces=new(),LoweredWhy=new(),AnnoyedWhy=new();
        internal static void Add(Dictionary<string,int> d,string key)=>d[key]=d.GetValueOrDefault(key)+1;
    }

    private static async System.Threading.Tasks.Task Execute(GardenGame g)
    {
        try
        {
            string Env(string key,string fallback)=>OS.GetEnvironment(key) is {Length:>0} v ? v : fallback;
            string profile=Env("MORI_FACE_PROFILE","healthy");ulong seed=ulong.Parse(Env("MORI_FACE_SEED","1450"));int seconds=int.Parse(Env("MORI_FACE_SECONDS","1200"));
            string directory=Path.GetDirectoryName(AutonomyTwinProbe.Get<string>(g,"savePath"))!;Directory.CreateDirectory(directory);
            g.SetPhysicsProcess(false);GD.Seed(seed);
            PetState Actor(string name,TamagochiPersonality traits,int run)
            {
                var s=new PetState{Name=name,Run=run,Swim=200,Fullness=80,Energy=80,Fun=65,Joy=60,SocialNeed=35,PersonalitySchemaVersion=1,Personality=traits,FavoriteToy="Rattle"};
                s.Skills[TamagochiLessonCatalog.Drawing]=3;s.Skills[TamagochiLessonCatalog.Singing]=2;return s;
            }
            var pet=Actor("Calm",new(),180);pet.GardenEggs.Clear();
            var others=new (string Name,TamagochiPersonality Traits,int Run)[]{("Grumpy",new(){Kindness=-90,Charm=-70,Carefree=-60,Solitude=50},180),("Lively",new(){Energetic=90,Carefree=80,Chatty=60},260),
                ("Loner",new(){Solitude=90,Chatty=-70},180),("Curious",new(){Curious=95,Kindness=50},220),("Baby",new(){Naive=70,Kindness=30},0)};
            for(int i=0;i<others.Length;i++)
                pet.GardenEggs.Add(new(){Id="face-"+others[i].Name.ToLowerInvariant(),Hatched=true,Color="White",X=19+i*1.4f,Z=12.5f+i%2*2,Tamagochi=Actor(others[i].Name,others[i].Traits,others[i].Run)});
            AutonomyTwinProbe.Set(g,"pet",pet);AutonomyTwinProbe.Set(g,"petZone",GardenZone.Garden);AutonomyTwinProbe.Set(g,"carrying",false);AutonomyTwinProbe.Set(g,"callTime",0f);AutonomyTwinProbe.Set(g,"mainActivity",null);
            AutonomyTwinProbe.Call(g,"SwitchZone",GardenZone.Garden,true);
            var friend=AutonomyTwinProbe.Get<CharacterBody3D>(g,"friend");friend.Position=new(18,0,14);friend.Visible=true;
            AutonomyTwinProbe.Get<CharacterBody3D>(g,"player").Position=new(35,0,25);AutonomyTwinProbe.Set(g,"wanderTarget",friend.Position);AutonomyTwinProbe.Set(g,"wanderTime",0f);
            var world=AutonomyTwinProbe.Get<Node3D>(g,"world");
            for(int i=0;i<4;i++)
            {
                var food=new FruitTree{IsFeeder=true,SingleUse=true};world.AddChild(food);food.Place(new(18+i*1.7f,.18f,16f));
                var toy=i<2 ? new ToyCar{IsRattle=true} : new ToyCar();world.AddChild(toy);toy.Position=new(18+i*1.7f,.02f,11f);
            }
            var states=new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!)).ToArray();var tallies=states.Select(_=>new Tally()).ToArray();
            void Condition()
            {
                foreach(var s in states)
                    if(profile=="neglected"){s.Joy=0;s.SocialNeed=Math.Max(s.SocialNeed,90);s.Energy=Math.Max(s.Energy,60);s.Fullness=Math.Max(s.Fullness,50);}
                    else if(profile=="hungry"){s.Fullness=Math.Min(s.Fullness,8);s.Energy=Math.Max(s.Energy,50);}
                    else{s.Joy=Math.Clamp(s.Joy,50,75);s.SocialNeed=Math.Min(s.SocialNeed,60);s.Energy=Math.Max(s.Energy,35);s.Fullness=Math.Max(s.Fullness,40);}
            }
            await g.ToSignal(g.GetTree(),SceneTree.SignalName.PhysicsFrame);await g.ToSignal(g.GetTree(),SceneTree.SignalName.PhysicsFrame);
            TamagochiLeisure.ForgetReachability();var harness=new AutonomyTwinProbe.Harness(g);PhysicsServer3D.SetActive(false);
            const float dt=1f/30;
            for(int frame=0;frame<seconds*30;frame++)
            {
                if(frame%30==0)Condition();
                pet.GardenSeconds+=dt;g.StepMoriPhysiology(dt);g._PhysicsProcess(dt);harness.Step(frame,dt);
                var eggs=(GardenEgg[])AutonomyTwinProbe.Get(g,"GardenResidents")!;var friendArt=AutonomyTwinProbe.Get<Node3D>(g,"friendArt");
                for(int i=0;i<states.Length;i++)
                {
                    var egg=i==0 ? null : eggs.FirstOrDefault(e=>e.Data.Id==pet.GardenEggs[i-1].Id);
                    if((i==0 ? friendArt : egg?.Art) is not ImportedTamagochi model)continue;
                    var body=i==0 ? friend : (CharacterBody3D)egg!;
                    var t=tallies[i];var d=model.ExpressionDiagnostics;var (opening,slant)=model.DrawnLid();
                    t.Frames++;Tally.Add(t.Faces,d.CurrentExpression);
                    if(model.VisibleEyeLayers()>1)t.Layers++;
                    string why=$"{d.CurrentExpression} <- {d.CurrentPose}, {d.Source}: {d.SuppressionReason}; mood {d.DominantEmotion}; action {g.IndividualActionFor(body)?.Lifecycle.Current?.Type ?? "-"}";
                    bool lowered=model.EyeShapeName=="Open" && model.BlinkAmount<=0 && opening<1-LoweredLid;
                    if(lowered){t.Lowered++;Tally.Add(t.LoweredWhy,why);}
                    if(d.CurrentExpression is "Annoyed" or "Angry"){t.Annoyed++;Tally.Add(t.AnnoyedWhy,why);}
                }
                if(frame%30==0){harness.Refresh();harness.BeforeYield();await g.ToSignal(g.GetTree(),SceneTree.SignalName.ProcessFrame);harness.AfterYield();}
            }
            double Share(int n,int of)=>Math.Round(100.0*n/Math.Max(1,of),2);
            object Top(IEnumerable<Dictionary<string,int>> all,int of)=>all.SelectMany(x=>x).GroupBy(x=>x.Key).Select(x=>(x.Key,Sum:x.Sum(y=>y.Value))).OrderByDescending(x=>x.Sum).Take(14).ToDictionary(x=>x.Key,x=>Share(x.Sum,of));
            int total=tallies.Sum(t=>t.Frames);
            var result=new{profile,seed,seconds,total,
                loweredPercent=Share(tallies.Sum(t=>t.Lowered),total),annoyedPercent=Share(tallies.Sum(t=>t.Annoyed),total),framesWithTwoEyePictures=tallies.Sum(t=>t.Layers),
                faces=Top(tallies.Select(t=>t.Faces),total),loweredWhy=Top(tallies.Select(t=>t.LoweredWhy),total),annoyedWhy=Top(tallies.Select(t=>t.AnnoyedWhy),total),
                tamagochi=states.Select((s,i)=>new{s.Name,lowered=Share(tallies[i].Lowered,tallies[i].Frames),annoyed=Share(tallies[i].Annoyed,tallies[i].Frames),faces=Top(new[]{tallies[i].Faces},tallies[i].Frames)}).ToArray()};
            string json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping});
            File.WriteAllText(Path.Combine(directory,"face-audit.json"),json);
            GD.Print($"FACE_AUDIT_OK: {profile} seed {seed}, {seconds} s: lowered lids {result.loweredPercent} %, annoyed {result.annoyedPercent} %, two eye pictures {result.framesWithTwoEyePictures}");
            g.GetTree().Quit();
        }
        catch(Exception error){GD.PushError("FACE_AUDIT_FAILED: "+error);g.GetTree().Quit(1);}
    }
}

// G.5A measurement: with MORI_FACE_CENSUS=1 any existing scene check (a lesson, an expedition, a race, a karate
// bout) also counts the faces every Tamagochi in it really shows. Off in the game; it only reads. Written next to the
// check's own isolated save as face-census.json.
internal static class TamagochiFaceCensus
{
    internal static readonly bool Enabled=OS.GetEnvironment("MORI_FACE_CENSUS")=="1" && OS.GetEnvironment("MORI_TEST_DIRECTORY").Length>0;
    private static readonly Dictionary<string,int> faces=new(),displeased=new();
    private static int frames,lowered,layers,unexplained;
    internal static void Count(ImportedTamagochi model)
    {
        if(!model.IsVisibleInTree())return;
        var d=model.ExpressionDiagnostics;var (opening,_)=model.DrawnLid();
        frames++;faces[d.CurrentExpression]=faces.GetValueOrDefault(d.CurrentExpression)+1;
        if(model.VisibleEyeLayers()>1)layers++;
        if(model.EyeShapeName=="Open" && model.BlinkAmount<=0 && opening<1-TamagochiFaceAudit.LoweredLid)lowered++;
        if(d.CurrentExpression is "Annoyed" or "Angry")
        {
            string why=$"{d.Reason} [{d.Controller}]";displeased[why]=displeased.GetValueOrDefault(why)+1;
            if(string.IsNullOrWhiteSpace(d.Reason) || d.Reason.StartsWith("Ordinary"))unexplained++;
        }
        if(frames%600==0)Write();
    }
    private static void Write()=>File.WriteAllText(Path.Combine(OS.GetEnvironment("MORI_TEST_DIRECTORY"),"face-census.json"),
        JsonSerializer.Serialize(new{frames,lowered,framesWithTwoEyePictures=layers,unexplainedDispleased=unexplained,faces,displeased},new JsonSerializerOptions{WriteIndented=true}));
}
