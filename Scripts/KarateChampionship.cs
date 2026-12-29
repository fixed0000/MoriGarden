using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// The Karate Championship somebody of the garden is in: eight at the start, a bout of its own in every round, and at the end
// the champion of the stadium. It lies in the save between the bouts.
public sealed class KarateChampionshipRun
{
    public string PetId {get;set;}="";
    public string PetName {get;set;}="";
    public int Seed {get;set;}
    // The eight in the order of the tree: 0 meets 1, 2 meets 3 and so on.
    public List<string> Slots {get;set;}=new();
    // The winners of all matches that have been fought: four, two and one of them.
    public List<string> Winners {get;set;}=new();
    public int Draws {get;set;}
    [System.Text.Json.Serialization.JsonIgnore] public int Round=>Winners.Count<4 ? 0 : Winners.Count<6 ? 1 : Winners.Count<7 ? 2 : 3;
    // Who is still in, two by two, for a round of the tree.
    public string[] Pairing(int round)=>round==0 ? Slots.ToArray() : round==1 ? Winners.Take(4).ToArray() : round==2 ? Winners.Skip(4).Take(2).ToArray() : new[]{Winners.Count>6 ? Winners[6] : "",KarateChampionship.Champion.Id};
    [System.Text.Json.Serialization.JsonIgnore] public string Opponent
    {
        get{var now=Pairing(Round);int at=Array.IndexOf(now,PetId);return at<0 ? "" : now[at%2==0 ? at+1 : at-1];}
    }
    internal bool Valid()
    {
        if(!DiscoveryMemory.ValidId(PetId) || PetName is not {Length:<=40} || Slots is not {Count:8} || Slots.Distinct().Count()!=8 || Slots.Count(s=>s==PetId)!=1 || Slots.Any(s=>s!=PetId && KarateChampionship.Find(s)==null) || Winners==null || Winners.Count is not (0 or 4 or 6 or 7) || Draws is <0 or >1000)return false;
        for(int round=0,at=0;round<3 && at<Winners.Count;round++){var pairs=Pairing(round);for(int i=0;i<pairs.Length;i+=2,at++)if(Winners[at]!=pairs[i] && Winners[at]!=pairs[i+1])return false;}
        return Pairing(Round).Contains(PetId);
    }
}
public static class KarateChampionship
{
    public const string Id="karate-championship",Title="Karate Championship";
    public const int BoutEnergy=6;
    public static readonly string[] Rounds={"Quarter-final","Semi-final","Final","Title Bout"};
    // A fighter of the championship: a style and a strength of its own, the same in every round.
    public sealed record Fighter(string Id,string Name,string Color,KarateStyle Style,int Rating,Func<int,PetState> Create);
    private static readonly SportsRival champion=new("briar","Briar","Black","Champion",1.02f,1.08f,1.10f,1.06f,1.10f,720,860,20);
    public static readonly Fighter Champion=new("npc-briar",champion.Name,champion.Color,KarateStyle.Counter,800,champion.Create);
    // The eight of the stadium. The rating is the strength they come with; the style is how they use it.
    public static readonly Fighter[] Field=SportsRivals.All.Select((r,i)=>new Fighter("npc-"+r.Id,r.Name,r.Color,r.Karate,new[]{540,500,600,620,560,480,640,520}[i],r.Create)).ToArray();
    public static Fighter? Find(string id)=>id==Champion.Id ? Champion : Field.FirstOrDefault(f=>f.Id==id);
    public static bool Open(PetState athlete)=>athlete.Athletics.Results.TryGetValue("karate-expert",out var r) && r.Wins>0;
    public const string Requirement="Win Expert Karate with this Pet to be invited.";
    public static string? Refusal(PetState owner,string petId)
    {
        var pet=ExpeditionRoster.Free(owner).FirstOrDefault(p=>p.Id==petId);
        if(pet==null)return "Choose an eligible Tamagochi.";
        if(owner.Stadium.KarateChampionship!=null)return "Finish the Karate Championship first.";
        if(!Open(pet.State))return Requirement;
        return pet.State.Energy<SportsChampionships.LeastEnergy ? pet.State.Name+" needs a rest before the bout." : null;
    }
    public static KarateChampionshipRun? Begin(PetState owner,string petId,int seed)
    {
        if(Refusal(owner,petId)!=null)return null;
        seed&=0x3fffffff;var random=new Random(seed);var slots=Field.OrderBy(_=>random.Next()).Take(7).Select(f=>f.Id).ToList();slots.Insert(random.Next(8),petId);
        string name=ExpeditionRoster.Free(owner).First(p=>p.Id==petId).State.Name;
        return owner.Stadium.KarateChampionship=new(){PetId=petId,PetName=name.Length>40 ? name[..40] : name,Seed=seed,Slots=slots};
    }
    public static ExpeditionPet? Athlete(PetState owner)=>owner.Stadium.KarateChampionship is {} run ? ExpeditionRoster.Free(owner).FirstOrDefault(p=>p.Id==run.PetId) : null;
    public static string NameOf(KarateChampionshipRun run,string id)=>id==run.PetId ? run.PetName : Find(id)?.Name ?? "";
    private static int BoutSeed(KarateChampionshipRun run,int match,int again)=>unchecked(run.Seed+match*104729+again*7919);
    // The next bout of the Pet itself, as it stands on the mat.
    public static TamagochiKarate Bout(KarateChampionshipRun run,ExpeditionPet athlete)
    {
        var rival=Find(run.Opponent)!;int seed=BoutSeed(run,20+run.Round,run.Draws);
        return new(new(athlete.Id,athlete.Color,athlete.State,new(-.65f,0),seed),new(rival.Id,rival.Color,rival.Create(rival.Rating),new(.65f,0),seed+7,rival.Style));
    }
    // A bout without spectators, by the same rules. Somebody has to win: after a few draws the lot decides.
    internal static string Decide(KarateChampionshipRun run,string a,string b,int match)
    {
        var first=Find(a)!;var second=Find(b)!;
        for(int again=0;again<4;again++)
        {
            int seed=BoutSeed(run,match,again);var fight=new TamagochiKarate(new(a,first.Color,first.Create(first.Rating),new(-.65f,0),seed,first.Style),new(b,second.Color,second.Create(second.Rating),new(.65f,0),seed+7,second.Style));
            while(!fight.Finished)fight.Step(.5f);if(fight.Winner!=null)return fight.Winner;
        }
        return new Random(BoutSeed(run,match,9)).Next(2)==0 ? a : b;
    }
    public enum Verdict { Again,Through,Over }
    // Writes a finished bout of the Pet into the tree. `retired`: it left the mat; the bout is lost.
    public static Verdict? Settle(PetState owner,KarateChampionshipRun run,TamagochiKarate fight,bool retired,out ChampionshipPrize? prize)
    {
        prize=null;if(!ReferenceEquals(owner.Stadium.KarateChampionship,run) || !retired && !fight.Finished || fight.A.Id!=run.PetId || fight.B.Id!=run.Opponent)return null;
        var pet=fight.A.Pet;pet.SpendEnergy(BoutEnergy,"karate result");
        if(!retired && fight.Winner==null){run.Draws++;return Verdict.Again;}
        bool won=!retired && fight.Winner==run.PetId;int round=run.Round;
        if(won)pet.TrainProgress("Power",1);
        if(round<3)
        {
            var pairs=run.Pairing(round);int match=run.Winners.Count;
            for(int i=0;i<pairs.Length;i+=2)
                run.Winners.Add(pairs[i]==run.PetId || pairs[i+1]==run.PetId ? won ? run.PetId : run.Opponent2(pairs,i) : Decide(run,pairs[i],pairs[i+1],match+i/2));
        }
        run.Draws=0;if(won && round<3)return Verdict.Through;
        // Out of the tournament, or the title bout is over.
        int place=round==3 ? won ? 1 : 2 : round==2 ? 3 : round==1 ? 4 : 5;
        for(int left=run.Round;left<3;left=run.Round){var pairs=run.Pairing(left);int match=run.Winners.Count;for(int i=0;i<pairs.Length;i+=2)run.Winners.Add(Decide(run,pairs[i],pairs[i+1],match+i/2));}
        string final=run.Winners[6],title=round==3 ? won ? run.PetId : Champion.Id : Decide(run,final,Champion.Id,7);
        var podium=new List<string>{NameOf(run,title),NameOf(run,title==final ? Champion.Id : final),NameOf(run,run.Winners[4]==final ? run.Winners[5] : run.Winners[4])};
        LastTree=run;owner.Stadium.KarateChampionship=null;
        prize=SportsChampionships.Award(owner,Id,run.PetId,place,round+(won ? 1 : 0),4,podium);return Verdict.Over;
    }
    private static string Opponent2(this KarateChampionshipRun run,string[] pairs,int i)=>pairs[i]==run.PetId ? pairs[i+1] : pairs[i];
    // The tree of the championship that has just ended, for the last screen.
    internal static KarateChampionshipRun? LastTree {get;private set;}
}
