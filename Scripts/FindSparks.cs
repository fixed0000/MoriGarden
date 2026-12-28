using System.Collections.Generic;
using Godot;

namespace Mori;

// A handful of petals, drops, grass or dust when a Pet touches what it has found. One-shot particles that remove themselves.
internal static class FindSparks
{
    private static readonly Dictionary<DiscoveryKind,Color> Tints=new()
    {
        [DiscoveryKind.Plant]=new("d8b9dc"),[DiscoveryKind.Water]=new("cfeaf6"),[DiscoveryKind.Sound]=new("a9c078"),[DiscoveryKind.Hidden]=new("9dbb74"),
        [DiscoveryKind.Stone]=new("b9b7a8"),[DiscoveryKind.Shelter]=new("a88f6a")
    };
    internal static void Burst(DiscoveryInterest item,DiscoveryKind kind,float strength)
    {
        if(!Tints.TryGetValue(kind,out var tint) && item.Spark==null || !item.IsInsideTree() || DisplayServer.GetName()=="headless")return;
        tint=item.Spark ?? tint;
        bool water=kind==DiscoveryKind.Water,light=kind is DiscoveryKind.Plant or DiscoveryKind.Hidden or DiscoveryKind.Sound;
        var drops=new CpuParticles3D
        {
            Name="FindSparks",OneShot=true,Emitting=true,Explosiveness=.85f,Amount=Mathf.Clamp((int)(5+7*strength),4,18),Lifetime=light ? 1.5f : .7f,
            EmissionShape=CpuParticles3D.EmissionShapeEnum.Sphere,EmissionSphereRadius=.12f,Direction=Vector3.Up,Spread=60,InitialVelocityMin=.35f,InitialVelocityMax=.5f+.7f*strength,
            Gravity=Vector3.Down*(light ? .75f : 3.6f),ScaleAmountMin=.6f,ScaleAmountMax=1.2f,AngularVelocityMin=-200,AngularVelocityMax=200,
            Mesh=water ? new SphereMesh{Radius=.012f,Height=.024f,RadialSegments=6,Rings=3} : new QuadMesh{Size=light ? new(.034f,.022f) : new Vector2(.018f,.018f)},
            MaterialOverride=new StandardMaterial3D{AlbedoColor=tint,CullMode=BaseMaterial3D.CullModeEnum.Disabled,Roughness=.9f,
                BillboardMode=light || water ? BaseMaterial3D.BillboardModeEnum.Disabled : BaseMaterial3D.BillboardModeEnum.Enabled},
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
        };
        item.AddChild(drops);drops.Position=Vector3.Up*Mathf.Max(.08f,item.Definition.LookHeight*.8f);
        drops.Finished+=drops.QueueFree;
    }
}
