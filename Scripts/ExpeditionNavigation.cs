using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// One dry-land graph shared by the team. Geometry is sampled, not duplicated as a second landscape.
internal sealed partial class ExpeditionRouteGraph : AStar3D
{
    internal Func<long,long,bool>? Blocked;
    public override bool _FilterNeighbor(long fromId,long neighborId) => Blocked?.Invoke(fromId,neighborId)==true;
}

internal sealed class ExpeditionNavigation : ITamagochiRoutePlanner
{
    private readonly ExpeditionRouteGraph graph=new();
    private readonly Dictionary<Vector2I,long> cells=new();
    private readonly float grid;
    private readonly Rect2 bounds;
    private readonly NaturalWaterBody water;
    private readonly Func<float,float,float> height;
    private static readonly Vector2I[] NeighborSteps={new(1,0),new(0,1),new(1,1),new(1,-1)};
    private readonly Node3D world;
    internal string Area { get; }
    public NavigationContext Ground { get; }
    // Structures over the water. Each is one link of the graph between two banks, open only to those who may use it.
    internal IReadOnlyList<ExpeditionCrossing> Crossings { get; }
    private readonly List<(ExpeditionCrossing Way,long West,long East)> links=new();
    // How much longer the way over a structure seems to a companion; null: it cannot use it. Unset: nobody uses it.
    internal Func<CharacterBody3D,ExpeditionCrossing,float?>? CrossingCost;
    internal Vector2[] Landmarks=>ExpeditionArt.Landmarks(Area);
    internal NaturalWaterBody Water=>water;
    internal TamagochiFlightSurface FlightSurface { get; }
    internal bool ClearWaterLine(Vector3 at)
    {
        probe.Transform=new(Basis.Identity,at+Vector3.Up*.32f);
        return world.GetWorld3D().DirectSpaceState.IntersectShape(probe,1).Count==0;
    }
    internal float Height(float x,float z)=>height(x,z);
    private readonly PhysicsShapeQueryParameters3D probe=new() { Shape=new SphereShape3D { Radius=.25f },CollisionMask=Barrier.Walkers };
    public ExpeditionNavigation(Node3D world) : this(world,ExpeditionArt.Area(world)) {}
    private ExpeditionNavigation(Node3D world,string area) : this(world,area,ExpeditionArt.Bounds(area),
        ExpeditionArt.Water(area),(x,z)=>ExpeditionArt.Height(x,z,area)) {}

