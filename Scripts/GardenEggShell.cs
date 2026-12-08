using System;
using System.Linq;
using Godot;

namespace Mori;

// Pair identity survives hatching, travel, carrying and dressing. Each half has one body.
internal partial class GardenEggShell : Node3D
{
    private static ArrayMesh? lower,upper,helmet,trousers,lining;
    internal GardenEggShellState Data=null!;
    internal static GardenEggShell Restore(Node3D parent,GardenEggShellState data,bool animate=false)
    {
        var node=new GardenEggShell{Name="Eggshell_"+data.Id,Data=data};parent.AddChild(node);
        foreach(bool top in new[]{false,true})
        {
            var half=new EggShellBody{ Name=top ? "Top" : "Bottom",Pair=node,Top=top };
            node.AddChild(half);half.Restore(animate);
        }
        return node;
    }
    internal static ArrayMesh Mesh(bool top,bool worn=false)
    {
        if(worn)return top ? helmet ??= Build(true,true) : trousers ??= Build(false,true);
        return top ? upper ??= Build(true) : lower ??= Build(false);
    }
    internal static ArrayMesh Lining=>lining ??= Build(true,true,false);
    internal static Vector3 ToVector(WorldPoint p)=>new(p.X,p.Y,p.Z);
    internal static WorldPoint ToPoint(Vector3 p)=>new(p.X,p.Y,p.Z);
    private static ArrayMesh Build(bool top,bool worn=false,bool apertures=true)
    {
        var mesh=new SurfaceTool();mesh.Begin(Godot.Mesh.PrimitiveType.Triangles);
        int slices=worn ? 160 : 32,rings=worn ? 80 : 10;
        // Jagged rim is identical on the two halves; an inner wall and rim give real thickness.
        float Rim(float a)=>.045f*Mathf.Cos(a*12);
        (Vector3,Vector2) Vertex(int slice,int ring,bool inside)
        {
            float a=slice*Mathf.Tau/slices;
            float rim=Mathf.Pi/2+Rim(a);
            float theta=top ? Mathf.Lerp(.001f,worn ? 2.32f+Rim(a) : rim,ring/(float)rings) : Mathf.Lerp(rim,Mathf.Pi-.001f,ring/(float)rings);
            float radius=inside ? .474f : .5f;
            return (new Vector3(Mathf.Sin(theta)*Mathf.Sin(a),Mathf.Cos(theta),Mathf.Sin(theta)*Mathf.Cos(a))*radius,new(slice/(float)slices,theta/Mathf.Pi));
        }
        void V((Vector3 p,Vector2 uv) v){mesh.SetUV(v.uv);mesh.AddVertex(v.p);}
        void Quad((Vector3,Vector2) a,(Vector3,Vector2) b,(Vector3,Vector2) c,(Vector3,Vector2) d,bool reverse)
        {if(reverse){V(a);V(c);V(b);V(a);V(d);V(c);}else{V(a);V(b);V(c);V(a);V(c);V(d);}}
        for(int s=0;s<slices;s++)
        {
            bool Hole(int slice,int ring)
            {
                if(!worn || !apertures)return false;
                var v=(Vertex(slice,ring,false).Item1+Vertex(slice+1,ring+1,false).Item1)*.5f;
                if(top)return v.Z>.25f && (Mathf.Pow((v.X-.17f)/.11f,2)+Mathf.Pow((v.Y+.07f)/.14f,2)<1 || Mathf.Pow((v.X+.17f)/.11f,2)+Mathf.Pow((v.Y+.07f)/.14f,2)<1);
                return v.Y<-.12f && (Mathf.Pow((v.X-.25f)/.235f,2)+Mathf.Pow((v.Z-.02f)/.51f,2)<1 || Mathf.Pow((v.X+.25f)/.235f,2)+Mathf.Pow((v.Z-.02f)/.51f,2)<1);
            }
            for(int r=0;r<rings;r++)
            {
                if(Hole(s,r))continue;
                foreach(bool inside in new[]{false,true})Quad(Vertex(s,r,inside),Vertex(s+1,r,inside),Vertex(s+1,r+1,inside),Vertex(s,r+1,inside),inside);
                // Close the thickness around apertures, not across the opening.
                if(Hole((s+slices-1)%slices,r))Quad(Vertex(s,r,false),Vertex(s,r+1,false),Vertex(s,r+1,true),Vertex(s,r,true),false);
                if(Hole((s+1)%slices,r))Quad(Vertex(s+1,r+1,false),Vertex(s+1,r,false),Vertex(s+1,r,true),Vertex(s+1,r+1,true),false);
                if(r>0 && Hole(s,r-1))Quad(Vertex(s+1,r,false),Vertex(s,r,false),Vertex(s,r,true),Vertex(s+1,r,true),false);
                if(r<rings-1 && Hole(s,r+1))Quad(Vertex(s,r+1,false),Vertex(s+1,r+1,false),Vertex(s+1,r+1,true),Vertex(s,r+1,true),false);
            }
            int edge=top ? rings : 0;
            Quad(Vertex(s,edge,false),Vertex(s+1,edge,false),Vertex(s+1,edge,true),Vertex(s,edge,true),!top);
        }
        mesh.GenerateNormals();return mesh.Commit();
    }
}
