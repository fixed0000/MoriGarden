using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// Route = a walk through waypoints, Sky = lying down to watch clouds (Mori Garden),
// View = a short calm sit looking out over the water (Coastal Cove). New values are appended
// so the saved string names of the existing ones never change.
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum LeisureDestinationType { Route, Sky, View }
public sealed record LeisureDestination(string Id,LeisureDestinationType Type,int Index,IReadOnlyList<WorldPoint> Points)
{
    public WorldPoint End=>Points[^1];
    // The area is the stable first segment of the ID ("garden/…", "coastal-cove/…").
    public string Area=>Id[..Id.IndexOf('/')];
}

// Saved identity and geometry share one explicit mapping. Changing this order
// or any anchor requires a deliberate compatibility decision, not a new index.
// route-2's last anchor moved from (36,0,41) to (36,0,36): the old point lay inside the
// scenery prism at (34,2.1,42.5). Memories store the ID, so saved preferences remain valid.
// (U.4.5) route-0 ends beside the Ruined Courtyard; the complex moved 19 m west, so the walk keeps
// its start (12,0,12) and its end at the same place relative to the plaza: (64,0,12) -> (45,0,12).
public static class LeisureDestinationCatalog
{
    public const string Area="garden", SourcePrefix="garden/leisure/", CoastalArea="coastal-cove";
    public static string PrefixFor(string area)=>area+"/leisure/";
    private static LeisureDestination D(string id,LeisureDestinationType type,int index,params WorldPoint[] points)=>new(id,type,index,Array.AsReadOnly(points));
    // Mori Garden: unchanged IDs and order (saved memories refer to these IDs); route-0 see above.
    public static IReadOnlyList<LeisureDestination> All { get; }=Array.AsReadOnly(new[]{
        D("garden/leisure/route-0",LeisureDestinationType.Route,0,new WorldPoint(12,0,12),new WorldPoint(23,0,12),new WorldPoint(34,0,12),new WorldPoint(45,0,12)),
        D("garden/leisure/route-1",LeisureDestinationType.Route,1,new WorldPoint(-15,0,14),new WorldPoint(-25,0,14),new WorldPoint(-35,0,14),new WorldPoint(-45,0,14)),
        D("garden/leisure/route-2",LeisureDestinationType.Route,2,new WorldPoint(36,0,5),new WorldPoint(36,0,17),new WorldPoint(36,0,29),new WorldPoint(36,0,36)),
        D("garden/leisure/route-3",LeisureDestinationType.Route,3,new WorldPoint(-10,0,25),new WorldPoint(-22,0,30),new WorldPoint(-34,0,35),new WorldPoint(-46,0,40)),
        D("garden/leisure/sky-0",LeisureDestinationType.Sky,0,new WorldPoint(0,0,12)),
        D("garden/leisure/sky-1",LeisureDestinationType.Sky,1,new WorldPoint(11,0,10)),
        D("garden/leisure/sky-2",LeisureDestinationType.Sky,2,new WorldPoint(-2,0,4)),
        D("garden/leisure/sky-3",LeisureDestinationType.Sky,3,new WorldPoint(14,0,-1))});
    // Coastal Cove: dry beach a few metres above the waterline (CoastalCove.Shore). Y is resolved
    // from the real terrain at runtime; only X/Z identify the place.
    public static IReadOnlyList<LeisureDestination> Coastal { get; }=Array.AsReadOnly(new[]{
        D("coastal-cove/leisure/shore-0",LeisureDestinationType.Route,0,new WorldPoint(-6.7f,0,-6),new WorldPoint(-3.4f,0,-1),new WorldPoint(-1.5f,0,4),new WorldPoint(-3.2f,0,9)),
        D("coastal-cove/leisure/shore-1",LeisureDestinationType.Route,1,new WorldPoint(-.1f,0,10),new WorldPoint(1.9f,0,5),new WorldPoint(.8f,0,0),new WorldPoint(-2.6f,0,-5)),
        D("coastal-cove/leisure/sea-view-0",LeisureDestinationType.View,0,new WorldPoint(-1.6f,0,7)),
        D("coastal-cove/leisure/sea-view-1",LeisureDestinationType.View,1,new WorldPoint(-4.4f,0,-4))});
    // Marble Isle: round the fountain between the statues, out to the balustrade, a look over the endless water.
    public static IReadOnlyList<LeisureDestination> Isle { get; }=Array.AsReadOnly(new[]{
        D("marble-isle/leisure/fountain-round",LeisureDestinationType.Route,0,new WorldPoint(0,0,-5.8f),new WorldPoint(5.8f,0,0),new WorldPoint(0,0,5.8f),new WorldPoint(-5.8f,0,0)),
        D("marble-isle/leisure/colonnade",LeisureDestinationType.Route,1,new WorldPoint(0,0,9.6f),new WorldPoint(0,0,6.4f),new WorldPoint(6.2f,0,0),new WorldPoint(14.5f,0,0)),
        D("marble-isle/leisure/west-walk",LeisureDestinationType.Route,2,new WorldPoint(0,0,-9),new WorldPoint(-4.4f,0,-4.4f),new WorldPoint(-9,0,0),new WorldPoint(-15.5f,0,0)),
        D("marble-isle/leisure/sea-view-0",LeisureDestinationType.View,0,new WorldPoint(26,0,0)),
        D("marble-isle/leisure/sea-view-1",LeisureDestinationType.View,1,new WorldPoint(-26,0,0)),
        D("marble-isle/leisure/ring-north",LeisureDestinationType.Route,3,new WorldPoint(19.4f,0,0),new WorldPoint(16.8f,0,9.7f),new WorldPoint(9.7f,0,16.8f),new WorldPoint(0,0,19.4f)),
        D("marble-isle/leisure/ring-south",LeisureDestinationType.Route,4,new WorldPoint(-19.4f,0,0),new WorldPoint(-16.8f,0,-9.7f),new WorldPoint(-9.7f,0,-16.8f),new WorldPoint(0,0,-19.4f)),
        D("marble-isle/leisure/lily-pond",LeisureDestinationType.Route,5,new WorldPoint(13.7f,0,13.7f),new WorldPoint(15,0,15)),
        D("marble-isle/leisure/sundial",LeisureDestinationType.Route,6,new WorldPoint(13.7f,0,-13.7f),new WorldPoint(15.8f,0,-15.8f)),
        D("marble-isle/leisure/orchard",LeisureDestinationType.Route,7,new WorldPoint(-13.7f,0,-13.7f),new WorldPoint(-16.7f,0,-16.7f)),
        D("marble-isle/leisure/bower",LeisureDestinationType.Route,8,new WorldPoint(-13.7f,0,13.7f),new WorldPoint(-15.9f,0,15.9f)),
        D("marble-isle/leisure/sky-0",LeisureDestinationType.Sky,0,new WorldPoint(0,0,8.6f)),
        D("marble-isle/leisure/sky-1",LeisureDestinationType.Sky,1,new WorldPoint(8.6f,0,.4f))});
    // The village: round the old square, to the spring, under the fruit trees, in through the high door; a seat at a
    // low window or by the water. The heights come from the real floors.
    // Hall and laboratory of the research centre, in its own coordinates (see VillagePlan.Centre).
    private static WorldPoint CentrePoint(float x,float z){const float yaw=-2.837f;return new(11+x*System.MathF.Cos(yaw)+z*System.MathF.Sin(yaw),0,22.5f-x*System.MathF.Sin(yaw)+z*System.MathF.Cos(yaw));}
    public static IReadOnlyList<LeisureDestination> Village { get; }=Array.AsReadOnly(new[]{
        D("tamagochi-village/leisure/square-round",LeisureDestinationType.Route,0,new WorldPoint(0,0,-7.4f),new WorldPoint(7.4f,0,0),new WorldPoint(0,0,7.6f),new WorldPoint(-7.6f,0,-1)),
        D("tamagochi-village/leisure/spring-walk",LeisureDestinationType.Route,1,new WorldPoint(10.4f,0,1.2f),new WorldPoint(11.2f,0,6.4f),new WorldPoint(9.4f,0,14.6f),new WorldPoint(0,0,14)),
        D("tamagochi-village/leisure/grove-walk",LeisureDestinationType.Route,2,new WorldPoint(-7.2f,0,18.6f),new WorldPoint(-13.4f,0,18.2f),new WorldPoint(-20.9f,0,17.8f)),
        D("tamagochi-village/leisure/old-walls",LeisureDestinationType.Route,3,new WorldPoint(-11.8f,0,-4.1f),new WorldPoint(-8.6f,0,-11.6f),new WorldPoint(-10.8f,0,-16.9f)),
        D("tamagochi-village/leisure/long-hall",LeisureDestinationType.Route,4,new WorldPoint(1.6f,0,-13.2f),new WorldPoint(1.6f,0,-15.6f),new WorldPoint(1.2f,0,-18.4f)),
        D("tamagochi-village/leisure/research-centre",LeisureDestinationType.Route,5,CentrePoint(0,6.9f),CentrePoint(0,3.0f),CentrePoint(-2.45f,.75f),CentrePoint(-6.0f,-.05f)),
        D("tamagochi-village/leisure/hall-window",LeisureDestinationType.View,0,new WorldPoint(6.0f,0,-17.9f)),
        D("tamagochi-village/leisure/tower-window",LeisureDestinationType.View,1,new WorldPoint(-17.5f,0,-8.6f)),
        D("tamagochi-village/leisure/spring-bank",LeisureDestinationType.View,2,new WorldPoint(11.9f,0,8)),
        D("tamagochi-village/leisure/sky-0",LeisureDestinationType.Sky,0,new WorldPoint(6,0,17)),
        D("tamagochi-village/leisure/sky-1",LeisureDestinationType.Sky,1,new WorldPoint(3,0,-3))});
    public static IReadOnlyList<LeisureDestination> Every { get; }=Array.AsReadOnly(All.Concat(Coastal).Concat(Isle).Concat(Village).ToArray());
    public static IReadOnlyList<LeisureDestination> For(string? area)=>area==Area ? All : area==CoastalArea ? Coastal : area==WorldCatalog.Isle ? Isle : area==WorldCatalog.Village ? Village : Array.Empty<LeisureDestination>();
    public static bool HasArea(string? area)=>For(area).Count>0;
    static LeisureDestinationCatalog()
    {
        if(All.Count!=8 || All.Select(d=>d.Id).Distinct().Count()!=8 || new[]{LeisureDestinationType.Route,LeisureDestinationType.Sky}.Any(t=>
            !All.Where(d=>d.Type==t).Select(d=>d.Index).SequenceEqual(new[]{0,1,2,3}) || All.Where(d=>d.Type==t).Any(d=>d.Points.Count!=(t==LeisureDestinationType.Route ? 4 : 1))))
            throw new InvalidOperationException("Incomplete leisure destination registry");
        if(Every.Select(d=>d.Id).Distinct().Count()!=Every.Count || All.Any(d=>d.Area!=Area) || Coastal.Any(d=>d.Area!=CoastalArea) ||
            Coastal.Count(d=>d.Type==LeisureDestinationType.Route)<2 || Coastal.Any(d=>d.Points.Count!=(d.Type==LeisureDestinationType.Route ? 4 : 1)) ||
            Enum.GetValues<LeisureDestinationType>().Any(t=>!Coastal.Where(d=>d.Type==t).Select(d=>d.Index).SequenceEqual(Enumerable.Range(0,Coastal.Count(d=>d.Type==t)))))
            throw new InvalidOperationException("Inconsistent coastal leisure destination registry");
    }
    public static LeisureDestination? Find(string? id)=>Every.FirstOrDefault(d=>d.Id==id);
}
