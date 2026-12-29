using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --journey-check: one long walk with three Pets, the way a player goes: along the paths, with stops at the finds, berries
// and a camp. It measures what the Pets do with their time, how they feel at the end and whether anybody gets stuck.
// --journey-seed=N changes the characters and the dice.
public partial class GardenGame
{
    private bool journeyStarted;
    private void RunJourneyCheck(){if(journeyStarted)return;journeyStarted=true;CheckJourney();}
    private async void CheckJourney()
    {
        try
        {
            SetPhysicsProcess(false);Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);GetWindow().Title="MoriGarden — Isolated journey check";const float dt=1f/60;int checks=0;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("JOURNEY: "+description);}
            int seed=int.TryParse(OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--journey-seed="))?.Split('=')[1],out int given) ? given : 1;var dice=new Random(seed);
            pet.GardenEggs.Clear();
            pet.GardenEggs.Add(new(){Id="walk-a"+seed,Hatched=true,Color="Yellow",Tamagochi=new(){Name="Fern"}});pet.GardenEggs.Add(new(){Id="walk-b"+seed,Hatched=true,Color="Blue",Tamagochi=new(){Name="Pip"}});
            foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!)))
            {
                int Trait()=>dice.Next(-80,81);
                p.Personality=new(){Energetic=Trait(),Kindness=Trait(),Curious=Trait(),Chatty=Trait(),Solitude=Trait(),Carefree=Trait(),Naive=Trait(),Charm=Trait()};
                p.Run=dice.Next(150,500);p.Swim=dice.Next(50,500);p.Bond=70;p.Energy=90;p.Fullness=70;p.Joy=p.Fun=60;p.Curiosity=dice.Next(-40,90);p.Sociability=dice.Next(-40,90);p.Initiative=dice.Next(200,700);
            }
            pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();SwitchZone(GardenZone.Expedition);GD.Seed((ulong)seed);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;var finds=team.Discoveries;
            foreach(var a in team.Members)foreach(var b in team.Members)if(string.CompareOrdinal(a.Pet.Id,b.Pet.Id)<0)pet.SocialLink(a.Pet.Id,b.Pet.Id,create:true)!.Met=true;
            var stops=new (Vector2 At,float Stay)[]{(new(-9,14.6f),12),(new(-20,14),14),(new(-31,18),22),(new(-48,18),95),(new(-55,22),25),(new(-44,-6),25),(new(-28,-3),18),(new(-13,-7),25),(new(5,-20),12),(new(8,-34),25),(new(17,-30),20),(new(0,-5),14),(new(11,11),25),(new(1,24),10)};
            var at=nav.Nearest(new(0,0,23));player.Position=at;int step=0;
            var doing=team.Members.ToDictionary(m=>m,_=>new SortedDictionary<string,int>());var stuck=team.Members.ToDictionary(m=>m,_=>(Ticks:0,Worst:0,From:Vector3.Zero,Where:Vector3.Zero,Why:""));float farthest=0;int apart=0;
            async System.Threading.Tasks.Task Tick(Vector3 to)
            {
                player.Position=at=to;team.Step(dt,at,camera);step++;
                foreach(var m in team.Members)
                {
                    string what=finds.Sessions.FirstOrDefault(s=>s.Pet==m) is {} s ? "study/"+s.Phase+(s.Item.Interaction is Campfire ? " fire" : s.Item.Interaction is BerryBush ? " berries" : "") : m.Intent.ToString()+(m.Pet.State.RestCycle.IsSleeping() ? " asleep" : m.Partner!=null ? " pair" : "");
                    doing[m][what]=doing[m].GetValueOrDefault(what)+1;
                    float away=ExpeditionCompanion.Flat(m.Body.Position,at);farthest=Mathf.Max(farthest,away);if(away>22)apart++;
                    var t=stuck[m];bool walks=!m.AtGoal && !m.Transitioning && (m.Intent is ExpeditionIntent.Follow or ExpeditionIntent.Explore || what.StartsWith("study/Travel"));
                    if(!walks || ExpeditionCompanion.Flat(m.Body.Position,t.From)>.35f)stuck[m]=(0,t.Worst,m.Body.Position,t.Where,t.Why);
                    else stuck[m]=t.Ticks+1>t.Worst ? (t.Ticks+1,t.Ticks+1,t.From,m.Body.Position,what+" "+m.RouteDebug) : t with {Ticks=t.Ticks+1};
                    if(stuck[m].Ticks is 60 or 180 or 300)GD.Print($"JOURNEY_HALT {step/60f:0.0} {m.Pet.State.Name} {stuck[m].Ticks/60} s {what} at {m.Body.Position} busy {m.Busy} {m.BusyWith} action {m.Lifecycle.Current?.Phase} rest {m.Pet.State.RestCycle.Phase} v {m.Body.Velocity} air {m.MotionForCheck.Airborne} {m.RouteDebug}");
                }
                if(step%240==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            foreach(var (goal,stay) in stops)
            {
                var way=nav.Path(at,nav.Nearest(new(goal.X,0,goal.Y)));if(way.Length==0)throw new Exception($"The walk has no way from {at} to {goal}");
                foreach(var point in way)
                    while(ExpeditionCompanion.Flat(at,point)>.06f)
                    {
                        var next=at.MoveToward(new(point.X,at.Y,point.Z),2.3f*dt);
                        // A player waits for those who fall behind.
                        if(team.Members.Any(m=>ExpeditionCompanion.Flat(m.Body.Position,at)>13) && step%600<420)next=at;
                        next.Y=nav.Height(next.X,next.Z);await Tick(next);
                        if(step>60*60*40)throw new Exception("The walk does not end: the player waits for "+string.Join(", ",team.Members.Where(m=>ExpeditionCompanion.Flat(m.Body.Position,at)>13).Select(m=>m.Pet.State.Name+" "+m.Body.Position+" "+m.RouteDebug)));
                    }
                foreach(var fire in finds.Fires)if(stay>60 && ExpeditionCompanion.Flat(fire.GlobalPosition,at)<8)fire.Light();
                for(int i=0;i<stay*60;i++)await Tick(at);
                GD.Print($"JOURNEY_STOP {goal} at {step/60} s: "+string.Join(" | ",team.Members.Select(m=>$"{m.Pet.State.Name} E{m.Pet.State.Energy:0} F{m.Pet.State.Fullness:0} fun{m.Pet.State.Fun:0} joy{m.Pet.State.Joy:0} {ExpeditionCompanion.Flat(m.Body.Position,at):0.0}m")));
            }
            foreach(var m in team.Members)
            {
                var p=m.Pet.State;GD.Print($"JOURNEY_PET {p.Name} run {p.Run} swim {p.Swim} curiosity {p.Curiosity:0} sociability {p.Sociability:0} initiative {p.Initiative} | visits {pet.Expedition.Memory(m.Pet.Id).Objects.Count(r=>r.Visits>0)} crossings {m.CrossingsMade} recoveries {m.Recoveries}");
                GD.Print("JOURNEY_TIME "+p.Name+" "+string.Join(", ",doing[m].OrderByDescending(d=>d.Value).Select(d=>$"{d.Key} {100f*d.Value/step:0.0}%")));
                GD.Print($"JOURNEY_STUCK {p.Name} {stuck[m].Worst/60f:0.0} s at {stuck[m].Where} {stuck[m].Why}");
            }
            foreach(var e in finds.Events.GroupBy(e=>e.Action).OrderByDescending(g=>g.Count()))GD.Print($"JOURNEY_EVENT {e.Count()} {e.Key}");
            GD.Print($"JOURNEY_ALL {step/60} s, farthest {farthest:0.0} m, beyond 22 m {apart/60} s, fires {finds.Fires.Sum(f=>f.Stories)} stories {finds.Fires.Sum(f=>f.Songs)} songs, berries {finds.Bushes.Sum(b=>b.Eaten)}");
            Check(stuck.Values.All(s=>s.Worst<60*6),$"Nobody stands still on its way for long, at most {stuck.Values.Max(s=>s.Worst)/60f:0.0} s");
            Check(team.Members.Sum(m=>pet.Expedition.Memory(m.Pet.Id).Objects.Count(r=>r.Visits>0))>=6,"The Pets examined at least six things together");
            Check(team.Members.All(m=>m.Pet.State.Fullness>15 && m.Pet.State.Energy>10),"Nobody comes home starving or worn out");
            GD.Print($"JOURNEY_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("JOURNEY_CHECK_FAILED: "+error);GD.Print("JOURNEY_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
