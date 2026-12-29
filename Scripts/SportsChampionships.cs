using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// A championship: several races of the courses that already exist, one after the other, with the same eight racers.
public sealed record ChampionshipInfo(string Id,string Title,string Category,int Level,string[] Races,string Note)
{
    public int Rating=>Races.Max(r=>SportsCatalog.Find(r)!.Rating);
}
// One racer in the table. Places has one entry for every race that has been run; 0 is a race that was not finished.
public sealed class ChampionshipRow
{
    public string Id {get;set;}="";
    public string Name {get;set;}="";
    public int Points {get;set;}
    public float Seconds {get;set;}
    public List<int> Places {get;set;}=new();
    // The share of Race Stamina that was left at the last finish, and the Energy (of a rival; the Pet has its own).
    public float Stamina {get;set;}=1;
    public float Energy {get;set;}=95;
}
// The championship somebody of the garden is in. It lies in the save between the races.
public sealed class ChampionshipRun
{
    public string Id {get;set;}="";
    public string PetId {get;set;}="";
    public int Seed {get;set;}
    public int Race {get;set;}          // how many races have been run
    public List<ChampionshipRow> Rows {get;set;}=new();
    [System.Text.Json.Serialization.JsonIgnore] public ChampionshipInfo Info=>SportsChampionships.Find(Id)!;
    [System.Text.Json.Serialization.JsonIgnore] public SportsEvent Next=>SportsCatalog.Find(Info.Races[Math.Min(Race,Info.Races.Length-1)])!;
    [System.Text.Json.Serialization.JsonIgnore] public bool Over=>Race>=Info.Races.Length;
    public ChampionshipRow Row(string id)=>Rows.Single(r=>r.Id==id);
    // The common table: points, then the better places, then the shorter time of all races together.
    public ChampionshipRow[] Table()=>Rows.OrderByDescending(r=>r.Points).ThenBy(r=>string.Concat(Enumerable.Range(1,8).Select(place=>(char)('z'-r.Places.Count(p=>p==place)))),StringComparer.Ordinal)
        .ThenBy(r=>r.Seconds).ThenBy(r=>r.Id,StringComparer.Ordinal).ToArray();
    public int Place(string id)=>Array.FindIndex(Table(),r=>r.Id==id)+1;
    internal bool Valid()
    {
        var info=SportsChampionships.Find(Id);
        return info!=null && DiscoveryMemory.ValidId(PetId) && Race>=0 && Race<info.Races.Length && Rows is {Count:8} && Rows.All(r=>r!=null && DiscoveryMemory.ValidId(r.Id) && r.Places!=null && r.Places.Count==Race && r.Places.All(p=>p is >=0 and <=8)
            && float.IsFinite(r.Seconds) && r.Seconds>=0 && float.IsFinite(r.Stamina) && r.Stamina is >=0 and <=1 && float.IsFinite(r.Energy) && r.Energy is >=0 and <=100 && r.Points==r.Places.Sum(SportsChampionships.Points))
            && Rows.Select(r=>r.Id).Distinct().Count()==8 && Rows.Count(r=>r.Id==PetId)==1 && Rows.Where(r=>r.Id!=PetId).All(r=>SportsChampionships.Rival(r.Id)!=null);
    }
}
// What one Pet has reached in one championship, and the cups that stand for it.
public sealed class ChampionshipRecord
{
    public int Entries {get;set;}
    public int Gold {get;set;}
    public int Silver {get;set;}
    public int Bronze {get;set;}
    public int BestPlace {get;set;}=99;
    public int BestPoints {get;set;}
    [System.Text.Json.Serialization.JsonIgnore] public string Cup=>Gold>0 ? "Gold" : Silver>0 ? "Silver" : Bronze>0 ? "Bronze" : "";
    internal void Validate()
    {
        Entries=Math.Clamp(Entries,0,1000000);Gold=Math.Clamp(Gold,0,Entries);Silver=Math.Clamp(Silver,0,Entries-Gold);Bronze=Math.Clamp(Bronze,0,Entries-Gold-Silver);
        BestPlace=Math.Clamp(BestPlace,1,99);BestPoints=Math.Clamp(BestPoints,0,1000);
    }
}
// One finished championship in the history of the garden.
public sealed class ChampionshipEntry
{
    public string Id {get;set;}="";
    public string PetId {get;set;}="";
    public string Pet {get;set;}="";
    public int Place {get;set;}
    public int Points {get;set;}
    public int Day {get;set;}
    public List<string> Podium {get;set;}=new();
    internal bool Valid()=>SportsChampionships.Title(Id).Length>0 && DiscoveryMemory.ValidId(PetId) && Pet is {Length:>0 and <=40} && Place is >=1 and <=8 && Points is >=0 and <=1000 && Day>=0 && Podium is {Count:<=3} && Podium.All(p=>p is {Length:<=40});
}
public sealed record ChampionshipPrize(int Place,int Stars,string Cup,bool FirstCup,string Message);

