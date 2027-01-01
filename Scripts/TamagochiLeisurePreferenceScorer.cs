using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mori;

public sealed record LeisurePlaceScore(string Id,LeisureDestinationType Type,bool Available,float LearnedBias,float SpatialBias,float TotalBias,float SelectionWeight);
public sealed record LeisureSelectionSnapshot(string AreaId,string? CurrentId,string? RecentRoute,string? RecentSky,string Outcome,IReadOnlyList<LeisurePlaceScore> Destinations);

public static class TamagochiLeisurePreferenceScorer
{
    public static LeisurePlaceScore Evaluate(TamagochiMemory memory,string area,string id,bool available=true,bool recent=false)
    {
        var d=LeisureDestinationCatalog.Find(id) ?? throw new ArgumentException("Unknown leisure destination");
        if(d.Area!=area)return new(id,d.Type,false,0,0,0,0);
        var experience=memory.Events.Where(e=>e.Kind==TamagochiMemoryKind.Pleasant && e.Source==id && e.Area==area && e.Valence>0)
            .OrderByDescending(e=>e.LastAt).FirstOrDefault();
        float learned=experience is {Importance:>0} ? Math.Clamp(.05f*Math.Min(5,experience.Occurrences)*experience.Influence(memory.Seconds)/experience.Importance,0,.25f) : 0;
        float spatial=Math.Clamp(memory.Events.Where(e=>e.Area==area && !e.Source.StartsWith(LeisureDestinationCatalog.PrefixFor(area),StringComparison.Ordinal) &&
            e.Place is {} p && d.Points.Any(point=>(p.X-point.X)*(p.X-point.X)+(p.Z-point.Z)*(p.Z-point.Z)<9))
            .Sum(e=>e.Valence*e.Influence(memory.Seconds)*.18f),-.15f,.15f);
        float total=Math.Clamp(learned+spatial,-.30f,.30f);
        return new(id,d.Type,available,learned,spatial,total,available ? Math.Clamp(1+total,.70f,1.30f)*(recent ? .85f : 1) : 0);
    }
    public static IReadOnlyList<LeisurePlaceScore> Candidates(TamagochiMemory memory,string area,IEnumerable<string> available,string? recentRoute=null,string? recentSky=null)
    {
        var ids=available.ToHashSet(StringComparer.Ordinal);
        // Only this area's places: Mori Garden and Coastal Cove preferences never mix.
        var places=LeisureDestinationCatalog.For(area);
        int routes=places.Count(d=>d.Type==LeisureDestinationType.Route && ids.Contains(d.Id));
        int calm=places.Count(d=>d.Type!=LeisureDestinationType.Route && ids.Contains(d.Id));
        return places.Select(d=>Evaluate(memory,area,d.Id,ids.Contains(d.Id),
            d.Type==LeisureDestinationType.Route ? routes>1 && recentRoute==d.Id : calm>1 && recentSky==d.Id)).ToArray();
    }
    public static LeisurePlaceScore? WeightedChoice(IEnumerable<LeisurePlaceScore> candidates,Random random)
    {
        var items=candidates.ToArray();
        var rows=items.Select(DecisionRow).ToArray();
        var selected=TamagochiDecisionEngine.PickRelative(rows,row=>row.FinalScore,random.NextDouble);
        return selected==null ? null : items[Array.IndexOf(rows,selected)];
    }
    private static TamagochiOptionScore DecisionRow(LeisurePlaceScore place)
    {
        var option=new TamagochiOption(place.Type.ToString(),place.Id,
            place.Available && float.IsFinite(place.SelectionWeight) && place.SelectionWeight>0 ? TamagochiFeasibility.Routine : TamagochiFeasibility.Unavailable,
            place.Available ? "Reachable in current area" : "Unavailable in current area",0);
        float repeat=float.IsFinite(place.SelectionWeight) ? Math.Max(0,1+place.TotalBias-place.SelectionWeight)*.5f : 0;
        return TamagochiDecisionEngine.Evaluate(option,new(place.Available && float.IsFinite(place.SelectionWeight) ? place.SelectionWeight*.5f+repeat-place.TotalBias*.5f : 0,0,0,
            Preference:place.LearnedBias*.5f,Experience:(place.TotalBias-place.LearnedBias)*.5f),repeat);
    }
    public static LeisurePlaceScore? Choose(IReadOnlyList<LeisurePlaceScore> candidates,Random random) =>
        Choose(candidates,random,out _);
    internal static LeisurePlaceScore? Choose(IReadOnlyList<LeisurePlaceScore> candidates,Random random,out TamagochiDecisionSnapshot snapshot)
    {
        var rows=candidates.Select(DecisionRow).ToArray();
        bool Eligible(TamagochiOptionScore row)=>row.FinalScore>0;
        bool IsRoute(TamagochiOptionScore row)=>row.Option.ActionId==nameof(LeisureDestinationType.Route);
        bool routes=rows.Any(row=>Eligible(row) && IsRoute(row));
        bool calm=rows.Any(row=>Eligible(row) && !IsRoute(row));
        bool quiet=calm && (!routes || TamagochiDecisionEngine.PassesProbability(random.NextDouble(),.32));
        var selected=TamagochiDecisionEngine.PickRelative(rows,row=>IsRoute(row)!=quiet ? row.FinalScore : 0,random.NextDouble);
        snapshot=new("Leisure destination",new(selected?.Option,quiet ? "Calm activity" : routes ? "Walking route" : "No reachable destination"),
            Array.AsReadOnly(rows),Measure:"Relative weight within subtype",Probability:routes && calm ? .32f : null,
            UsedWeights:new System.Collections.ObjectModel.ReadOnlyDictionary<string,float>(
                rows.GroupBy(row=>row.Option.TargetId!).ToDictionary(group=>group.Key,group=>IsRoute(group.First())!=quiet ? group.First().FinalScore : 0)));
        return selected==null ? null : candidates[Array.IndexOf(rows,selected)];
    }
    public static bool RecordSuccess(TamagochiMemory memory,string area,string id)
    {
        var d=LeisureDestinationCatalog.Find(id);
        if(d==null || d.Area!=area)return false;
        string text=d.Type switch
        {
            LeisureDestinationType.Route=>area==LeisureDestinationCatalog.Area ? "Enjoyed completing a garden walk." : area==WorldCatalog.Isle ? "Enjoyed a walk between the white columns." : area==WorldCatalog.Village ? "Enjoyed a walk through the village." : "Enjoyed a walk along the shore.",
            LeisureDestinationType.Sky=>area==WorldCatalog.Village ? "Enjoyed watching the sky over the village." : "Enjoyed watching the sky in the garden.",
            _=>area==WorldCatalog.Village ? "Enjoyed sitting quietly and looking around the village." : "Enjoyed resting with a view of the sea.",
        };
        return memory.Record(TamagochiMemoryKind.Pleasant,id,area,text,.55f,.55f,place:d.End);
    }
}

public sealed partial class PetState
{
    [JsonIgnore] public LeisureSelectionSnapshot? LeisureSelection { get; internal set; }
    private string PreferenceArea=>LeisureDestinationCatalog.HasArea(LeisureSelection?.AreaId) ? LeisureSelection!.AreaId : LeisureDestinationCatalog.Area;
    public object PlacePreferenceDiagnostics()=>new{area=PreferenceArea,current=LeisureSelection,
        destinations=TamagochiLeisurePreferenceScorer.Candidates(History,PreferenceArea,
            LeisureSelection?.Destinations.Where(d=>d.Available).Select(d=>d.Id) ?? Array.Empty<string>(),LeisureSelection?.RecentRoute,LeisureSelection?.RecentSky)};
}
