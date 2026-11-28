using System;
using Godot;

namespace Mori;

// Decorative closed, thick meshes, with the same UVs/material as the original egg.
// No physics bodies: shells cannot block, attach to, or push a Chao.
internal partial class GardenEggShell : Node3D
{
    private static ArrayMesh? lower,upper;
    internal static GardenEggShell Restore(Node3D parent,GardenEggShellState data,bool animate=false)
    {
        var node=new GardenEggShell{Name="Eggshell_"+data.Id};parent.AddChild(node);
        var scale=data.Large ? new Vector3(.42f,.55f,.42f) : new Vector3(.31f,.43f,.31f);
        lower ??= Build(false);upper ??= Build(true);
        var bottom=new MeshInstance3D{Name="Bottom",Mesh=lower,Scale=scale,Position=ToVector(data.Bottom)+Vector3.Up*(scale.Y*.5f)};
        var top=new MeshInstance3D{Name="Top",Mesh=upper,Scale=scale,Position=ToVector(data.Top)+Vector3.Up*(scale.Z*.5f),Rotation=new(Mathf.Pi/2,data.Yaw,0)};
        bottom.MaterialOverride=GardenEgg.ShellMaterial(GardenEgg.Pigment(data.Color));top.MaterialOverride=bottom.MaterialOverride;
        node.AddChild(bottom);node.AddChild(top);
        if(animate)
        {
            var landed=top.Position;var start=bottom.Position;
            top.Position=start;top.Rotation=Vector3.Zero;
            var tween=node.CreateTween().SetParallel();
            tween.TweenMethod(Callable.From<float>(t=>top.Position=start.Lerp(landed,t)+Vector3.Up*(.38f*Mathf.Sin(Mathf.Pi*t))),0f,1f,.8);
            tween.TweenProperty(top,"rotation",new Vector3(Mathf.Pi/2,data.Yaw,0),.8);
        }
        return node;
    }
    internal static Vector3 ToVector(WorldPoint p)=>new(p.X,p.Y,p.Z);
    internal static WorldPoint ToPoint(Vector3 p)=>new(p.X,p.Y,p.Z);
    private static ArrayMesh Build(bool top)
    {
        var mesh=new SurfaceTool();mesh.Begin(Mesh.PrimitiveType.Triangles);
        const int slices=32,rings=10;
        // Jagged rim is identical on the two halves; an inner wall and rim give real thickness.
        float Rim(float a)=>.045f*Mathf.Cos(a*12);
        (Vector3,Vector2) Vertex(int slice,int ring,bool inside)
        {
            float a=slice*Mathf.Tau/slices;
            float rim=Mathf.Pi/2+Rim(a);
            float theta=top ? Mathf.Lerp(.001f,rim,ring/(float)rings) : Mathf.Lerp(rim,Mathf.Pi-.001f,ring/(float)rings);
            float radius=inside ? .474f : .5f;
            return (new Vector3(Mathf.Sin(theta)*Mathf.Sin(a),Mathf.Cos(theta),Mathf.Sin(theta)*Mathf.Cos(a))*radius,new(slice/(float)slices,theta/Mathf.Pi));
        }
        void V((Vector3 p,Vector2 uv) v){mesh.SetUV(v.uv);mesh.AddVertex(v.p);}
        void Quad((Vector3,Vector2) a,(Vector3,Vector2) b,(Vector3,Vector2) c,(Vector3,Vector2) d,bool reverse)
        {if(reverse){V(a);V(c);V(b);V(a);V(d);V(c);}else{V(a);V(b);V(c);V(a);V(c);V(d);}}
        for(int s=0;s<slices;s++)
        {
            for(int r=0;r<rings;r++)foreach(bool inside in new[]{false,true})
                Quad(Vertex(s,r,inside),Vertex(s+1,r,inside),Vertex(s+1,r+1,inside),Vertex(s,r+1,inside),inside);
            int edge=top ? rings : 0;
            Quad(Vertex(s,edge,false),Vertex(s+1,edge,false),Vertex(s+1,edge,true),Vertex(s,edge,true),!top);
        }
        mesh.GenerateNormals();return mesh.Commit();
    }
}
