using System;
using System.Linq;
using Godot;

namespace Mori;

// Whisper Birches: a golden grove behind the forest. Three quiet clearings, three things to eat, three traces.
internal static class BirchGrove
{
    internal static readonly Rect2 Bounds=new(-26,-26,52,51);
    internal enum Food { None,Rowan,Acorn,Apple }
    internal enum Clearing { None,Ferns,Stones,OldBirch }
    internal static readonly (Food Kind,Vector2 At,string Name,string Color)[] Foods=
    { (Food.Rowan,new(-13,9),"rowan berries","d8402f"),(Food.Acorn,new(18,-1),"acorns","a8743a"),(Food.Apple,new(-3,-10),"golden apples","f0b93c") };
    internal static readonly (Clearing Kind,Vector2 At,string Name)[] Clearings=
    { (Clearing.Ferns,new(-17,-10),"Fern Hollow"),(Clearing.Stones,new(13,-15),"Ring of Stones"),(Clearing.OldBirch,new(16,12),"Fallen Birch") };
    internal static readonly (string Id,Vector2 At)[] Traces={("supper",new(-5,12)),("wool",new(7,3)),("prints",new(-7,0))};
    // What the Pets may look into here besides the three traces: the fallen fruit and the quiet corners.
    internal static readonly (string Id,DiscoveryKind Kind,Vector2 At,string Title)[] Finds=
    { ("rowan",DiscoveryKind.Plant,new(-11.7f,9.7f),"Rowan berries"),("acorns",DiscoveryKind.Plant,new(16.4f,-.2f),"Acorns"),("apples",DiscoveryKind.Plant,new(-1.7f,-9.2f),"Golden apples"),
      ("ferns",DiscoveryKind.Shelter,new(-15.5f,-9.2f),"Fern Hollow"),("ring",DiscoveryKind.Stone,new(11.5f,-13.8f),"Ring of Stones"),("fallen-birch",DiscoveryKind.Shelter,new(14.3f,12.6f),"Fallen Birch") };
    internal static readonly System.Collections.Generic.Dictionary<Food,BerryKind> InHands=new()
    { [Food.Rowan]=new("rowan","rowan berries","Rowan","d8402f","8a1f1a"),[Food.Acorn]=new("acorn","acorns","Oak","b98246","6f4a22"),[Food.Apple]=new("golden-apple","golden apples","Apple tree","f6c044","c07f1e") };
    internal static string? Title(string id)
    {
        if(!id.StartsWith(WorldCatalog.Birches+"/"))return null;
        string name=id[(WorldCatalog.Birches.Length+1)..];
        foreach(var f in Finds)if(f.Id==name)return f.Title;
        return FawnMission.Title(name);
    }
    private static readonly Vector2[][] Paths=
    {
        NatureTerrain.SmoothPath(new(0,24),new(0,17),new(-2,9),new(0,2),new(3,-5),new(8,-11),new(13,-15)),
        NatureTerrain.SmoothPath(new(-2,9),new(-7,8),new(-13,9)),
        NatureTerrain.SmoothPath(new(0,2),new(-7,0),new(-13,-5),new(-17,-10)),
        NatureTerrain.SmoothPath(new(0,17),new(7,16),new(12,14),new(16,12)),
        NatureTerrain.SmoothPath(new(0,2),new(7,3),new(13,1),new(18,-1)),
        NatureTerrain.SmoothPath(new(3,-5),new(0,-8),new(-3,-10))
    };
    internal static float Height(float x,float z)
    {
        var p=new Vector2(x,z);
        float land=.55f+.42f*Mathf.Sin(x*.17f+.5f)*Mathf.Cos(z*.15f)+.16f*Mathf.Sin(x*.34f+z*.27f);
        land-=.75f*Mathf.Exp(-p.DistanceSquaredTo(Clearings[0].At)/34);land+=.85f*Mathf.Exp(-p.DistanceSquaredTo(Clearings[1].At)/46);
        land=Mathf.Lerp(land,0,(1-Mathf.SmoothStep(3,8,Mathf.Abs(x)))*Mathf.SmoothStep(12,19,z));
        float edge=Mathf.Max(Mathf.SmoothStep(20,34,Mathf.Abs(x)),Mathf.Max(Mathf.SmoothStep(20,34,-z),Mathf.SmoothStep(26,38,z)));
        return land+edge*4.2f;
    }
    private static float Bed(float x,float z)=>Site.Water.Bed(x,z);
    internal static Vector3 On(Vector2 p,float up=0)=>new(p.X,Bed(p.X,p.Y)+up,p.Y);
    internal static readonly ExpeditionSite Site=new(Bounds,(x,z)=>Bed(x,z),ExpeditionSite.Dry("WhisperBirches",Bounds,Height),
        new Vector2[]{new(-15,-8),new(11,-13),new(14,11),new(0,17),new(-9,8),new(3,-4)},Build,new(0,.03f,18));

