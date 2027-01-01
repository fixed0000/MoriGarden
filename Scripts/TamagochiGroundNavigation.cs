using System.Linq;
using Godot;

namespace Mori;

internal enum GroundRejection { None, OutOfBounds, NoSupport, SteepSlope, HeightStep, Obstacle, Water }

internal readonly record struct GroundProbe(bool Ok,GroundRejection Reason,Vector3 Floor,ulong FloorCollider)
{
    internal static GroundProbe Fail(GroundRejection reason) => new(false,reason,default,0);
}

// Which ground an ordinary dry-land walker may use. Intentional swimming, island
// crossings and cliff routes keep their own executors and never use this context.
// Water: optional area-specific rule for ground that is too wet for this context (e.g. the sea).
internal sealed record NavigationContext(bool GardenPond,Rect2? Bounds,float MinNormalY=.7f,System.Func<Vector3,bool>? Water=null)
{
    // The garden the Pets live in right now: Mori Garden, the marble island or the village.
    internal static NavigationContext Garden=>MarbleIsle.Here ? MarbleIsle.Ground : VillagePlan.Here ? VillagePlan.Ground : Home;
    private static readonly NavigationContext Home=new(true,new Rect2(GardenArt.GardenMinX+1,GardenArt.RearBoundary+.7f,
        GardenArt.GardenHalfWidth-GardenArt.GardenMinX-2,GardenArt.GardenHalfDepth-GardenArt.RearBoundary-1.7f));
    // Coastal Cove, expedition terrain and other areas are bounded by their real colliders.
    internal static readonly NavigationContext Open=new(false,null);
    // Coastal Cove Leisure: dry beach inside the cove's boundary walls; any sea water is
    // rejected (ordinary wandering may still wade the shallows and keeps using Open).
    internal static readonly NavigationContext Coast=new(false,new Rect2(-27,-21,55,42),Water:p=>CoastalCove.Water.Depth(new(p.X,p.Z))>.02f);
}

// Bounded ground checks against the real Godot colliders and the actor's own
// CollisionShape3D. They run when a route is chosen or replanned, not every frame.
internal static class TamagochiGroundNavigation
{
    internal const float SupportProbe=1.1f, MaxStepPerMetre=.62f, MaxStep=.28f;
    // Physics queries issued by these checks; read by the navigation diagnostics.
    internal static ulong Queries { get; private set; }

    internal static GroundProbe CheckPoint(CharacterBody3D actor,Vector3 at,NavigationContext context,float referenceY,float tolerance=.6f,bool checkBody=true,float drop=-1)
    {
        if (context.Bounds is Rect2 bounds && !bounds.HasPoint(new Vector2(at.X,at.Z))) return GroundProbe.Fail(GroundRejection.OutOfBounds);
        var space=actor.GetWorld3D().DirectSpaceState;
        var from=new Vector3(at.X,referenceY+SupportProbe,at.Z);
        if (drop<0) drop=tolerance;
        var ray=PhysicsRayQueryParameters3D.Create(from,new Vector3(at.X,referenceY-Mathf.Max(SupportProbe,drop+.15f),at.Z),1,new Godot.Collections.Array<Rid>{actor.GetRid()});
        Queries++;
        var hit=space.IntersectRay(ray);
        if (hit.Count==0) return GroundProbe.Fail(GroundRejection.NoSupport);
        var floor=(Vector3)hit["position"];
        if (((Vector3)hit["normal"]).Y<context.MinNormalY) return GroundProbe.Fail(GroundRejection.SteepSlope);
        if (floor.Y-referenceY>tolerance || referenceY-floor.Y>drop) return GroundProbe.Fail(GroundRejection.HeightStep);
        if (context.GardenPond && GardenArt.IsPondWater(floor)) return GroundProbe.Fail(GroundRejection.Water);
        if (context.Water?.Invoke(floor)==true) return GroundProbe.Fail(GroundRejection.Water);
        ulong floorId=(ulong)hit["collider_id"];
        if (checkBody && Overlaps(actor,floor,floorId)) return GroundProbe.Fail(GroundRejection.Obstacle);
        return new(true,GroundRejection.None,floor,floorId);
    }

