using System;
using System.Linq;
using Godot;

namespace Mori;

/// <summary>Which kind of ground the walker is on; decides the water rule.</summary>
internal enum NavigationGround { Garden, CoastalCove, Other }

/// <summary>
/// Per-call rules for ordinary dry-land walking. Swimming, island hops,
/// cliffs and expedition paths are separate systems and never use this.
/// </summary>
internal readonly record struct NavigationContext(NavigationGround Ground,Func<Vector3,Vector3>? Bounds=null,
    float MaximumStep=.30f,float MinimumNormal=.7f)
{
    internal static NavigationContext Garden=>new(NavigationGround.Garden);
    internal static NavigationContext For(GardenZone zone,Func<Vector3,Vector3>? bounds=null)=>
        new(zone==GardenZone.Garden ? NavigationGround.Garden : zone==GardenZone.CoastalCove ? NavigationGround.CoastalCove : NavigationGround.Other,bounds);
}

internal readonly record struct GroundCheck(bool Ok,string Reason,Vector3 Point)
{
    internal static GroundCheck Pass(Vector3 at)=>new(true,"",at);
    internal static GroundCheck Fail(string reason,Vector3 at)=>new(false,reason,at);
}

/// <summary>
/// Bounded checks against the real Godot physics world and the actor's own
/// CollisionShape3D. No second garden geometry and no navigation server:
/// expensive checks run when a goal or detour is chosen, never every frame.
/// </summary>
internal static class ChaoGroundNavigation
{
    internal const uint WorldMask=1;
    private const float Lift=.065f, SupportAbove=.6f, SupportBelow=.5f, ProbeSpacing=.9f;
    private const int MaximumProbes=8;
    /// <summary>Physics queries issued by these checks (for before/after statistics).</summary>
    internal static long Queries { get; private set; }
    internal static void ResetQueryCount()=>Queries=0;