public static class SportsChampionships
{
    public const int LeastEnergy=15;
    private static string[] Of(int level,params string[] courses)=>courses.Select(c=>"race-"+c+"-"+level).ToArray();
    public static readonly ChampionshipInfo[] All={
        new("championship-sprout","Sprout Championship",SportsCatalog.Beginner,1,Of(1,"crab-pool","stump-valley","mushroom-forest","block-canyon"),"Four short races for young racers."),
        new("championship-meadow","Meadow Championship",SportsCatalog.Beginner,2,Of(2,"mushroom-forest","block-canyon","crab-pool","stump-valley"),"The same four courses against trained rivals."),
        new("championship-valley","Valley Championship",SportsCatalog.Beginner,3,Of(3,"block-canyon","crab-pool","stump-valley","mushroom-forest"),"The best racers of the four Beginner courses."),
        new("championship-lagoon","Lagoon Championship",SportsCatalog.Jewel,2,Of(2,"aquamarine","peridot","topaz"),"Water, forest and sky: three long races."),
        new("championship-canyon","Canyon Championship",SportsCatalog.Jewel,3,Of(3,"peridot","garnet","aquamarine","onyx","topaz"),"Five races. Whoever spends everything in the first will miss it in the last."),
        new("championship-grand","Grand Jewel Championship",SportsCatalog.Jewel,5,Of(5,"topaz","garnet","aquamarine","onyx","diamond"),"The five hardest races, with Diamond at the end.")};
    public static ChampionshipInfo? Find(string? id)=>All.FirstOrDefault(c=>c.Id==id);
    public static string Title(string? id)=>id==KarateChampionship.Id ? KarateChampionship.Title : Find(id)?.Title ?? "";
    private static readonly int[] points={10,8,6,5,4,3,2,1};
    // A race that was not finished gives nothing.
    public static int Points(int place)=>place is >=1 and <=8 ? points[place-1] : 0;
    public static bool Open(ChampionshipInfo c,PetState owner)=>c.Races.All(r=>SportsCatalog.Open(SportsCatalog.Find(r)!,owner));
    public static string Requirement(ChampionshipInfo c)=>c.Category==SportsCatalog.Jewel ? $"Open level {c.Level} of "+string.Join(", ",c.Races.Select(r=>SportsCatalog.Course(SportsCatalog.Find(r)!.Course)!.Title))+"." : $"Open level {c.Level} of all four Beginner courses.";

    // ---- The rest between two races. What is left in the bar is kept; which part of what was spent comes back depends on the Stamina of the
    // racer and on how rested it is (Energy, which itself comes back only at home). ----
    public static float Recovery(PetState pet)=>(.35f+.50f*pet.StaminaAbility/990f)*(.45f+.55f*Math.Clamp(pet.Energy,0,100)/100);
    public static float StartShare(ChampionshipRow row,PetState pet,int race)=>race==0 ? 1 : Math.Clamp(row.Stamina+(1-row.Stamina)*Recovery(pet),0,1);
    // A rival spends the same Energy as a Pet, and rests a little while the Pets do.
    private const float RivalEffort=10,RivalRest=4;