    // White bark with dark strokes, warm at the foot.
    private static ShaderMaterial Bark()=>new() { Shader=new Shader { Code="""
        shader_type spatial;
        varying vec3 at;
        float hash(vec2 p) { return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453); }
        void vertex() { at=VERTEX; }
        void fragment() {
            float around=atan(at.x,at.z)*1.6; vec2 cell=vec2(floor(around*1.3+floor(at.y*5.5)*.37),floor(at.y*5.5));
            vec2 inside=vec2(fract(around*1.3+floor(at.y*5.5)*.37),fract(at.y*5.5));
            float stroke=step(.52,hash(cell))*smoothstep(.10,.04,abs(inside.y-.5)*(.6+abs(inside.x-.5)*2.4))*smoothstep(.5,.36,abs(inside.x-.5));
            vec3 white=mix(vec3(.80,.78,.72),vec3(.90,.89,.85),hash(floor(at.xy*vec2(9.0,3.0))));
            white=mix(vec3(.36,.30,.25),white,smoothstep(.0,.75,at.y+hash(cell)*.25));
            ALBEDO=mix(white,vec3(.16,.14,.14),stroke*.88); ROUGHNESS=.9; SPECULAR=.2;
        }
        """ } };
    internal static (Mesh Trunk,Mesh Crown) Birch(int seed)
    {
        var random=new RandomNumberGenerator { Seed=(ulong)seed };var wood=new SurfaceTool();var leaves=new SurfaceTool();wood.Begin(Mesh.PrimitiveType.Triangles);leaves.Begin(Mesh.PrimitiveType.Triangles);
        float tall=random.RandfRange(7.2f,9.4f);var top=new Vector3(random.RandfRange(-.7f,.7f),tall,random.RandfRange(-.7f,.7f));var middle=top*.5f+new Vector3(random.RandfRange(-.2f,.2f),0,random.RandfRange(-.2f,.2f));
        NatureModels.Tube(wood,new(0,-.3f,0),middle,.20f,.135f,9);NatureModels.Tube(wood,middle,top,.135f,.03f,8);
        for(int i=0;i<13;i++)
        {
            float up=.36f+.05f*i,turn=i*2.39996f+random.Randf()*.6f,reach=(1.75f-1.0f*Mathf.Abs(up-.55f))*random.RandfRange(.75f,1.15f);
            var start=up<.5f ? middle*(up/.5f) : middle.Lerp(top,(up-.5f)/.5f);var way=new Vector3(Mathf.Cos(turn),0,Mathf.Sin(turn));
            var knee=start+way*reach*.6f+Vector3.Up*.55f;var end=start+way*reach-Vector3.Up*random.RandfRange(.1f,.7f);
            NatureModels.Tube(wood,start,knee,.045f,.025f,5);NatureModels.Tube(wood,knee,end,.025f,.008f,4);
            // Thin twigs hang down like hair.
            for(int j=0;j<46;j++)
            {
                float along=random.Randf();var from=along<.5f ? start.Lerp(knee,.35f+along*1.3f) : knee.Lerp(end,(along-.5f)*2);
                var p=from+new Vector3(random.RandfRange(-.42f,.42f),-random.Randf()*random.Randf()*1.7f+.15f,random.RandfRange(-.42f,.42f));
                float warm=random.Randf();
                NatureModels.Leaf(leaves,p,random.RandfRange(.13f,.24f),random.Randf()*Mathf.Tau,random.RandfRange(-1.1f,1.1f),new Color(random.RandfRange(.92f,1.1f),Mathf.Lerp(.72f,1.05f,warm),Mathf.Lerp(.6f,1.1f,warm)));
            }
        }
        wood.GenerateNormals();leaves.GenerateNormals();return (wood.Commit(),leaves.Commit());
    }
    private static float Free(Vector2 p)=>new[]{NatureTerrain.PathDistance(p,Paths)-1.7f,Clearings.Min(c=>c.At.DistanceTo(p))-5.2f,Foods.Min(f=>f.At.DistanceTo(p))-2.6f,Traces.Min(t=>t.At.DistanceTo(p))-1.9f}.Min();

