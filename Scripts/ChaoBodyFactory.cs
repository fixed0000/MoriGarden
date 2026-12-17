using Godot;

namespace Mori;

internal static class ChaoBodyFactory
{
    internal static T Attach<T>(T body) where T : CharacterBody3D
    {
        body.CollisionLayer=0;
        body.AddToGroup("GardenChao");
        body.AddChild(new CollisionShape3D { Position=new(0,.18f,0),Shape=new SphereShape3D { Radius=.17f } });
        return body;
    }
}
