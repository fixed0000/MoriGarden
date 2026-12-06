using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori.Tiny;

// The 2D maps by WorldCatalog area ID. Routes are never listed here: they come from
// WorldCatalog.Default.Routes; a map only says where each route's entrance and arrival are in 2D.
public sealed class TinyWorldRegistry
{
    private static TinyWorldRegistry? shared;
    public static TinyWorldRegistry Default=>shared ??=new TinyWorldRegistry(TinyAreas.All,WorldCatalog.Default);
    public WorldCatalog Catalog {get;}
    private readonly Dictionary<string,TinyAreaDefinition> areas;
    private readonly Dictionary<string,TinyNavigationMap> navigation=new();
    public TinyWorldRegistry(IEnumerable<TinyAreaDefinition> definitions,WorldCatalog catalog)
    {
        Catalog=catalog;areas=new(StringComparer.Ordinal);
        foreach(var area in definitions)if(!areas.TryAdd(area.Id,area))throw new ArgumentException("Two 2D maps share the area ID "+area.Id);
        var problems=Problems().ToList();if(problems.Count>0)throw new ArgumentException("2D world does not match WorldCatalog: "+string.Join("; ",problems));
    }
    public IReadOnlyCollection<TinyAreaDefinition> Areas=>areas.Values;
    public bool Has(string id)=>areas.ContainsKey(id);
    public TinyAreaDefinition Area(string id)=>areas.TryGetValue(id,out var a) ? a : throw new KeyNotFoundException("No 2D map for "+id);
    // Navigation is built once per map, the first time it is needed, for the shared actor radius.
    public TinyNavigationMap Navigation(string id)
    {
        if(!navigation.TryGetValue(id,out var map))navigation[id]=map=new TinyNavigationMap(Area(id),TinyAreas.ActorRadius);
        return map;
    }
    public int BuiltNavigationMaps=>navigation.Count;
    public string Title(string id)=>Catalog.Areas.TryGetValue(id,out var a) ? a.Title : id;
    public bool IsOpen(string id,ExpeditionProgress progress)=>Catalog.IsOpen(id,progress);
    // Routes leaving an area whose destination is open, exactly as the 3D game offers them.
    public IEnumerable<WorldRoute> Exits(string areaId,ExpeditionProgress progress)=>Catalog.Exits(areaId,progress);
    public WorldRoute? Route(string routeId)=>Catalog.Routes.FirstOrDefault(r=>r.Id==routeId);
    // A route can be taken from `areaId` only if it starts there and its destination is open.
    public string? TravelProblem(string routeId,string areaId,ExpeditionProgress progress)
    {
        var route=Route(routeId);
        if(route==null)return "There is no such route.";
        if(route.From!=areaId)return "That way does not start here.";
        if(!Catalog.IsOpen(route.To,progress))return Title(route.To)+" is not open yet.";
        if(!areas.ContainsKey(route.To))return "That area has no 2D map.";
        return null;
    }
    // Every catalog area has a map; every route has an entrance in its start map and an arrival in its
    // end map; no map names a route the catalog does not have; entrances and arrivals stand on open ground.
    public IEnumerable<string> Problems()
    {
        foreach(var id in Catalog.Areas.Keys)if(!areas.ContainsKey(id))yield return "no map for area "+id;
        foreach(var id in areas.Keys)if(!Catalog.Areas.ContainsKey(id))yield return "map "+id+" is not a WorldCatalog area";
        var routes=Catalog.Routes.ToDictionary(r=>r.Id);
        foreach(var area in areas.Values)
        {
            foreach(var gate in area.Gates)
            {
                if(!routes.TryGetValue(gate.RouteId,out var r))yield return $"{area.Id}: gate for unknown route {gate.RouteId}";
                else if(r.From!=area.Id)yield return $"{area.Id}: gate {gate.RouteId} belongs to {r.From}";
                if(area.Gates.Count(g=>g.RouteId==gate.RouteId)>1)yield return $"{area.Id}: two gates for {gate.RouteId}";
            }
            foreach(var arrival in area.Arrivals)
            {
                if(!routes.TryGetValue(arrival.RouteId,out var r))yield return $"{area.Id}: arrival for unknown route {arrival.RouteId}";
                else if(r.To!=area.Id)yield return $"{area.Id}: arrival {arrival.RouteId} ends in {r.To}";
                if(area.Gates.Any(g=>System.Numerics.Vector2.Distance(g.At,arrival.Spawn)<g.Radius+TinyAreas.ActorRadius*2))yield return $"{area.Id}: arrival {arrival.RouteId} stands inside a gate";
            }
        }
        foreach(var route in Catalog.Routes)
        {
            if(areas.TryGetValue(route.From,out var from) && from.Gate(route.Id)==null)yield return $"route {route.Id}: no entrance in {route.From}";
            if(areas.TryGetValue(route.To,out var to) && to.Arrival(route.Id)==null)yield return $"route {route.Id}: no arrival in {route.To}";
        }
    }
}
