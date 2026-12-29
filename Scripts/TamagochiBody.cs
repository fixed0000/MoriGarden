using System.Linq;
using Godot;

namespace Mori;

internal readonly record struct TamagochiBodyShape(float Radius,float Height,float Center)
{
    internal static readonly TamagochiBodyShape Ball=new(.17f,0,.18f);
    internal static readonly TamagochiBodyShape Capsule=new(.14f,.41f,.235f);

    internal static TamagochiBodyShape For(PetState? state,Vector3 development)
    {
        if(state==null || state.Form=="seed" || state.IsEgg)return Ball;
        float radius=Capsule.Radius*Mathf.Max(development.X,development.Z);
        float height=Mathf.Max(2*radius,Capsule.Height*development.Y);
        return new(radius,height,height*.5f+.03f);
    }

    internal CollisionShape3D Collider() =>
        new() { Name="TamagochiCollider",Position=new(0,Center,0),Shape=Height>0 ? new CapsuleShape3D { Radius=Radius,Height=Height } : new SphereShape3D { Radius=Radius } };
}

internal static class TamagochiBody
{
    internal static void Apply(Node3D art,PetState state,Vector3 development)
    {
        if(art.GetParent() is not CharacterBody3D body || Collider(body) is not {} collider)return;
        var profile=TamagochiBodyShape.For(state,development);
        if(Mathf.IsEqualApprox(collider.Position.Y,profile.Center) &&
            (collider.Shape is CapsuleShape3D c && Mathf.IsEqualApprox(c.Radius,profile.Radius) && Mathf.IsEqualApprox(c.Height,profile.Height) ||
             collider.Shape is SphereShape3D s && profile.Height==0 && Mathf.IsEqualApprox(s.Radius,profile.Radius)))return;
        Shape3D next=profile.Height>0
            ? new CapsuleShape3D { Radius=profile.Radius,Height=profile.Height }
            : new SphereShape3D { Radius=profile.Radius };
        float rootY=FeetY(body)+Half(next)-profile.Center;
        if(body.IsInsideTree() && !Fits(body,next,profile.Center,rootY))return;
        collider.Shape=next;
        collider.Position=new(0,profile.Center,0);
        if(!Mathf.IsEqualApprox(body.Position.Y,rootY))
            body.Position=new(body.Position.X,rootY,body.Position.Z);
    }

    private static bool Fits(CharacterBody3D body,Shape3D shape,float center,float rootY)
    {
        var transform=body.GlobalTransform;
        transform.Origin+=Vector3.Up*(rootY-body.Position.Y)+transform.Basis*new Vector3(0,center,0);
        using var probe=new PhysicsShapeQueryParameters3D
        {
            Shape=shape,Transform=transform,CollisionMask=body.CollisionMask,
            Exclude=new Godot.Collections.Array<Rid>{body.GetRid()}
        };
        return body.GetWorld3D().DirectSpaceState.IntersectShape(probe,1).Count==0;
    }

    internal static CollisionShape3D? Collider(Node3D body) =>
        body.GetNodeOrNull<CollisionShape3D>(NodeNames.TamagochiCollider) ?? body.GetChildren().OfType<CollisionShape3D>().FirstOrDefault();

    // Half the vertical extent of the collision shape (0 for shapes a Tamagochi body never uses).
    internal static float Half(Shape3D? shape) =>
        shape is CapsuleShape3D capsule ? capsule.Height*.5f : shape is SphereShape3D sphere ? sphere.Radius : 0;

    // How far the lowest point of the shape (the feet) lies below the body origin:
    // capsule -.03 and ball -.01, i.e. the feet are above the origin.
    internal static float SoleBelowRoot(CollisionShape3D collider) => Half(collider.Shape)-collider.Position.Y;

    // Feet level: the body origin minus the offset of the shape's lowest point. A rule that must not
    // depend on the body shape compares this, not Position.Y.
    internal static float FeetY(Node3D body) =>
        Collider(body) is {} collider ? body.Position.Y-SoleBelowRoot(collider) : body.Position.Y;

    // GardenArt's point query includes the authored shelf and excludes the mountain interior.
    internal static bool InPond(Node3D body,Vector3 root)
    {
        root.Y+=FeetY(body)-body.Position.Y-.03f;
        return GardenArt.IsPondWater(root);
    }

    // Retain the original landing height in physical sole coordinates.
    internal static float RootAtFeetY(Node3D body,float height)=>height+body.Position.Y-FeetY(body);
    internal static float PondEntryRootY(Node3D body)=>RootAtFeetY(body,.055f);

    internal static float CarryOffset(Node3D body,bool hatched)
    {
        if(!hatched)return .19f;
        if(Collider(body)?.Shape is CapsuleShape3D capsule)
            return .14f*capsule.Height/TamagochiBodyShape.Capsule.Height;
        return .14f;
    }
}