    internal sealed record Racer(string Id,string Name,string Color,Func<int,PetState> Create);
    // Every rival is found again by its id, so the same seven stand at every start.
    internal static Racer? Rival(string id)
    {
        if(SportsRivals.All.FirstOrDefault(r=>"npc-"+r.Id==id) is {} plain)return new(id,plain.Name,plain.Color,rating=>plain.Create(rating));
        if(SportsRivals.Jewel.FirstOrDefault(r=>"npc-"+r.Id==id) is {} jewel)return new(id,jewel.Name,jewel.Coat,rating=>jewel.Create(rating,Array.IndexOf(SportsRivals.Jewel,jewel)+1));
        return null;
    }
    // Who meets in a championship: for the Jewel races somebody of every speciality, so no course belongs to one of them.
    private static string[] Field(ChampionshipInfo c,int seed)
    {
        var random=new Random(seed);
        if(c.Category!=SportsCatalog.Jewel)return SportsRivals.All.OrderBy(_=>random.Next()).Take(7).Select(r=>"npc-"+r.Id).ToArray();
        var picked=SportsRivals.Jewel.GroupBy(r=>r.Skill).Select(g=>g.OrderBy(_=>random.Next()).First()).ToList();
        picked.Add(SportsRivals.Jewel.Where(r=>!picked.Contains(r)).OrderBy(_=>random.Next()).First());
        return picked.OrderBy(_=>random.Next()).Select(r=>"npc-"+r.Id).ToArray();
    }
    public static string? Refusal(PetState owner,string petId,string championship)
    {
        var info=Find(championship);var pet=ExpeditionRoster.Free(owner).FirstOrDefault(p=>p.Id==petId);
        if(info==null || pet==null)return "Choose an eligible Tamagochi and a championship.";
        if(owner.Stadium.Championship is {} run)return $"Finish the {run.Info.Title} first.";
        if(!Open(info,owner))return Requirement(info);
        return pet.State.Energy<LeastEnergy ? pet.State.Name+" needs a rest before the start." : null;
    }
    public static ChampionshipRun? Begin(PetState owner,string petId,string championship,int seed)
    {
        if(Refusal(owner,petId,championship)!=null)return null;
        var info=Find(championship)!;var pet=ExpeditionRoster.Free(owner).First(p=>p.Id==petId).State;var run=new ChampionshipRun{Id=info.Id,PetId=petId,Seed=seed&0x3fffffff};
        run.Rows.Add(new(){Id=petId,Name=pet.Name,Energy=Math.Clamp(pet.Energy,0,100)});foreach(string id in Field(info,run.Seed))run.Rows.Add(new(){Id=id,Name=Rival(id)!.Name});
        return owner.Stadium.Championship=run;
    }
    // The Pet that began it, if it can race just now.
    public static ExpeditionPet? Athlete(PetState owner)=>owner.Stadium.Championship is {} run ? ExpeditionRoster.Free(owner).FirstOrDefault(p=>p.Id==run.PetId) : null;
    // The eight at the start of the next race, as far recovered as they are.
    public static RaceEntrant[] Entrants(ChampionshipRun run,ExpeditionPet athlete)
    {
        int seed=unchecked(run.Seed+run.Race*7919);
        return run.Rows.Select((row,i)=>
        {
            bool own=row.Id==run.PetId;var rival=own ? null : Rival(row.Id)!;var pet=own ? athlete.State : rival!.Create(run.Next.Rating);if(!own)pet.Energy=row.Energy;
            var racer=new RaceEntrant(row.Id,own ? athlete.Color : rival!.Color,pet,seed+i);racer.Fatigue=racer.Capacity*StartShare(row,pet,run.Race);return racer;
        }).ToArray();
    }
    // Writes a finished race into the table. `retired`: the Pet left the course; it is last and gets nothing.
    public static bool Settle(PetState owner,ChampionshipRun run,TamagochiRace race,bool retired=false)
    {
        if(run.Over || !ReferenceEquals(owner.Stadium.Championship,run) || race.Entrants.Count!=8 || race.Entrants.Any(e=>run.Rows.All(r=>r.Id!=e.Id)))return false;
        var order=race.Standings.OrderBy(e=>retired && e.Id==run.PetId ? 1 : 0).ToArray();
        for(int i=0;i<order.Length;i++)
        {
            var racer=order[i];bool finished=racer.FinishedAt>=0 && !(retired && racer.Id==run.PetId);var row=run.Row(racer.Id);int place=finished ? i+1 : 0;
            row.Places.Add(place);row.Points+=Points(place);row.Seconds+=finished ? racer.FinishedAt : race.TimeLimit;row.Stamina=racer.StaminaFraction;
            if(racer.Id!=run.PetId)row.Energy=Math.Clamp(row.Energy-RivalEffort+RivalRest,0,100);
        }
        // The race itself trains and tires the Pet like every other one; stars and cups come at the end.
        var pet=race.Entrants.First(e=>e.Id==run.PetId).Pet;int at=run.Row(run.PetId).Places[^1],wallet=pet.Stars;
        if(at>0)pet.CompleteRace(Math.Max(0,5-at));else pet.SpendEnergy(8,"race result");
        pet.Stars=wallet;run.Row(run.PetId).Energy=Math.Clamp(pet.Energy,0,100);run.Row(run.PetId).Name=pet.Name;run.Race++;return true;
    }
    // After the last race: the prize, the record of the Pet and the history of the garden, once.
    public static ChampionshipPrize? Award(PetState owner)
    {
        if(owner.Stadium.Championship is not {Over:true} run)return null;
        var table=run.Table();int place=run.Place(run.PetId);owner.Stadium.Championship=null;
        return Award(owner,run.Id,run.PetId,place,table[place-1].Points,run.Info.Level+(run.Info.Category==SportsCatalog.Jewel ? 3 : 0),table.Take(3).Select(r=>r.Name).ToList());
    }
    internal static ChampionshipPrize? Award(PetState owner,string id,string petId,int place,int points,int weight,List<string> podium)
    {
        var pet=ExpeditionRoster.Available(owner).FirstOrDefault(p=>p.Id==petId)?.State;if(pet==null)return null;
        var records=pet.Athletics.Championships;if(!records.TryGetValue(id,out var record))records[id]=record=new();
        string cup=place switch{1=>"Gold",2=>"Silver",3=>"Bronze",_=>""};bool first=cup.Length>0 && place<record.BestPlace;
        record.Entries++;record.BestPlace=Math.Min(record.BestPlace,place);record.BestPoints=Math.Max(record.BestPoints,points);if(place==1)record.Gold++;else if(place==2)record.Silver++;else if(place==3)record.Bronze++;
        int stars=place switch{1=>16+weight*4,2=>10+weight*2,3=>6+weight,_=>Math.Max(1,6-place)+1};owner.Stars+=stars;
        owner.Stadium.ChampionshipHistory.Add(new(){Id=id,PetId=petId,Pet=pet.Name.Length>40 ? pet.Name[..40] : pet.Name,Place=place,Points=points,Day=(int)Math.Clamp(owner.GardenSeconds/GardenDayCycle.Period,0,10000000)+1,Podium=podium});
        if(owner.Stadium.ChampionshipHistory.Count>StadiumProgress.HistoryLimit)owner.Stadium.ChampionshipHistory.RemoveAt(0);
        string title=Title(id);bool again=pet.History.Events.Any(m=>m.Source==id+"-win");
        if(place==1 && !again)pet.History.Record(TamagochiMemoryKind.Pleasant,id+"-win","stadium","Won the "+title+".",1,1);
        else if(place is 2 or 3 && first)pet.History.Record(TamagochiMemoryKind.Pleasant,id+"-podium","stadium","Stood on the podium of the "+title+".",.7f,.8f);
        else if(record.Entries==1)pet.History.Record(TamagochiMemoryKind.Pleasant,id+"-entry","stadium","Took part in the "+title+".",.35f,.55f);
        return new(place,stars,cup,first,$"Stars +{stars}"+(cup.Length>0 ? $" · {cup} Cup of the {title}" : ""));
    }
    // Leaves a championship for good: it does not count as finished, and its place is free again.
    public static void GiveUp(PetState owner)=>owner.Stadium.Championship=null;
}
