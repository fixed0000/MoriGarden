using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Decorative ferns and low broad-leaved tropical plants of the main Mori Garden (Visual Refinement 1.1).
// Purely visual: no colliders, no scripts per frame. Each kind is one shared low-poly mesh drawn by one
// MultiMesh; all plants share one material (vertex colours, a barely visible wind sway in the shader).
//
// Variants:
//   FernSmall   - a compact fern: nine arching, notched fronds (path edges, rock feet, around trees).
//   FernBroad   - a larger tropical plant: wide, folded, arching leaves with a light midrib.
//   FernCluster - a group of both kinds at different sizes and turns.
internal static class GardenFern
{
    internal enum Kind { Small, Broad }
    internal readonly record struct Plant(Kind Kind,Vector3 Position,float Yaw,float Scale,string Group);
    private sealed record Group(string Name,string Style,Vector3 At,Kind[] Members,float Spread,float Scale=1);

    // Hand-placed group anchors (the first plant stands exactly there); the other plants of a group are
    // scattered around it with a fixed seed and must pass the same checks.
    private static readonly Group[] Groups =
    {
        new("waterfall-east","FernCluster",new(2.4f,0,-18.2f),new[]{Kind.Broad,Kind.Small,Kind.Small,Kind.Broad},2.4f),
        new("waterfall-east-wall","FernBroad",new(5.2f,0,-21.6f),new[]{Kind.Broad,Kind.Small},1.8f),
        new("pond-island","FernSmall",new(-12.48f,.32f,-11.05f),new[]{Kind.Small,Kind.Small},.55f,.62f),
        new("pond-east-shore","FernBroad",new(3.6f,0,-10.6f),new[]{Kind.Broad,Kind.Small,Kind.Small},1.9f),
        new("mountain-foot","FernCluster",new(10,0,-21.3f),new[]{Kind.Broad,Kind.Small,Kind.Broad,Kind.Small},2.6f),
        new("mountain-foot-east","FernBroad",new(22,0,-21.5f),new[]{Kind.Broad,Kind.Small,Kind.Small},2.2f),
        new("mountain-foot-west","FernSmall",new(-28.5f,0,-17.5f),new[]{Kind.Small,Kind.Broad,Kind.Small},2.0f),
        new("tree-north","FernSmall",new(4.6f,0,-16.4f),new[]{Kind.Small,Kind.Small},1.3f),
        new("tree-east","FernCluster",new(21.2f,0,-9.4f),new[]{Kind.Broad,Kind.Small,Kind.Small},1.5f),
        new("tree-west","FernBroad",new(-25.4f,0,-5.8f),new[]{Kind.Broad,Kind.Small},1.4f),
        new("pond-south-west","FernSmall",new(-19.8f,0,.2f),new[]{Kind.Small,Kind.Broad},1.5f),
        new("tree-south-west","FernSmall",new(-19.2f,0,9.2f),new[]{Kind.Small,Kind.Small},1.4f),
        new("tree-orchard","FernSmall",new(10.4f,0,8.8f),new[]{Kind.Small,Kind.Broad},1.3f),
        new("path-edge-south","FernSmall",new(-2.3f,0,8.3f),new[]{Kind.Small,Kind.Small},1.1f),
        new("path-edge-terrace","FernBroad",new(9.2f,0,15.4f),new[]{Kind.Broad,Kind.Small},1.4f),
        new("south-pillars","FernCluster",new(-4.6f,0,28.6f),new[]{Kind.Broad,Kind.Small,Kind.Small},1.8f),
        new("south-pillars-east","FernSmall",new(16.6f,0,25.6f),new[]{Kind.Small,Kind.Small},1.3f),
    };


