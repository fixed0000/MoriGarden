using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// What the rain does not come through: crowns of trees, roofs and the cloths over the fires. Every cover is a round one at the
// height where the drops stop; a long roof is a row of them. The falling drops and their rings on the ground ask here.
internal static class RainCover
{
    internal const int Shown=24;
    internal readonly record struct Cover(Vector3 At,float Radius);
    private static readonly List<Cover> covers=new();
    internal static IReadOnlyList<Cover> All=>covers;
    internal static void Clear()=>covers.Clear();
    internal static void Add(Vector3 at,float radius)=>covers.Add(new(at,radius));
    internal static bool Over(Vector3 p)=>covers.Any(c=>p.Y<c.At.Y && new Vector2(p.X-c.At.X,p.Z-c.At.Z).LengthSquared()<c.Radius*c.Radius);

    // Everything in this place that keeps the rain off.
    internal static void Gather(Node3D world)
    {
        covers.Clear();
        if(world.FindChild("MeadowRainfall",false,false)!=null && !MeadowWeather.OverGarden)foreach(var (at,radius) in WindfallMeadow.Crowns)Add(at,radius);
        if(VillagePlan.Here && world.HasNode("TamagochiVillage"))foreach(var (at,radius) in VillagePlan.Covers())Add(at,radius);
        foreach(var node in world.GetChildren().OfType<Node3D>().ToArray())
            if(node is FruitTree {IsFeeder:false,IsBranchSlot:false} || node.HasMeta("rain_roof") || node.HasMeta("coastal_palm") || node.Name.ToString().StartsWith("GreenhouseEntrance",System.StringComparison.Ordinal))Measure(node);
            else if(node.FindChild("CampCloth",true,false) is Node3D cloth)Add(cloth.GlobalPosition,CampRoof.Dry);
    }
    // The upper part of the thing as it stands there.
    private static void Measure(Node3D node)
    {
        Aabb? all=null;
        foreach(var mesh in node.FindChildren("*",nameof(VisualInstance3D),true,false).OfType<GeometryInstance3D>())
        {
            var box=mesh.GlobalTransform*mesh.GetAabb();if(box.GetCenter().Y<node.GlobalPosition.Y+1.9f || box.Size.Y>9)continue;
            all=all is {} known ? known.Merge(box) : box;
        }
        if(all is not {} top || top.Size.X<.6f || top.Size.Z<.6f)return;
        bool along=top.Size.X>=top.Size.Z;float wide=along ? top.Size.Z : top.Size.X,length=along ? top.Size.X : top.Size.Z,radius=wide*.47f,height=top.Position.Y+top.Size.Y*.4f;var middle=top.GetCenter();
        int parts=Mathf.Max(1,Mathf.CeilToInt((length-wide)/(wide*.45f))+1);
        for(int i=0;i<parts;i++)
        {
            float t=parts==1 ? 0 : Mathf.Lerp(-(length-wide)*.5f,(length-wide)*.5f,i/(parts-1f));
            Add(new(middle.X+(along ? t : 0),height,middle.Z+(along ? 0 : t)),radius);
        }
    }
    // The covers around the camera, for the shader of the drops.
    internal static Vector4[] Near(Vector3 eye)
    {
        var near=new Vector4[Shown];int i=0;
        foreach(var c in covers.OrderBy(c=>new Vector2(c.At.X-eye.X,c.At.Z-eye.Z).Length()-c.Radius).Take(Shown))near[i++]=new(c.At.X,c.At.Y,c.At.Z,c.Radius);
        for(;i<Shown;i++)near[i]=new(0,-1000,0,0);
        return near;
    }
}
