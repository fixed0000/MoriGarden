using System;
using System.Linq;
using Godot;

namespace Mori;

internal sealed partial class StadiumSession
{
    private readonly Func<PetState> owner;
    private readonly Node3D world;
    private readonly Action save;
    private readonly Action<string> message;
    private readonly Action<bool> showResident;
    internal StadiumUi Ui {get;}
    internal TamagochiRace? Race {get;private set;}
    internal TamagochiKarate? Fight {get;private set;}
    internal StadiumView? View {get;private set;}
    internal ExpeditionPet? Entrant {get;private set;}
    internal SportsEvent? Event {get;private set;}
    internal SportsPrize? Prize {get;private set;}
    internal int BoutWins {get;private set;}
    internal int Bout {get;private set;}
    internal bool InCompetition=>Race!=null || Fight!=null;
    internal readonly TamagochiSimulationContext Physiology=new("stadium",TamagochiRestContext.None,illnessOnset:false);
    internal bool Blocking=>InCompetition || Ui.MenuVisible;
    internal bool BetweenBouts {get;private set;}
    internal bool ResultsReady {get;private set;}
    internal bool CanCheer=>Entrant is {} entrant && !ResultsReady && !BetweenBouts
        && (Race?.CanCheer(entrant.Id) ?? Fight?.CanCheer(entrant.Id) ?? false);
    private string ticket="";
    private int seed;
    private float elapsed;
    private Camera3D? activeCamera;
    private float voiceWait;
    internal int WatchIndex {get;private set;}
    // The race or karate scene was just built (the game applies its display settings to it).
    internal Action? ViewBuilt {get;set;}
    // Everybody stands at the start (the game shows the course first).
    internal Action? Started {get;set;}
    internal StadiumSession(Node3D parent,Node3D world,Func<PetState> owner,Action save,Action<string> message,Action<bool> showResident)
    {
        this.world=world;this.owner=owner;this.save=save;this.message=message;this.showResident=showResident;
        Ui=new();parent.AddChild(Ui);Ui.Initialize(owner);Ui.Start=Start;Ui.Leave=Leave;Ui.Next=Next;Ui.Cheer=Cheer;Ui.Worn=save;Ui.StartChampionship=StartChampionship;Ui.GiveUp=GiveUpChampionship;
    }
    internal void Watch(int index){if(Race!=null)WatchIndex=Math.Clamp(index,0,Race.Entrants.Count-1);}
    internal void Open(){if(InCompetition)return;Ui.Open();}
    internal void Start(string petId,string eventId)
    {
        var entrant=ExpeditionRoster.Free(owner()).FirstOrDefault(p=>p.Id==petId);var competition=SportsCatalog.Find(eventId);
        if(entrant==null || competition==null || !SportsCatalog.Open(competition,owner(),entrant.State) || entrant.State.Energy<15){message("Choose an eligible Tamagochi and an unlocked competition.");return;}
        Enter(entrant,competition);
        if(competition.Mode==SportMode.Race)
        {
            var entrants=new System.Collections.Generic.List<RaceEntrant>{new(petId,entrant.Color,entrant.State,seed)};
            entrants.AddRange(SportsRivals.Entrants(competition,seed));
            Race=new(competition,entrants);View=new(world);View.BuildRace(Race);ViewBuilt?.Invoke();
        }
        else BeginBout();
        save();Started?.Invoke();
    }
    // Everything a start has in common: who, what, and a ticket.
    private void Enter(ExpeditionPet entrant,SportsEvent competition)
    {
        string petId=entrant.Id;ClearView();Race=null;Fight=null;run=null;cup=null;ChampionshipPrize=null;asked=0;Ui.Stage="";Ui.Totals=null;Ui.Warn("");Entrant=entrant;Event=competition;
        // The competition owns the entrant's physiological updates while it lasts (no garden update).
        var competitor=entrant.State;entrant.State.Physiology.Enter(Physiology,()=>InCompetition && ReferenceEquals(Entrant?.State,competitor));owner().Stadium.LastPet=petId;ticket=owner().Stadium.Begin(petId,competition.Id);seed=Random.Shared.Next();
        Bout=BoutWins=0;ResultsReady=BetweenBouts=false;Prize=null;elapsed=0;WatchIndex=0;showResident(false);
        entrant.State.History.Visit("stadium","Tamagochi Stadium");
    }
    private void BeginBout()
    {
        ClearView();Race=null;ResultsReady=BetweenBouts=false;
        var rival=SportsRivals.All[(Bout+Event!.Level+2)%SportsRivals.All.Length];
        var opponent=rival.Create(Event.Rating+Bout*18);
        Fight=new(new(Entrant!.Id,Entrant.Color,Entrant.State,new System.Numerics.Vector2(-.65f,0),seed+Bout*17),new("npc-"+rival.Id,rival.Color,opponent,new System.Numerics.Vector2(.65f,0),seed+Bout*17+7,rival.Karate));
        View=new(world);View.BuildKarate(Fight);ViewBuilt?.Invoke();
    }
    internal void Step(float dt,Camera3D camera)
    {
        if(!InCompetition)return;activeCamera=camera;elapsed+=dt;voiceWait=Math.Max(0,voiceWait-dt);if(asked>0 && (asked-=dt)<=0)Ui.Warn("");
        if(!ResultsReady && !BetweenBouts){Physiology.BeginStep();Entrant!.State.Physiology.Step(Physiology,dt);}
        if(Race is {} race)
        {
            if(!ResultsReady)race.Step(dt);View!.Race(race,race.Entrants[WatchIndex].Id,camera,dt);
            string countdown=race.Countdown>0 ? $"Starting in {Mathf.CeilToInt(race.Countdown)}" : "";
            string board=string.Join("\n",race.Standings.Select(e=>$"{e.Place}. {e.Pet.Name}  {(e.FinishedAt>=0 ? e.FinishedAt.ToString("0.00")+"s" : (e.Distance/race.Course.Length*100).ToString("0")+"%")}"));
            var selected=race.Entrants[0];string segment=race.Course.Surfaces[race.Course.Locate(selected.Distance).Section].ToString();
            if(!ResultsReady)Ui.RaceHud(race,race.Entrants[WatchIndex]);
            if(race.Finished && !ResultsReady && run!=null)SettleRace(race,false);
            else if(race.Finished && !ResultsReady)
            {
                var result=Race.Entrants[0];Prize=SportsRewards.Apply(owner(),new(ticket,Entrant!.Id,Event!.Id,result.Place,result.FinishedAt<0 ? elapsed : result.FinishedAt,Cleared:result.FinishedAt>=0));ResultsReady=true;
                if(Prize?.Medal.Length>0 && JewelMedals.All.FirstOrDefault(m=>m.Course==Event.Medal) is {} jewel)View.PrizeMedal=jewel.Id;
                Ui.Results(board+$"\n\n{Entrant.State.Name}: place {result.Place}\n"+(Prize?.Message ?? "Entry closed.")+(Prize?.NewRecord==true ? "\nNew personal record!" : ""),false);save();
                TamagochiSounds.Play(View.Bodies[0],"mood");
            }
        }
        else if(Fight is {} fight)
        {
            if(fight.Finished || !ResultsReady && !BetweenBouts)fight.Step(dt);View!.Karate(fight,Entrant!.Id,camera,dt);
            Ui.KarateHud(fight,Bout+1,Event!.Bouts,BoutWins);
            if(fight.Finished && !ResultsReady && !BetweenBouts && cup!=null)SettleBout(fight,false);
            else if(fight.Finished && !ResultsReady && !BetweenBouts)
            {
                bool won=fight.Winner==Entrant.Id,draw=fight.Winner==null;if(won)BoutWins++;
                BetweenBouts=(won && Bout+1<Event!.Bouts) || draw;
                string result=draw ? "Draw" : (won ? Entrant.State.Name : fight.B.Pet.Name)+" wins";
                if(!BetweenBouts)
                {
                    Prize=SportsRewards.Apply(owner(),new(ticket,Entrant!.Id,Event!.Id,won ? 1 : 2,elapsed,BoutWins,won));ResultsReady=true;save();
                }
                Ui.Results($"Tournament victories: {BoutWins}/{Event!.Bouts}\n"+(BetweenBouts ? "Next bout is ready. You may continue or leave." : Prize?.Message ?? "Entry closed."),BetweenBouts,draw ? "Retry bout" : "Next bout");
                TamagochiSounds.Play(View.Bodies[0],"mood");
            }
        }
    }
    internal void Cheer()
    {
        bool heard=Race?.Cheer(Entrant!.Id) ?? Fight?.Cheer(Entrant!.Id) ?? false;
        if(heard && View!=null){View.Celebrate();if(voiceWait<=0){TamagochiSounds.Play(View.Bodies[0],"voice");voiceWait=.3f;}}
    }
    internal void Next()
    {
        if(BetweenRaces){BeginChampionshipRace();return;}
        if(BetweenBouts && cup!=null){BeginTitleBout();return;}
        if(!BetweenBouts || Fight==null)return;if(Fight.Winner==Entrant!.Id)Bout++;else seed=unchecked(seed+104729);
        BeginBout();
    }
    internal void Leave()
    {
        if(InCompetition && !ResultsReady)
        {
            // A championship waits in the save where it is: the same start is run again another time.
            if(cup==null && BetweenBouts && BoutWins>0)SportsRewards.Apply(owner(),new(ticket,Entrant!.Id,Event!.Id,99,elapsed,BoutWins,false,true));
            else owner().Stadium.Cancel();
            save();
        }
        Race=null;Fight=null;run=null;cup=null;ResultsReady=BetweenBouts=false;Ui.Stage="";Ui.Totals=null;Ui.Warn("");ClearView();Ui.HideAll();showResident(true);if(activeCamera!=null && GodotObject.IsInstanceValid(activeCamera))activeCamera.Fov=65;
    }
    internal void Key(Key key){if(key is Godot.Key.Q or Godot.Key.Space)Cheer();else if(Race!=null && key is Godot.Key.Left or Godot.Key.Right){WatchIndex=(WatchIndex+(key==Godot.Key.Right ? 1 : Race.Entrants.Count-1))%Race.Entrants.Count;}else if(key==Godot.Key.Escape)AskLeave();else if(key==Godot.Key.Enter && (BetweenBouts || BetweenRaces))Next();}
    private void ClearView(){View?.Dispose();View=null;}
    internal void Dispose(){Leave();if(GodotObject.IsInstanceValid(Ui)){Ui.GetParent().RemoveChild(Ui);Ui.QueueFree();}}
}