    /// <summary>Is there a walkable surface right under this point? Returns its height.</summary>
    internal static bool TrySupport(CharacterBody3D actor,Vector3 at,float referenceY,NavigationContext context,out Vector3 ground,out string reason)
    {
        Queries++;
        var hit=actor.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(
            new Vector3(at.X,referenceY+SupportAbove,at.Z),new Vector3(at.X,referenceY-SupportBelow,at.Z),WorldMask,new Godot.Collections.Array<Rid>{actor.GetRid()}));
        ground=new(at.X,referenceY,at.Z);
        if(hit.Count==0){reason="No support";return false;}
        var normal=(Vector3)hit["normal"];ground=(Vector3)hit["position"];
        if(normal.Y<context.MinimumNormal){reason="Surface too steep";return false;}
        if(Mathf.Abs(ground.Y-referenceY)>context.MaximumStep){reason="Height difference";return false;}
        reason="";return true;
    }

    internal static bool DryWater(Vector3 at,NavigationContext context)=>context.Ground switch
    {
        NavigationGround.Garden=>!GardenArt.IsPondWater(at),
        // Ordinary walks stay on land; wading remains a separate, deliberate behaviour.
        NavigationGround.CoastalCove=>CoastalCove.Water.Depth(new(at.X,at.Z))<.02f,
        _=>true
    };

    private static bool InsideBounds(Vector3 at,NavigationContext context)
    {
        if(context.Bounds==null)return true;
        var bound=context.Bounds(at);
        return new Vector2(bound.X-at.X,bound.Z-at.Z).LengthSquared()<.0025f;
    }

    /// <summary>Is the actor's real collision shape free at this ground point?</summary>
    internal static bool BodyFits(CharacterBody3D actor,Vector3 ground)
    {
        var shape=actor.GetChildren().OfType<CollisionShape3D>().FirstOrDefault(s=>!s.Disabled && s.Shape!=null);
        if(shape==null)return true;
        Queries++;
        var transform=new Transform3D(actor.GlobalBasis,ground+Vector3.Up*Lift+actor.GlobalBasis*shape.Position);
        var query=new PhysicsShapeQueryParameters3D{Shape=shape.Shape,Transform=transform,CollisionMask=actor.CollisionMask & WorldMask,
            Exclude=new Godot.Collections.Array<Rid>{actor.GetRid()},Margin=.01f};
        return actor.GetWorld3D().DirectSpaceState.IntersectShape(query,1).Count==0;
    }

    /// <summary>Endpoint safety: bounds, support, slope, height, water and body clearance.</summary>
    internal static GroundCheck CheckPoint(CharacterBody3D actor,Vector3 at,NavigationContext context,float? referenceY=null)
    {
        if(!InsideBounds(at,context))return GroundCheck.Fail("Outside area",at);
        if(!DryWater(at,context))return GroundCheck.Fail("Water",at);
        if(!TrySupport(actor,at,referenceY ?? actor.GlobalPosition.Y,context,out var ground,out var reason))return GroundCheck.Fail(reason,ground);
        if(!BodyFits(actor,ground))return GroundCheck.Fail("Inside obstacle",ground);
        return GroundCheck.Pass(ground);
    }

    /// <summary>
    /// A straight walk is accepted only when the whole body can sweep along it
    /// and the ground under it stays supported, gentle and dry. Line of sight
    /// alone is never treated as passable.
    /// </summary>
    internal static GroundCheck CheckSegment(CharacterBody3D actor,Vector3 from,Vector3 to,NavigationContext context)
    {
        var flat=to-from;flat.Y=0;
        float length=flat.Length();
        var end=CheckPoint(actor,to,context,from.Y);
        if(!end.Ok)return end;
        if(length<.05f)return end;
        // Sweep the actor's own shape (not a zero-width ray) along the segment.
        if(SweepBlocked(actor,from,end.Point-from))return GroundCheck.Fail("Obstacle on path",to);
        int probes=Math.Clamp(Mathf.CeilToInt(length/ProbeSpacing),1,MaximumProbes);
        float previous=from.Y;
        for(int i=1;i<probes;i++)
        {
            var p=from+flat*(i/(float)probes);
            if(!DryWater(p,context))return GroundCheck.Fail("Water on path",p);
            if(!TrySupport(actor,p,previous,context,out var ground,out var reason))return GroundCheck.Fail(reason+" on path",p);
            previous=ground.Y;
        }
        if(Mathf.Abs(end.Point.Y-previous)>context.MaximumStep)return GroundCheck.Fail("Height difference on path",to);
        return end;
    }

    internal static bool SweepBlocked(CharacterBody3D actor,Vector3 from,Vector3 travel)
    {
        Queries++;
        var at=actor.GlobalTransform;at.Origin=from+Vector3.Up*Lift;
        var hit=new KinematicCollision3D();
        travel.Y=0;
        return actor.TestMove(at,travel,hit) && hit.GetNormal().Y<.58f;
    }

    /// <summary>
    /// Look for one safe sidestep waypoint between two points: offsets to the
    /// committed side first, then the other side. Both legs must pass.
    /// </summary>
    internal static bool TryFindDetour(CharacterBody3D actor,Vector3 from,Vector3 to,NavigationContext context,int preferredSide,out Vector3 waypoint,out int side)
    {
        waypoint=to;side=0;
        var flat=to-from;flat.Y=0;
        float length=flat.Length();
        if(length<.3f)return false;
        var heading=flat/length;
        var across=heading.Cross(Vector3.Up);
        float along=Mathf.Min(length*.5f,1.6f);
        foreach(float offset in new[]{1.05f,1.75f})
            foreach(int s in new[]{preferredSide>=0 ? 1 : -1,preferredSide>=0 ? -1 : 1})
            {
                var candidate=from+heading*along+across*(s*offset);
                var first=CheckSegment(actor,from,candidate,context);
                if(!first.Ok)continue;
                // Short gaps must open all the way; for long legs the next stretch must at least be walkable.
                var leg=length<=3.2f ? to : first.Point+(to-first.Point).LimitLength(2.6f);
                if(!CheckSegment(actor,first.Point,leg,context).Ok)continue;
                waypoint=first.Point;side=s;return true;
            }
        return false;
    }
}
