using System.Linq;
using Godot;

namespace Mori;

// What stops who walks and nothing else: bushes, hedges, furniture and those who sit at it. The hero and the Pets feel it,
// the camera, the eyes of the Pets and thrown things go on as before. It is never a step to climb on.
internal static class Barrier
{
    internal const uint Layer=1u<<18,Walkers=1|Layer;
    // Higher than anybody jumps; what is drawn inside may be low.
    internal const float High=2.2f;
    private const string Name="Barrier";

    // Where a Pet goes in and out but the hero does not.
    internal const uint HeroLayer=1u<<17;
    internal static void Add(Node3D root,Shape3D shape,Transform3D at,bool heroOnly=false)
    {
        string name=heroOnly ? Name+"Hero" : Name;if(root.GetNodeOrNull<StaticBody3D>(name) is not {} body)
        {body=new StaticBody3D { Name=name,CollisionLayer=heroOnly ? HeroLayer : Layer,CollisionMask=0 };body.SetMeta("no_step",true);root.AddChild(body);}
        body.AddChild(new CollisionShape3D { Shape=shape,Transform=at });
    }
    internal static void Round(Node3D root,Vector3 foot,float radius,float high=High)=>Add(root,new CylinderShape3D { Radius=radius,Height=high+.4f },new(Basis.Identity,foot+Vector3.Up*(high/2-.2f)));
    internal static void Box(Node3D root,Vector3 foot,Vector2 size,float yaw=0,float high=High)=>Add(root,new BoxShape3D { Size=new(size.X,high+.4f,size.Y) },new(new Basis(Vector3.Up,yaw),foot+Vector3.Up*(high/2-.2f)));
    // A leafy shrub (NatureModels.Understory(2)): the outer leaves give way, the twigs do not.
    internal static void Bush(Node3D root,Transform3D pose)=>Round(root,pose.Origin,.68f*pose.Basis.Scale.X,1.7f);
}