    // The whole body must fit: the actor's real collision shape is placed at the floor point.
    private static bool Overlaps(CharacterBody3D actor,Vector3 floor,ulong floorId)
    {
        var shape=TamagochiBody.Collider(actor);
        if(shape?.Disabled==true || shape?.Shape==null)return false;
        var query=new PhysicsShapeQueryParameters3D
        {
            Shape=shape.Shape, CollisionMask=actor.CollisionMask==0 ? 1u : actor.CollisionMask,
            Transform=new Transform3D(actor.GlobalBasis.Orthonormalized()*shape.Basis,floor+Vector3.Up*.06f+actor.GlobalBasis*shape.Position),
            Exclude=new Godot.Collections.Array<Rid>{actor.GetRid()},
        };
        Queries++;
        foreach (var result in actor.GetWorld3D().DirectSpaceState.IntersectShape(query,8))
            if ((ulong)result["collider_id"]!=floorId) return true;
        return false;
    }

    // Walkable straight segment for this body: support, slope, height and water are
    // sampled at bounded intervals and every interval is swept with the real shape.
    internal static GroundRejection CheckSegment(CharacterBody3D actor,Vector3 from,Vector3 to,NavigationContext context,bool startInWater=false)
    {
        var flat=to-from;flat.Y=0;
        float length=flat.Length();
        if (length<.05f) return Mathf.Abs(from.Y-to.Y)>.6f ? GroundRejection.HeightStep : GroundRejection.None;
        int samples=Mathf.Clamp(Mathf.CeilToInt(length/1.25f),1,12);
        float spacing=length/samples;
        var previous=from;
        for (int i=1;i<=samples;i++)
        {
            var point=from+flat*(i/(float)samples);
            var probe=CheckPoint(actor,point,context,previous.Y,MaxStep+spacing*MaxStepPerMetre,checkBody:i==samples);
            if (!probe.Ok && !(startInWater && probe.Reason==GroundRejection.Water)) return probe.Reason;
            var floor=probe.Ok ? probe.Floor : new Vector3(point.X,previous.Y,point.Z);
            if (Swept(actor,previous,floor)) return GroundRejection.Obstacle;
            previous=floor;
        }
        return GroundRejection.None;
    }

    private static bool Swept(CharacterBody3D actor,Vector3 from,Vector3 to)
    {
        var start=new Transform3D(actor.GlobalBasis,from+Vector3.Up*.065f);
        using var collision=new KinematicCollision3D();
        Queries++;
        // Gentle floor contacts slide; a steep face across the path is an obstacle.
        return actor.TestMove(start,to-from,collision,.001f) && collision.GetNormal().Y<.58f;
    }

    // The static path is clear yet the walker cannot advance: another Tamagochi is in the way.
    // Step aside on the walker's own right (so two walkers meeting head-on pass each other),
    // or on the left when the right is not safe ground.
    internal static Vector3? SideStep(CharacterBody3D actor,Vector3 toward,NavigationContext context,float preferredSide=0)
    {
        var flat=toward-actor.Position;flat.Y=0;
        if (flat.LengthSquared()<.01f) return null;
        var heading=flat.Normalized();var right=heading.Cross(Vector3.Up);
        float first=preferredSide!=0 ? Mathf.Sign(preferredSide) : 1;
        foreach (float sign in new[]{first,-first})
        {
            var point=actor.Position+right*(sign*.85f)+heading*.25f;
            var probe=CheckPoint(actor,point,context,actor.Position.Y);
            if (probe.Ok && CheckSegment(actor,actor.Position,probe.Floor,context)==GroundRejection.None) return probe.Floor;
        }
        return null;
    }

    // One intermediate point around an obstacle, tried on both sides at increasing offsets.
    internal static Vector3? FindDetour(CharacterBody3D actor,Vector3 from,Vector3 to,NavigationContext context,float preferredSide=0)
    {
        var flat=to-from;flat.Y=0;
        float length=flat.Length();
        if (length<.3f) return null;
        var heading=flat/length;var side=heading.Cross(Vector3.Up);
        float first=preferredSide!=0 ? Mathf.Sign(preferredSide) : 1;
        foreach (float offset in new[]{1.3f,2.4f,3.6f})
            foreach (float sign in new[]{first,-first})
            {
                var point=from+heading*Mathf.Min(length*.5f,offset+.8f)+side*(sign*offset);
                point.Y=from.Y;
                var probe=CheckPoint(actor,point,context,from.Y,MaxStep+offset*MaxStepPerMetre);
                if (!probe.Ok) continue;
                if (CheckSegment(actor,from,probe.Floor,context)!=GroundRejection.None) continue;
                if (CheckSegment(actor,probe.Floor,to,context)!=GroundRejection.None) continue;
                return probe.Floor;
            }
        return null;
    }
}
