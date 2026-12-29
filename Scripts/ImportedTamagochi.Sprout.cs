using System;
using Godot;

namespace Mori;

public partial class ImportedTamagochi
{
    // One smooth bump: where it stands on the head, which way it grows at full strength, and how wide it is.
    private readonly record struct Bump(Vector3 At,Vector3 Grows,float Wide);
    private static readonly string[] SproutShapes={"Swim","Fly","Run","Power","Light","Dark"};
    // Both sides alike; the same places as the crests of the grown Pets (Tools/tamagochi_forms.py).
    private static readonly Bump[][] SproutBumps=
    {
        new Bump[]{new(new(0,.33f,-.13f),new(0,-.012f,-.060f),.085f),new(new(.13f,.25f,-.03f),new(.032f,.004f,-.016f),.048f)},
        new Bump[]{new(new(.10f,.36f,-.03f),new(.046f,.034f,-.018f),.050f)},
        new Bump[]{new(new(0,.385f,-.05f),new(0,.034f,-.042f),.050f),new(new(.10f,.32f,-.09f),new(.016f,.018f,-.044f),.046f)},
        new Bump[]{new(new(.085f,.385f,-.01f),new(.018f,.046f,.002f),.044f)},
        new Bump[]{new(new(0,.41f,-.03f),new(0,.040f,-.004f),.075f)},
        new Bump[]{new(new(.06f,.29f,-.14f),new(.012f,.016f,-.042f),.044f)}
    };
    private static ArrayMesh? sproutHead;
    private static Mesh? sproutOf;
    private TamagochiSprout sprout;
    private int sproutTint;
    internal TamagochiSprout Sprout=>sprout;
    internal const int TintSteps=8;

    // The child's own head with six shapes in it; the face keeps its place.
    private static ArrayMesh SproutHead(Mesh plain)
    {
        if(GodotObject.IsInstanceValid(sproutHead) && sproutOf==plain)return sproutHead!;
        var mesh=new ArrayMesh{BlendShapeMode=Mesh.BlendShapeMode.Normalized};foreach(string name in SproutShapes)mesh.AddBlendShape(name);
        for(int s=0;s<plain.GetSurfaceCount();s++)
        {
            var arrays=plain.SurfaceGetArrays(s);var points=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();var normals=arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var shapes=new Godot.Collections.Array<Godot.Collections.Array>();
            foreach(var bumps in SproutBumps)
            {
                var at=new Vector3[points.Length];var face=new Vector3[points.Length];
                for(int i=0;i<points.Length;i++)(at[i],face[i])=Bulge(points[i],normals[i],bumps);
                var shape=new Godot.Collections.Array();shape.Resize((int)Mesh.ArrayType.Max);
                shape[(int)Mesh.ArrayType.Vertex]=at;shape[(int)Mesh.ArrayType.Normal]=face;
                if(arrays[(int)Mesh.ArrayType.Tangent].VariantType!=Variant.Type.Nil)shape[(int)Mesh.ArrayType.Tangent]=arrays[(int)Mesh.ArrayType.Tangent];
                shapes.Add(shape);
            }
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays,shapes);mesh.SurfaceSetMaterial(s,plain.SurfaceGetMaterial(s));
        }
        sproutOf=plain;return sproutHead=mesh;
    }
    private static (Vector3 At,Vector3 Normal) Bulge(Vector3 p,Vector3 normal,Bump[] bumps)
    {
        var moved=Vector3.Zero;var turned=normal;
        // Nothing moves where the face is painted.
        float free=1-Mathf.SmoothStep(.02f,.085f,p.Z);if(free<=0)return (p,normal);
        foreach(var bump in bumps)
            for(int side=bump.At.X==0 ? 1 : -1;side<=1;side+=2)
            {
                var at=bump.At*new Vector3(side,1,1);var grows=bump.Grows*new Vector3(side,1,1);var off=p-at;
                float much=free*Mathf.Exp(-off.LengthSquared()/(bump.Wide*bump.Wide));moved+=grows*much;
                turned+=off*(2/(bump.Wide*bump.Wide)*much*grows.Dot(normal));
            }
        return (p+moved,turned.Normalized());
    }

    private void TakeSprout(TamagochiSprout next)
    {
        if(FirstModel || sprout==next)return;
        sprout=next;
        if(FindChild("HeadPivot",true,false) is not Node3D pivot || pivot.GetNodeOrNull<MeshInstance3D>("Head_1") is not {} head)return;
        if(head.Mesh is ArrayMesh own && own.GetBlendShapeCount()==SproutShapes.Length || next!=default)
        {
            if(head.Mesh.GetSurfaceCount()==0)return;
            if(head.Mesh is not ArrayMesh known || known.GetBlendShapeCount()!=SproutShapes.Length)head.Mesh=SproutHead(head.Mesh);
            var values=new[]{next.Swim,next.Fly,next.Run,next.Power,Math.Max(0,next.Mood),Math.Max(0,-next.Mood)};
            for(int i=0;i<values.Length;i++)head.SetBlendShapeValue(i,values[i]);
        }
        int tint=Mathf.RoundToInt(next.Mood*TintSteps);if(tint!=sproutTint){sproutTint=tint;DrawLook();}
    }
}