    internal static void Build(Node3D root)
    {
        var random=new RandomNumberGenerator { Seed=90417 };var chance=new Random(90417);
        var around=new Rect2I(-44,-44,88,88);
        var ground=ExpeditionSite.Ground("""
            vec3 moss=mix(vec3(.36,.37,.17),vec3(.47,.44,.19),broad);
            float litter=smoothstep(.35,.8,noise(world.xz*1.1)*.6+fine*.5);
            base=mix(moss,mix(vec3(.72,.50,.16),vec3(.80,.61,.22),fine),litter*(.55+.35*broad)*(1.0-mask.b));
            base=mix(base,mix(vec3(.44,.34,.22),vec3(.56,.44,.29),broad)*(.92+.16*fine),mask.r*.85);
            base=mix(base,mix(vec3(.24,.36,.15),vec3(.33,.45,.20),fine),mask.b*.8);
            """,p=>new Color(1-Mathf.SmoothStep(.55f,1.35f,NatureTerrain.PathDistance(p,Paths)+.18f*Mathf.Sin(p.X*2.3f+p.Y*1.7f)),0,Mathf.Max(0,1-Clearings.Min(c=>c.At.DistanceTo(p))/4.6f)),around);
        NatureTerrain.BuildTile(root,Bed,around,ground,"BirchGround");
        var models=new NatureModels(root,24);var bark=Bark();
        var trees=Enumerable.Range(0,6).Select(i=>Birch(700+i)).ToArray();
        var golds=new[]{"e0a92c","e9bd45","d58a2a"}.Select(c=>NatureModels.Foliage(new(c))).ToArray();
        var stand=new System.Collections.Generic.List<Vector2>();
        for(int i=0;i<2600 && stand.Count<330;i++)
        {
            var p=new Vector2(random.RandfRange(-42,42),random.RandfRange(-42,42));bool inside=Bounds.Grow(1).HasPoint(p);
            if(p.Y>19 && Mathf.Abs(p.X)<5.5f || Free(p)<0 || stand.Any(q=>q.DistanceSquaredTo(p)<(inside ? 7.5f : 5)))continue;
            stand.Add(p);int kind=random.RandiRange(0,5);float size=random.RandfRange(.82f,1.2f);
            var pose=new Transform3D(Basis.FromEuler(new(0,random.Randf()*Mathf.Tau,0)).Scaled(Vector3.One*size),On(p));
            models.Instance("BirchWood"+kind,trees[kind].Trunk,bark,pose);models.Instance("BirchLeaves"+kind+"_"+i%3,trees[kind].Crown,golds[i%3],pose);
            if(inside)ExpeditionSite.Solid(root,new CylinderShape3D { Radius=.22f*size,Height=5 },new(Basis.Identity,On(p,2.4f)));
        }
        // Leaves on the ground, grass between them and ferns in the shade.
        var fallen=new QuadMesh { Size=new(.17f,.12f),Orientation=PlaneMesh.OrientationEnum.Y };var dry=new[]{"e2ab2e","c9772a","efcf5e"}.Select(c=>new StandardMaterial3D { AlbedoColor=new(c),Roughness=.95f,CullMode=BaseMaterial3D.CullModeEnum.Disabled }).ToArray();
        for(int i=0;i<4200;i++)
        {
            var p=new Vector2(random.RandfRange(-27,27),random.RandfRange(-27,27));
            if(Traces.Any(t=>t.At.DistanceTo(p)<(t.Id=="wool" ? .5f : 1.5f)) || Clearings.Any(c=>c.At.DistanceTo(p)<.8f))continue;
            models.Instance("MeadowDetailLeaves"+i%3,fallen,dry[i%3],new(Basis.FromEuler(new(random.RandfRange(-.35f,.35f),random.Randf()*Mathf.Tau,random.RandfRange(-.35f,.35f))),On(p,.025f)));
        }
        var fern=NatureModels.Foliage(new("8f9a3f"));var green=NatureModels.Foliage(new("5f8340"));
        for(int i=0;i<520;i++)
        {
            var p=new Vector2(random.RandfRange(-27,27),random.RandfRange(-27,27));if(NatureTerrain.PathDistance(p,Paths)<1.25f || Clearings.Any(c=>c.At.DistanceTo(p)<2.6f) || Traces.Any(t=>t.At.DistanceTo(p)<1.1f))continue;
            var bush=new Transform3D(Basis.FromEuler(new(0,random.Randf()*Mathf.Tau,0)).Scaled(Vector3.One*random.RandfRange(.5f,.95f)),On(p));models.Instance("GroveGrass"+i%3,NatureModels.Understory(i%3),i%4==0 ? green : fern,bush);if(i%3==2)Barrier.Bush(root,bush);
        }
        for(int i=0;i<46;i++)
        {
            float a=i*2.39996f,r=2.7f+2.5f*random.Randf();if(Mathf.Sin(a-.7f)>.86f)continue; // one way in
            var p=Clearings[0].At+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;if(NatureTerrain.PathDistance(p,Paths)<1.1f)continue;
            models.Instance("HollowFerns",NatureModels.Understory(1),green,new(Basis.FromEuler(new(0,random.Randf()*Mathf.Tau,0)).Scaled(Vector3.One*random.RandfRange(1.2f,1.9f)),On(p)));
        }
        // The ring of stones, mossy on the north side.
        var stone=NatureModels.StoneMaterial();var rocks=Enumerable.Range(0,4).Select(i=>NatureModels.Rock(320+i)).ToArray();
        void Rock(Vector2 p,Vector3 size,int kind,bool solid=true)
        {
            var pose=new Transform3D(Basis.FromEuler(new(.05f,random.Randf()*Mathf.Tau,.06f)).Scaled(size),On(p,size.Y*.35f));models.Instance("GroveRocks"+kind,rocks[kind],stone,pose);
            if(solid)ExpeditionSite.Solid(root,new CylinderShape3D { Radius=Mathf.Max(size.X,size.Z)*.92f,Height=size.Y*2 },new(Basis.Identity,pose.Origin));
        }
        for(int i=0;i<9;i++){float a=i*Mathf.Tau/9+.2f;var p=Clearings[1].At+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*4.3f;if(NatureTerrain.PathDistance(p,Paths)>1.2f)Rock(p,new(.55f+.2f*(i%2),.95f+.35f*(i%3),.42f),i%4);}
        foreach(var p in new Vector2[]{new(-22,3),new(22,-8),new(-10,-21),new(5,-22),new(22,19),new(-21,18)})Rock(p,new(random.RandfRange(.8f,1.5f),random.RandfRange(.6f,1.2f),random.RandfRange(.8f,1.3f)),chance.Next(4));
        // The fallen birch leans on its own roots and makes a roof.
        {
            var foot=On(Clearings[2].At+new Vector2(4.2f,-3.2f),2.5f);var tip=On(Clearings[2].At+new Vector2(-3.6f,3.5f),.35f);var wood=new SurfaceTool();wood.Begin(Mesh.PrimitiveType.Triangles);
            var length=foot.DistanceTo(tip);NatureModels.Tube(wood,Vector3.Zero,new(0,length*.5f,.25f),.42f,.34f,11);NatureModels.Tube(wood,new(0,length*.5f,.25f),new(0,length,0),.34f,.16f,10);
            for(int i=0;i<9;i++){float a=i*2.4f;NatureModels.Tube(wood,new(0,.1f,0),new(Mathf.Cos(a)*random.RandfRange(.8f,1.5f),-.35f-.3f*random.Randf(),Mathf.Sin(a)*random.RandfRange(.8f,1.5f)),.15f,.02f,6);}
            wood.GenerateNormals();var log=new MeshInstance3D { Name="FallenBirch",Mesh=wood.Commit(),MaterialOverride=bark,Position=foot,Quaternion=new Quaternion(Vector3.Up,(tip-foot).Normalized()) };root.AddChild(log);
            ExpeditionSite.Solid(root,new CapsuleShape3D { Radius=.38f,Height=length },new(new Basis(log.Quaternion),(foot+tip)*.5f));
            Rock(Clearings[2].At+new Vector2(4.3f,-3.4f),new(1.5f,1.9f,1.35f),2);
            for(int i=0;i<12;i++)models.Instance("LogMoss",NatureModels.Understory(2),green,new(Basis.FromEuler(new(0,i,0)).Scaled(Vector3.One*.45f),foot.Lerp(tip,.1f+i*.07f)+Vector3.Up*.33f));
        }
        // What grows here to eat.
        foreach(var (kind,at,_,color) in Foods)
        {
            var fruit=NatureModels.Stiff(new(color));fruit=new StandardMaterial3D { AlbedoColor=new(color),Roughness=.45f };
            var tree=NatureModels.Tree(kind==Food.Acorn ? 0 : 2,440+(int)kind);float size=kind==Food.Acorn ? .72f : .95f;
            var pose=new Transform3D(Basis.Identity.Scaled(Vector3.One*size),On(at));
            root.AddChild(new MeshInstance3D { Name=kind+"Wood",Mesh=tree.Trunk,MaterialOverride=GardenArt.Material(new("5a4636")),Transform=pose });
            root.AddChild(new MeshInstance3D { Name=kind+"Crown",Mesh=tree.Crown,MaterialOverride=NatureModels.Foliage(new(kind==Food.Rowan ? "c9602c" : kind==Food.Acorn ? "9c7a2c" : "8f9c3c")),Transform=pose });
            ExpeditionSite.Solid(root,new CylinderShape3D { Radius=kind==Food.Acorn ? .32f : .2f,Height=4 },new(Basis.Identity,On(at,2)));
            for(int i=0;i<(kind==Food.Apple ? 22 : 30);i++)
            {
                float a=i*2.39996f,r=(kind==Food.Acorn ? 2.4f : 1.5f)*Mathf.Sqrt((i+1)/30f);var p=at+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;
                bool down=kind==Food.Acorn || i%4==0;var place=down ? On(p,.05f) : On(at)+new Vector3(1.25f*(p.X-at.X),1.95f+.55f*random.Randf(),1.25f*(p.Y-at.Y));
                if(kind==Food.Rowan)ExpeditionSite.Berries(models,"Rowan",fruit,down ? place : place,.13f,down ? .045f : .062f,down ? 5 : 14,chance);
                else models.Instance(kind+"Fruit",new SphereMesh { Radius=1,Height=kind==Food.Acorn ? 2.8f : 1.9f,RadialSegments=10,Rings=6 },fruit,new(Basis.FromEuler(new(down ? 1.3f : 0,a,0)).Scaled(Vector3.One*(kind==Food.Acorn ? .058f : .125f)),place+Vector3.Up*(kind==Food.Apple && down ? .05f : 0)));
            }
        }
        models.Flush();ExpeditionSite.Fence(root,Bounds);
        if(DisplayServer.GetName()!="headless")
            root.AddChild(new CpuParticles3D { Name="FallingLeaves",Amount=90,Lifetime=9,Preprocess=9,LocalCoords=false,Position=new(0,8.5f,0),EmissionShape=CpuParticles3D.EmissionShapeEnum.Box,EmissionBoxExtents=new(25,1.5f,25),
                Direction=new(.4f,-1,.2f),Spread=20,InitialVelocityMin=.3f,InitialVelocityMax=.7f,Gravity=new(.06f,-.12f,.03f),AngularVelocityMin=-70,AngularVelocityMax=70,AngleMin=0,AngleMax=360,ScaleAmountMin=.7f,ScaleAmountMax=1.2f,
                Mesh=new QuadMesh { Size=new(.16f,.11f) },CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,MaterialOverride=new StandardMaterial3D { AlbedoColor=new("e6b13a"),BillboardMode=BaseMaterial3D.BillboardModeEnum.Particles,CullMode=BaseMaterial3D.CullModeEnum.Disabled,Roughness=1 } });
        var mission=new FawnMission { Name="PlaceMission" };root.AddChild(mission);mission.BuildParts();
    }
}
