using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Mori;

// G.6 measurement: "--dancing-check --dancing-free --seed=N --seconds=S" (isolated profile only). A garden
// of six Pets of different character, all of whom know singing, drawing and dancing, lives by itself in the
// reproducible harness of the autonomy probe. Nothing is arranged: it counts the dances that really began,
// ended and were broken off (and why), the time each Pet spends with every activity, the pauses between
// dances, places that stay reserved without an owner and any Pet doing two things at once.
internal static class TamagochiDanceAudit
{
    internal static bool Run(GardenGame g){_=Execute(g);return true;}
    private sealed class Tally
    {
        internal float Dance,Watch,Sing,Draw,Asleep;internal int Double;
        internal readonly Dictionary<string,int> Actions=new(),Reasons=new();
        internal readonly List<double> Starts=new(),Gaps=new();internal double EndedAt=-1;
        internal int Started,Completed,Cancelled;
        internal static void Add(Dictionary<string,int> d,string key)=>d[key]=d.GetValueOrDefault(key)+1;
    }
    private static async System.Threading.Tasks.Task Execute(GardenGame g)
    {
        try
        {
            string Argument(string key,string fallback)=>OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--"+key+"="))?[(key.Length+3)..] ?? fallback;
            ulong seed=ulong.Parse(Argument("seed","1450"));int seconds=int.Parse(Argument("seconds","1800"));
            string directory=Path.GetDirectoryName(AutonomyTwinProbe.Get<string>(g,"savePath"))!;Directory.CreateDirectory(directory);
            g.SetPhysicsProcess(false);GD.Seed(seed);
            PetState Actor(string name,TamagochiPersonality traits,int run,int dancing)
            {
                var s=new PetState{Name=name,Run=run,Swim=200,Fullness=80,Energy=80,Fun=65,Joy=60,SocialNeed=35,PersonalitySchemaVersion=1,Personality=traits,FavoriteToy="Rattle"};
                s.Skills[TamagochiLessonCatalog.Dancing]=dancing;s.Skills[TamagochiLessonCatalog.Drawing]=3;s.Skills[TamagochiLessonCatalog.Singing]=3;return s;
            }
            // The seed also changes who they are: ids decide tastes, pauses and first moments.
            string tag=$"dance{seed}-";
            var pet=Actor("Calm",new(),180,3);pet.GardenEggs.Clear();
            var others=new (string Name,TamagochiPersonality Traits,int Run,int Level)[]{("Grumpy",new(){Kindness=-90,Charm=-70,Carefree=-60,Solitude=50},180,2),("Lively",new(){Energetic=90,Carefree=80,Chatty=60},260,5),
                ("Loner",new(){Solitude=90,Chatty=-70},180,4),("Curious",new(){Curious=95,Kindness=50},220,1),("Baby",new(){Naive=70,Kindness=30},0,3)};
            for(int i=0;i<others.Length;i++)
                pet.GardenEggs.Add(new(){Id=tag+others[i].Name.ToLowerInvariant(),Hatched=true,Color="White",X=19+i*1.4f,Z=12.5f+i%2*2,Tamagochi=Actor(others[i].Name,others[i].Traits,others[i].Run,others[i].Level)});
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
            var levels=states.Select(s=>TamagochiAcademy.Level(s,TamagochiLessonCatalog.Dancing)).ToArray();
            // A garden that is looked after: nobody starves or drops with fatigue, moods stay ordinary.
            void Care(){foreach(var s in states){s.Joy=Math.Clamp(s.Joy,45,80);s.SocialNeed=Math.Min(s.SocialNeed,60);s.Energy=Math.Max(s.Energy,30);s.Fullness=Math.Max(s.Fullness,35);}}
            await g.ToSignal(g.GetTree(),SceneTree.SignalName.PhysicsFrame);await g.ToSignal(g.GetTree(),SceneTree.SignalName.PhysicsFrame);
            TamagochiLeisure.ForgetReachability();var harness=new AutonomyTwinProbe.Harness(g);PhysicsServer3D.SetActive(false);
            const float dt=1f/30;int orphanSpots=0,orphanPlaces=0,most=0,mostWatchers=0,crowded=0,worstOrphan=0,orphanRun=0;float closest=99;
            int poseLeft=0;var log=new List<string>();
            for(int frame=0;frame<seconds*30;frame++)
            {
                if(frame%30==0)Care();
                pet.GardenSeconds+=dt;g.StepMoriPhysiology(dt);g._PhysicsProcess(dt);harness.Step(frame,dt);
                var eggs=(GardenEgg[])AutonomyTwinProbe.Get(g,"GardenResidents")!;var friendArt=AutonomyTwinProbe.Get<Node3D>(g,"friendArt");double now=frame*dt;
                var singing=TamagochiSongStage.Active;var drawing=TamagochiDrawingStage.Active;var stage=TamagochiDanceStage.Active;
                int active=0,watching=0;
                for(int i=0;i<states.Length;i++)
                {
                    var egg=i==0 ? null : eggs.FirstOrDefault(e=>e.Data.Id==pet.GardenEggs[i-1].Id);if(i>0 && egg==null)continue;
                    var body=i==0 ? friend : (CharacterBody3D)egg!;var art=i==0 ? friendArt : egg!.Art;var layer=i==0 ? g.MainLayer : egg!.Layer;
                    var dance=layer.Autonomy.Leisure.Dancing;var eye=layer.Autonomy.DanceWatcher;var t=tallies[i];
                    if(dance.Active){t.Dance+=dt;active++;}
                    if(eye.Watching){t.Watch+=dt;watching++;}
                    bool sings=singing.Any(s=>s.Body==body),draws=drawing.Any(d=>d.Body==body);if(sings)t.Sing+=dt;if(draws)t.Draw+=dt;
                    if(states[i].RestCycle.IsSleeping())t.Asleep+=dt;
                    if((dance.Active ? 1 : 0)+(sings ? 1 : 0)+(draws ? 1 : 0)+(eye.Watching ? 1 : 0)>1 || dance.Active && states[i].RestCycle.IsSleeping())t.Double++;
                    if(!dance.Active && ImportedTamagochi.Dances(art))poseLeft++;
                    Tally.Add(t.Actions,dance.Active ? "Dancing" : g.IndividualActionFor(body)?.Lifecycle.Current?.Type ?? (states[i].RestCycle.IsSleeping() ? "Sleeping" : "Wandering or idle"));
                    if(dance.Started>t.Started){t.Started=dance.Started;t.Starts.Add(now);if(t.EndedAt>=0)t.Gaps.Add(now-t.EndedAt);log.Add($"{now:0}s {states[i].Name} starts {dance.Current?.Title} L{dance.Level}");}
                    if(dance.Completed>t.Completed){t.Completed=dance.Completed;t.EndedAt=now;log.Add($"{now:0}s {states[i].Name} finished");}
                    if(dance.Cancelled>t.Cancelled){t.Cancelled=dance.Cancelled;Tally.Add(t.Reasons,dance.LastReason);log.Add($"{now:0}s {states[i].Name} broken off: {dance.LastReason}");}
                }
                var entries=TamagochiPerchChoice.Registry(friend).Entries;int spots=entries.Count(e=>e.Request.Key.Kind=="DanceSpot"),places=entries.Count(e=>e.Request.Key.Kind==TamagochiDanceWatcher.PlaceKind);
                orphanSpots+=spots!=active ? 1 : 0;orphanPlaces+=places!=watching ? 1 : 0;orphanRun=spots!=active || places!=watching ? orphanRun+1 : 0;worstOrphan=Math.Max(worstOrphan,orphanRun);
                most=Math.Max(most,stage.Count);mostWatchers=Math.Max(mostWatchers,stage.Select(d=>d.Watchers).DefaultIfEmpty().Max());crowded+=stage.Count>TamagochiDanceStage.MaximumDancers ? 1 : 0;
                for(int i=0;i<stage.Count;i++)for(int j=i+1;j<stage.Count;j++)closest=Math.Min(closest,new Vector2(stage[i].Body.Position.X-stage[j].Body.Position.X,stage[i].Body.Position.Z-stage[j].Body.Position.Z).Length());
                if(frame%30==0){harness.Refresh();harness.BeforeYield();await g.ToSignal(g.GetTree(),SceneTree.SignalName.ProcessFrame);harness.AfterYield();}
            }
            var layers=new[]{g.MainLayer}.Concat(((GardenEgg[])AutonomyTwinProbe.Get(g,"GardenResidents")!).Select(e=>e.Layer)).ToArray();
            double P(float v)=>Math.Round(100*v/seconds,2);
            var rows=states.Select((s,i)=>
            {
                var t=tallies[i];var leisure=layers[i].Autonomy.Leisure;string id=i==0 ? "main" : pet.GardenEggs[i-1].Id;int frames=Math.Max(1,t.Actions.Values.Sum());
                return new{s.Name,level=levels[i],stillLevel=TamagochiAcademy.Level(s,TamagochiLessonCatalog.Dancing),t.Started,t.Completed,t.Cancelled,reasons=t.Reasons,dancePercent=P(t.Dance),singPercent=P(t.Sing),drawPercent=P(t.Draw),watchPercent=P(t.Watch),sleepPercent=P(t.Asleep),
                    cooldown=Math.Round(TamagochiCreativeSkills.Cooldown(TamagochiCreativeSkills.Dancing,id),0),shortestPause=t.Gaps.Count==0 ? -1 : Math.Round(t.Gaps.Min(),0),pauses=t.Gaps.Select(x=>Math.Round(x)).ToArray(),
                    songs=leisure.Singing.Completed,drawings=leisure.Drawing.Completed,watched=layers[i].Autonomy.DanceWatcher.Snapshot(),considered=leisure.Dancing.Considered,wished=leisure.Dancing.Wished,lastAdmission=leisure.Dancing.LastAdmission,
                    doubleFrames=t.Double,actions=t.Actions.OrderByDescending(a=>a.Value).Take(14).ToDictionary(a=>a.Key,a=>Math.Round(100.0*a.Value/frames,1))};
            }).ToArray();
            var result=new{seed,seconds,started=tallies.Sum(t=>t.Started),completed=tallies.Sum(t=>t.Completed),cancelled=tallies.Sum(t=>t.Cancelled),
                reasons=tallies.SelectMany(t=>t.Reasons).GroupBy(r=>r.Key).ToDictionary(r=>r.Key,r=>r.Sum(x=>x.Value)),dancePercent=Math.Round(100*tallies.Sum(t=>t.Dance)/seconds/states.Length,2),mostPercent=P(tallies.Max(t=>t.Dance)),
                songs=rows.Sum(r=>r.songs),drawings=rows.Sum(r=>r.drawings),watched=layers.Sum(l=>l.Autonomy.DanceWatcher.Watched),glanced=layers.Sum(l=>l.Autonomy.DanceWatcher.Glanced),ignored=layers.Sum(l=>l.Autonomy.DanceWatcher.Ignored),cheered=layers.Sum(l=>l.Autonomy.DanceWatcher.Cheered),
                orphanSpotFrames=orphanSpots,orphanPlaceFrames=orphanPlaces,longestOrphanFrames=worstOrphan,poseLeftFrames=poseLeft,doubleFrames=tallies.Sum(t=>t.Double),most,mostWatchers,closest=Math.Round(closest,2),pets=rows,log};
            var options=new JsonSerializerOptions{WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
            File.WriteAllText(Path.Combine(directory,"dancing-free.json"),JsonSerializer.Serialize(result,options));
            var problems=new List<string>();void Need(bool ok,string what){if(!ok)problems.Add(what);}
            Need(result.completed>=3,$"only {result.completed} natural dances in {seconds} s");
            Need(result.mostPercent<20 && result.dancePercent<12,$"dancing takes over: {result.dancePercent} % of all time, one Pet {result.mostPercent} %");
            Need(result.doubleFrames==0,$"{result.doubleFrames} frames of doing two things");
            Need(worstOrphan<=2 && poseLeft<=2,$"reservations without an owner (longest {worstOrphan} frames), pose left {poseLeft}");
            Need(crowded==0 && mostWatchers<=TamagochiDanceStage.MaximumWatchers,"too many dancers or watchers");
            Need(rows.All(r=>r.level==r.stillLevel),"dancing changed a level");
            Need(rows.All(r=>r.shortestPause<0 || r.shortestPause>=r.cooldown-1),"a dance began before the re-use period was over");
            Need(result.songs+result.drawings>0 && rows.All(r=>r.actions.Count>=4),"nothing else happens in the garden");
            string line=$"seed {seed}, {seconds} s: {result.started} dances began, {result.completed} finished, {result.cancelled} broken off; {result.dancePercent} % of the time (at most {result.mostPercent} %); {result.songs} songs, {result.drawings} drawings; watched {result.watched}, glanced {result.glanced}, ignored {result.ignored}";
            if(problems.Count>0){GD.PushError("DANCING_FREE_FAILED: "+line+" :: "+string.Join("; ",problems));g.GetTree().Quit(1);return;}
            GD.Print("DANCING_FREE_OK: "+line);g.GetTree().Quit();
        }
        catch(Exception error){GD.PushError("DANCING_FREE_FAILED: "+error);g.GetTree().Quit(1);}
    }
}
