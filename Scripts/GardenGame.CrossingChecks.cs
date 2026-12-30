using System;
using System.Collections.Generic;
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
            pet.GardenEggs.Add(new(){Id="cross-timid",Hatched=true,Color="Yellow",Tamagochi=new(){Name="Fern",Personality=new(){Energetic=-90,Kindness=20},Aggressiveness=-60}});
            pet.GardenEggs.Add(new(){Id="cross-plain",Hatched=true,Color="Blue",Tamagochi=new(){Name="Pip"}});
            foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!))){p.Run=400;p.Swim=0;p.Fly=0;p.Power=0;p.Bond=90;p.Energy=p.Fullness=95;p.Joy=60;p.Fun=60;}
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
                        var at=m.Body.Position;if(nav.Water.Depth(new(at.X,at.Z))>.05f && TamagochiBody.FeetY(m.Body)<nav.Water.LevelAt(new(at.X,at.Z))-.02f)wet++;
                    }
                    if(team.Members.All(m=>(m.Body.Position.X-to.X)*side>-1 && !m.Crossing))break;
                    if(i%1200==0)foreach(var m in team.Members)GD.Print($"CROSSING_TRACE {i/60}s {m.Pet.State.Name} {m.CrossingDebug} / {m.Intent} {m.RouteDebug} / {m.WaterDebug}");
                    if(i%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                return (i,wet,over);
            }
            if(review){await ReviewCrossing(bridge,stones,Place,p=>observer=p,()=>observer);GD.Print("CROSSING_REVIEW_OK");GetTree().Quit();return;}

            // The player itself: up to both bridge ends, straight and slanting, walking, running and with a Pet in the arms' pace.
            {
                int walks=0;string stuck="";
                foreach(bool east in new[]{true,false})foreach(float aside in new[]{-1.05f,-.6f,-.2f,0,.3f,.7f,1.05f})foreach(float slant in new[]{-.45f,-.2f,0,.2f,.45f})
                {
                    var from=east ? bridge.West : bridge.East;float side=east ? 1 : -1;var start=new Vector2(from.X-side*1.6f,from.Z+aside-slant*1.6f);
                    if(Mathf.Abs(start.Y-from.Z)>1.35f)continue;
                    player.Position=new(start.X,WindfallMeadow.Height(start.X,start.Y)+.05f,start.Y);verticalSpeed=0;var way=new Vector3(side,0,slant).Normalized();walks++;
                    for(int i=0;i<30;i++)MovePlayer(dt,Vector3.Zero);
                    var trail=new List<Vector3>();
                    for(int i=0;i<150 && (player.Position.X-from.X)*side<1.9f && Mathf.Abs(player.Position.Z-from.Z)<1.02f;i++){MovePlayer(dt,way);trail.Add(player.Position);if(i>=12 && trail[i].DistanceTo(trail[i-12])<.30f){stuck+=$" [{(east ? "west" : "east")} {aside:0.0} {slant:0.0} at x+{(player.Position.X-from.X)*side:0.00} z{player.Position.Z-from.Z:+0.00;-0.00} y{player.Position.Y-from.Y:+0.00;-0.00}]";break;}}
                }
                Check(stuck=="",$"The player walks onto the bridge {walks} times without being held:{stuck}");
                if(OS.GetCmdlineUserArgs().Contains("--hero-only")){GD.Print($"CROSSING_CHECK_OK: {checks}");GetTree().Quit();return;}
            }
            var first=team.Members[0];Place(bridge.West+Vector3.Left*2);var target=nav.Nearest(bridge.East+Vector3.Right*2.4f);
            float over=Walk(first,target);nav.CrossingCost=null;float round=Walk(first,target);
            nav.CrossingCost=(body,way)=>team.Members.FirstOrDefault(m=>m.Body==body)?.CrossingCost(way,nav.Area);
            Check(over>0 && over<round*.6f,$"The way over the bridge is {over:0} m, round the river {(round>0 ? round.ToString("0") : "none")} m");
            // Nobody is held up on the stones or at the gap, wherever the player or a friend stands on the far side.
            float worst=0;string held="";
            foreach(var way in new[]{stones,bridge})foreach(bool east in new[]{true,false})foreach(var (past,friendThere) in new[]{(.3f,false),(1.2f,false),(1.8f,true)})
            {
                var from=east ? way.West : way.East;var to=east ? way.East : way.West;float side=east ? 1 : -1;
                foreach(var m in team.Members)m.Pet.State.History.Record(TamagochiMemoryKind.IndependentStudy,way.Id,nav.Area,"Knows it",.6f,.6f);
                Place(from+Vector3.Left*side*2.2f);observer=nav.Nearest(to+Vector3.Right*side*past);player.Position=observer;team.Command("Follow",observer);
                // A friend stands exactly where they come down.
                var landing=(east ? way.Legs[^2].To : way.Legs[1].From);if(friendThere){team.Members[2].Body.Position=landing;team.Members[2].Body.ResetPhysicsInterpolation();team.Members[2].SetIntent(ExpeditionIntent.Observe,landing,60);}
                var still=new float[3];var was=team.Members.Select(m=>m.Body.Position).ToArray();
                for(int i=0;i<60*45;i++)
                {
                    Frame();
                    for(int k=0;k<3;k++)
                    {
                        var m=team.Members[k];bool on=m.Crossing && m.Body.Position.X>MathF.Min(from.X,to.X)+.4f && m.Body.Position.X<MathF.Max(from.X,to.X)-.4f;
                        if(on && ExpeditionCompanion.Flat(m.Body.Position,was[k])<.02f)still[k]+=dt;else{still[k]=0;was[k]=m.Body.Position;}
                        if(still[k]>worst){worst=still[k];held=$"{m.Pet.State.Name} on the {way.Name} {(east ? "east" : "west")}, player {past} m past it: {m.CrossingDebug} friend {friendThere}; others "+string.Join(" | ",team.Members.Where(n=>n!=m).Select(n=>n.Body.Position+" "+n.CrossingDebug+" "+n.Intent));}
                    }
                    if(team.Members.All(m=>(m.Body.Position.X-to.X)*side>-.6f && !m.Crossing))break;
                    if(i%600==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                if(friendThere)team.Members[2].SetIntent(ExpeditionIntent.Observe,team.Members[2].Body.Position,1);
                GD.Print($"CROSSING_HELD {way.Name} {(east ? "east" : "west")} {past}: {worst:0.0} s; {held}");
            }
            Check(worst<2.1f,$"Nobody gets stuck on the way over: at most {worst:0.0} s in one place ({held})");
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

            // How to get over is thought out every time. The same place, many characters:
            var tally=new Dictionary<string,int>();var again=new Dictionary<string,int>();var spot=nav.Nearest(bridge.West.Lerp(stones.West,.5f));var beyond=nav.Nearest(bridge.East.Lerp(stones.East,.5f)+Vector3.Right*2);
            foreach(bool known in new[]{false,true})
                for(int i=0;i<160;i++)
                {
                    var r=new Random(i);int T()=>r.Next(-90,91);
                    var state=new PetState{Personality=new(){Energetic=T(),Carefree=T(),Kindness=T(),Solitude=T(),Curious=T(),Chatty=T(),Naive=T()},Aggressiveness=T(),Run=300,Swim=i%2==0 ? 0 : r.Next(150,900),Energy=85,Fullness=85};
                    if(known)state.History.Record(TamagochiMemoryKind.IndependentStudy,bridge.Id,nav.Area,"Was over the river.",.6f,.6f);
                    string choice=first.PreviewCrossing(new("over-"+i,"Pink",state),nav,spot,beyond) ?? "none";var into=known ? again : tally;into[choice]=into.GetValueOrDefault(choice)+1;
                }
            string Text(Dictionary<string,int> t)=>string.Join(", ",t.OrderByDescending(p=>p.Value).Select(p=>p.Key+" "+p.Value));
            GD.Print("CROSSING_FACTS: "+first.SwimBlock(nav,spot,beyond));
            Check(new[]{"Bridge","Stones","Swim"}.All(k=>tally.GetValueOrDefault(k)>=8) && tally.Keys.Any(k=>k is "Refuse" or "Call" or "Detour" or "Wait"),"The first time everyone decides by character: "+Text(tally));
            Check(again.Keys.All(k=>k is "Bridge" or "Stones" or "Swim" or "Jump" or "Fly" or "Wade") && again.Count>=3,"Whoever knows the river always goes over, each its own way: "+Text(again));

            // Six times there and back with the same three: nobody runs round, and they do not all do the same.
            foreach(var m in team.Members){m.Pet.State.History.Events.Clear();m.Pet.State.Swim=m==team.Members[2] ? 700 : 0;}
            var ways=team.Members.ToDictionary(m=>m,_=>new List<string>());float longest=0;
            for(int trip=0;trip<6;trip++)
            {
                bool east=trip%2==0;Place(nav.Nearest(east ? spot : beyond));observer=east ? beyond : spot;player.Position=observer;team.Command("Follow",observer);
                var start=team.Members.ToDictionary(m=>m,m=>m.CrossingDecisions);var gone=team.Members.ToDictionary(m=>m,_=>0f);var last=team.Members.ToDictionary(m=>m,m=>m.Body.Position);int i=0;
                for(;i<60*120;i++)
                {
                    Frame();foreach(var m in team.Members){gone[m]+=ExpeditionCompanion.Flat(last[m],m.Body.Position);last[m]=m.Body.Position;}
                    if(team.Members.All(m=>ExpeditionCompanion.Flat(m.Body.Position,observer)<7 && !m.Crossing && m.WaterDebug=="none"))break;
                    if(i%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                if(i>=60*120)throw new Exception($"Trip {trip+1}: not everybody is over: "+string.Join(" | ",team.Members.Select(m=>$"{m.Pet.State.Name} {m.Body.Position} {m.LastCrossingChoice} {m.CrossingDebug} {m.RouteDebug} {m.WaterDebug} {m.Intent}")));
                foreach(var m in team.Members){ways[m].Add(m.CrossingDecisions>start[m] ? m.LastCrossingChoice ?? "?" : "(no thought)");longest=Mathf.Max(longest,gone[m]);}
            }
            string all=string.Join(" | ",ways.Select(w=>w.Key.Pet.State.Name+": "+string.Join(" ",w.Value)));
            Check(longest<round*.8f && ways.Values.All(w=>w.Count(x=>x=="(no thought)")<=1),$"Six trips there and back, each thought out, nobody runs round the river (at most {longest:0} m of {round:0}): {all}");
            Check(ways.Values.SelectMany(w=>w).Where(x=>x!="(no thought)").Distinct().Count()>=2,"They do not all go the same way");foreach(var m in team.Members)m.Pet.State.Swim=0;

            // Character: the timid one stops and looks down first; a crawler does not jump at all.
            var timid=team.Members.First(m=>m.Pet.Id=="cross-timid");foreach(var m in team.Members)m.Pet.State.History.Events.Clear();
            Check(timid.CrossingCost(bridge,nav.Area)>first.CrossingCost(bridge,nav.Area)+.3f,"To a timid Pet the bridge seems a longer way");
            first.Pet.State.Run=0;Check(first.CrossingCost(bridge,nav.Area)==null && Walk(first,nav.Nearest(first.Body.Position.X>bridge.West.X+8 ? bridge.West+Vector3.Left*3 : bridge.East+Vector3.Right*3))>over,"A Pet that still crawls goes round");first.Pet.State.Run=400;

            // Set down in the middle of the deck it walks off by itself.
            Place(bridge.West+Vector3.Left*3);observer=nav.Nearest(bridge.West+Vector3.Left*3);player.Position=observer;team.Command("Wait",observer);
            var deck=bridge.Legs[1].From.Lerp(bridge.Legs[1].To,.6f);team.Hold(first);Frame();first.EndHeld(deck+Vector3.Up*.02f);
            int left=0;for(;left<60*60 && (nav.CrossingUnder(first.Body.Position,TamagochiBody.FeetY(first.Body))!=null || first.Crossing || left<60);left++)Frame();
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
                if(i%30==0 && way==stones)GD.Print($"FILM_TRACE {frame} "+string.Join(" | ",team.Members.Select(m=>$"{m.Pet.State.Name} {m.CrossingDebug} {m.Intent}")));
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
internal sealed partial class ExpeditionCompanion
{
    internal string SwimBlock(ExpeditionNavigation nav,Vector3 from,Vector3 player)
    {
        var at=Body.Position;int swim=Pet.State.Swim;
        try{Body.Position=from;Pet.State.Swim=600;return FindWater(nav,player) is not {} route ? "no water between" : $"width {route.Width:0.0} depth {route.Depth:0.00} clear {route.Swimmable} detour {route.Detour:0}: "+(CrossingFacts(WaterChoice.Swim,new WaterTrip(route,player),nav,1f/60) is var f ? $"{f.Blocked ?? "can swim"} effort {f.Effort:0.00} success {f.Success:0.00}" : "");}
        finally{Body.Position=at;Pet.State.Swim=swim;}
    }
    // For the check: which way another Pet would choose if it stood here.
    internal string? PreviewCrossing(ExpeditionPet other,ExpeditionNavigation nav,Vector3 from,Vector3 player)
    {
        var (was,at)=(Pet,Body.Position);var (last,away)=(lastCrossing,stayAway);
        try
        {
            Pet=other;Body.Position=from;lastCrossing=null;stayAway=0;
            if(FindWater(nav,player) is not {} route)return null;
            Body.Position=route.Near;
            return ChooseCrossing(new WaterTrip(route,player){Structures=StructuresNear(route,nav),Known=KnowsWayOver(route,nav)},nav).ToString();
        }
        finally{Pet=was;Body.Position=at;lastCrossing=last;stayAway=away;}
    }
}