    private static readonly Vector2 IslandCenter=new(-13.2f,-10.8f);
    // Places a plant must leave free: (centre, radius). Swim exit shore, Plaza gate and its steps, the Tamagochi
    // Machine, the island path, feeder, bed, signs and the training animals' homes.
    private static readonly (Vector2 At,float Radius)[] Keep =
    {
        (new(-1.2f,-1.2f),3.5f), (new(-18.45f,-16.85f),4.5f), (new(-23.25f,-16f),3.5f), (new(-23.25f,-14.58f),2.2f),
        (new(-22.52f,-9.75f),2.6f), (new(-14.05f,-10.22f),.95f), (new(-5,4),2.4f), (new(5,4),2.9f), (new(2,-5.15f),1.3f),
        (new(4,16),1.3f), (new(37,5),1.3f), (new(-11,-2.2f),1.6f), (new(5,-6),1.6f), (new(11,3),1.6f), (new(9,12),1.6f),
        (new(3,9),1.6f), (new(-4,-7),1.6f),
    };

    internal static IReadOnlyList<Plant> Placed => placed;
    internal static int Rejected { get; private set; }
    private static readonly List<Plant> placed=new();

    internal static void Build(Node3D root,IReadOnlyList<Vector2> trees)
    {
        placed.Clear();
        placed.AddRange(Layout(trees,out int rejected));
        Rejected=rejected;
        // Measuring only: the visual review can leave the plants out to price them (never in normal play).
        if (OS.GetEnvironment("MORI_REVIEW_NO_FERNS")=="1" && OS.GetCmdlineUserArgs().Contains("--garden-visual-review")) return;
        foreach (var kind in new[]{Kind.Small,Kind.Broad})
        {
            var plants=placed.Where(p=>p.Kind==kind).ToArray();
            if (plants.Length==0) continue;
            var rng=new RandomNumberGenerator { Seed=kind==Kind.Small ? 6211UL : 6212UL };
            var multi=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,
                Mesh=kind==Kind.Small ? SmallMesh : BroadMesh,InstanceCount=plants.Length };
            for (int i=0;i<plants.Length;i++)
            {
                var p=plants[i];
                multi.SetInstanceTransform(i,new Transform3D(new Basis(Vector3.Up,p.Yaw).Scaled(Vector3.One*p.Scale),p.Position));
                float tone=rng.RandfRange(.95f,1.05f);
                // Alpha carries the wind phase; the shader never writes ALPHA, so the plant stays opaque.
                multi.SetInstanceColor(i,new Color(tone*rng.RandfRange(.98f,1.02f),tone,tone*rng.RandfRange(.96f,1.02f),rng.Randf()));
            }
            root.AddChild(new MultiMeshInstance3D { Name=kind==Kind.Small ? "FernSmall" : "FernBroad",Multimesh=multi,
                MaterialOverride=GardenSurfaceMaterials.Fern });
        }
    }

    internal static List<Plant> Layout(IReadOnlyList<Vector2> trees,out int rejected)
    {
        var result=new List<Plant>();
        rejected=0;
        for (int g=0;g<Groups.Length;g++)
        {
            var group=Groups[g];
            var rng=new RandomNumberGenerator { Seed=(ulong)(4271+g*97) };
            bool cluster=group.Style=="FernCluster";
            for (int m=0;m<group.Members.Length;m++)
            {
                var kind=group.Members[m];
                bool done=false;
                for (int attempt=0;attempt<10 && !done;attempt++)
                {
                    var at=group.At;
                    if (m>0 || attempt>0)
                    {
                        float angle=rng.Randf()*Mathf.Tau, radius=group.Spread*Mathf.Sqrt(rng.RandfRange(.25f,1f));
                        at+=new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);
                    }
                    float spacing=kind==Kind.Broad ? 1.5f : 1.0f;
                    if (Blocked(at,kind,trees)!=null || result.Any(p=>Flat(p.Position,at)<spacing)) continue;
                    float scale=kind==Kind.Broad ? rng.RandfRange(.85f,1.15f) :
                        cluster && m>0 ? rng.RandfRange(.6f,.95f) : rng.RandfRange(.85f,1.15f);
                    result.Add(new Plant(kind,at,rng.Randf()*Mathf.Tau,scale*group.Scale,group.Name));
                    done=true;
                }
                if (!done) rejected++;
            }
        }
        return result;
    }

    // Why a spot cannot hold a plant (null when it can). Uses the garden's own definitions: pond water and
    // shore, trails (the ground shader's formulas), trees, the island path, Plaza gate, mountain room, props.
    internal static string? Blocked(Vector3 at,Kind kind,IReadOnlyList<Vector2> trees)
    {
        var p=new Vector2(at.X,at.Z);
        float reach=kind==Kind.Broad ? 1.6f : 1.1f;
        if (at.Y>.2f)
        {
            float fromCentre=p.DistanceTo(IslandCenter);
            return fromCentre<.55f || fromCentre>.85f ? "off the island top" :
                p.DistanceTo(new(-14.05f,-10.22f))<1.0f ? "island landing" : null;
        }
        if (at.X<GardenArt.GardenMinX+3 || at.X>GardenArt.GardenHalfWidth-3 || at.Z>38.5f || at.Z<GardenArt.RearBoundary+2.5f)
            return "outside the open garden";
        if (at.X>-29 && at.X<-3 && at.Z<-18.6f) return "inside the mountain rock";
        float courtyardX=at.X-GardenLandscape.CourtyardOffset.X;
        if (courtyardX>53.5f && courtyardX<83.5f && at.Z>-13 && at.Z<11.5f) return "courtyard paving";
        if (p.DistanceTo(new Vector2(GardenArt.Pond.X,GardenArt.Pond.Z))<GardenArt.PondRadius+1.3f) return "pond or wet shore";
        if (GardenArt.IsPondWater(at) || MountainInterior.Contains(at+Vector3.Up*.3f)) return "water or mountain room";
        foreach (var tree in trees) if (p.DistanceTo(tree)<2.0f) return "tree trunk and roots";
        foreach (var (keep,radius) in Keep) if (p.DistanceTo(keep)<radius+reach*.5f) return "kept free for play";
        foreach (var pillar in GardenLandscape.SouthPillars) if (p.DistanceTo(new(pillar.X,pillar.Z))<1.25f) return "pillar";
        for (int i=0;i<9;i++) if (p.DistanceTo(new(1+i*1.1f,18+i*.82f))<1.9f) return "terrace slab";
        foreach (var offset in new[]{Vector2.Zero,new(reach,0),new(-reach,0),new(0,reach),new(0,-reach)})
            if (Trail(p+offset)>.06f) return "trail";
        return null;
    }

    // The ground shader's trail formulas (GardenSurfaceMaterials.GroundCode), for placement only.
    internal static float Trail(Vector2 p)
    {
        static float S(float a,float b,float x) { float t=Mathf.Clamp((x-a)/(b-a),0,1); return t*t*(3-2*t); }
        float path=(1-S(.65f,1.6f,Mathf.Abs(p.X-Mathf.Sin(p.Y*.29f)*.85f)))*(1-S(6,11,p.Y));
        float side=(1-S(.6f,1.55f,Mathf.Abs(p.Y+4+p.X*.54f)))*S(1,5,p.X);
        path=Mathf.Max(path,side);
        float cross=(1-S(.65f,1.85f,Mathf.Abs(p.Y-5.5f-Mathf.Sin(p.X*.095f)*2.3f)))*S(9,18,Mathf.Abs(p.X))*(1-S(90,110,Mathf.Abs(p.X)));
        float along=(1-S(.65f,1.6f,Mathf.Abs(p.X-2-Mathf.Sin(p.Y*.11f)*4.5f)))*S(13,26,Mathf.Abs(p.Y));
        return Mathf.Max(Mathf.Max(path,cross*.75f),along*.77f);
    }

    private static float Flat(Vector3 a,Vector3 b) => new Vector2(a.X-b.X,a.Z-b.Z).Length();

    // ---------------------------------------------------------------- meshes (built once, shared)
    private static Mesh? smallMesh, broadMesh;
    internal static Mesh SmallMesh => smallMesh ??= BuildPlant(Kind.Small);
    internal static Mesh BroadMesh => broadMesh ??= BuildPlant(Kind.Broad);

    private static Mesh BuildPlant(Kind kind)
    {
        var st=new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var rng=new RandomNumberGenerator { Seed=kind==Kind.Small ? 5101UL : 5102UL };
        int next=0;
        if (kind==Kind.Small)
        {
            var stem=new Color(.15f,.32f,.08f); var mid=new Color(.25f,.52f,.13f); var tip=new Color(.35f,.64f,.17f);
            for (int i=0;i<9;i++)
            {
                bool inner=i%3==0;
                float yaw=i*Mathf.Tau/9+rng.RandfRange(-.22f,.22f);
                Frond(st,ref next,yaw,inner ? .78f : rng.RandfRange(1.0f,1.2f),inner ? .13f : .17f,
                    inner ? .20f : .42f+rng.RandfRange(-.08f,.08f),inner ? 1.15f : 1.80f+rng.RandfRange(-.15f,.10f),
                    .22f,20,true,.10f,stem,mid,tip);
            }
        }
        else
        {
            var stem=new Color(.17f,.34f,.09f); var mid=new Color(.22f,.50f,.13f); var tip=new Color(.32f,.61f,.17f);
            for (int i=0;i<6;i++)
            {
                float yaw=i*Mathf.Tau/6+rng.RandfRange(-.25f,.25f);
                Frond(st,ref next,yaw,rng.RandfRange(1.55f,1.80f),rng.RandfRange(.44f,.50f),
                    .42f+rng.RandfRange(-.06f,.06f),1.72f+rng.RandfRange(-.12f,.12f),.17f,12,false,.20f,stem,mid,tip);
            }
            for (int i=0;i<2;i++)
                Frond(st,ref next,i*Mathf.Pi+.7f,1.2f,.34f,.14f,1.0f,.17f,10,false,.22f,stem,mid,tip);
        }
        return st.Commit();
    }

    // One arching frond / leaf: a centreline that starts upright and bends outward and down, three vertices
    // per row (left edge, midrib, right edge) with the edges dropped a little (a soft folded leaf).
    private static void Frond(SurfaceTool st,ref int next,float yaw,float length,float halfWidth,float pitch0,float pitch1,
        float fold,int rows,bool notched,float stalk,Color stem,Color mid,Color tip)
    {
        var dir=new Vector3(Mathf.Cos(yaw),0,Mathf.Sin(yaw));
        var side=dir.Cross(Vector3.Up);
        var c=dir*.03f+Vector3.Up*.03f;
        for (int k=0;k<=rows;k++)
        {
            float t=k/(float)rows;
            float pitch=Mathf.Lerp(pitch0,pitch1,Mathf.Pow(t,1.5f));
            var along=(dir*Mathf.Sin(pitch)+Vector3.Up*Mathf.Cos(pitch)).Normalized();
            if (k>0) c+=along*(length/rows);
            c.Y=Mathf.Max(c.Y,.05f);
            var up=side.Cross(along);
            float u=Mathf.Clamp((t-stalk)/(1-stalk),0,1);
            float w=t<stalk ? .010f : notched ?
                halfWidth*Mathf.Pow(1-u,.75f)*Mathf.SmoothStep(0,.18f,u) :
                halfWidth*Mathf.Pow(Mathf.Sin(Mathf.Pi*Mathf.Pow(u,.85f)),.65f);
            if (notched && k%2==1) w*=.55f;
            w=Mathf.Max(w,.004f);
            var color=t<stalk ? stem : mid.Lerp(tip,Mathf.Pow(u,.8f));
            color=color*(.74f+.26f*Mathf.SmoothStep(0,.35f,t));
            var drop=-up*fold*w;
            Vertex(st,c-side*w+drop,(up-side*fold).Normalized(),t,color*.96f);
            Vertex(st,c,up,t,color*1.07f);
            Vertex(st,c+side*w+drop,(up+side*fold).Normalized(),t,color*.96f);
        }
        for (int k=0;k<rows;k++)
        {
            int l=next+k*3, m=l+1, r=l+2, l1=l+3, m1=l+4, r1=l+5;
            foreach (int index in new[]{m,m1,r, r,m1,r1, l,m1,m, l,l1,m1}) st.AddIndex(index);
        }
        next+=3*(rows+1);
    }

    private static void Vertex(SurfaceTool st,Vector3 at,Vector3 normal,float t,Color color)
    {
        color.A=1;
        st.SetColor(color); st.SetUV(new(0,t)); st.SetNormal(normal); st.AddVertex(at);
    }
}
