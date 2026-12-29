using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public sealed class SportsRecord
{
    public int Entries {get;set;}
    public int Wins {get;set;}
    public int BestPlace {get;set;}=99;
    public float BestSeconds {get;set;}
    public int BoutWins {get;set;}
    public int BestBouts {get;set;}
}
public sealed class TamagochiAthletics
{
    public Dictionary<string,SportsRecord> Results {get;set;}=new();
    public HashSet<string> Medals {get;set;}=new();
    public HashSet<string> Cups {get;set;}=new();
    // The jewel medal worn on the chest in the garden (a medal id), or none.
    public string WornMedal {get;set;}="";
    // The championships this Pet has raced or fought to the end, with its cups (SportsChampionships.cs).
    public Dictionary<string,ChampionshipRecord> Championships {get;set;}=new();
    public string KarateRank
    {
        get
        {
            int progress=0;foreach(var entry in Results){var e=SportsCatalog.Find(entry.Key);if(e?.Mode!=SportMode.Karate)continue;int best=entry.Value.Wins>0 ? 5 : Math.Clamp(entry.Value.BestBouts,0,5);if(best>0)progress=Math.Max(progress,(e.Level-1)*5+best);}
            return progress==0 ? "Unranked" : progress>=20 ? "Grand Master" : progress<=10 ? (11-progress)+" Kyu" : (progress-10)+" Dan";
        }
    }
    public void Validate()
    {
        Results=(Results ?? new()).Where(p=>DiscoveryMemory.ValidId(p.Key) && p.Value!=null).Take(128).ToDictionary(p=>p.Key,p=>p.Value);
        foreach(var r in Results.Values){r.Entries=Math.Clamp(r.Entries,0,1000000);r.Wins=Math.Clamp(r.Wins,0,r.Entries);r.BestPlace=Math.Clamp(r.BestPlace,1,99);r.BoutWins=Math.Clamp(r.BoutWins,0,1000000);r.BestBouts=Math.Clamp(r.BestBouts,0,5);r.BestSeconds=float.IsFinite(r.BestSeconds) ? Math.Clamp(r.BestSeconds,0,3600) : 0;}
        Medals=new((Medals ?? new()).Where(DiscoveryMemory.ValidId).Take(128));Cups=new((Cups ?? new()).Where(DiscoveryMemory.ValidId).Take(32));
        Championships=(Championships ?? new()).Where(p=>SportsChampionships.Title(p.Key).Length>0 && p.Value!=null).ToDictionary(p=>p.Key,p=>p.Value);foreach(var record in Championships.Values)record.Validate();
        if(JewelMedals.Of(WornMedal)==null || !Medals.Contains(WornMedal))WornMedal="";
    }
}
public sealed class StadiumProgress
{
    public string? ActiveTicket {get;set;}
    public string? ActivePet {get;set;}
    public string? ActiveEvent {get;set;}
    public string LastPet {get;set;}="main";
    public HashSet<string> Toys {get;set;}=new();
    public List<string> Receipts {get;set;}=new();
    // The races somebody of this garden has won: what opens the next ones for everybody.
    public HashSet<string> Won {get;set;}=new();
    // The championship and the Karate Championship somebody is in just now: they wait here between two starts, also when
    // the game is closed. Leaving a start does not end them (Cancel below only closes the one competition).
    public ChampionshipRun? Championship {get;set;}
    public KarateChampionshipRun? KarateChampionship {get;set;}
    public const int HistoryLimit=64;
    public List<ChampionshipEntry> ChampionshipHistory {get;set;}=new();
    // Every Pet of the save, also one that is in a cocoon or at school just now.
    internal static IEnumerable<PetState> Everybody(PetState owner)=>new[]{owner}.Concat((owner.GardenEggs ?? new()).Where(e=>e?.Tamagochi!=null).Select(e=>e.Tamagochi!));
    // Wins from before the shared progress (or brought by a Pet) count as well.
    public void Collect(PetState owner)
    {
        foreach(var state in Everybody(owner))foreach(var result in state.Athletics.Results)
            if(result.Value.Wins>0 && SportsCatalog.Events.Any(e=>e.Id==result.Key && e.Mode==SportMode.Race))Won.Add(result.Key);
    }
    public string Begin(string pet,string competition)
    {ActivePet=pet;ActiveEvent=competition;return ActiveTicket=Guid.NewGuid().ToString("N");}
    public void Cancel(){ActiveTicket=ActivePet=ActiveEvent=null;}
    public void Validate()
    {
        Toys=new((Toys ?? new()).Where(t=>t is "champion-rattle" or "karate-ball" or "canyon-car"));Receipts=(Receipts ?? new()).Where(DiscoveryMemory.ValidId).Distinct().TakeLast(64).ToList();
        Won=new((Won ?? new()).Where(id=>SportsCatalog.Events.Any(e=>e.Id==id && e.Mode==SportMode.Race)));
        if(Championship?.Valid()==false)Championship=null;if(KarateChampionship?.Valid()==false)KarateChampionship=null;
        ChampionshipHistory=(ChampionshipHistory ?? new()).Where(e=>e?.Valid()==true).TakeLast(HistoryLimit).ToList();
        LastPet=DiscoveryMemory.ValidId(LastPet) ? LastPet : "main";
        if(!DiscoveryMemory.ValidId(ActiveTicket) || !DiscoveryMemory.ValidId(ActivePet) || SportsCatalog.Find(ActiveEvent ?? "")==null)Cancel();
    }
}
public sealed record SportsOutcome(string Ticket,string PetId,string EventId,int Place,float Seconds,int BoutWins=0,bool Cleared=true,bool Withdrawn=false);
public sealed record SportsPrize(int Stars,string Medal,string Cup,string Toy,bool NewRecord,string Message);
public static class SportsRewards
{
    public static SportsPrize? Apply(PetState owner,SportsOutcome outcome)
    {
        var ledger=owner.Stadium;var e=SportsCatalog.Find(outcome.EventId);
        var participant=ExpeditionRoster.Available(owner).FirstOrDefault(p=>p.Id==outcome.PetId);
        if(e==null || participant==null || ledger.ActiveTicket!=outcome.Ticket || ledger.ActivePet!=outcome.PetId || ledger.ActiveEvent!=outcome.EventId || ledger.Receipts.Contains(outcome.Ticket))return null;
        var pet=participant.State;var history=pet.Athletics;
        if(!history.Results.TryGetValue(e.Id,out var record))history.Results[e.Id]=record=new();
        bool firstWin=record.Wins==0,win=outcome.Cleared && outcome.Place==1;
        bool best=e.Mode==SportMode.Race && outcome.Cleared && (record.BestSeconds<=0 || outcome.Seconds<record.BestSeconds);
        record.Entries++;record.BestPlace=Math.Min(record.BestPlace,outcome.Place);record.BoutWins+=outcome.BoutWins;record.BestBouts=Math.Max(record.BestBouts,outcome.BoutWins);
        if(best)record.BestSeconds=outcome.Seconds;if(win)record.Wins++;
        if(win && e.Mode==SportMode.Race)ledger.Won.Add(e.Id);
        string medal="",cup="",toy="";
        if(win && e.Medal.Length>0)
        {
            var jewel=JewelMedals.All.FirstOrDefault(m=>m.Course==e.Medal);
            if(history.Medals.Add(jewel?.Id ?? e.Id+"-"+e.Medal.ToLowerInvariant()))medal=(jewel?.Title ?? e.Medal)+" Medal";
        }
        if(win && e.Cup && !(e.Id=="karate-super" && history.Cups.Contains("karate-master")) && history.Cups.Add(e.Id))cup=e.Title+" Cup";
        if(win && e.Toy.Length>0 && ledger.Toys.Add(e.Toy))toy=e.Toy switch{"champion-rattle"=>"Champion Rattle","karate-ball"=>"Karate Beach Ball",_=>"Canyon Toy Car"};
        int stars=outcome.Withdrawn ? outcome.BoutWins*2 : win ? (firstWin ? 8+e.Level*2 : 3+e.Level) : outcome.Cleared ? Math.Max(1,5-outcome.Place) : outcome.BoutWins*2;
        owner.Stars+=stars;
        if(e.Mode==SportMode.Race)
        {
            if(outcome.Cleared)
            {int wallet=pet.Stars;pet.CompleteRace(Math.Max(0,5-outcome.Place));pet.Stars=wallet;}
            else pet.SpendEnergy(8,"race result");
        }
        else {pet.SpendEnergy(outcome.Withdrawn ? 2 : 8,"karate result");if(outcome.BoutWins>0)pet.TrainProgress("Power",Math.Min(3,outcome.BoutWins));}
        string area="stadium";
        if(record.Entries==1)pet.History.Record(TamagochiMemoryKind.Pleasant,"sports-entry-"+e.Mode.ToString().ToLowerInvariant(),area,e.Mode==SportMode.Race ? "Took part in Tamagochi Race." : "Took part in Tamagochi Karate.",.35f,.55f);
        if(win && !pet.History.Events.Any(m=>m.Source=="sports-win-"+e.Mode.ToString().ToLowerInvariant()))pet.History.Record(TamagochiMemoryKind.Pleasant,"sports-win-"+e.Mode.ToString().ToLowerInvariant(),area,e.Mode==SportMode.Race ? "Won a first Tamagochi Race." : "Won a first Tamagochi Karate tournament.",.85f,.9f);
        if(e.Category==SportsCatalog.Jewel && medal.Length>0)pet.History.Record(TamagochiMemoryKind.Pleasant,"medal-"+e.Medal,area,"Won the "+medal+".",1,1);
        if(cup.Length>0)pet.History.Record(TamagochiMemoryKind.Pleasant,"cup-"+e.Id,area,"Won the "+cup+".",1,1);
        if(!win && !outcome.Withdrawn && e.Level>=3)pet.History.Record(TamagochiMemoryKind.Unpleasant,"sports-setback-"+e.Mode.ToString().ToLowerInvariant(),area,"Faced a difficult competition and kept trying.",-.25f,.4f);
        ledger.Receipts.Add(outcome.Ticket);if(ledger.Receipts.Count>64)ledger.Receipts.RemoveAt(0);ledger.Cancel();
        return new(stars,medal,cup,toy,best,$"Stars +{stars}"+(medal.Length>0 ? " · "+medal : "")+(cup.Length>0 ? " · "+cup : "")+(toy.Length>0 ? " · "+toy : ""));
    }
}

// The six jewel medals: one for the last level of each Jewel course.
public sealed record JewelMedal(string Course,string Title,string Shape){public string Id=>"jewel-"+Course;}
public static class JewelMedals
{
    public static readonly JewelMedal[] All={new("aquamarine","Aquamarine","drop"),new("topaz","Topaz","sun"),new("peridot","Peridot","leaf"),new("garnet","Garnet","shield"),new("onyx","Onyx","moon"),new("diamond","Diamond","star")};
    public static JewelMedal? Of(string? id)=>All.FirstOrDefault(m=>m.Id==id);
    public static JewelMedal[] Won(PetState pet)=>All.Where(m=>pet.Athletics.Medals.Contains(m.Id)).ToArray();
    // Puts a medal on, or takes it off with an empty id; only one that this Pet has won itself.
    public static bool Wear(PetState pet,string id)
    {
        if(id.Length>0 && (Of(id)==null || !pet.Athletics.Medals.Contains(id)))return false;
        pet.Athletics.WornMedal=id;return true;
    }
}
