using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Mori.Tiny;

// Ground materials. Each has a repeatable tile picture: shared/terrain/<name>.png (see TinyGarden/Art/README.md).
public enum TinySurface { Grass, Lawn, Meadow, Dirt, Path, Sand, WetSand, Stone, Plaza, Track, Floor, Moss, Wood, Cliff, Shallow, Deep }
public enum TinyCreatureMotion { Orbit, Wander, Swim, Hover }

// Painted ground, in order (later patches lie on top). Edge = width of the soft, uneven border in pixels.
public sealed record TinyPatch(TinySurface Surface,TinyShape Shape,float Edge=10);
// Water blocks ordinary walking. Deep = the part painted as deep water (null: all shallow).
public sealed record TinyWater(string Id,TinyShape Shape,TinyShape? Deep=null,bool Sea=false);
// Invisible collision (walls, cliffs, fences, building bodies).
public sealed record TinyBlocker(string Id,TinyShape Shape);
// A picture standing on the ground. At = the point on the ground under its base (used for depth sorting).
// Footprint = what blocks walking (null: walk-through, e.g. flowers). Ground props lie flat under actors.
public sealed record TinyProp(string Art,Vector2 At,float Scale=1,TinyShape? Footprint=null,bool Flip=false,bool Ground=false,bool Foreground=false,string? Label=null);
// Entrance of a WorldCatalog route that starts in this area: walking into Radius around At takes it.
public sealed record TinyGate(string RouteId,Vector2 At,float Radius,Vector2 Outward);
// Where a route that ends in this area puts the traveller (outside every gate), and the facing on arrival.
public sealed record TinyArrival(string RouteId,Vector2 Spawn,Vector2 Facing);
// Existing 3D creatures of this area (never PetState). SourceId is the 3D habitat or object ID.
public sealed record TinyCreatureSpawn(string Kind,string SourceId,Vector2 Home,float Radius,TinyCreatureMotion Motion,string? RequiredFlag=null,bool Collectable=false);

public sealed class TinyAreaDefinition
{
    public string Id {get;init;}="";
    public string Title {get;init;}="";
    public Vector2 Size {get;init;}
    public Vector2 DefaultSpawn {get;init;}
    public TinySurface Base {get;init;}=TinySurface.Grass;
    // Inside this outline walking is allowed (minus water, blockers and prop footprints).
    public TinyShape Walkable {get;init;}=null!;
    public IReadOnlyList<TinyPatch> Patches {get;init;}=Array.Empty<TinyPatch>();
    public IReadOnlyList<TinyWater> Water {get;init;}=Array.Empty<TinyWater>();
    public IReadOnlyList<TinyBlocker> Blockers {get;init;}=Array.Empty<TinyBlocker>();
    public IReadOnlyList<TinyProp> Props {get;init;}=Array.Empty<TinyProp>();
    public IReadOnlyList<TinyGate> Gates {get;init;}=Array.Empty<TinyGate>();
    public IReadOnlyList<TinyArrival> Arrivals {get;init;}=Array.Empty<TinyArrival>();
    public IReadOnlyList<Vector2> RestSpots {get;init;}=Array.Empty<Vector2>();
    public IReadOnlyList<Vector2> TamagochiSlots {get;init;}=Array.Empty<Vector2>();
    public IReadOnlyList<TinyCreatureSpawn> Creatures {get;init;}=Array.Empty<TinyCreatureSpawn>();
    // Camera: preferred zoom at a 1240 × 790 view; it never zooms out past the map edges.
    public float CameraZoom {get;init;}=1;
    // Colour of the light (multiplies the whole area) and the sky/edge colour.
    public string Tint {get;init;}="ffffff";
    public string EdgeColour {get;init;}="4f8a4a";
    // Garden only: where the old single-screen garden (1280 × 800) lies in this map, for 2D save migration.
    public Vector2? LegacyOrigin {get;init;}
    public float LegacyScale {get;init;}=1;

    public IEnumerable<TinyShape> Obstacles=>Water.Select(w=>w.Shape).Concat(Blockers.Select(b=>b.Shape)).Concat(Props.Where(p=>p.Footprint!=null).Select(p=>p.Footprint!));
    public bool InWater(Vector2 p,float radius=0)=>Water.Any(w=>w.Shape.Touches(p,radius));
    // Feet circle of `radius` fits: inside the walkable outline and clear of water, blockers and footprints.
    public bool Clear(Vector2 p,float radius)
    {
        if(!float.IsFinite(p.X) || !float.IsFinite(p.Y))return false;
        if(Walkable.Distance(p)>-radius)return false;
        foreach(var shape in Obstacles)if(shape.Distance(p)<radius)return false;
        return true;
    }
    public TinyGate? Gate(string routeId)=>Gates.FirstOrDefault(g=>g.RouteId==routeId);
    public TinyArrival? Arrival(string routeId)=>Arrivals.FirstOrDefault(a=>a.RouteId==routeId);
    public Vector2 LegacyToMap(Vector2 old)=>(LegacyOrigin ?? DefaultSpawn)+old*LegacyScale;
}
