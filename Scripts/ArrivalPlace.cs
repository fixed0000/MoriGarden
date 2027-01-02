using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Godot;

namespace Mori;

// One of the places where the train has stopped: a packed file with stones, land, plants, solid bodies, ways and baked
// light, made by Tools/arrival_station.py and Tools/arrival_hillside.py.
internal sealed class ArrivalPlace
{
    internal const string Folder="res://Assets/Arrival/";
    // Mori Garden itself: day, dusk, night and rain pass over it, so its light is not fixed.
    internal bool Living { get; init; }
    internal string Name { get; }
    internal float Water { get; }
    internal float Sea { get; }
    internal Vector3 Sun { get; }
    internal float Air { get; init; }=.0016f;
    internal Vector3 Haze { get; init; }=new(.62f,.72f,.78f);
    internal IReadOnlyDictionary<string,Vector3> Nodes { get; }
    internal GroundMap Map { get; }
    internal Vector3[] Way { get; }
    internal float[][] Shafts { get; }
    internal float[][] StillWater { get; }
    internal float[]? Mirrored { get; }
    internal float Lowest { get; }
    // Below this line every stone is dark and damp.
    internal float WetLine { get; }
    private readonly float[][] wet;
    internal Rect2 Bounds { get; }
    private readonly float[] bed;private readonly int bedWide;private readonly float seaFrom;
    internal Vector3 this[string node]=>Nodes[node];
    private readonly JsonElement head;private readonly byte[] bytes;private readonly int start;private readonly (Vector3 At,Color Light)[] probes;

    internal ArrivalPlace(string file)
    {
        using var packed=new GZipStream(Open(file.Contains("://") ? file : Folder+file),CompressionMode.Decompress);using var all=new MemoryStream();packed.CopyTo(all);bytes=all.ToArray();
        if(bytes.Length<8 || bytes[0]!='A' || bytes[1]!='R' || bytes[2]!='R')throw new InvalidDataException("Not an arrival place: "+file);
        int length=BitConverter.ToInt32(bytes,4);start=8+length;head=JsonDocument.Parse(bytes.AsMemory(8,length)).RootElement;var meta=head.GetProperty("meta");
        Name=head.GetProperty("name").GetString()!;Water=meta.GetProperty("water").GetSingle();Sea=meta.GetProperty("sea").GetSingle();Sun=Vector(meta.GetProperty("sun")).Normalized();
        Nodes=meta.GetProperty("nodes").EnumerateObject().ToDictionary(p=>p.Name,p=>Vector(p.Value));var order=Nodes.Keys.ToList();
        Map=new(Nodes.Values.ToArray(),meta.GetProperty("ways").EnumerateArray().Select(w=>{var ends=w.GetString()!.Split('-');return (order.IndexOf(ends[0]),order.IndexOf(ends[1]));}).ToArray(),Array.Empty<GroundPlace>(),order.Select((n,i)=>(n,i)).ToDictionary(p=>p.n,p=>p.i));
        Way=meta.GetProperty("way").EnumerateArray().Select(Vector).ToArray();Shafts=meta.GetProperty("shafts").EnumerateArray().Select(s=>s.EnumerateArray().Select(v=>v.GetSingle()).ToArray()).ToArray();
        var spot=head.TryGetProperty("probes",out var p) ? Floats(p,6) : Array.Empty<float>();var grid=head.GetProperty("bed");bed=Floats(grid,1);bedWide=grid.GetProperty("w").GetInt32();Bounds=new(grid.GetProperty("x").GetSingle(),grid.GetProperty("z").GetSingle(),bedWide-1,bed.Length/bedWide-1);seaFrom=meta.GetProperty("seaFrom").GetSingle();Lowest=meta.GetProperty("lowest").GetSingle();
        WetLine=meta.GetProperty("wetline").GetSingle();wet=meta.GetProperty("wet").EnumerateArray().Select(s=>s.EnumerateArray().Select(v=>v.GetSingle()).ToArray()).ToArray();
        StillWater=meta.GetProperty("still").EnumerateArray().Select(s=>s.EnumerateArray().Select(v=>v.GetSingle()).ToArray()).ToArray();Mirrored=meta.TryGetProperty("mirrored",out var m) ? m.EnumerateArray().Select(v=>v.GetSingle()).ToArray() : null;
        probes=Enumerable.Range(0,spot.Length/6).Select(i=>(new Vector3(spot[i*6],spot[i*6+1],spot[i*6+2]),new Color(spot[i*6+3],spot[i*6+4],spot[i*6+5]))).ToArray();
    }
    private static Stream Open(string path)
    {
        string file=ProjectSettings.GlobalizePath(path);if(File.Exists(file))return File.OpenRead(file);
        var packed=Godot.FileAccess.GetFileAsBytes(path);if(packed.Length==0)throw new FileNotFoundException(path);return new MemoryStream(packed);
    }
    private static Vector3 Vector(JsonElement e)=>new(e[0].GetSingle(),e[1].GetSingle(),e[2].GetSingle());
    private ReadOnlySpan<T> Read<T>(int at,int count) where T:struct=>MemoryMarshal.Cast<byte,T>(bytes.AsSpan(start+at,count*Marshal.SizeOf<T>()));
    private float[] Floats(JsonElement e,int width)=>Read<float>(e.GetProperty("at").GetInt32(),e.GetProperty("n").GetInt32()*width).ToArray();

