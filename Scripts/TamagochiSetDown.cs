using System.Collections.Generic;
using Godot;

namespace Mori;

// U.6 shared safe set-down of a carried Tamagochi (Mori, residents, companions, any future context).
// The area supplies its own bounds/water/walkability rule and its nearest valid point (garden
// bounds, the expedition navigation); this contract checks the real body against support, slope,
// obstacles and other Tamagochi, and is asked again right before the release.
public readonly record struct TamagochiBodySize(float Radius,float Height)
{
    public static readonly TamagochiBodySize Default=new(.16f,.36f);
    public static TamagochiBodySize Of(Node3D body)
    {
        foreach(var child in body.GetChildren())
            if(child is CollisionShape3D {Shape:{} shape} collider)
                return shape switch
                {
                    SphereShape3D sphere=>new(sphere.Radius,collider.Position.Y+sphere.Radius),
                    CapsuleShape3D capsule=>new(capsule.Radius,collider.Position.Y+capsule.Height*.5f),
                    BoxShape3D box=>new(Mathf.Max(box.Size.X,box.Size.Z)*.5f,collider.Position.Y+box.Size.Y*.5f),
                    _=>Default
                };
        return Default;
    }
}

public interface ITamagochiSetDownArea
{
    string Name { get; }
    // The area's own rule (bounds, deep water, walkable surface); reason when refused.
    bool Allowed(Vector3 floor,out string reason);
    Vector3 Nearest(Vector3 point);
}

public sealed record TamagochiSetDownResult(Vector3 Point,bool AsWanted,string Reason);

public static class TamagochiSetDown
{
    public const float MinimumSupportNormal=.82f; // about 35°
    public readonly record struct Other(Vector3 Position,float Radius);

    // Null when the body can stand at `point`; otherwise the reason. `floor` is the support found.
    public static string? Check(PhysicsDirectSpaceState3D space,TamagochiBodySize body,Vector3 point,ITamagochiSetDownArea area,
        Godot.Collections.Array<Rid> exclude,IEnumerable<Other> others,out Vector3 floor)
    {
        floor=point;
        var ground=space.IntersectRay(PhysicsRayQueryParameters3D.Create(point+Vector3.Up*.6f,point+Vector3.Down*1.6f,1,exclude));
        if(ground.Count==0)return "no support under the body";
        floor=(Vector3)ground["position"];
        if(((Vector3)ground["normal"]).Y<MinimumSupportNormal)return "surface too steep";
        if(!area.Allowed(floor,out string why))return why;
        using var probe=new SphereShape3D{Radius=body.Radius};
        using var query=new PhysicsShapeQueryParameters3D{Shape=probe,CollisionMask=Barrier.Walkers,Transform=new(Basis.Identity,floor+Vector3.Up*(body.Radius+.04f)),Exclude=exclude};
        if(space.IntersectShape(query,1).Count>0)return "inside a wall, rock or log";
        foreach(var other in others)
        {
            var d=other.Position-floor;d.Y=0;
            if(d.Length()<body.Radius+other.Radius && Mathf.Abs(other.Position.Y-floor.Y)<body.Height)return "another Tamagochi is there";
        }
        return null;
    }

    // The wanted point, else the area's nearest valid point if it is close by, else the player's own spot, else the
    // nearest valid point however far it is. Never a point inside an obstacle when a valid one exists.
    public static TamagochiSetDownResult Choose(PhysicsDirectSpaceState3D space,TamagochiBodySize body,Vector3 wanted,ITamagochiSetDownArea area,
        Godot.Collections.Array<Rid> exclude,IReadOnlyList<Other> others,Vector3 fallback)
    {
        string? first=Check(space,body,wanted,area,exclude,others,out var floor);
        if(first==null)return new(floor,true,"");
        var near=area.Nearest(wanted);
        bool valid=Check(space,body,near,area,exclude,others,out var nearFloor)==null,close=new Vector2(near.X-wanted.X,near.Z-wanted.Z).Length()<1.6f;
        if(valid && close)return new(nearFloor,false,first+"; nearest valid point of "+area.Name);
        string? last=Check(space,body,fallback,area,exclude,others,out var fallbackFloor);
        if(valid && last!=null)return new(nearFloor,false,first+"; nearest valid point of "+area.Name);
        return new(last==null ? fallbackFloor : fallback,false,first+(last==null ? "; set down at the player's spot" : "; no valid point, player's spot ("+last+")"));
    }
}
