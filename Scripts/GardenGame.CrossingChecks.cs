using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --meadow-crossing-check: Pets that follow the player use the broken bridge and the stepping stones instead of
// running round the river. --meadow-crossing-review (graphical) writes the frames of a short film.
public partial class GardenGame
{
    private bool crossingCheckStarted;
    private void RunCrossingCheck(){if(crossingCheckStarted)return;crossingCheckStarted=true;CheckCrossings();}
    private async void CheckCrossings()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            bool review=OS.GetCmdlineUserArgs().Contains("--meadow-crossing-review") && DisplayServer.GetName()!="headless";
            GetWindow().Title="MoriGarden — Isolated crossing check";
            int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("CROSSING: "+description);}
            pet.GardenEggs.Clear();pet.Personality=new(){Energetic=70,Carefree=50};pet.Aggressiveness=50;
            pet.GardenEggs.Add(new(){Id="cross-timid",Hatched=true,Color="Yellow",Chao=new(){Name="Fern",Personality=new(){Energetic=-90,Kindness=20},Aggressiveness=-60}});
            pet.GardenEggs.Add(new(){Id="cross-plain",Hatched=true,Color="Blue",Chao=new(){Name="Pip"}});
            foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Chao!))){p.Run=400;p.Swim=0;p.Fly=0;p.Power=0;p.Bond=90;p.Energy=p.Fullness=95;p.Joy=60;p.Fun=60;}
            pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();
            SwitchZone(GardenZone.Expedition);GD.Seed(12);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;team.Discoveries.AutoScan=false;team.Plays=false;
            Check(nav.Crossings.Count==2 && team.Members.Count==3,"The meadow has two ways over the river: "+string.Join(", ",nav.Crossings.Select(c=>$"{c.Name} {c.Length:0} m")));
            var bridge=nav.Crossings[0];var stones=nav.Crossings[1];Vector3 observer=default;
            void Frame(){team.Step(dt,observer,camera);}
            void Place(Vector3 at)
            {
                for(int i=0;i<3;i++)
                {
                    var m=team.Members[i];m.ResetWaterTravel();m.Pet.State.Energy=m.Pet.State.Fullness=95;m.Pet.State.Joy=60;
                    m.Body.Position=nav.Nearest(at+new Vector3(0,0,-1.6f+1.6f*i));m.Body.ResetPhysicsInterpolation();m.SetIntent(ExpeditionIntent.Observe,m.Body.Position,1);
                }
            }
            float Walk(ExpeditionCompanion m,Vector3 goal){float sum=0;var at=m.Body.Position;foreach(var p in nav.Plan(m.Body,goal,null,out _)){sum+=ExpeditionCompanion.Flat(at,p);at=p;}return sum;}
            async Task<(int Frames,int Wet,int Over)> Follow(ExpeditionCrossing way,bool east,int limit)
            {
                var from=east ? way.West : way.East;var to=east ? way.East : way.West;float side=east ? 1 : -1;
                Place(from+Vector3.Left*side*2.2f);observer=nav.Nearest(to+Vector3.Right*side*2.4f);player.Position=observer;team.Command("Follow",observer);
                int wet=0,over=0,i=0;var seen=new bool[3];
                for(;i<limit;i++)
                {
                    Frame();
                    for(int k=0;k<3;k++)
                    {
                        var m=team.Members[k];if(!seen[k] && m.Crossing){seen[k]=true;over++;}
                        var at=m.Body.Position;if(nav.Water.Depth(new(at.X,at.Z))>.05f && ChaoBody.FeetY(m.Body)<nav.Water.LevelAt(new(at.X,at.Z))-.02f)wet++;
                    }
                    if(team.Members.All(m=>(m.Body.Position.X-to.X)*side>-1 && !m.Crossing))break;
                    if(i%1200==0)foreach(var m in team.Members)GD.Print($"CROSSING_TRACE {i/60}s {m.Pet.State.Name} {m.CrossingDebug} / {m.Intent} {m.RouteDebug} / {m.WaterDebug}");
                    if(i%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                return (i,wet,over);
            }
            if(review){await ReviewCrossing(bridge,stones,Place,p=>observer=p,()=>observer);GD.Print("CROSSING_REVIEW_OK");GetTree().Quit();return;}

            var first=team.Members[0];Place(bridge.West+Vector3.Left*2);var target=nav.Nearest(bridge.East+Vector3.Right*2.4f);
            float over=Walk(first,target);nav.CrossingCost=null;float round=Walk(first,target);
            nav.CrossingCost=(body,way)=>team.Members.FirstOrDefault(m=>m.Body==body)?.CrossingCost(way,nav.Area);
            Check(over>0 && over<round*.6f,$"The way over the bridge is {over:0} m, round the river {(round>0 ? round.ToString("0") : "none")} m");
            foreach(var (way,label) in new[]{(bridge,"bridge"),(stones,"stones")})
                foreach(bool east in new[]{true,false})
                {
                    foreach(var m in team.Members)if(east)m.Pet.State.History.Events.Clear();
                    int falls=team.Members.Sum(m=>m.CrossingFalls),recoveries=team.Members.Sum(m=>m.Recoveries);
                    var (frames,wet,went)=await Follow(way,east,60*120);
                    var notes=team.Members.Select(m=>m.Pet.State.History.Events.FirstOrDefault(e=>e.Source==way.Id)?.Description ?? "-").ToArray();
                    if(went<3 || frames>=60*120)throw new Exception($"Not everybody came over the {label} ({went}/3, {frames/60} s): "+string.Join(" | ",team.Members.Select(m=>$"{m.Pet.State.Name} {m.Body.Position} {m.CrossingDebug} {m.RouteDebug} {m.WaterDebug}")));
                    Check(wet==0 && team.Members.Sum(m=>m.CrossingFalls)==falls && team.Members.Sum(m=>m.Recoveries)==recoveries,$"All three came over the {label} to the {(east ? "east" : "west")} in {frames/60} s with dry feet");
                    if(east)Check(notes.All(n=>n.Contains(way.Name)),"They remember it: "+string.Join(" ",notes.Distinct()));
                }

            // Character: the timid one stops and looks down first; a crawler does not jump at all.
            var timid=team.Members.First(m=>m.Pet.Id=="cross-timid");foreach(var m in team.Members)m.Pet.State.History.Events.Clear();
            Check(timid.CrossingCost(bridge,nav.Area)>first.CrossingCost(bridge,nav.Area)+.3f,"To a timid Pet the bridge seems a longer way");
            first.Pet.State.Run=0;Check(first.CrossingCost(bridge,nav.Area)==null && Walk(first,nav.Nearest(first.Body.Position.X>bridge.West.X+8 ? bridge.West+Vector3.Left*3 : bridge.East+Vector3.Right*3))>over,"A Pet that still crawls goes round");first.Pet.State.Run=400;

            // Set down in the middle of the deck it walks off by itself.
            Place(bridge.West+Vector3.Left*3);observer=nav.Nearest(bridge.West+Vector3.Left*3);player.Position=observer;team.Command("Wait",observer);
            var deck=bridge.Legs[1].From.Lerp(bridge.Legs[1].To,.6f);team.Hold(first);Frame();first.EndHeld(deck+Vector3.Up*.02f);
            int left=0;for(;left<60*60 && (nav.CrossingUnder(first.Body.Position,ChaoBody.FeetY(first.Body))!=null || first.Crossing || left<60);left++)Frame();
            Check(left<60*60 && nav.Safe(first.Body.Position),$"Set down on the deck it finds its way to the bank ({left/60} s)");

            // Falling in is not the end: the ordinary rescue takes it to the bank, and it is remembered.
            Place(bridge.West+Vector3.Left*3);first.Body.Position=deck+Vector3.Up*.02f;first.UpdateGoal(bridge.East);for(int i=0;i<30;i++)Frame();
            Check(first.Crossing,"It is on its way over the bridge");
            first.Body.Position=bridge.Legs[2].From.Lerp(bridge.Legs[2].To,.5f) with{Y=nav.Water.LevelAt(new(bridge.Legs[2].From.X,bridge.Legs[2].From.Z))-.25f,Z=bridge.Legs[2].From.Z+2.4f};
            int swim=0;for(;swim<60*90 && !(nav.Safe(first.Body.Position) && first.WaterDebug=="none" && !first.Crossing);swim++)Frame();
            Check(swim<60*90 && first.CrossingFalls==1 && first.Pet.State.History.Events.Any(e=>e.Source==bridge.Id && e.Valence<0),$"After a fall into the river it reaches the bank ({swim/60} s) and remembers it");
            Check(first.CrossingCost(bridge,nav.Area)>1,"and is more careful with the bridge");
            GD.Print($"MEADOW_CROSSING_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("MEADOW_CROSSING_CHECK_FAILED: "+error);GD.Print("MEADOW_CROSSING_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
    private async Task ReviewCrossing(ExpeditionCrossing bridge,ExpeditionCrossing stones,Action<Vector3> place,Action<Vector3> observe,Func<Vector3> observer)
    {
        string folder=Path.GetDirectoryName(savePath)!;const float dt=1f/60;var team=expeditionTeam!;var nav=team.Navigation;int frame=0;
        teamUi.Visible=false;foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Visible=false;
        foreach(var way in new[]{bridge,stones})
        {
            place(way.West+Vector3.Left*2.2f);observe(nav.Nearest(way.East+Vector3.Right*2.4f));player.Position=observer();team.Command("Follow",observer());
            for(int i=0;i<60*70;i++)
            {
                team.Step(dt,observer(),camera);
                var lead=team.Members.Where(m=>m.Crossing).OrderBy(m=>m.Pet.Id=="cross-timid" ? 0 : 1).FirstOrDefault() ?? team.Members[0];
                var at=way==bridge ? bridge.Legs[2].From.Lerp(bridge.Legs[2].To,.5f) : lead.Body.Position;
                camera.GlobalPosition=at+new Vector3(-2.3f,1.5f,4.2f);camera.LookAt(at+Vector3.Up*.2f);
                if(i%6==0 && team.Members.Any(m=>m.Crossing))
                {
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(folder,$"film-{frame++:0000}.jpg"),.9f);
                }
                if(team.Members.All(m=>m.Body.Position.X>way.East.X-1 && !m.Crossing))break;
            }
            GD.Print($"FILM {way.Name} until {frame}");
        }
    }
}