    // The floor under every water, metre by metre.
    internal float Bed(float x,float z){int i=Mathf.Clamp(Mathf.RoundToInt(x-Bounds.Position.X),0,bedWide-1),j=Mathf.Clamp(Mathf.RoundToInt(z-Bounds.Position.Y),0,bed.Length/bedWide-1);return bed[j*bedWide+i];}
    internal float Level(Vector2 p)=>p.X>seaFrom ? Sea : wet.Any(r=>p.X>r[0] && p.Y>r[1] && p.X<r[2] && p.Y<r[3]) ? Water : -1000;

    // How much soft light there is at a place: what somebody standing there is lit with.
    internal Color Light(Vector3 at)
    {
        var sum=Vector3.Zero;float weight=0;
        foreach(var (p,c) in probes){var d=p-at;d.Y*=1.6f;float q=d.LengthSquared();if(q>64)continue;float w=1/(.35f+q*q);sum+=new Vector3(c.R,c.G,c.B)*w;weight+=w;}
        if(weight<1e-5f)return new(.5f,.6f,.7f);sum/=weight;return new(MathF.Pow(sum.X,.74f),MathF.Pow(sum.Y,.74f),MathF.Pow(sum.Z,.74f));
    }

    internal Node3D Build(Node3D world)
    {
        var root=new Node3D{Name=Name};world.AddChild(root);var skins=new Dictionary<string,Material>();
        foreach(var piece in head.GetProperty("meshes").EnumerateArray())
        {
            string kind=piece.GetProperty("m").GetString()!;int v=piece.GetProperty("v").GetInt32(),count=piece.GetProperty("i").GetInt32();var lo=Vector(piece.GetProperty("lo"));var size=Vector(piece.GetProperty("size"))/65535f;
            var p=Read<ushort>(piece.GetProperty("p").GetInt32(),v*3);var n=Read<sbyte>(piece.GetProperty("n").GetInt32(),v*3);var l=Read<byte>(piece.GetProperty("l").GetInt32(),v*4);var d=Read<byte>(piece.GetProperty("d").GetInt32(),v*4);var t=Read<int>(piece.GetProperty("t").GetInt32(),count);
            var at=new Vector3[v];var normal=new Vector3[v];var color=new Color[v];var uv=new Vector2[v];var uv2=new Vector2[v];
            for(int i=0;i<v;i++)
            {
                at[i]=lo+new Vector3(p[i*3]*size.X,p[i*3+1]*size.Y,p[i*3+2]*size.Z);normal[i]=new Vector3(n[i*3],n[i*3+1],n[i*3+2]).Normalized();
                color[i]=new(l[i*4]/255f,l[i*4+1]/255f,l[i*4+2]/255f,l[i*4+3]/255f);uv[i]=new(d[i*4]/255f,d[i*4+1]/255f);uv2[i]=new(d[i*4+2]/255f,d[i*4+3]/255f);
            }
            var index=new int[count];for(int i=0;i<count;i+=3){index[i]=t[i];index[i+1]=t[i+2];index[i+2]=t[i+1];}
            var data=new Godot.Collections.Array();data.Resize((int)Mesh.ArrayType.Max);data[(int)Mesh.ArrayType.Vertex]=at;data[(int)Mesh.ArrayType.Normal]=normal;data[(int)Mesh.ArrayType.Color]=color;data[(int)Mesh.ArrayType.TexUV]=uv;data[(int)Mesh.ArrayType.TexUV2]=uv2;data[(int)Mesh.ArrayType.Index]=index;
            var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,data);
            if(!skins.TryGetValue(kind,out var skin))skins[kind]=skin=kind=="glass" ? Glass() : ArrivalShaders.Make(kind,this);
            bool open=kind is "glass" or "sea" or "far";var shown=new MeshInstance3D{Name=kind,Mesh=mesh,MaterialOverride=skin,CastShadow=open ? GeometryInstance3D.ShadowCastingSetting.Off : kind=="stone" ? GeometryInstance3D.ShadowCastingSetting.DoubleSided : GeometryInstance3D.ShadowCastingSetting.On};
            if(kind is "glass" or "bed" or "gravel" or "wood" or "iron")shown.Layers=2;root.AddChild(shown);
        }
        Plant(root);Solid(root);Beams(root);return root;
    }
    private static Material Glass()=>new StandardMaterial3D{Transparency=BaseMaterial3D.TransparencyEnum.Alpha,AlbedoColor=new(.50f,.62f,.66f,.20f),Roughness=.06f,MetallicSpecular=.9f,CullMode=BaseMaterial3D.CullModeEnum.Disabled};

    private void Solid(Node3D root)
    {
        var body=new StaticBody3D{Name="Solid"};root.AddChild(body);var a=Floats(head.GetProperty("boxes"),16);
        for(int i=0;i<a.Length;i+=16)
        {
            if(a[i+15]>.5f){Barrier.Add(root,new BoxShape3D{Size=new(a[i+3],a[i+4],a[i+5])},new(new Basis(new(a[i+6],a[i+9],a[i+12]),new(a[i+7],a[i+10],a[i+13]),new(a[i+8],a[i+11],a[i+14])),new(a[i],a[i+1],a[i+2])));continue;}
            var size=new Vector3(MathF.Abs(a[i+3]),MathF.Abs(a[i+4]),MathF.Abs(a[i+5]));if(size.X<.02f || size.Y<.02f || size.Z<.02f)continue;
            body.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=size},Transform=new(new Basis(new(a[i+6],a[i+9],a[i+12]),new(a[i+7],a[i+10],a[i+13]),new(a[i+8],a[i+11],a[i+14])),new(a[i],a[i+1],a[i+2]))});
        }
        var t=Floats(head.GetProperty("tris"),3);if(t.Length==0)return;var faces=new Vector3[t.Length/3];
        for(int i=0;i+2<faces.Length;i+=3)foreach(var (to,from) in new[]{(0,0),(1,2),(2,1)})faces[i+to]=new(t[(i+from)*3],t[(i+from)*3+1],t[(i+from)*3+2]);
        var land=new StaticBody3D{Name="Land"};if(Living)foreach(string mark in new[]{"stone","unclimbable","no_step"})land.SetMeta(mark,true);land.AddChild(new CollisionShape3D{Shape=new ConcavePolygonShape3D{Data=faces,BackfaceCollision=true}});root.AddChild(land);
    }

    private void Plant(Node3D root){foreach(var set in head.GetProperty("plants").EnumerateArray())Sow(root,set.GetProperty("kind").GetString()!,Floats(set,16));}
    // Plants that the game itself has found a place for: the light comes in the colour, the tone in its last part.
    internal void Sow(Node3D root,string kind,IReadOnlyList<(Transform3D At,Color Light)> plants)
    {
        var a=new float[plants.Count*16];
        for(int i=0;i<plants.Count;i++){var (t,c)=plants[i];new[]{t.Origin.X,t.Origin.Y,t.Origin.Z,t.Basis.X.X,t.Basis.Y.X,t.Basis.Z.X,t.Basis.X.Y,t.Basis.Y.Y,t.Basis.Z.Y,t.Basis.X.Z,t.Basis.Y.Z,t.Basis.Z.Z,c.R,c.G,c.B,c.A}.CopyTo(a,i*16);}
        Sow(root,kind,a);
    }
    private Material? bark;
    // In the garden the plants have names of their own, by which anybody can tell what gives way.
    private static string SoftName(string kind)=>kind.StartsWith("flower") ? "WildFlowers" : kind switch{"fern"=>"WildFern","reed"=>"PondRushes","lily"=>"PondLeaves","grass" or "meadow"=>"DetailGrass","leaf"=>"WallIvy",_=>kind};
    private void Sow(Node3D root,string kind,float[] a)
    {
        bark??=ArrivalShaders.Leaf(this,new("5b4a38"),new("7a6650"),.25f,9,trunk:true);
        {
            (Mesh Mesh,Material Skin,float Cell,float Far,bool Shadow)[] parts=kind switch
            {
                "grass"=>new[]{((Mesh)ArrivalPlants.Blades(18,.26f,.52f,.34f,11),(Material)ArrivalShaders.Leaf(this,new("5f7e33"),new("93a34e"),1,.42f,far:46),14f,48f,false)},
                "meadow"=>new[]{((Mesh)ArrivalPlants.Blades(26,.48f,.95f,.42f,12,true),(Material)ArrivalShaders.Leaf(this,new("648038"),new("aaac5c"),1.15f,.85f,far:58),14f,60f,false)},
                "reed"=>new[]{((Mesh)ArrivalPlants.Blades(13,.8f,1.55f,.26f,13),(Material)ArrivalShaders.Leaf(this,new("55763a"),new("93a356"),.6f,1.4f),20f,90f,false)},
                "fern"=>new[]{((Mesh)ArrivalPlants.Fern(),(Material)ArrivalShaders.Leaf(this,new("3f6a2b"),new("82a146"),.55f,.55f),16f,75f,false)},
                "shrub"=>new[]{((Mesh)NatureModels.Understory(2),(Material)ArrivalShaders.Leaf(this,new("3f5a2c"),new("74894a"),.5f,1),20f,120f,true)},
                "leaf"=>new[]{((Mesh)ArrivalPlants.Ivy(),(Material)ArrivalShaders.Leaf(this,new("47752f"),new("8fb04c"),.35f,.01f),12f,95f,true)},
                "lily"=>new[]{((Mesh)ArrivalPlants.Lily(),(Material)ArrivalShaders.Leaf(this,new("42703a"),new("8aa552"),0,.01f),18f,80f,false)},
                "glow"=>new[]{((Mesh)ArrivalPlants.Mushrooms(),(Material)ArrivalShaders.Leaf(this,new("8fd6c2"),new("c9f0dc"),0,.1f,glow:.55f),30f,60f,false)},
                _ when kind.StartsWith("flower")=>new[]{((Mesh)ArrivalPlants.Flower(kind[^1]-'0'),(Material)ArrivalShaders.Leaf(this,Colors.White,Colors.White,.9f,.3f),18f,60f,false)},
                _=>Tree(kind[^1]-'0')
            };
            (Mesh,Material,float,float,bool)[] Tree(int i){if(i>=6){var (bole,leaves)=GardenTreeArt.Young(i);var (low,high)=i switch{6=>(new Color("44692b"),new Color("8ea649")),7=>(new("527331"),new("a3ac50")),_=>(new("3b6230"),new("7c9a45"))};return new[]{(bole,(Material)GardenTreeArt.Wood,46f,0f,true),(leaves,ArrivalShaders.Leaf(this,low,high,.5f,4.6f),46f,0f,true)};}
                var (trunk,crown)=ArrivalPlants.Tree(i);var (c1,c2)=ArrivalPlants.Crown(i);return new[]{((Mesh)trunk,(Material)bark,46f,0f,true),((Mesh)crown,(Material)ArrivalShaders.Leaf(this,c1,c2,.55f,i%3==2 ? 5 : 9),46f,0f,true)};}
            foreach(var (mesh,skin,cell,far,shadow) in parts)
                foreach(var group in Enumerable.Range(0,a.Length/16).GroupBy(i=>(Mathf.FloorToInt(a[i*16]/cell),Mathf.FloorToInt(a[i*16+2]/cell),kind=="leaf" ? Mathf.FloorToInt(a[i*16+1]/12) : 0)))
                {
                    var list=group.ToArray();var middle=list.Aggregate(Vector3.Zero,(s,i)=>s+new Vector3(a[i*16],a[i*16+1],a[i*16+2]))/list.Length;
                    var multi=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,UseCustomData=true,Mesh=mesh,InstanceCount=list.Length};
                    for(int k=0;k<list.Length;k++)
                    {
                        int i=list[k]*16;multi.SetInstanceTransform(k,new(new Basis(new(a[i+3],a[i+6],a[i+9]),new(a[i+4],a[i+7],a[i+10]),new(a[i+5],a[i+8],a[i+11])),new Vector3(a[i],a[i+1],a[i+2])-middle));multi.SetInstanceColor(k,Colors.White);multi.SetInstanceCustomData(k,new(a[i+12],a[i+13],a[i+14],a[i+15]));
                    }
                    var shown=new MultiMeshInstance3D{Name=Living ? SoftName(kind)+$"{root.GetChildCount()}" : kind,Multimesh=multi,MaterialOverride=skin,Position=middle,ExtraCullMargin=1,CastShadow=shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off};
                    if(far>0)shown.VisibilityRangeEnd=far+cell;if(kind is "grass" or "meadow" or "lily" or "glow" || kind.StartsWith("flower"))shown.Layers=2;root.AddChild(shown);
                }
        }
    }

    // Sunlight that can be seen in the air under every hole of the roof.
    private void Beams(Node3D root)
    {
        if(Shafts.Length==0)return;var random=new RandomNumberGenerator{Seed=77};
        foreach(var s in Shafts)
        {
            var from=new Vector3(s[0],s[1],s[2])+Sun*3;float half=s[3],floor=Water-.4f,length=(from.Y-floor)/Sun.Y;var along=-Sun;var side=along.Cross(Vector3.Forward).Normalized();
            for(int i=0;i<7;i++)
            {
                float turn=i*MathF.PI/7;var right=side.Rotated(along,turn);var face=right.Cross(along).Normalized();var mid=from+along*length*.5f+face*random.RandfRange(-.45f,.45f)*half;float wide=half*random.RandfRange(1.3f,1.9f);
                var skin=(ShaderMaterial)ArrivalShaders.Make("beam",this);skin.SetShaderParameter("flip",(float)i+s[0]);skin.SetShaderParameter("strength",.085f);
                root.AddChild(new MeshInstance3D{Name="Beam",Layers=2,Mesh=new QuadMesh{Size=new(wide,length)},MaterialOverride=skin,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,Transform=new(new Basis(right,-along,face),mid)});
            }
            var ground=from+along*length*.62f;
            root.AddChild(new CpuParticles3D{Name="Motes",Layers=2,Position=ground,Amount=70,Lifetime=14,Preprocess=14,EmissionShape=CpuParticles3D.EmissionShapeEnum.Box,EmissionBoxExtents=new(half*.8f,5,half*.8f),Gravity=Vector3.Zero,Direction=Vector3.Up,Spread=180,InitialVelocityMin=.02f,InitialVelocityMax=.10f,
                Mesh=new QuadMesh{Size=new(.022f,.022f),Material=new StandardMaterial3D{ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,BillboardMode=BaseMaterial3D.BillboardModeEnum.Enabled,Transparency=BaseMaterial3D.TransparencyEnum.Alpha,AlbedoColor=new(1,.93f,.76f,.55f)}},CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
        }
    }
}

// Still water gives the whole hall back: a second camera below the surface draws what the eye would see in it.
internal partial class ArrivalMirror : Node3D
{
    internal float Level { get; init; }
    internal float Share { get; init; }=.5f;
    internal Func<Vector3,bool> Near { get; init; }=_=>true;
    internal ShaderMaterial Water { get; init; }=null!;
    private SubViewport port=null!;private Camera3D eye=null!;private Godot.Environment air=null!;
    public override void _Ready()
    {
        port=new SubViewport{Name="Mirror",Size=new(960,540),RenderTargetUpdateMode=SubViewport.UpdateMode.Always,Msaa3D=Viewport.Msaa.Disabled,PositionalShadowAtlasSize=0};AddChild(port);
        air=new Godot.Environment();eye=new Camera3D{Current=true,CullMask=1,Environment=air};port.AddChild(eye);Water.SetShaderParameter("mirror",port.GetTexture());Water.SetShaderParameter("mirror_gain",2f);
    }
    public override void _Process(double delta)
    {
        var view=GetViewport().GetCamera3D();if(view==null)return;var at=view.GlobalPosition;bool seen=at.Y>Level+.05f && Near(at);
        port.RenderTargetUpdateMode=seen ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;Water.SetShaderParameter("has_mirror",seen ? 1f : 0f);if(!seen)return;
        var size=(Vector2I)(GetViewport().GetVisibleRect().Size*Share);if(size.X>0 && port.Size!=size)port.Size=size.Clamp(new Vector2I(160,90),new Vector2I(1400,900));
        Vector3 Flip(Vector3 v)=>new(v.X,-v.Y,v.Z);var b=view.GlobalBasis.Orthonormalized();
        eye.GlobalTransform=new(new Basis(Flip(b.X),-Flip(b.Y),Flip(b.Z)),new(at.X,2*Level-at.Y,at.Z));eye.Fov=view.Fov;eye.Near=view.Near;eye.Far=view.Far;eye.KeepAspect=view.KeepAspect;
        if(GetWorld3D().Environment is {} main){air.BackgroundMode=main.BackgroundMode;air.Sky=main.Sky;air.BackgroundEnergyMultiplier=main.BackgroundEnergyMultiplier;air.AmbientLightSource=main.AmbientLightSource;air.AmbientLightColor=main.AmbientLightColor;air.AmbientLightEnergy=main.AmbientLightEnergy;air.TonemapMode=Godot.Environment.ToneMapper.Linear;air.TonemapExposure=.5f;}
    }
}
