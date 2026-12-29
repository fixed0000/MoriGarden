using System;
using System.Collections.Generic;
using System.Linq;
using Mori;

// Mass simulations of the Jewel races: `dotnet run --project Tests -- --jewel-balance [races]`.
// Nothing here is drawn; the same race code runs that runs in the stadium.
internal static class JewelBalance
{
    internal static readonly string[] Skills={"Swim","Fly","Run","Power","Mind","All"};
    // A Pet of the player's: `main` in what it is good at, `rest` in everything else (abilities, 0…990).
    internal static PetState Athlete(string skill,int main,int rest,int stamina)
    {
        int Of(string name)=>skill=="All" || skill==name || skill=="Mind" && name is "Luck" or "Intelligence" && skill=="Mind" ? main : rest;
        var pet=new PetState{Name=skill,Run=Of("Run"),Swim=Of("Swim"),Fly=Of("Fly"),Power=Of("Power"),Luck=Of("Luck"),Intelligence=Of("Intelligence"),Stamina=stamina,Initiative=500,Energy=100,Joy=80};
        pet.EnsureStatistics();return pet;
    }
    internal static RaceEntrant Race(SportsEvent e,PetState pet,int seed,out TamagochiRace race,bool cheer=false)
    {
        var racer=new RaceEntrant("player","White",pet,seed);race=new TamagochiRace(e,new[]{racer}.Concat(SportsRivals.Entrants(e,seed)));
        while(!race.Finished){race.Step(.1f);if(cheer && racer.StaminaFraction>.35f)race.Cheer("player");}
        return racer;
    }
    internal static void Report(int races,string only="")
    {
        foreach(var course in SportsCatalog.In(SportsCatalog.Jewel).Where(c=>only.Length==0 || c.Id==only))
        {
            string special=SportsRivals.Special(course.Id);Console.WriteLine($"\n== {course.Title} ({new RaceCourse(SportsCatalog.Find("race-"+course.Id+"-1")!).Length:0} m, made for {special})");
            for(int level=1;level<=course.Ratings.Length;level++)
            {
                var e=SportsCatalog.Find("race-"+course.Id+"-"+level)!;int rating=e.Rating;var line=new List<string>();
                foreach(string skill in Skills)
                {
                    // Equal training: the same sum of points for everybody, spent on one thing or on all.
                    var pet=skill=="All" ? Athlete("All",(int)(rating*.865f),0,rating) : Athlete(skill,Math.Min(990,(int)(rating*1.25f)),(int)(rating*.80f),rating);
                    var runs=Enumerable.Range(0,races).AsParallel().Select(i=>{var r=Race(e,pet,i*7919+level,out var race);return(r.Place,r.FinishedAt,Dnf:race.Entrants.Count(x=>x.FinishedAt<0),Energy:r.StaminaFraction);}).ToArray();
                    line.Add($"{skill} {runs.Count(r=>r.Place==1)*100/races,3}% p{runs.Average(r=>r.Place):0.0} {runs.Average(r=>r.FinishedAt),5:0}s e{runs.Average(r=>r.Energy):0.0}{(runs.Sum(r=>r.Dnf)>0 ? " DNF "+runs.Sum(r=>r.Dnf) : "")}");
                }
                Console.WriteLine($"  level {level} ({rating}): "+string.Join(" | ",line));
            }
        }
    }
}
