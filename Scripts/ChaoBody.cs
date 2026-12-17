using System.Linq;
using Godot;

namespace Mori;

// U.9.1b: one description of a Chao body. The shape is data: every Chao is built by the same
// factory from a ChaoBodyShape. Until the body shape is decided for all Chao (see
// docs/chao-expedition-core-u9-1b.md, §4), the main Chao keeps the capsule and the others the ball.
internal readonly record struct ChaoBodyShape(float Radius,float Height,float Center)
{
    internal static readonly ChaoBodyShape Ball=new(.17f,0,.18f);
    internal static readonly ChaoBodyShape Capsule=new(.14f,.41f,.235f);

    internal CollisionShape3D Collider() =>
        new() { Position=new(0,Center,0),Shape=Height>0 ? new CapsuleShape3D { Radius=Radius,Height=Height } : new SphereShape3D { Radius=Radius } };
}

internal static class ChaoBody
{
    internal static CollisionShape3D? Collider(Node3D body) => body.GetChildren().OfType<CollisionShape3D>().FirstOrDefault();

    // Half the vertical extent of the collision shape (0 for shapes a Chao body never uses).
    internal static float Half(Shape3D? shape) =>
        shape is CapsuleShape3D capsule ? capsule.Height*.5f : shape is SphereShape3D sphere ? sphere.Radius : 0;

    // How far the lowest point of the shape (the feet) lies below the body origin:
    // capsule -.03 and ball -.01, i.e. the feet are above the origin.
    internal static float SoleBelowRoot(CollisionShape3D collider) => Half(collider.Shape)-collider.Position.Y;

    // Feet level: the body origin minus the offset of the shape's lowest point. A rule that must not
    // depend on the body shape compares this, not Position.Y.
    internal static float FeetY(Node3D body) =>
        Collider(body) is {} collider ? body.Position.Y-SoleBelowRoot(collider) : body.Position.Y;
}
