using System;
using System.Linq;
using Godot;

namespace Mori;

// A championship in the stadium: the same session as a single start, but what comes out of it goes into the table or the
// tree that lies in the save (SportsChampionships.cs, KarateChampionship.cs).
internal sealed partial class StadiumSession
{
    private ChampionshipRun? run;private KarateChampionshipRun? cup;private float asked;
    internal bool InChampionship=>run!=null || cup!=null;
    // The result of a race is in the table and another race follows.
    internal bool BetweenRaces=>run is {Over:false} && ResultsReady;
    internal ChampionshipPrize? ChampionshipPrize {get;private set;}
    internal void StartChampionship(string petId,string id)
    {
        var garden=owner();
        if(id==KarateChampionship.Id)
        {
            if(garden.Stadium.KarateChampionship==null){if(KarateChampionship.Refusal(garden,petId) is {} no){message(no);return;}KarateChampionship.Begin(garden,petId,Random.Shared.Next());}
            BeginTitleBout();return;
        }
        if(garden.Stadium.Championship==null){if(SportsChampionships.Refusal(garden,petId,id) is {} no){message(no);return;}SportsChampionships.Begin(garden,petId,id,Random.Shared.Next());}
        else if(garden.Stadium.Championship.Id!=id){message($"Finish the {garden.Stadium.Championship.Info.Title} first.");return;}
        BeginChampionshipRace();
    }
    internal void GiveUpChampionship(string id)
    {
        if(id==KarateChampionship.Id)owner().Stadium.KarateChampionship=null;else if(owner().Stadium.Championship?.Id==id)SportsChampionships.GiveUp(owner());
        save();
    }
    private bool Ready(ExpeditionPet? athlete,string name)
    {
        if(athlete==null){message(name+" cannot compete just now.");return false;}
        if(athlete.State.Energy<SportsChampionships.LeastEnergy){message(name+" needs a rest first.");return false;}
        return true;
    }
    private bool BeginChampionshipRace()
    {
        var next=owner().Stadium.Championship!;var athlete=SportsChampionships.Athlete(owner());if(!Ready(athlete,next.Row(next.PetId).Name))return false;
        Enter(athlete!,next.Next);run=next;cup=null;
        Race=new(next.Next,SportsChampionships.Entrants(next,athlete!));View=new(world);View.BuildRace(Race);ViewBuilt?.Invoke();Ui.Stage=$"Race {next.Race+1} of {next.Info.Races.Length}  ·  {next.Info.Title}";
        Ui.Totals=next.Rows.ToDictionary(r=>r.Id,r=>r.Points);save();Started?.Invoke();return true;
    }
    private bool BeginTitleBout()
    {
        var next=owner().Stadium.KarateChampionship!;var athlete=KarateChampionship.Athlete(owner());if(!Ready(athlete,next.PetName))return false;
        Enter(athlete!,new(KarateChampionship.Id,KarateChampionship.Title+"  ·  "+KarateChampionship.Rounds[next.Round],SportMode.Karate,"",4,KarateChampionship.Champion.Rating,Array.Empty<RaceSurface>(),KarateChampionship.Rounds.Length));cup=next;run=null;
        Bout=BoutWins=next.Round;Fight=KarateChampionship.Bout(next,athlete!);View=new(world);View.BuildKarate(Fight);ViewBuilt?.Invoke();Ui.Stage=KarateChampionship.Rounds[next.Round].ToUpperInvariant();save();Started?.Invoke();return true;
    }
    // The race is over, or the Pet has left it.
    private void SettleRace(TamagochiRace race,bool retired)
    {
        var now=run!;if(!SportsChampionships.Settle(owner(),now,race,retired))return;
        owner().Stadium.Cancel();ResultsReady=true;var row=now.Row(now.PetId);int place=row.Places[^1];
        string text=retired ? $"{row.Name} left the race: no points." : place==0 ? $"{row.Name} did not finish: no points." : $"{row.Name}: {StadiumUi.Place(place)}, +{SportsChampionships.Points(place)} points.";
        if(now.Over)
        {
            var shown=now.Table();int final=now.Place(now.PetId);ChampionshipPrize=SportsChampionships.Award(owner());
            // The last ceremony is for the whole championship: the podium follows the table.
            foreach(var racer in race.Entrants)racer.Place=Array.FindIndex(shown,r=>r.Id==racer.Id)+1;
            View!.PrizeCup=true;text+=$"\nChampionship:  {StadiumUi.Place(final)} of eight, {row.Points} points\n{ChampionshipPrize?.Message}";
        }
        else
        {
            float share=SportsChampionships.StartShare(row,Entrant!.State,now.Race);bool tired=Entrant.State.Energy<SportsChampionships.LeastEnergy;
            text+=$"\nNext:  {SportsCatalog.Course(now.Next.Course)!.Title}\nStamina {row.Stamina*100:0}% left, {share*100:0}% at the next start"+(tired ? $"\n{row.Name} needs a rest in the garden first." : $"  ·  Energy {Entrant.State.Energy:0}");
        }
        Ui.ChampionshipResults(now,text,!now.Over && Entrant!.State.Energy>=SportsChampionships.LeastEnergy);save();if(View!.Bodies.Count>0)TamagochiSounds.Play(View.Bodies[0],"mood");
    }
    private void SettleBout(TamagochiKarate fight,bool retired)
    {
        var now=cup!;int round=now.Round;string rival=fight.B.Pet.Name;var verdict=KarateChampionship.Settle(owner(),now,fight,retired,out var prize);if(verdict==null)return;
        owner().Stadium.Cancel();bool tired=Entrant!.State.Energy<SportsChampionships.LeastEnergy;string name=Entrant.State.Name;
        if(verdict==KarateChampionship.Verdict.Over)
        {
            ResultsReady=true;ChampionshipPrize=prize;if(prize?.Place==1)BoutWins=4;
            Ui.KarateChampionshipResults(now,(prize?.Place==1 ? $"{name} is the new Karate Champion!" : retired ? $"{name} left the mat." : $"{rival} wins. {name}: {StadiumUi.Place(prize?.Place ?? 5)}.")+"\n"+(prize?.Message ?? ""),false,"",owner().Stadium.ChampionshipHistory.LastOrDefault()?.Podium.FirstOrDefault()==KarateChampionship.Champion.Name ? KarateChampionship.Champion.Id : now.Winners[6]);
        }
        else
        {
            BetweenBouts=true;bool again=verdict==KarateChampionship.Verdict.Again;if(!again)BoutWins=now.Round;var next=KarateChampionship.Find(now.Opponent)!;
            Ui.KarateChampionshipResults(now,(again ? "A draw: the bout is fought again." : $"{KarateChampionship.Rounds[round]} won. Next: {KarateChampionship.Rounds[now.Round]} against {next.Name}, {next.Style}.")+(tired ? $"\n{name} needs a rest in the garden first." : $"\nEnergy {Entrant.State.Energy:0} / 100. You may go on now or later."),!tired,again ? "Fight again" : "Next bout");
        }
        save();TamagochiSounds.Play(View!.Bodies[0],"mood");
    }
    // Esc in the middle of a championship start: asked once, then it counts as lost.
    private void AskLeave()
    {
        if(!InChampionship || ResultsReady || BetweenBouts){Leave();return;}
        if(asked<=0){asked=4;Ui.Warn(run!=null ? "Esc again: leave this race without points" : "Esc again: leave the mat and lose the bout");return;}
        asked=0;Ui.Warn("");
        if(Race is {} race){for(int i=0;i<4000 && !race.Finished;i++)race.Step(.5f);SettleRace(race,true);}
        else if(Fight is {} fight){fight.Concede(Entrant!.Id);SettleBout(fight,true);}
    }
}
