using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --race-audit: the four Beginner races in the real window, once with a strong and once with a weak
// selected Tamagochi. Measures the rendered athletes against the real course colliders and saves
// screenshots from the ordinary race camera. Generated athletes only; the profile is MORI_TEST_DIRECTORY.
public partial class GardenGame
{
    private bool raceAuditStarted;
    private int raceAuditFrames;
    private void RunRaceAudit(){if(raceAuditStarted || ++raceAuditFrames<3)return;raceAuditStarted=true;AuditRaces();}

    private sealed class RacerTrace
    {
        public string Name="";public float MaxStep,RunGapMin=99,RunGapMax=-99,FootMin=99,FootMax=-99,ClimbWallMin=99,ClimbWallMax=-99,ExhaustedSeconds,MinStamina=999,Finish=-1;
        public int Penetrations,Trips,Place,FloatFrames,SinkFrames;public string WorstStep="",Penetrated="";
        public readonly List<string> Phases=new();
        public readonly TamagochiFlightPoseTrace FlightPose=new();
    }

    private async void AuditRaces()
    {
        try
        {
            SetPhysicsProcess(false);
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            var log=new StringBuilder();void Line(string text){GD.Print("RACE_AUDIT: "+text);log.AppendLine(text);}
            var space=GetWorld3D().DirectSpaceState;
            float Ground(Vector3 at)
            {
                var hit=space.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.6f,at+Vector3.Down*3,1));
                return hit.Count>0 ? ((Vector3)hit["position"]).Y : float.NaN;
            }
            using var probe=new SphereShape3D{Radius=.07f};
            bool Inside(Vector3 at){using var query=new PhysicsShapeQueryParameters3D{Shape=probe,CollisionMask=1,Transform=new(Basis.Identity,at)};return space.IntersectShape(query,1).Count>0;}
            float WallAhead(Node3D body)
            {
                var from=body.GlobalPosition+Vector3.Up*.22f;var forward=body.GlobalBasis.Z;
                var hit=space.IntersectRay(PhysicsRayQueryParameters3D.Create(from-forward*.05f,from+forward*1.2f,1));
                return hit.Count>0 ? ((Vector3)hit["position"]).DistanceTo(from) : 9;
            }
            string[] courses={"crab-pool","stump-valley","mushroom-forest","block-canyon"};
            var summary=new List<object>();
            string only=OS.GetEnvironment("MORI_RACE_ONLY");bool resultsOnly=only=="results"; // "results": only the saved-results part
            bool verifyFlight=OS.GetCmdlineUserArgs().Contains("--race-flight-pose");
            int measuredRacers=0;
            foreach(string athleteId in new[]{"stadium-fern","stadium-pip"})foreach(string course in courses)
            {
                if(resultsOnly || only.Length>0 && !(athleteId+"/"+course).Contains(only))continue;
                SetupStadiumDemo();var session=stadium!;var athlete=pet.GardenEggs.Single(e=>e.Id==athleteId).Tamagochi!;athlete.Energy=100;
                session.Start(athleteId,"race-"+course+"-1");var race=session.Race!;
                if(verifyFlight)
                    foreach(var body in session.View!.Bodies)
                        body.GetChildren().OfType<ImportedTamagochi>().Single().SetPhysicsProcess(false);
                var traces=race.Entrants.Select(e=>new RacerTrace{Name=e.Pet.Name}).ToArray();var last=new Vector3[8];var shots=new HashSet<string>();
                string tag=(athleteId=="stadium-fern" ? "strong" : "weak")+"-"+course;
                async Task Shot(string name)
                {
                    if(!shots.Add(name))return;
                    if(only.Length>0)Line($"SHOT {name} camera={camera.GlobalPosition} tamagochi={session.View!.Bodies[race.Entrants.IndexOf(race.Entrants[0])].GlobalPosition} d={race.Entrants[0].Distance:0.00} phase={race.Entrants[0].Traversal.Phase}");await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,tag+"-"+name+".png"));
                }
                bool tripped=false;float clock=0;int frame=0;
                while(!session.ResultsReady && clock<240)
                {
                    for(int sub=0;sub<2 && !session.ResultsReady;sub++)
                    {
                        // One forced stumble per run on the flat, so the fall is seen in every audit.
                        var watched=race.Entrants[0];
                        if(!tripped && race.Countdown<=0 && watched.Distance>race.Course.Length*.12f && watched.Traversal.Phase==RaceObstaclePhase.Run && !watched.Traversal.OwnsMovement && course=="mushroom-forest"){race.Trip(watched);tripped=true;}
                        session.Step(1f/60,camera);clock+=1f/60;frame++;if(sub==0)UpdateUi();
                        var bodies=session.View!.Bodies;
                        for(int i=0;i<race.Entrants.Count;i++)
                        {
                            var racer=race.Entrants[i];var body=bodies[i];var trace=traces[i];var at=body.GlobalPosition;
                            if(frame>2 && !race.Finished){float step=at.DistanceTo(last[i]);if(step>trace.MaxStep){trace.MaxStep=step;trace.WorstStep=$"{racer.Traversal.Phase}/{racer.Action} d={racer.Distance:0.00}";}}
                            last[i]=at;
                            var art=body.GetChildren().OfType<ImportedTamagochi>().Single();
                            if(verifyFlight)
                            {
                                art._PhysicsProcess(1f/60);
                                trace.FlightPose.Sample(art,racer.Traversal.Phase==RaceObstaclePhase.Glide &&
                                    ImportedTamagochi.RaceGuidedFlight(racer.Pet,racer.Traversal.Phase));
                            }
                            if(race.Countdown>0 || race.Finished)continue;
                            string phase=racer.Action is RaceAction.Fall or RaceAction.Prone or RaceAction.Rise ? racer.Action.ToString() : racer.Action==RaceAction.Finish ? "Finish" : racer.Traversal.Phase.ToString();
                            if(trace.Phases.Count==0 || trace.Phases[^1]!=phase)
                            {
                                // Where the Tamagochi leaves the ground: its distance to the platform rim in its own lane
                                // (positive = still on the platform), and the floor under it just before.
                                if(phase=="Takeoff" && course=="stump-valley")
                                {
                                    var center=race.Course.Anchors[2];var mine=racer.Traversal.Position;float flat=new Vector2(mine.X-center.X,mine.Z-center.Z).Length();
                                    float floor=Ground(at);
                                    Line($"TAKEOFF {racer.Pet.Name} lane {racer.Lane:0.00} fly {racer.Pet.FlyAbility} run {racer.Pet.RunAbility}: {RaceCourse.StumpRadius-flat:0.00} m inside the rim, body {at.Y:0.00} floor {floor:0.00}");
                                }
                                trace.Phases.Add(phase);
                            }
                            if(racer.Action==RaceAction.Fall && racer.TripAge<.02f)trace.Trips++;
                            trace.MinStamina=Mathf.Min(trace.MinStamina,racer.Fatigue);if(racer.Winded && racer.FinishedAt<0)trace.ExhaustedSeconds+=1f/60;
                            bool onFoot=racer.Action==RaceAction.Move && racer.Traversal.Phase==RaceObstaclePhase.Run && !racer.Traversal.OwnsMovement && race.Course.TravelSurface(racer.Distance,racer.Pet,racer.Lane)==RaceSurface.Run;
                            if(onFoot)
                            {
                                float ground=Ground(at);
                                if(!float.IsNaN(ground))
                                {
                                    float gap=at.Y-ground;trace.RunGapMin=Mathf.Min(trace.RunGapMin,gap);trace.RunGapMax=Mathf.Max(trace.RunGapMax,gap);
                                    float foot=Mathf.Min((art.FindChild("FootL",true,false) as Node3D)?.GlobalPosition.Y ?? at.Y,(art.FindChild("FootR",true,false) as Node3D)?.GlobalPosition.Y ?? at.Y)-ground;
                                    trace.FootMin=Mathf.Min(trace.FootMin,foot);trace.FootMax=Mathf.Max(trace.FootMax,foot);
                                    if(gap>.08f)trace.FloatFrames++;if(gap<-.06f)trace.SinkFrames++;
                                    if(gap<-.06f && trace.SinkFrames==1 && only.Length>0){var hit=space.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.6f,at+Vector3.Down*3,1));Line($"SINK {racer.Pet.Name} d={racer.Distance:0.00} at={at} hit={(Vector3)hit["position"]} by={((Node)(GodotObject)hit["collider"]).GetParent()?.Name}/{((Node)(GodotObject)hit["collider"]).Name} normal={(Vector3)hit["normal"]}");}
                                }
                            }
                            if(racer.Traversal.Phase is RaceObstaclePhase.Climb or RaceObstaclePhase.Mount && racer.Action==RaceAction.Move)
                            {float wall=WallAhead(body);trace.ClimbWallMin=Mathf.Min(trace.ClimbWallMin,wall);trace.ClimbWallMax=Mathf.Max(trace.ClimbWallMax,racer.Traversal.Phase==RaceObstaclePhase.Climb ? wall : trace.ClimbWallMax);}
                            if(racer.Action==RaceAction.Move && racer.Traversal.Phase is not (RaceObstaclePhase.Swim or RaceObstaclePhase.EnterWater or RaceObstaclePhase.LeaveWater) && Inside(at+Vector3.Up*.24f)){trace.Penetrations++;if(trace.Penetrated.Length==0)trace.Penetrated=$"{racer.Traversal.Phase} d={racer.Distance:0.00}";}
                        }
                    }
                    var me=race.Entrants[0];string now=me.Action is RaceAction.Fall or RaceAction.Prone or RaceAction.Rise ? me.Action.ToString().ToLowerInvariant() : me.Traversal.Phase.ToString().ToLowerInvariant();
                    if(course=="stump-valley" && me.Traversal.Phase==RaceObstaclePhase.Run && race.Course.Sample(me.Distance) is {Section:1,Fraction:>.82f})await Shot("ramp-top");
                    if(course=="stump-valley" && me.Traversal.Phase==RaceObstaclePhase.FailedFlight && me.Traversal.Position.Y<1.6f)await Shot("failedflight-low");
                    if(race.Countdown>0 && race.Countdown<1.2f)await Shot("start");
                    else if(!race.Finished && (me.Traversal.OwnsMovement ? me.Traversal.Progress>.45f : true) && me.FinishedAt<0)
                    {
                        if(me.Action is RaceAction.Fall or RaceAction.Prone or RaceAction.Rise){if(me.TripAge>.5f && me.Action!=RaceAction.Fall || me.Action==RaceAction.Rise)await Shot(now);}
                        else if(now!="run" || clock>6 && !shots.Contains("run"))await Shot(now);
                    }
                    if(session.ResultsReady)break;
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                if(verifyFlight)
                    foreach(var trace in traces.Where(t=>t.FlightPose.Samples>=20))
                    {
                        Line($"RACE_FLIGHT_POSE {tag} {trace.Name}: {trace.FlightPose}");
                        if(!trace.FlightPose.Steady)throw new Exception($"Final race flight pose deviates for {trace.Name}: {trace.FlightPose}");
                        measuredRacers++;
                    }
                for(int i=0;i<30;i++){session.Step(1f/60,camera);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
                await Shot("ceremony");
                var record=athlete.Athletics.Results.GetValueOrDefault("race-"+course+"-1");
                Line($"== {tag}: finished={race.Finished} time={race.Time-3:0.00}s place={race.Entrants[0].Place} entries={record?.Entries} best={record?.BestSeconds:0.00} prize='{session.Prize?.Message}' owner-results={pet.Athletics.Results.Count}");
                for(int i=0;i<race.Entrants.Count;i++)
                {
                    var r=race.Entrants[i];var t=traces[i];t.Place=r.Place;t.Finish=r.FinishedAt;
                    var skill=course switch{"crab-pool"=>r.Pet.SwimAbility,"stump-valley"=>r.Pet.FlyAbility,"block-canyon"=>r.Pet.PowerAbility,_=>r.Pet.RunAbility};
                    Line($"  {i} {t.Name,-7} skill={skill,4} run={r.Pet.RunAbility,4} place={t.Place} t={t.Finish:0.00} step={t.MaxStep:0.000}({t.WorstStep}) gap={t.RunGapMin:0.000}..{t.RunGapMax:0.000} float={t.FloatFrames} sink={t.SinkFrames} foot={t.FootMin:0.000}..{t.FootMax:0.000} wall={t.ClimbWallMin:0.00}..{t.ClimbWallMax:0.00} inside={t.Penetrations}({t.Penetrated}) trips={t.Trips} stamina={t.MinStamina:0.0} tired={t.ExhaustedSeconds:0.0}s");
                    Line($"     phases: {string.Join(">",t.Phases)}");
                }
                session.Leave();
            }
            if(only.Length>0 && !resultsOnly)goto Done;
            // ---- Results on a copied real save (old format without any sports data) ----
            {
                string input=OS.GetEnvironment("MORI_RACE_INPUT");if(!File.Exists(input))throw new Exception("MORI_RACE_INPUT copy is required.");
                int failures=0;void Check(bool ok,string text){Line((ok ? "PASS " : "FAIL ")+text);if(!ok)failures++;}
                pet=SaveStore.Load(input,out string warning);pet.Stadium.Cancel();carrying=false;SwitchZone(GardenZone.Stadium,restoring:true);
                Check(warning=="" && pet.Athletics.Results.Count==0 && pet.GardenEggs.All(e=>e.Tamagochi==null || e.Tamagochi.Athletics.Results.Count==0),"old save without sports data loads with empty records");
                var resident=pet.GardenEggs.First(e=>e.Hatched && e.Tamagochi!=null);var tamagochi=resident.Tamagochi!;var session=stadium!;
                (int Stars,int Place,float Seconds) Run(string id)
                {
                    tamagochi.Energy=100;int before=pet.Stars;session.Start(resident.Id,id);if(session.Race==null)throw new Exception("race did not start for "+resident.Id);
                    // Until the race itself closes: a slow crawler out of race Stamina may need its whole time limit
                    // (SA2B Stamina rules: no refill, crawl when empty), longer than a fixed 600 s.
                    int steps=(int)((3+session.Race.TimeLimit+30)/.1f);
                    for(int i=0;i<steps && !session.ResultsReady;i++)session.Step(.1f,camera);
                    if(!session.ResultsReady)throw new Exception($"race did not close within its own time limit ({session.Race.TimeLimit:0} s)");
                    var me=session.Race!.Entrants[0];var outcome=(pet.Stars-before,me.Place,me.FinishedAt);
                    int stars=pet.Stars;session.Step(.1f,camera);session.Step(.1f,camera);Check(pet.Stars==stars,"results screen does not pay the same finished race twice");
                    session.Leave();return outcome;
                }
                var first=Run("race-mushroom-forest-1");var record=tamagochi.Athletics.Results["race-mushroom-forest-1"];
                Check(record.Entries==1 && pet.Athletics.Results.Count==0 && pet.GardenEggs.Where(e=>e!=resident && e.Tamagochi!=null).All(e=>e.Tamagochi!.Athletics.Results.Count==0),$"result belongs to the selected resident {tamagochi.Name} only (place {first.Place}, {first.Seconds:0.00}s, +{first.Stars} stars)");
                Check(Math.Abs(record.BestSeconds-first.Seconds)<.001f,"first finish sets the best time");
                var second=Run("race-mushroom-forest-1");
                Check(record.Entries==2 && Math.Abs(record.BestSeconds-Math.Min(first.Seconds,second.Seconds))<.001f,$"best time keeps the faster run ({first.Seconds:0.00} / {second.Seconds:0.00} -> {record.BestSeconds:0.00})");
                int expected=first.Place==1 && second.Place==1 ? 4 : second.Place==1 ? (record.Wins==1 ? 10 : 4) : Math.Max(1,5-second.Place);
                Check(second.Stars==expected,$"repeat race pays ordinary stars by the existing rules (+{second.Stars}, expected +{expected})");
                string ticket=pet.Stadium.Begin(resident.Id,"race-mushroom-forest-3");var top=new SportsOutcome(ticket,resident.Id,"race-mushroom-forest-3",1,30);
                int was=pet.Stars;var prize=SportsRewards.Apply(pet,top);int paid=pet.Stars-was;
                Check(prize!=null && prize.Cup.Length>0 && prize.Toy.Length>0 && paid==14,$"first level-3 win: cup, toy, +{paid} stars");
                Check(SportsRewards.Apply(pet,top)==null && pet.Stars==was+paid,"the same receipt cannot pay twice");
                ticket=pet.Stadium.Begin(resident.Id,"race-mushroom-forest-3");was=pet.Stars;var again=SportsRewards.Apply(pet,new(ticket,resident.Id,"race-mushroom-forest-3",1,29))!;
                Check(again.Cup=="" && again.Toy=="" && again.Medal=="" && pet.Stars-was==6 && tamagochi.Athletics.Cups.Count==1,$"repeat win: ordinary +{pet.Stars-was} stars, no second cup/medal/toy");
                Save();var loaded=SaveStore.Load(savePath,out warning);var back=loaded.GardenEggs.Single(e=>e.Id==resident.Id).Tamagochi!;
                Check(warning=="" && back.Athletics.Results["race-mushroom-forest-1"].Entries==2 && back.Athletics.Results["race-mushroom-forest-3"].BestSeconds==29 && back.Athletics.Cups.SetEquals(tamagochi.Athletics.Cups) && loaded.GardenEggs.Count==pet.GardenEggs.Count && loaded.Stadium.Toys.Contains("champion-rattle"),"records, cup, toy and residents survive saving and loading");
                Line(failures==0 ? "RESULTS_OK" : "RESULTS_FAILED "+failures);
            }
            Done:
            if(verifyFlight && measuredRacers==0)throw new Exception("No race entrant completed a measurable steady glide");
            File.WriteAllText(Path.Combine(directory,"race-audit.txt"),log.ToString());
            GD.Print("RACE_AUDIT_DONE");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("RACE_AUDIT_FAILED: "+error);GetTree().Quit(1);}
    }
}