    internal ExpeditionNavigation(Node3D world,string area,Rect2 bounds,NaturalWaterBody water,Func<float,float,float> height)
    {
        this.world=world;
        Area=area;
        this.bounds=bounds;
        this.water=water;
        this.height=height;
        FlightSurface=new(false,Safe,Nearest,Height,RescueAfter:6,RescueBelow:4,RescueLift:.6f);
        Ground=new(false,bounds,Water:p=>water.Depth(new(p.X,p.Z))>.015f);
        grid=Area==WorldCatalog.Meadow ? 1.6f : 1.1f;
        var space=world.GetWorld3D().DirectSpaceState;
        int minX=Mathf.CeilToInt(bounds.Position.X/grid),minZ=Mathf.CeilToInt(bounds.Position.Y/grid);
        int maxX=Mathf.FloorToInt(bounds.End.X/grid),maxZ=Mathf.FloorToInt(bounds.End.Y/grid);
        graph.ReserveSpace((maxX-minX+1)*(maxZ-minZ+1));
        long id=0;
        for(int x=minX;x<=maxX;x++) for(int z=minZ;z<=maxZ;z++)
        {
            var p=new Vector3(x*grid,0,z*grid); p.Y=Height(p.X,p.Z)+.02f;
            if(!Safe(p,space)) continue;
            graph.AddPoint(id,p); cells[new(x,z)]=id++;
        }
        foreach(var (cell,pointId) in cells)
            foreach(var step in NeighborSteps)
                if(cells.TryGetValue(cell+step,out long other))
                {
                    if(step.X!=0 && step.Y!=0 && (!cells.ContainsKey(cell+new Vector2I(step.X,0)) || !cells.ContainsKey(cell+new Vector2I(0,step.Y))))continue;
                    var a=graph.GetPointPosition(pointId);var b=graph.GetPointPosition(other);
                    if(Mathf.Abs(a.Y-b.Y)<.6f*grid/1.1f &&
                       SafeBetween(a,b,.25f,space) && SafeBetween(a,b,.5f,space) && SafeBetween(a,b,.75f,space))
                        graph.ConnectPoints(pointId,other);
                }
        Crossings=Area==WorldCatalog.Meadow ? ExpeditionCrossing.In(world).ToArray() : Array.Empty<ExpeditionCrossing>();
        foreach(var way in Crossings)
        {
            long west=id++,east=id++;
            if(!Bank(way.West,west,space) | !Bank(way.East,east,space))continue;
            graph.ConnectPoints(west,east);links.Add((way,west,east));
            graph.SetPointDisabled(west);graph.SetPointDisabled(east);
        }
    }
    private bool Bank(Vector3 at,long id,PhysicsDirectSpaceState3D space)
    {
        at.Y=Height(at.X,at.Z)+.02f;graph.AddPoint(id,at);
        var center=new Vector2I(Mathf.RoundToInt(at.X/grid),Mathf.RoundToInt(at.Z/grid));int joined=0;
        for(int x=-2;x<=2;x++)for(int z=-2;z<=2;z++)
            if(cells.TryGetValue(center+new Vector2I(x,z),out long other) && graph.GetPointPosition(other) is var p && Mathf.Abs(p.Y-at.Y)<.8f &&
                SafeBetween(at,p,.25f,space) && SafeBetween(at,p,.5f,space) && SafeBetween(at,p,.75f,space)){graph.ConnectPoints(id,other);joined++;}
        return joined>0;
    }
    private void OpenCrossings(CharacterBody3D? actor)
    {
        foreach(var (way,west,east) in links)
        {
            float? cost=actor==null ? null : CrossingCost?.Invoke(actor,way);
            foreach(long end in new[]{west,east}){graph.SetPointDisabled(end,cost==null);graph.SetPointWeightScale(end,cost ?? 1);}
        }
    }
    // The next step of a route leads over a structure: which one, and in which direction.
    internal (ExpeditionCrossing Way,bool Eastward)? CrossingBetween(Vector3 from,Vector3 to,float near=.6f)
    {
        foreach(var (way,_,_) in links)
        {
            if(ExpeditionCompanion.Flat(to,way.East)<.1f && ExpeditionCompanion.Flat(from,way.West)<near)return (way,true);
            if(ExpeditionCompanion.Flat(to,way.West)<.1f && ExpeditionCompanion.Flat(from,way.East)<near)return (way,false);
        }
        return null;
    }
    internal ExpeditionCrossing? CrossingOn(IReadOnlyList<Vector3> path)
    {
        for(int i=1;i<path.Count;i++)if(CrossingBetween(path[i-1],path[i],.1f) is {} link)return link.Way;
        return null;
    }
    // In the water, deep enough to float, with nothing standing there.
    internal bool InWater(Vector3 at)=>at.IsFinite() && bounds.HasPoint(new(at.X,at.Z)) && water.Depth(new(at.X,at.Z))>.015f && ClearWaterLine(at with { Y=water.LevelAt(new(at.X,at.Z))-.08f });
    // Standing on a structure above the water.
    internal ExpeditionCrossing? CrossingUnder(Vector3 at,float feet)
    {
        var xz=new Vector2(at.X,at.Z);
        return links.Count==0 || water.Depth(xz)<=.015f || feet<water.LevelAt(xz)+.04f ? null : links.Select(l=>l.Way).FirstOrDefault(w=>w.LegUnder(at)>=0);
    }
    private bool SafeBetween(Vector3 from,Vector3 to,float weight,PhysicsDirectSpaceState3D space)
    {
        var point=from.Lerp(to,weight);
        float ground=Height(point.X,point.Z)+.02f;
        if(ground-point.Y>.28f) return false;
        point.Y=ground;
        return Safe(point,space);
    }
    public bool Safe(Vector3 point)=>Safe(point,world.GetWorld3D().DirectSpaceState);
    private bool Safe(Vector3 point,PhysicsDirectSpaceState3D space)
    {
        if(!point.IsFinite() || !bounds.HasPoint(new(point.X,point.Z)) || water.Depth(new(point.X,point.Z))>.015f)return false;
        probe.Transform=new Transform3D(Basis.Identity,point+Vector3.Up*.34f);
        return space.IntersectShape(probe,1).Count==0;
    }
    private long ClosestPoint(Vector3 at)
    {
        var cell=new Vector2I(Mathf.RoundToInt(at.X/grid),Mathf.RoundToInt(at.Z/grid));
        float best=float.MaxValue;
        long nearest=-1;
        for(int x=-2;x<=2;x++) for(int z=-2;z<=2;z++)
        {
            if(!cells.TryGetValue(cell+new Vector2I(x,z),out long id)) continue;
            var delta=graph.GetPointPosition(id)-at;
            float distance=delta.X*delta.X+delta.Z*delta.Z;
            if(distance<best) { best=distance;nearest=id; }
        }
        if(nearest>=0)return nearest;
        at.Y=Height(at.X,at.Z);
        return graph.GetClosestPoint(at);
    }
    public Vector3 Nearest(Vector3 at)
    {
        long id=ClosestPoint(at); return id<0 ? new(0,.02f,23) : graph.GetPointPosition(id);
    }
    public Vector3[] Path(Vector3 from,Vector3 to)
    {
        OpenCrossings(null);
        long a=ClosestPoint(from), b=ClosestPoint(to);
        return a<0 || b<0 ? System.Array.Empty<Vector3>() : graph.GetPointPath(a,b);
    }
    public Vector3[] Plan(CharacterBody3D actor,Vector3 goal,Func<long,long,bool>? blocked,out string reason)
    {
        var from=actor.Position;
        var target=TamagochiGroundNavigation.CheckPoint(actor,goal,Ground,goal.Y,.6f);
        if(!target.Ok)
        {
            reason="unsafe goal: "+target.Reason;
            return Array.Empty<Vector3>();
        }
        // The provider may project a point onto its measured floor, but must not
        // substitute a different height or a different position for the request.
        if(Mathf.Abs(target.Floor.Y-goal.Y)>.45f)
        {
            reason="goal has no support at its requested elevation";
            return Array.Empty<Vector3>();
        }

        bool Clear(Vector3 a,Vector3 b) => TamagochiGroundNavigation.CheckSegment(actor,a,b,Ground)==GroundRejection.None;
        if(blocked==null && from.DistanceSquaredTo(goal)<4 && Clear(from,target.Floor))
        {reason="";return new[]{target.Floor};}
        bool Joined(Vector3 a,Vector3 b) => CrossingBetween(a,b,.1f)!=null || Clear(a,b);
        var starts=Connectors(from).Where(id=>Clear(from,graph.GetPointPosition(id))).Take(3).ToArray();
        if(starts.Length==0)
        {
            reason="no safe connector from Tamagochi to graph";
            return Array.Empty<Vector3>();
        }
        var ends=Connectors(target.Floor).Where(id=>Clear(graph.GetPointPosition(id),target.Floor)).Take(3).ToArray();
        if(ends.Length==0)
        {
            reason="no safe connector from graph to goal";
            return Array.Empty<Vector3>();
        }

        OpenCrossings(actor);
        // A link too narrow for this body is left out and the way is looked for again, round the bush.
        var narrow=new HashSet<(long,long)>();
        graph.Blocked=(a,b)=>narrow.Contains((Math.Min(a,b),Math.Max(a,b))) || blocked?.Invoke(a,b)==true;
        graph.NeighborFilterEnabled=blocked!=null;
        try
        {
            foreach(long start in starts)
                foreach(long end in ends)
                {
                    var ids=graph.GetIdPath(start,end);
                    if(ids.Length==0)continue;
                    var path=Array.ConvertAll(ids,id=>graph.GetPointPosition(id));
                    // Validate the adjoining edges where the body's size and
                    // current blockers can differ from the shared graph sample.
                    bool fits=true;
                    for(int tries=0;path.Length>1;tries++)
                    {
                        int bad=!Joined(path[0],path[1]) ? 0 : !Joined(path[^2],path[^1]) ? path.Length-2 : -1;
                        if(bad<0)break;
                        narrow.Add((Math.Min(ids[bad],ids[bad+1]),Math.Max(ids[bad],ids[bad+1])));graph.NeighborFilterEnabled=true;
                        ids=tries<6 ? graph.GetIdPath(start,end) : Array.Empty<long>();
                        if(ids.Length==0){fits=false;break;}
                        path=Array.ConvertAll(ids,id=>graph.GetPointPosition(id));
                    }
                    if(!fits)continue;
                    // The nearest point of the graph is often behind the walker: go straight to the first
                    // point it can reach on its own, never past a bridge or stones.
                    int skip=0;
                    if(blocked==null)
                        while(skip<4 && skip+1<path.Length && CrossingBetween(path[skip],path[skip+1],.1f)==null && Clear(from,path[skip+1]))skip++;
                    path=path[skip..];
                    var result=new Vector3[path.Length+1];
                    path.CopyTo(result,0);
                    result[^1]=target.Floor;
                    reason="";
                    return result;
                }
        }
        finally
        {
            graph.NeighborFilterEnabled=false;
            graph.Blocked=null;
            OpenCrossings(null);
        }
        reason="no graph path between safe connectors";
        return Array.Empty<Vector3>();
    }

    private IEnumerable<long> Connectors(Vector3 at)
    {
        var center=new Vector2I(Mathf.RoundToInt(at.X/grid),Mathf.RoundToInt(at.Z/grid));
        var local=new List<long>(25);
        for(int x=-2;x<=2;x++)for(int z=-2;z<=2;z++)
            if(cells.TryGetValue(center+new Vector2I(x,z),out long id))local.Add(id);
        return local.OrderBy(id=>graph.GetPointPosition(id).DistanceSquaredTo(at)).Take(8);
    }

    public (long From,long To)? EdgeAt(Vector3 from,Vector3 to)
    {
        long a=ClosestPoint(from), b=ClosestPoint(to);
        return a>=0 && b>=0 && a!=b && graph.ArePointsConnected(a,b) ? (Math.Min(a,b),Math.Max(a,b)) : null;
    }
}
