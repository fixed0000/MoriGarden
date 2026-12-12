using System.Collections.Generic;
using Godot;

namespace Mori;

// One dry-land graph shared by the team. Geometry is sampled, not duplicated as a second landscape.
internal sealed class ExpeditionNavigation
{
    private readonly AStar3D graph=new();
    private readonly Dictionary<Vector2I,long> cells=new();
    private readonly float grid;
    private readonly Rect2 bounds;
    private readonly NaturalWaterBody water;
    private static readonly Vector2I[] NeighborSteps={new(1,0),new(0,1),new(1,1),new(1,-1)};
    private readonly Node3D world;
    internal string Area { get; }
    internal Vector2[] Landmarks=>ExpeditionArt.Landmarks(Area);
    internal NaturalWaterBody Water=>water;
    internal bool ClearWaterLine(Vector3 at)
    {
        probe.Transform=new(Basis.Identity,at+Vector3.Up*.32f);
        return world.GetWorld3D().DirectSpaceState.IntersectShape(probe,1).Count==0;
    }
    internal float Height(float x,float z)=>ExpeditionArt.Height(x,z,Area);
    private readonly PhysicsShapeQueryParameters3D probe=new() { Shape=new SphereShape3D { Radius=.25f },CollisionMask=1 };
    public ExpeditionNavigation(Node3D world)
    {
        this.world=world;
        Area=ExpeditionArt.Area(world);
        bounds=ExpeditionArt.Bounds(Area);
        water=ExpeditionArt.Water(Area);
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
        long a=ClosestPoint(from), b=ClosestPoint(to);
        return a<0 || b<0 ? System.Array.Empty<Vector3>() : graph.GetPointPath(a,b);
    }
    public void Repair(Vector3 from,Vector3 waypoint)
    {
        long a=ClosestPoint(from),b=ClosestPoint(waypoint);
        if(a>=0 && b>=0 && a!=b && graph.ArePointsConnected(a,b))graph.DisconnectPoints(a,b);
    }
}
