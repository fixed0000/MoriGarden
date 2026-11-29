using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mori;

public sealed record LeisurePlaceScore(string Id,LeisureDestinationType Type,bool Available,float LearnedBias,float SpatialBias,float TotalBias,float SelectionWeight);
public sealed record LeisureSelectionSnapshot(string AreaId,string? CurrentId,string? RecentRoute,string? RecentSky,string Outcome,IReadOnlyList<LeisurePlaceScore> Destinations);

public static class ChaoLeisurePreferenceScorer
{
    public static LeisurePlaceScore Evaluate(ChaoMemory memory,string area,string id,bool available=true,bool recent=false)
    {
        var d=LeisureDestinationCatalog.Find(id) ?? throw new ArgumentException("Unknown leisure destination");
        if(d.Area!=area)return new(id,d.Type,false,0,0,0,0);
        var experience=memory.Events.Where(e=>e.Kind==ChaoMemoryKind.Pleasant && e.Source==id && e.Area==area && e.Valence>0)
            .OrderByDescending(e=>e.LastAt).FirstOrDefault();
        float learned=experience is {Importance:>0} ? Math.Clamp(.05f*Math.Min(5,experience.Occurrences)*experience.Influence(memory.Seconds)/experience.Importance,0,.25f) : 0;
        float spatial=Math.Clamp(memory.Events.Where(e=>e.Area==area && !e.Source.StartsWith(LeisureDestinationCatalog.PrefixFor(area),StringComparison.Ordinal) &&
            e.Place is {} p && d.Points.Any(point=>(p.X-point.X)*(p.X-point.X)+(p.Z-point.Z)*(p.Z-point.Z)<9))
            .Sum(e=>e.Valence*e.Influence(memory.Seconds)*.18f),-.15f,.15f);
        float total=Math.Clamp(learned+spatial,-.30f,.30f);
        return new(id,d.Type,available,learned,spatial,total,available ? Math.Clamp(1+total,.70f,1.30f)*(recent ? .85f : 1) : 0);
    }
    public static IReadOnlyList<LeisurePlaceScore> Candidates(ChaoMemory memory,string area,IEnumerable<string> available,string? recentRoute=null,string? recentSky=null)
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
        var items=candidates.Where(c=>c.Available && float.IsFinite(c.SelectionWeight) && c.SelectionWeight>0).ToArray();
        if(items.Length==0)return null;
        double pick=random.NextDouble()*items.Sum(c=>(double)c.SelectionWeight);
        foreach(var item in items){pick-=item.SelectionWeight;if(pick<0)return item;}return items[^1];
    }
    public static LeisurePlaceScore? Choose(IReadOnlyList<LeisurePlaceScore> candidates,Random random)
    {
        // A walk or a calm stop (garden sky watching, coastal sea view) at the existing .32 share.
        bool routes=candidates.Any(c=>c.Available && c.Type==LeisureDestinationType.Route);
        var calm=candidates.Where(c=>c.Available && c.Type!=LeisureDestinationType.Route).Select(c=>c.Type).Distinct().ToArray();
        if(!routes && calm.Length==0)return null;
        if(calm.Length>0 && (!routes || random.NextDouble()<.32))
            return WeightedChoice(candidates.Where(c=>c.Type!=LeisureDestinationType.Route),random);
        return WeightedChoice(candidates.Where(c=>c.Type==LeisureDestinationType.Route),random);
    }
    public static bool RecordSuccess(ChaoMemory memory,string area,string id)
    {
        var d=LeisureDestinationCatalog.Find(id);
        if(d==null || d.Area!=area)return false;
        string text=d.Type switch
        {
            LeisureDestinationType.Route=>area==LeisureDestinationCatalog.Area ? "Enjoyed completing a garden walk." : "Enjoyed a walk along the shore.",
            LeisureDestinationType.Sky=>"Enjoyed watching the sky in the garden.",
            _=>"Enjoyed resting with a view of the sea.",
        };
        return memory.Record(ChaoMemoryKind.Pleasant,id,area,text,.55f,.55f,place:d.End);
    }
}

public sealed partial class PetState
{
    [JsonIgnore] public LeisureSelectionSnapshot? LeisureSelection { get; internal set; }
    private string PreferenceArea=>LeisureDestinationCatalog.HasArea(LeisureSelection?.AreaId) ? LeisureSelection!.AreaId : LeisureDestinationCatalog.Area;
    public object PlacePreferenceDiagnostics()=>new{area=PreferenceArea,current=LeisureSelection,
        destinations=ChaoLeisurePreferenceScorer.Candidates(History,PreferenceArea,
            LeisureSelection?.Destinations.Where(d=>d.Available).Select(d=>d.Id) ?? Array.Empty<string>(),LeisureSelection?.RecentRoute,LeisureSelection?.RecentSky)};
}
