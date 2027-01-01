using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// A quiet place somebody can lie down or stay dry in: the node of the map before it and the spot itself.
internal sealed record GroundPlace(string Id,int Node,Vector3 Spot,bool Bed,bool Roof);
// The ways of an area with walls in it. Mori Garden and the other open places have none: there everybody walks straight
// or round one obstacle, as always. Where there are houses, the same walkers go from node to node through the doors.
internal sealed record GroundMap(Vector3[] Nodes,(int A,int B)[] Ways,GroundPlace[] Places,IReadOnlyDictionary<string,int> Names)
{
    internal static GroundMap? For(string? area)=>area switch { WorldCatalog.Village=>VillagePlan.Map,WorldCatalog.Station=>FloodedStation.Site.Place.Map,WorldCatalog.Hillside=>ForgottenHillside.Site.Place.Map,_=>null };
    private List<int>[]? next;
    private List<int>[] Next
    {
        get
        {
            if(next!=null)return next;
            var all=Nodes.Select(_=>new List<int>()).ToArray();foreach(var (a,b) in Ways){all[a].Add(b);all[b].Add(a);}
            return next=all;
        }
    }
    private static float Flat(Vector3 a,Vector3 b)=>new Vector2(a.X-b.X,a.Z-b.Z).Length();
    private static bool Same(Vector3 a,Vector3 b)=>Flat(a,b)<.3f && Mathf.Abs(a.Y-b.Y)<.8f;
    private static bool Straight(CharacterBody3D actor,Vector3 from,Vector3 to,NavigationContext context)=>TamagochiGroundNavigation.CheckSegment(actor,from,to,context)==GroundRejection.None;
    // Everything from the nearest node it can walk to: how far, and where from. Empty when it stands in no man's land.
    private (float[] Far,int[] From) Spread(CharacterBody3D actor,NavigationContext context)
    {
        var far=Enumerable.Repeat(float.PositiveInfinity,Nodes.Length).ToArray();var from=Enumerable.Repeat(-1,Nodes.Length).ToArray();int found=0;
        foreach(int i in Enumerable.Range(0,Nodes.Length).Where(i=>Flat(Nodes[i],actor.Position)<14 && Mathf.Abs(Nodes[i].Y-actor.Position.Y)<1.3f).OrderBy(i=>Flat(Nodes[i],actor.Position)).Take(9))
            if(Same(Nodes[i],actor.Position) || Straight(actor,actor.Position,Nodes[i],context)){far[i]=Flat(Nodes[i],actor.Position);if(++found==3)break;}
        var open=new PriorityQueue<int,float>();for(int i=0;i<far.Length;i++)if(float.IsFinite(far[i]))open.Enqueue(i,far[i]);
        while(open.TryDequeue(out int at,out float cost))
        {
            if(cost>far[at])continue;
            foreach(int to in Next[at]){float sum=cost+Flat(Nodes[at],Nodes[to]);if(sum<far[to]-.001f){far[to]=sum;from[to]=at;open.Enqueue(to,sum);}}
        }
        return (far,from);
    }
    private Vector3[] Trail(int[] from,int node,Vector3 end)
    {
        var line=new List<Vector3>{end};for(int i=node;i>=0;i=from[i])line.Add(Nodes[i]);
        line.Reverse();return line.ToArray();
    }
    // The places it can reach from here, nearest first, each with its way.
    internal IEnumerable<(GroundPlace Place,float Far,Vector3[] Way)> Reach(CharacterBody3D actor,NavigationContext context,Func<GroundPlace,bool> wanted,float most=40)
    {
        var (far,from)=Spread(actor,context);
        foreach(var place in Places.Where(p=>wanted(p) && far[p.Node]+Flat(Nodes[p.Node],p.Spot)<most).OrderBy(p=>far[p.Node]+Flat(Nodes[p.Node],p.Spot)))
            yield return (place,far[place.Node]+Flat(Nodes[place.Node],place.Spot),Trail(from,place.Node,place.Spot));
    }
    // A way to any point, or none. The last node must see the point.
    internal Vector3[]? Way(CharacterBody3D actor,Vector3 to,NavigationContext context)
    {
        return From(actor,context)(to);
    }
    // The same for several points: the actor's surroundings are looked at only once.
    internal Func<Vector3,Vector3[]?> From(CharacterBody3D actor,NavigationContext context)
    {
        (float[] Far,int[] From)? known=null;
        return to=>Flat(actor.Position,to)<9 && Straight(actor,actor.Position,to,context) ? new[]{to} : Way(actor,to,context,known ??= Spread(actor,context));
    }
    private Vector3[]? Way(CharacterBody3D actor,Vector3 to,NavigationContext context,(float[] Far,int[] From) spread)
    {
        var (far,from)=spread;
        foreach(int i in Enumerable.Range(0,Nodes.Length).Where(i=>float.IsFinite(far[i]) && Flat(Nodes[i],to)<10 && Mathf.Abs(Nodes[i].Y-to.Y)<1.3f).OrderBy(i=>far[i]+Flat(Nodes[i],to)*1.2f).Take(6))
            if(Same(Nodes[i],to) || Straight(actor,Nodes[i],to,context))return Trail(from,i,to);
        return null;
    }
    // Nobody else lies there or stands in front of it.
    internal static bool Free(CharacterBody3D actor,Vector3 spot)
    {
        var query=new PhysicsShapeQueryParameters3D{Shape=new SphereShape3D{Radius=.34f},Transform=new(Basis.Identity,spot+Vector3.Up*.42f),CollisionMask=actor.CollisionMask==0 ? 1u : actor.CollisionMask,Exclude=new(){actor.GetRid()}};
        foreach(var hit in actor.GetWorld3D().DirectSpaceState.IntersectShape(query,8))if(hit["collider"].AsGodotObject() is CharacterBody3D)return false;
        return true;
    }
}
