using System.Collections.Generic;
using Godot;

namespace Mori;

// Shared rock shapes for the Mori Garden. A boulder is a dense unit sphere (radius .5) trimmed by a few
// planes and gently dented, so it reads as a chiselled stone mass instead of a ball. It only ever moves
// inward, so a boulder drawn where a sphere collider stands never pokes out past that collider.
internal static class GardenRockMesh
{
    private static readonly Dictionary<int,ArrayMesh> boulders=new();
    private static ArrayMesh? reedBlade;
    internal const int Variants=6;

    internal static ArrayMesh Boulder(int variant)
    {
        variant=((variant%Variants)+Variants)%Variants;
        if (boulders.TryGetValue(variant,out var known)) return known;
        var rng=new RandomNumberGenerator { Seed=(ulong)(9100+variant*37) };
        var cuts=new List<(Vector3 Normal,float Distance)>();
        for (int i=0;i<8;i++)
        {
            var normal=new Vector3(rng.RandfRange(-1,1),rng.RandfRange(-.75f,1),rng.RandfRange(-1,1)).Normalized();
            cuts.Add((normal,rng.RandfRange(.452f,.485f)));
        }
        var dentSeed=new Vector3(rng.Randf()*17,rng.Randf()*17,rng.Randf()*17);
        var sphere=new SphereMesh { Radius=.5f,Height=1,RadialSegments=28,Rings=16 };
        var arrays=sphere.GetMeshArrays();
        var vertices=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var indices=arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        var moved=new Vector3[vertices.Length];
        for (int i=0;i<vertices.Length;i++)
        {
            var p=vertices[i];
            foreach (var (normal,distance) in cuts)
            {
                float excess=p.Dot(normal)-distance;
                if (excess>0) p-=normal*excess;
            }
            float dent=.5f+.5f*Mathf.Sin(p.X*9.1f+dentSeed.X)*Mathf.Sin(p.Y*7.3f+dentSeed.Y)*Mathf.Sin(p.Z*8.2f+dentSeed.Z);
            moved[i]=p*(1-.035f*dent);
        }
        var tool=new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        for (int i=0;i<indices.Length;i++) tool.AddVertex(moved[indices[i]]);
        tool.Index();
        tool.GenerateNormals();
        var mesh=tool.Commit();
        boulders[variant]=mesh;
        return mesh;
    }

    // A thin four-sided blade one metre tall with its base at -0.5 (scaled per reed).
    internal static ArrayMesh ReedBlade => reedBlade ??= Build(new CylinderMesh
        { TopRadius=.005f,BottomRadius=.035f,Height=1,RadialSegments=4,Rings=1,CapTop=false,CapBottom=false }.GetMeshArrays());

    private static ArrayMesh Build(Godot.Collections.Array arrays)
    {
        var mesh=new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        return mesh;
    }
}
