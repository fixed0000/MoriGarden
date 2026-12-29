using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// `--championship-check`: a whole championship of races and the Karate Championship in the real stadium, through its menu,
// with a restart of the garden in between. `--karate-style-check`: the styles, the state and the player's support on the mat.
public partial class GardenGame
{
    private bool championshipCheckStarted;
    private const string Racer="cup-racer";
    private void RunChampionshipCheck(){if(championshipCheckStarted)return;championshipCheckStarted=true;CheckChampionships();}
    private void RunKarateStyleCheck(){if(championshipCheckStarted)return;championshipCheckStarted=true;CheckKarateStyles();}
    private static PetState CheckAthlete(string name,int value)=>new(){Name=name,Run=value,Swim=value,Fly=value,Power=value,Stamina=value,Energy=100,Fullness=95,Joy=80,Fun=80};
    // The stadium of a fresh garden on a save of its own; `value` are the abilities of the racer.
    private void StadiumFor(PetState garden)
    {
        stadium?.Dispose();stadium=null;pet=garden;pet.GardenSeconds=60;testMode=false;cinemaAsked=false;mainActivity=null;carrying=sleeping=false;petZone=GardenZone.Garden;SwitchZone(GardenZone.Stadium,restoring:true);cinemaQuiet=1e6f;
    }
    private async void CheckChampionships()
    {
        try
        {
            SetPhysicsProcess(false);bool drawn=DisplayServer.GetName()!="headless";string folder=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(folder);int checks=0;const float dt=1f/60;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("CHAMPIONSHIP: "+text);}
            async System.Threading.Tasks.Task Pass(int frames=1){for(int i=0;i<frames;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            async System.Threading.Tasks.Task Shot(string name){if(!drawn)return;UpdateUi();for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(Path.Combine(folder,name+".png"));}
            async System.Threading.Tasks.Task Steps(float seconds,Func<bool>? until=null){for(int i=0;i<seconds*60 && until?.Invoke()!=true;i++){stadium!.Step(dt,camera);if(i%240==0)await Pass();}}
            async System.Threading.Tasks.Task Finish()
            {
                // The start and the end run in the stadium as they are; the long middle of a race goes by its rules alone.
                await Steps(8,()=>stadium!.ResultsReady || stadium.BetweenBouts);if(stadium!.Race is {} race && !stadium.ResultsReady)for(int i=0;i<60*600 && !race.Finished;i++)race.Step(dt);
                await Steps(900,()=>stadium!.ResultsReady || stadium.BetweenBouts);if(!stadium!.ResultsReady && !stadium.BetweenBouts)throw new Exception("The start did not come to an end");}
            // The whole garden is closed and read again from its file.
            async System.Threading.Tasks.Task Restart(){Save();var again=SaveStore.Load(savePath,out _);StadiumFor(again);await Pass(2);stadium!.Open();}
            var garden=new PetState{Name="Mori"};garden.GardenEggs.Clear();garden.GardenEggs.Add(new(){Id=Racer,Hatched=true,Color="Yellow",Tamagochi=CheckAthlete("Fern",330)});garden.GardenEggs.Add(new(){Id="cup-other",Hatched=true,Color="Blue",Tamagochi=CheckAthlete("Pip",200)});
            StadiumFor(garden);await Pass(3);PetState Fern()=>pet.GardenEggs.Single(e=>e.Id==Racer).Tamagochi!;StadiumUi Ui()=>stadium!.Ui;

            // ---- The menu.
            stadium!.Open();Ui().Select(Racer,SportMode.Race);Ui().OpenChampionship("championship-sprout");await Pass(2);await Shot("menu-championships");
            Check(Ui().OnChampionships && Ui().CanEnter && Ui().EnterText=="Enter","The Sprout Championship is open to a beginner");
            foreach(var c in SportsChampionships.All)Check(c.Races.Length is >=3 and <=5 && c.Races.All(r=>SportsCatalog.Find(r)!=null),$"{c.Title}: {c.Races.Length} races on courses that exist");
            Ui().OpenChampionship("championship-grand");Check(!Ui().CanEnter,"The Grand Jewel Championship is closed at first");await Pass(2);await Shot("menu-closed");
            Ui().OpenChampionship(KarateChampionship.Id);Check(!Ui().CanEnter && Ui().Info.Contains(KarateChampionship.Requirement),"The Karate Championship wants a win in Expert Karate");

            // ---- The first race.
            Ui().OpenChampionship("championship-sprout");stadium.StartChampionship(Racer,"championship-sprout");var run=pet.Stadium.Championship!;
            Check(run!=null && stadium.Race!=null && stadium.InChampionship && stadium.Race.Entrants.Count==8,"Race 1 of 4 is on, with eight racers");
            string[] field=run!.Rows.Select(r=>r.Id).Order().ToArray();await Steps(6);await Shot("race-1");await Finish();
            Check(run.Race==1 && run.Rows.All(r=>r.Places.Count==1) && run.Rows.All(r=>r.Points==SportsChampionships.Points(r.Places[0])),"The first race is in the table: "+string.Join(" ",run.Table().Select(r=>r.Points)));
            Check(Ui().Table.Visible && Ui().Table.Rows.Length==8 && stadium.BetweenRaces && Fern().Athletics.Results.Count==0,"The common table is on the screen; the race is no single competition");
            await Steps(3);await Shot("table-1");float stamina=run.Row(Racer).Stamina,energy=Fern().Energy;Check(energy<100 && stamina<1,$"The race has cost something: {stamina*100:0}% Stamina left, Energy {energy:0}");

            // ---- A restart between two races.
            await Restart();run=pet.Stadium.Championship!;
            Check(run!=null && run.Race==1 && run.Rows.Select(r=>r.Id).Order().SequenceEqual(field) && Math.Abs(run.Row(Racer).Stamina-stamina)<.001f,"After a restart the championship, its eight and their points are still there");
            Ui().OpenChampionship("championship-sprout");Check(Ui().EnterText=="Continue" && Ui().CanEnter,"The menu offers to go on");await Pass(2);await Shot("menu-continue");
            Ui().Select("cup-other",SportMode.Race);Ui().OpenChampionship("championship-sprout");stadium!.StartChampionship("cup-other","championship-sprout");
            Check(stadium.Entrant!.Id==Racer && stadium.Race!.Entrants[0].Id==Racer,"Nobody can take the place of the Pet: Fern goes on, whoever is chosen");
            float share=SportsChampionships.StartShare(run!.Row(Racer),Fern(),1);Check(share<1 && share>stamina && Math.Abs(stadium.Race.Entrants[0].StaminaFraction-share)<.02f,$"It starts with what it has got back: {stamina*100:0}% to {share*100:0}%");
            Check(stadium.Race.Entrants.Select(e=>e.Id).Order().SequenceEqual(field),"The same eight are at the start again");

            // The game is closed in the middle of a race: that race is run again, nothing is lost or won.
            await Steps(12);await Restart();run=pet.Stadium.Championship!;Check(run.Race==1 && run.Rows.All(r=>r.Places.Count==1),"Closed in the middle of the second race: it waits to be run again");

            // ---- Leaving a race on purpose.
            stadium!.StartChampionship(Racer,run.Id);await Steps(5);int before=run.Row(Racer).Points;stadium.Key(Key.Escape);Check(!stadium.ResultsReady && Ui().Warning.Length>0,"Escape asks first");await Shot("escape-asks");
            await Steps(5);Check(Ui().Warning.Length==0 && !stadium.ResultsReady,"Without an answer the race goes on");stadium.Key(Key.Escape);stadium.Key(Key.Escape);
            Check(run.Race==2 && run.Row(Racer).Points==before && run.Row(Racer).Places[1]==0 && run.Rows.Count(r=>r.Places[1]>0)>=6,"A race that is left gives no points, the others finish it");
            Fern().Energy=8;stadium.Next();Check(run.Race==2 && stadium.ResultsReady,"Too tired: the next race waits");stadium.Leave();stadium.Open();Ui().OpenChampionship(run.Id);Check(!Ui().CanEnter,"The menu says that a rest is needed");
            Fern().Energy=100;

            // ---- To the end, as the best of the garden.
            Fern().Statistics=TamagochiStatistics.Legacy(900,900,900,900,900,300,300);
            int stars=pet.Stars;stadium.StartChampionship(Racer,run.Id);await Finish();Check(run.Race==3 && stadium.BetweenRaces && run.Row(Racer).Places[2]==1,"The third race is won");stadium.Key(Key.Enter);Check(stadium.Race!=null && !stadium.ResultsReady,"Enter leads to the next race");await Finish();
            Check(pet.Stadium.Championship==null && stadium.ChampionshipPrize!=null && pet.Stadium.ChampionshipHistory.Count==1,"The fourth race ends the championship");
            var table=Ui().Table.Rows;var record=Fern().Athletics.Championships["championship-sprout"];int place=Array.FindIndex(table,r=>r.Id==Racer)+1;
            Check(record.BestPlace==place && (place>3 || record.Cup.Length>0) && pet.Stars>stars,$"Fern is number {place}: cup {record.Cup}, Stars {stars} to {pet.Stars}");
            Check(stadium.Race!.Entrants.OrderBy(e=>e.Place).Take(3).Select(e=>e.Id).SequenceEqual(table.Take(3).Select(r=>r.Id)),"The three on the podium are the first three of the table");
            Check(pet.Stadium.ChampionshipHistory[0].Podium.SequenceEqual(table.Take(3).Select(r=>r.Name)),"The history names them");
            await Steps(5);await Shot("ceremony");stadium.Leave();

            // A second one, won clearly, and the first three get their own cups.
            pet.Stadium.ChampionshipHistory.Clear();Fern().Energy=100;stadium.Open();stadium.StartChampionship(Racer,"championship-sprout");Check(stadium.Race!=null,"The same championship can be entered again");
            for(int r=0;r<4;r++){await Finish();if(r<3){Fern().Energy=100;stadium.Next();}}
            record=Fern().Athletics.Championships["championship-sprout"];Check(record.Gold>=1 && record.Entries==2 && stadium.ChampionshipPrize!.Place==1,"A strong Pet wins the Gold Cup");await Steps(5);await Shot("ceremony-gold");stadium.Leave();
            await Restart();record=Fern().Athletics.Championships["championship-sprout"];Check(record.Gold>=1 && record.Entries==2 && pet.Stadium.ChampionshipHistory.Count==1,"The cup and the history are in the save");
            Check(TamagochiMedicalChart.Build(Racer,"Yellow",Fern()).Cups.Any(c=>c.Contains("Gold Cup of the Sprout")),"The medical chart names the cup");
            Ui().OpenChampionship("championship-sprout",history:true);await Pass(2);await Shot("menu-history");Ui().OpenChampionship("championship-sprout");await Pass(2);await Shot("menu-cup");

            // ---- Giving up.
            stadium!.StartChampionship(Racer,"championship-sprout");stadium.Leave();Check(pet.Stadium.Championship!=null,"Leaving the stadium keeps the championship");stadium.GiveUpChampionship("championship-sprout");
            Check(pet.Stadium.Championship==null && Fern().Athletics.Championships["championship-sprout"].Entries==2,"Giving it up clears the place for another");

            // ---- The Karate Championship.
            Fern().Athletics.Results["karate-expert"]=new(){Entries=1,Wins=1,BestPlace=1};Fern().Energy=100;stadium.Open();Ui().Select(Racer,SportMode.Karate);Ui().OpenChampionship(KarateChampionship.Id);Check(Ui().CanEnter,"After Expert Karate the invitation is there");await Pass(2);await Shot("menu-karate");
            stadium.StartChampionship(Racer,KarateChampionship.Id);var cup=pet.Stadium.KarateChampionship!;Check(cup.Round==0 && stadium.Fight!=null && stadium.Fight.B.Id==cup.Opponent,"The quarter-final is on");
            await Steps(9);await Shot("karate-bout");
            for(int round=0;round<4;round++)
            {
                if(stadium!.Fight is {Finished:false} fight)
                {
                    // The bout is decided by hand here; that a Pet can win by itself is measured in the engine-free tests.
                    fight.B.Health=1;fight.A.Health=fight.A.MaxHealth;fight.A.Zeal=100;
                }
                while(true){await Finish();if(stadium.BetweenBouts && cup.Draws>0){stadium.Next();stadium.Fight!.B.Health=1;continue;}break;}
                if(stadium.ResultsReady)break;
                Check(cup.Round==round+1 && cup.Winners.Count==new[]{4,6,7}[round] && Ui().Tree.Run==cup,$"{KarateChampionship.Rounds[round]} won, the tree goes on: next {KarateChampionship.NameOf(cup,cup.Opponent)}");
                await Steps(1);await Shot("karate-tree-"+(round+1));
                if(round==1)
                {
                    int left=cup.Winners.Count;string next=cup.Opponent;stadium.Leave();await Restart();cup=pet.Stadium.KarateChampionship!;Check(cup.Winners.Count==left && cup.Opponent==next,"After a restart the tree is the same");
                    Fern().Energy=100;Ui().OpenChampionship(KarateChampionship.Id);Check(Ui().EnterText=="Continue" && Ui().CanEnter,"The menu offers the final");stadium!.StartChampionship(Racer,KarateChampionship.Id);
                }
                else{Fern().Energy=100;stadium.Next();}
                if(round==2)Check(stadium!.Fight!.B.Id==KarateChampionship.Champion.Id,"The champion waits in the Title Bout");
            }
            Check(stadium!.ChampionshipPrize is {Place:1} && Fern().Athletics.Championships[KarateChampionship.Id].Gold==1 && pet.Stadium.KarateChampionship==null && pet.Stadium.ChampionshipHistory.Last().Podium[0]=="Fern","Fern is the Karate Champion");
            await Steps(1);await Shot("karate-champion");stadium.Leave();
            Fern().Energy=100;stadium.StartChampionship(Racer,KarateChampionship.Id);await Steps(5);stadium.Key(Key.Escape);stadium.Key(Key.Escape);
            Check(stadium.ResultsReady && stadium.ChampionshipPrize is {Place:>=5} && pet.Stadium.KarateChampionship==null,"Leaving the mat is a lost bout, and the tournament goes to its end without Fern");await Steps(1);await Shot("karate-out");stadium.Leave();
            await Restart();Check(pet.Stadium.ChampionshipHistory.Count==3 && Fern().Athletics.Championships[KarateChampionship.Id].Entries==2,"Everything is in the save");
            GD.Print($"CHAMPIONSHIP_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("CHAMPIONSHIP_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }

    private async void CheckKarateStyles()
    {
        try
        {
            SetPhysicsProcess(false);bool drawn=DisplayServer.GetName()!="headless";string folder=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(folder);int checks=0;const float dt=1f/60;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("KARATE: "+text);}
            async System.Threading.Tasks.Task Pass(int frames=1){for(int i=0;i<frames;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            async System.Threading.Tasks.Task Shot(string name){if(!drawn)return;UpdateUi();for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(Path.Combine(folder,name+".png"));}
            var garden=new PetState{Name="Mori"};garden.GardenEggs.Clear();garden.GardenEggs.Add(new(){Id=Racer,Hatched=true,Color="Yellow",Tamagochi=CheckAthlete("Fern",500)});StadiumFor(garden);await Pass(3);
            PetState fern=pet.GardenEggs[0].Tamagochi!;var session=stadium!;
            async System.Threading.Tasks.Task Until(Func<TamagochiKarate,bool> done,float seconds=100){for(int i=0;i<seconds*60 && !done(session.Fight!);i++){session.Step(dt,camera);if(i%240==0)await Pass();}if(!done(session.Fight!))throw new Exception("It did not happen on the mat");}
            void Begin(){session.Leave();fern.Energy=100;session.Start(Racer,"karate-beginner");}

            // ---- The four ranks and their opponents.
            Check(SportsCatalog.Events.Count(e=>e.Mode==SportMode.Karate)==4,"There are still four ranks");Check(SportsRivals.All.Select(r=>r.Karate).Distinct().Count()==6,"The rivals have all six styles between them");
            var seen=new System.Collections.Generic.HashSet<KarateStyle>();
            foreach(string rank in new[]{"beginner","standard","expert","super"})
            {
                fern.Athletics.Results["karate-"+rank]=new(){Entries=1,Wins=1,BestPlace=1};fern.Energy=100;session.Start(Racer,"karate-"+rank);if(session.Fight==null)throw new Exception(rank+" did not start");
                for(int bout=0;bout<8 && session.Fight is {} f && !session.ResultsReady;bout++)
                {
                    var rival=SportsRivals.All.Single(r=>"npc-"+r.Id==f.B.Id);if(f.B.Style!=rival.Karate)throw new Exception(rival.Name+" fights "+f.B.Style);seen.Add(f.B.Style);
                    f.B.Health=1;f.A.Zeal=100;f.A.Health=f.A.MaxHealth;await Until(x=>x.Finished);session.Step(dt,camera);fern.Energy=100;if(session.BetweenBouts)session.Next();
                }
                session.Leave();
            }
            Check(seen.Count>=5,"The rivals of the four ranks fight in their own styles: "+string.Join(", ",seen));
            // The place itself, without the captions of the bout.
            Begin();await Until(f=>f.Time>4);async System.Threading.Tasks.Task Look(string name,Vector3 from,Vector3 to,float fov){if(!drawn)return;var hall=session.View!.Root;session.Ui.HideAll();foreach(var label in hall.FindChildren("*","Label3D",true,false).Cast<Label3D>())if(label.Text!="TAMAGOCHI KARATE")label.Hide();camera.Fov=fov;camera.GlobalPosition=hall.ToGlobal(from);camera.LookAt(hall.ToGlobal(to));await Shot(name);}
            await Look("court-picture",new(1.35f,1.25f,3.1f),new(-.05f,.62f,-1.0f),50);await Look("court",new(3.6f,2.5f,5.6f),new(0,.5f,-1.2f),52);await Look("court-hall",new(0,1.25f,-2.6f),new(0,1.0f,-5.9f),44);await Look("court-guardian-left",new(-1.9f,1.0f,-.7f),new(-2.75f,.78f,-2.95f),42);await Look("court-guardian-right",new(1.9f,1.0f,-.7f),new(2.75f,.78f,-2.95f),42);await Look("court-judge",new(0,.55f,-.55f),new(0,.36f,-1.75f),44);
            // The judge holds the flags in its paws, whatever it does with them.
            void Held(string when){var hall=session.View!.Root;var art=(ImportedTamagochi)hall.FindChild("RefereeArt",true,false);foreach(string f in new[]{"RefereeFlagL","RefereeFlagR"}){var flag=(Node3D)hall.FindChild(f,true,false);float gap=new[]{true,false}.Min(r=>ImportedTamagochi.PawTip(art,r)!.Value.DistanceTo(flag.GlobalPosition));if(gap>.05f)throw new Exception($"{when}: {f} is {gap:0.000} m away from the paw");}}
            session.Step(dt,camera);await Pass(5);Held("During the bout");GD.Print($"KARATE_COURT: {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)} primitives, {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} draw calls");
            Begin();await Until(f=>f.Time>6);await Shot("style-hud");Check(session.Fight!.B.Style!=KarateStyle.Balanced,"The opponent on the mat is "+session.Fight.B.Style);

            // ---- Zeal, meditation and the player.
            Begin();session.Fight!.A.Zeal=1;await Until(f=>f.A.Action==KarateAction.Meditate && f.A.ActionTime>.6f);await Shot("meditation");Check(session.Fight.A.Meditations>0,"Without Zeal it sits down and meditates");
            float zeal=session.Fight.A.Zeal;int cheers=0;for(int i=0;i<60*12 && session.Fight.A.Action==KarateAction.Meditate;i++){session.Fight.B.Position=new(1,0);if(i%12==0 && session.CanCheer){session.Cheer();cheers++;}session.Step(dt,camera);}
            Check(cheers>0 && session.Fight.A.Zeal>zeal,$"Cheering helps it up: Zeal {zeal:0} to {session.Fight.A.Zeal:0} after {cheers} calls");
            // Without the player it gets up as well.
            Begin();session.Fight!.A.Zeal=1;await Until(f=>f.A.Meditations>0);for(int i=0;i<60*40 && !session.Fight.Finished && session.Fight.A.Action==KarateAction.Meditate;i++){session.Fight.B.Position=new(1,.9f);session.Fight.A.Health=session.Fight.A.MaxHealth;session.Step(dt,camera);}
            Check(session.Fight.Finished || session.Fight.A.Action!=KarateAction.Meditate,"Nobody meditates for ever");

            // ---- Knockdown, knockout, ring out.
            Begin();var fight=session.Fight!;fight.B.Health=1;fight.A.Zeal=100;await Until(f=>f.Finished);await Pass(2);for(int i=0;i<40;i++)session.Step(dt,camera);await Shot("knockout");Held("For the winner");await Look("court-judge-win",new(0,.55f,-.55f),new(0,.36f,-1.75f),44);session.Step(dt,camera);Check(fight.Winner==Racer && fight.Method is "Knockout" or "Ring Out",$"The last blow ends the bout: {fight.Method}");
            bool out_=false;for(int again=0;again<8 && !out_;again++){Begin();fight=session.Fight!;fight.B.Position=new(1.15f,0);fight.A.Position=new(.8f,0);await Until(f=>f.Finished);out_=fight.Method=="Ring Out";}
            for(int i=0;i<25;i++)session.Step(dt,camera);await Shot("ring-out");Check(out_ && (fight.A.RingFalling || fight.B.RingFalling || Math.Max(Math.Abs(fight.B.Position.X),Math.Abs(fight.B.Position.Y))>TamagochiKarate.HalfExtent || Math.Max(Math.Abs(fight.A.Position.X),Math.Abs(fight.A.Position.Y))>TamagochiKarate.HalfExtent),"Pushed over the edge: Ring Out");

            // ---- The style of the Pet comes from its character and abilities, its state changes the tempo.
            var tired=CheckAthlete("Tired",500);tired.Energy=16;var fresh=CheckAthlete("Fresh",500);float Tempo(PetState p){var a=new KarateFighter("a","Red",p,new(-.65f,0),3);return KarateStyles.Now(a).Pause;}
            Check(Tempo(tired)>Tempo(fresh),$"A tired Pet fights slower: pause {Tempo(fresh):0.00} to {Tempo(tired):0.00}");
            float spent=100;Begin();fight=session.Fight!;await Until(f=>f.Time>15 || f.Finished);Check(fight.A.Zeal<spent || fight.A.Meditations>0,"Zeal goes down while it fights");
            float energy=fern.Energy;await Until(f=>f.Finished);session.Leave();Check(fern.Energy<=energy,"The bout costs Energy");
            session.Open();session.Ui.Select(Racer,SportMode.Karate);await Pass(2);await Shot("menu-style");Check(session.Ui.Info.Contains("fights "+KarateStyles.StyleOf(fern)),"The menu names the style: "+KarateStyles.StyleOf(fern));
            GD.Print($"KARATE_STYLE_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("KARATE_STYLE_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
}
