using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The Chao's solid surfaces (body, head, feet) as world-space triangles for the pose shown now,
// with an inside test. The supplied model is built from overlapping, partly open shells
// (Body_1/Body_2, Head_1..3), so a ray-parity test is unreliable; the generalized winding
// number (sum of the solid angles the triangles subtend, per mesh) is robust to both. Used by
// checks to find props passing through the Chao and by the prop-hold search. It reads the real
// meshes, not distances between node centres.
internal sealed class ChaoBodyGeometry
{
    internal static readonly string[] SolidParts={"Body_1","Body_2","Head_1","Head_2","Head_3","FootLMesh","FootRMesh"};
    private readonly List<(string Name,(Vector3 A,Vector3 B,Vector3 C)[] Triangles,Aabb Box)> parts=new();
    internal const float Threshold=.55f;

    internal static ChaoBodyGeometry Capture(ImportedChao art)
    {
        var geometry=new ChaoBodyGeometry();
        foreach(string name in SolidParts)
        {
            if(art.FindChild(name,true,false) is not MeshInstance3D mesh || mesh.Mesh==null || !mesh.IsVisibleInTree())continue;
            var triangles=Triangles(mesh,mesh.GlobalTransform).ToArray();
            if(triangles.Length==0)continue;
            var box=new Aabb(triangles[0].Item1,Vector3.Zero);
            foreach(var (a,b,c) in triangles){box=box.Expand(a);box=box.Expand(b);box=box.Expand(c);}
            geometry.parts.Add((name,triangles,box.Grow(.002f)));
        }
        return geometry;
    }

    internal static IEnumerable<(Vector3,Vector3,Vector3)> Triangles(MeshInstance3D mesh,Transform3D transform)
    {
        for(int s=0;s<mesh.Mesh.GetSurfaceCount();s++)
        {
            var arrays=mesh.Mesh.SurfaceGetArrays(s);
            var v=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var indexVariant=arrays[(int)Mesh.ArrayType.Index];
            int[] index=indexVariant.VariantType==Variant.Type.Nil ? Array.Empty<int>() : indexVariant.AsInt32Array();
            if(index.Length==0)index=Enumerable.Range(0,v.Length).ToArray();
            for(int i=0;i+2<index.Length;i+=3)yield return (transform*v[index[i]],transform*v[index[i+1]],transform*v[index[i+2]]);
        }
    }

    // Sample points on a node's meshes (vertices, triangle centres and edge midpoints), world space.
    internal static List<Vector3> SurfacePoints(Node3D root,Func<MeshInstance3D,bool>? include=null)
    {
        var points=new List<Vector3>();
        var meshes=root.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().ToList();
        if(root is MeshInstance3D self)meshes.Add(self);
        foreach(var mesh in meshes)
        {
            if(mesh.Mesh==null || !mesh.IsVisibleInTree() || include!=null && !include(mesh))continue;
            foreach(var (a,b,c) in Triangles(mesh,mesh.GlobalTransform))
            {points.Add(a);points.Add((a+b+c)/3);points.Add((a+b)*.5f);points.Add((b+c)*.5f);points.Add((c+a)*.5f);}
        }
        return points;
    }

    // Winding number of one part around p (≈1 inside a closed part, ≈0 outside).
    internal float Winding(int part,Vector3 p)
    {
        double sum=0;
        foreach(var (a0,b0,c0) in parts[part].Triangles)
        {
            var a=a0-p;var b=b0-p;var c=c0-p;
            double la=a.Length(),lb=b.Length(),lc=c.Length();
            double num=a.Dot(b.Cross(c));
            double den=la*lb*lc+a.Dot(b)*lc+a.Dot(c)*lb+b.Dot(c)*la;
            sum+=2*Math.Atan2(num,den);
        }
        return (float)Math.Abs(sum/(4*Math.PI));
    }
    internal string Describe(Vector3 p)=>string.Join(" ",parts.Select((x,i)=>$"{x.Name}={Winding(i,p):0.00}"));
    // Inside the Chao: inside any solid part (an open shell such as Body_1 or Body_2 reads ≈0.5
    // inside its half, so the halves are added together).
    internal bool Inside(Vector3 p)
    {
        float body=0,head=0;
        for(int i=0;i<parts.Count;i++)
        {
            if(!parts[i].Box.HasPoint(p))continue;
            float w=Winding(i,p);
            if(w>Threshold)return true;
            if(parts[i].Name.StartsWith("Body"))body+=w;else if(parts[i].Name.StartsWith("Head"))head+=w;
        }
        return body>Threshold || head>Threshold;
    }
    internal int CountInside(IEnumerable<Vector3> points)=>points.Count(Inside);

    // Distance from a point to the trunk (body and head surfaces); 0 inside it.
    internal float TorsoDistance(Vector3 p)
    {
        float best=float.MaxValue,body=0,head=0;
        for(int i=0;i<parts.Count;i++)
        {
            if(parts[i].Name.StartsWith("Foot"))continue;
            float w=Winding(i,p);
            if(parts[i].Name.StartsWith("Body"))body+=w;else head+=w;
            foreach(var (a,b,c) in parts[i].Triangles)best=Mathf.Min(best,p.DistanceTo(Closest(p,a,b,c)));
        }
        return body>Threshold || head>Threshold ? 0 : best;
    }
    // Closest point on triangle abc to p (Ericson, Real-Time Collision Detection 5.1.5).
    private static Vector3 Closest(Vector3 p,Vector3 a,Vector3 b,Vector3 c)
    {
        var ab=b-a;var ac=c-a;var ap=p-a;float d1=ab.Dot(ap),d2=ac.Dot(ap);if(d1<=0 && d2<=0)return a;
        var bp=p-b;float d3=ab.Dot(bp),d4=ac.Dot(bp);if(d3>=0 && d4<=d3)return b;
        float vc=d1*d4-d3*d2;if(vc<=0 && d1>=0 && d3<=0)return a+ab*(d1/(d1-d3));
        var cp=p-c;float d5=ab.Dot(cp),d6=ac.Dot(cp);if(d6>=0 && d5<=d6)return c;
        float vb=d5*d2-d1*d6;if(vb<=0 && d2>=0 && d6<=0)return a+ac*(d2/(d2-d6));
        float va=d3*d6-d5*d4;if(va<=0 && d4-d3>=0 && d5-d6>=0)return b+(c-b)*((d4-d3)/((d4-d3)+(d5-d6)));
        float denom=1/(va+vb+vc);return a+ab*(vb*denom)+ac*(vc*denom);
    }
}
