using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.3B: the medical chart of one Tamagochi, read from the shared sources only: abilities from
// PetState.Statistics (the same records the garden, races, karate and the editor use; no formula of
// its own), the innate personality scales, the health record and the saved competition history
// (PetState.Athletics). The chart owns no data and no copy of a history: it is rebuilt on every view.
public sealed record ChartAbility(string Name,int Level,int Points,int Progress,int Grade,string GradeLetter);
public sealed record ChartTrait(string Scale,int Value,string Label);
public sealed record ChartRecord(string EventId,string Title,string Mode,int Entries,int Wins,int Losses,int BestPlace,float BestSeconds,int BoutWins,int BestBouts);
public sealed record TamagochiMedicalChart(
    string Id,string Name,string Color,string LifeStage,string EvolutionType,string Alignment,IReadOnlyList<ChartAbility> Abilities,
    string Character,IReadOnlyList<ChartTrait> Traits,string FavoriteFruit,string Age,string Reincarnations,string Diagnosis,string HealthNote,
    IReadOnlyList<string> Medals,IReadOnlyList<string> Cups,IReadOnlyList<ChartRecord> Records,int RaceWins,int RaceLosses,int KarateWins,int KarateLosses,
    int KarateBoutWins,string KarateRank)
{
    public static readonly string[] AbilityNames={"Swim","Fly","Run","Power","Stamina"};
    public const string Grades="EDCBAS";

    public static TamagochiMedicalChart Build(string id,string color,PetState pet)
    {
        pet.EnsureStatistics();pet.EnsurePersonality();var health=TamagochiHealth.Ensure(pet);
        var abilities=AbilityNames.Select(name=>{var s=pet.Stat(name);return new ChartAbility(name,s.Level,s.Points,s.Progress,s.Grade,Grades[Math.Clamp(s.Grade,0,5)].ToString());}).ToArray();
        var traits=MarkedTraits(pet.Personality!);
        var history=pet.Athletics ?? new TamagochiAthletics();
        var records=history.Results.Where(r=>r.Value.Entries>0).Select(r=>
        {
            var e=SportsCatalog.Find(r.Key);var v=r.Value;
            return new ChartRecord(r.Key,e?.Title ?? r.Key,e?.Mode.ToString() ?? "Unknown",v.Entries,v.Wins,Math.Max(0,v.Entries-v.Wins),v.BestPlace,v.BestSeconds,v.BoutWins,v.BestBouts);
        }).OrderBy(r=>r.Mode).ThenBy(r=>r.Title,StringComparer.Ordinal).ToArray();
        int Sum(string mode,Func<ChartRecord,int> value)=>records.Where(r=>r.Mode==mode).Sum(value);
        string diagnosis=health.Definition is {} kind ? kind.Title : "Healthy";
        return new(id,pet.Name,color,pet.LifeStage,EvolutionTypeOf(pet),
            AlignmentOf(pet),
            abilities,CharacterOf(pet.Personality!,traits),traits,pet.FavoriteFruit,AgeText(pet),
            pet.StatReincarnations>0 ? pet.StatReincarnations.ToString() : "0 (reincarnation is not implemented yet)",
            diagnosis,TamagochiHealth.Status(pet),
            history.Medals.OrderBy(m=>m,StringComparer.Ordinal).Select(MedalTitle).ToArray(),
            history.Cups.OrderBy(c=>c,StringComparer.Ordinal).Select(c=>(SportsCatalog.Find(c)?.Title ?? c)+" Cup").Concat(history.Championships.Where(c=>c.Value.Cup.Length>0).OrderBy(c=>c.Key,StringComparer.Ordinal).Select(c=>c.Value.Cup+" Cup of the "+SportsChampionships.Title(c.Key))).ToArray(),
            records,Sum("Race",r=>r.Wins),Sum("Race",r=>r.Losses),Sum("Karate",r=>r.Wins),Sum("Karate",r=>r.Losses),Sum("Karate",r=>r.BoutWins),history.KarateRank);
    }

    public static string AlignmentOf(PetState pet)=>pet.IsEgg ? "Neutral (an egg)" : $"{pet.Alignment} ({MathF.Round(pet.AlignmentValue):+0;-0;0} on a scale from -100 to 100)";
    public static string EvolutionTypeOf(PetState pet)=>pet.IsEgg ? "Egg" : (pet.InChaosForm ? "Chaos form · " : "")+pet.Form switch
    {
        "seed"=>pet.LeaningTo==PetState.Normal ? "Child (not evolved yet, no clear gift so far)" : $"Child (not evolved yet, growing towards {pet.LeaningTo})",
        "tide"=>"Tide · Swim type",
        "comet"=>"Comet · Fly type",
        "swift"=>"Swift · Run type",
        "stone"=>"Stone · Power type",
        "bloom"=>"Bloom · Normal type",
        _=>pet.Form
    };

    private static string AgeText(PetState pet)
    {
        var span=TimeSpan.FromSeconds(Math.Max(0,pet.AgeSeconds));
        string time=span.TotalHours>=1 ? $"{(int)span.TotalHours} h {span.Minutes} min" : $"{span.Minutes} min";
        return $"{pet.AgeYears} Tamagochi year{(pet.AgeYears==1 ? "" : "s")} ({time} of life)";
    }

    private static string MedalTitle(string key)
    {
        if(JewelMedals.Of(key) is {} jewel)return jewel.Title+" Medal · Jewel race";
        int cut=key.LastIndexOf('-');if(cut<=0)return key;
        string colour=key[(cut+1)..];var e=SportsCatalog.Find(key[..cut]);
        return $"{char.ToUpperInvariant(colour[0])}{colour[1..]} Medal · {e?.Title ?? key[..cut]}";
    }

    // The innate scales, strongest first. A scale is a "marked" trait from ±40 (the scale runs −100…100;
    // the birth distribution stays within ±80, centred on 0).
    public const int Marked=40;
    private static readonly (string Scale,string Positive,string Negative)[] Words=
    {
        ("Curious","Curious","Uninterested"),("Kindness","Kind","Mean"),("Energetic","Energetic","Crybaby"),
        ("Naive","Shrewd","Naive"),("Solitude","Loner","Sociable"),("Vitality","Vigorous","Easily tired"),
        ("BigEater","Big eater","Small eater"),("Regain","Quick to recover","Slow to recover"),("Skillful","Skillful","Clumsy"),
        ("Charm","Charming","Plain"),("Chatty","Chatty","Quiet"),("Carefree","Carefree","Serious"),("Fickle","Fickle","Steady")
    };
    public static IReadOnlyList<ChartTrait> MarkedTraits(TamagochiPersonality p)=>Words
        .Select(w=>(w,v:TamagochiPersonalityEditor.Get(p,w.Scale)))
        .Where(x=>Math.Abs(x.v)>=Marked).OrderByDescending(x=>Math.Abs(x.v)).ThenBy(x=>x.w.Scale,StringComparer.Ordinal)
        .Select(x=>new ChartTrait(x.w.Scale,x.v,x.v>0 ? x.w.Positive : x.w.Negative)).ToArray();

    // One sentence from the same scales the behaviour reads (TamagochiPersonalityActivityWeights etc.).
    public static string CharacterOf(TamagochiPersonality p,IReadOnlyList<ChartTrait> traits)
    {
        if(traits.Count==0)return "Even-tempered: no trait stands out, so moods and habits decide the day.";
        var top=traits.Take(3).Select(t=>t.Label.ToLowerInvariant()).ToArray();
        string list=top.Length==1 ? top[0] : string.Join(", ",top[..^1])+" and "+top[^1];
        string lead=char.ToUpperInvariant(list[0])+list[1..];
        string strength=Math.Abs(traits[0].Value)>=70 ? "very clearly" : "clearly";
        return $"{lead}: the {traits[0].Label.ToLowerInvariant()} side shows {strength} in what this Tamagochi chooses to do.";
    }
}
