using System;
using System.Linq;
using System.Collections.Generic;
using Godot;

namespace Mori;

internal static partial class WindfallMeadow
{
    internal static readonly Vector2 Pond=new(13,3);
    internal static readonly Vector2 PondRadii=new(4.9f,3.7f);
    internal static readonly Rect2 Bounds=new(-100,-80,200,160);
    internal const float WaterLevel=.055f;
    // Quiet landmarks only: no collectible or mission behavior is attached to these places.
    internal static readonly Vector2[] ObservationSpots={new(-4,17),new(-8,6),new(6,9),new(20,9),new(-16,1),new(-21,-12),new(26,-12),new(1,-21),new(-62,13),new(-79,-24),new(-52,-54),new(28,-47),new(72,-42),new(72,49),new(-49,48),new(17,64)};
    internal static readonly NaturalWaterBody Water=new("MeadowWater",new Rect2(5,-71,76,132),WaterLevel,Height,Area:p=>PondDistance(p)<1.6f || WaterDistance(p)<1.7f,Surface:WaterSurface);
    private static readonly Vector2[][] Paths={
        NatureTerrain.SmoothPath(new(0,28),new(0,17),new(-5,8),new(-8,-2),new(-6,-12),new(2,-21),new(14,-22)),
        NatureTerrain.SmoothPath(new(-5,8),new(3,9),new(8,10),new(17,9),new(24,1),new(26,-12)),
        NatureTerrain.SmoothPath(new(-8,-2),new(-17,0),new(-24,5),new(-26,14),new(-18,19),new(-5,8)),
        NatureTerrain.SmoothPath(new(-26,14),new(-39,24),new(-62,13),new(-75,2),new(-80,-20),new(-68,-38),new(-58,-48),new(-52,-54)),
        NatureTerrain.SmoothPath(new(-52,-54),new(-44,-59),new(-31,-65),new(-8,-68),new(17,-67),new(43,-68),new(65,-66),new(81,-55),new(78,-36),new(81,-11),new(76,17),new(72,49)),
        NatureTerrain.SmoothPath(new(-24,5),new(-38,-5),new(-50,-20),new(-62,-23),new(-79,-24)),
        NatureTerrain.SmoothPath(new(1,-21),new(11,-32),new(24,-38),new(28,-47),new(23,-56),new(17,-67)),
        NatureTerrain.SmoothPath(new(-62,13),new(-61,30),new(-49,48),new(-25,53),new(-2,58),new(17,64),new(43,66),new(61,61),new(72,49)),
        NatureTerrain.SmoothPath(new(0,25),new(-9,35),new(-14,47),new(-25,53)),
        NatureTerrain.SmoothPath(new(72,49),new(84,39),new(82,26),new(76,17)),
        NatureTerrain.SmoothPath(new(81,-55),new(75,-52),new(72,-42)),
        NatureTerrain.SmoothPath(new(24,1),new(28,9),new(32,13)),
        NatureTerrain.SmoothPath(new(81,-11),new(69,-4),new(58,7),new(50,12))
    };
    private static readonly TrailIndex Trails=new(Paths);
    private static readonly float[,] Ground=BuildGround();
    private static readonly Vector2[] Clearings={new(-62,13),new(-49,48),new(72,-42),new(72,49),new(17,64)};
    private static readonly Vector2[] OuterForest={new(-48,16),new(-62,24),new(-76,12),new(-81,-3),new(-69,-8),new(-49,-13),
        new(-68,45),new(-82,35),new(-44,59),new(-23,66),new(82,-22),new(87,-4),new(67,22),new(83,28),new(89,53),new(37,55),new(19,-54)};
    private static readonly Vector2[] ForestCenters={new(-27,4),new(-21,-12),new(-30,18),new(27,17),new(28,-15)};
    internal static float PondDistance(Vector2 at)
    {
        var p=(at-Pond)/PondRadii; float a=Mathf.Atan2(p.Y,p.X);
        return p.Length()/(1+.065f*Mathf.Sin(a*3+.6f)+.04f*Mathf.Sin(a*5));
    }
    private static float CoreHeight(float x,float z)
    {
        float hill=4.4f*Mathf.Exp(-((x+23)*(x+23)+(z+13)*(z+13))/155)+
            3.2f*Mathf.Exp(-((x-26)*(x-26)+(z+14)*(z+14))/130)+
            1.1f*Mathf.Exp(-((x+25)*(x+25)+(z-17)*(z-17))/75);
        hill+=.10f*Mathf.Sin(x*.27f)*Mathf.Sin(z*.24f)+.035f*Mathf.Sin(x*.73f+z*.38f);
        float pool=1-Mathf.SmoothStep(.65f,1.4f,PondDistance(new(x,z)));
        hill=Mathf.Lerp(hill,-.245f,pool);
        float rim=(PondDistance(new(x,z))-1.38f)/.25f;
        hill+=.28f*Mathf.Exp(-rim*rim);
        float entrance=(1-Mathf.SmoothStep(3,8,Mathf.Abs(x)))*Mathf.SmoothStep(9,18,z);
        return Mathf.Lerp(hill,0,entrance);
    }
    private static float Mound(Vector2 p,Vector2 center,float rx,float rz)
    {
        var d=(p-center)/new Vector2(rx,rz);
        return Mathf.Exp(-d.LengthSquared());
    }

    internal static float WaterDistance(Vector2 p)
    {
        float center=42+6*Mathf.Sin((p.Y+7)*.064f)+3*Mathf.Sin(p.Y*.13f);
        float width=3.8f+1.4f*Mathf.Sin(p.Y*.12f+.5f);
        float river=Mathf.Sqrt(Mathf.Pow((p.X-center)/width,2)+Mathf.Pow(Mathf.Max(0,p.Y-46)/10,2)+Mathf.Pow(Mathf.Max(0,-p.Y-46)/9,2));
        var lake=(p-new Vector2(49,-47))/new Vector2(18,13);
        float angle=Mathf.Atan2(lake.Y,lake.X);
        return Mathf.Min(river,lake.Length()/(1+.09f*Mathf.Sin(angle*3)+.06f*Mathf.Cos(angle*5)));
    }

    private static float WaterSurface(Vector2 p)
    {
        if(p.X<24) return WaterLevel; // The old pond stays at its original elevation.
        return WaterLevel+.95f-.38f*Mathf.Clamp((p.Y+32)/8,0,1)
            -.36f*Mathf.Clamp((p.Y-2)/7,0,1)-.21f*Mathf.Clamp((p.Y-33)/9,0,1);
    }

    private static float[,] BuildGround()
    {
        var ground=new float[223,183];
        for(int x=0;x<ground.GetLength(0);x++) for(int z=0;z<ground.GetLength(1);z++)
            ground[x,z]=Relief(x-111,z-91);
        return ground;
    }

    internal static float Height(float x,float z)
    {
        if(x>=-111 && x<=111 && z>=-91 && z<=91 && x==Mathf.Floor(x) && z==Mathf.Floor(z))
            return Ground[(int)x+111,(int)z+91];
        return Relief(x,z);
    }

    private static float Relief(float x,float z)
    {
        Vector2 p=new(x,z);
        float broad=1.15f+.53f*Mathf.Sin(x*.106f+z*.04f)+.38f*Mathf.Cos(z*.12f-x*.055f);
        float highland=16*Mound(p,new(-53,-53),23,22)+8*Mound(p,new(-78,-35),17,26)+4*Mound(p,new(-27,-42),16,24);
        float terraces=3.5f*Mound(p,new(77,51),20,26)+2.7f*Mound(p,new(78,-37),17,28);
        float edge=Mathf.Max(Mathf.SmoothStep(89,108,Mathf.Abs(x)),Mathf.SmoothStep(69,88,Mathf.Abs(z)));
        float land=broad+highland+terraces+edge*(5+2*Mathf.Sin(x*.12f+z*.085f));
        float retain=(1-Mathf.SmoothStep(26,42,Mathf.Abs(x)))*(1-Mathf.SmoothStep(22,37,Mathf.Abs(z)));
        land=Mathf.Lerp(land,CoreHeight(x,z),retain);
        float bank=WaterDistance(p);
        float depth=.8f+.62f*Mathf.Sin(z*.081f)*Mathf.Sin(z*.081f)+1.6f*Mound(p,new(52,-47),13,11);
        if(bank>=2.2f)return land;
        float surface=WaterSurface(p);
        land+=Mathf.Max(0,surface+.2f-land)*(1-Mathf.SmoothStep(1.4f,2.2f,bank));
        float channel=surface+Mathf.Lerp(-depth,-.175f,Mathf.SmoothStep(.1f,.98f,bank));
        return Mathf.Lerp(channel,land,Mathf.SmoothStep(.85f,1.65f,bank));
    }

    private sealed class TrailIndex
    {
        private const int Cell=8;
        private readonly Dictionary<Vector2I,List<(Vector2 Start,Vector2 End)>> segments=new();
        private static Vector2I Key(Vector2 p)=>new(Mathf.FloorToInt(p.X/Cell),Mathf.FloorToInt(p.Y/Cell));
        internal TrailIndex(Vector2[][] paths)
        {
            foreach(var path in paths) for(int i=1;i<path.Length;i++)
            {
                var a=path[i-1]; var b=path[i];
                var min=Key(a.Min(b)-Vector2.One*4); var max=Key(a.Max(b)+Vector2.One*4);
                for(int x=min.X;x<=max.X;x++) for(int z=min.Y;z<=max.Y;z++)
                {
                    Vector2I cell=new(x,z);
                    if(!segments.TryGetValue(cell,out var list)) segments[cell]=list=new();
                    list.Add((a,b));
                }
            }
        }
        internal float Distance(Vector2 p)
        {
            if(!segments.TryGetValue(Key(p),out var list)) return 4;
            float d=16;
            foreach(var (a,b) in list)
            {
                var delta=b-a;
                float t=Mathf.Clamp((p-a).Dot(delta)/Mathf.Max(.0001f,delta.LengthSquared()),0,1);
                d=Mathf.Min(d,p.DistanceSquaredTo(a+delta*t));
            }
            return Mathf.Sqrt(d);
        }
    }

    // Where the trees of this visit stand; the map draws them.
    private static readonly List<(Vector2 At,float Size)> trees=new();
    // Where the crowns keep the rain off, and from which height down.
    internal static readonly List<(Vector3 At,float Radius)> Crowns=new();
    internal static IReadOnlyList<(Vector2 At,float Size)> Trees=>trees;
    // Trunks and rocks a Pet can hide behind.
    private static readonly List<(Vector2 At,float Radius)> covers=new();
    internal static IReadOnlyList<(Vector2 At,float Radius)> Covers=>covers;
    internal static float ForestCover(Vector2 p)
    {
        float cover=0;
        foreach(var c in ForestCenters) cover=Mathf.Max(cover,Mound(p,c,9,9));
        foreach(var c in OuterForest) cover=Mathf.Max(cover,Mound(p,c,13,11));
        return cover;
    }
    internal static IReadOnlyList<Vector2[]> Trail=>Paths;
    internal static bool DryLand(Vector2 p)=>PondDistance(p)>1.7f && WaterDistance(p)>1.8f && Water.Depth(p)<=0;
    internal static bool Wet(Vector3 p)=>Water.Contains(p);
    internal static float RouteDistance(Vector2 p)=>Trails.Distance(p);
    internal static void Build(Node3D root)
    {
        var rng=new RandomNumberGenerator { Seed=386271 };
        trees.Clear();covers.Clear();Crowns.Clear();
        var footprint=new Rect2I(-110,-90,220,180);
        var ground=NatureTerrain.CreateMaterial(p=>new Color(
            1-Mathf.SmoothStep(.72f,1.72f,RouteDistance(p)+Mathf.Sin(p.X*3+p.Y)*.12f),
            ForestCover(p),Mathf.Max(Mound(p,new(22,-22),8,8),.84f*Mound(p,new(-53,-52),20,18)),
            Mathf.Max(1-Mathf.SmoothStep(1,1.7f,PondDistance(p)),1-Mathf.SmoothStep(.99f,1.37f,WaterDistance(p)))),
            footprint,new(512,416));
        MeadowWeather.Ground=ground as ShaderMaterial;MeadowWeather.Ground!.SetShaderParameter("pools",ImageTexture.CreateFromImage(MeadowPuddles.Mask(footprint)));
        for(int x=-110;x<110;x+=20) for(int z=-90;z<90;z+=20)
            NatureTerrain.BuildTile(root,Height,new(x,z,20,20),ground,$"MeadowTerrain_{x}_{z}");
        WaterArt.Build(root,Water);
        var models=new NatureModels(root,24);
        var collisionCells=new Dictionary<Vector2I,StaticBody3D>();
        void AddObstacle(Shape3D shape,Transform3D transform)
        {
            var p=transform.Origin;
            Vector2I key=new(Mathf.FloorToInt(p.X/20),Mathf.FloorToInt(p.Z/20));
            if(!collisionCells.TryGetValue(key,out var body))
            {
                body=new StaticBody3D { Name=$"MeadowObstacles_{key.X}_{key.Y}" };
                body.SetMeta("no_step",true);
                collisionCells.Add(key,body);
            }
            body.AddChild(new CollisionShape3D { Shape=shape,Transform=transform });
        }
        var bark=GardenArt.Material(new("544a38")); var stone=NatureModels.StoneMaterial();
        var treeMeshes=Enumerable.Range(0,9).Select(i=>NatureModels.Tree(i/3,910+i)).ToArray();
        var leafMaterials=new Material[]{NatureModels.Foliage(new("526d3d")),NatureModels.Foliage(new("3f6041")),NatureModels.Foliage(new("698047"))};
        var positions=new List<Vector2>();
        var occupied=new List<(Vector2 Position,float Radius)>();
        var ruinsFootprint=new Rect2(76,47,10,12);
        void Tree(Vector2 p,int type,float scale,bool solid=true)
        {
            if(ruinsFootprint.HasPoint(p) || RouteDistance(p)<2.5f || PondDistance(p)<1.45f || WaterDistance(p)<1.27f || Clearings.Any(c=>c.DistanceSquaredTo(p)<30) || positions.Any(other=>other.DistanceSquaredTo(p)<7.84f)) return;
            int variant=type*3+rng.RandiRange(0,2); var mesh=treeMeshes[variant];
            float yaw=rng.Randf()*Mathf.Tau;
            var at=new Vector3(p.X,Water.Bed(p.X,p.Y),p.Y);
            var basis=Basis.FromEuler(new(rng.RandfRange(-.035f,.035f),yaw,rng.RandfRange(-.045f,.045f))).Scaled(Vector3.One*scale);
            // Reserve the original sample and consume its variation even if this site needs the space.
            positions.Add(p);
            if(MeadowObstacles.Reserved(p,.9f) || MeadowDiscoveries.Reserved(p,type==2 ? .6f : 1) || BerryBush.Reserved(p,type==2 ? .5f : .8f) || Campfire.Reserved(p,type==2 ? .3f : 1) || ExpeditionSite.Reserved(p,type==2 ? .3f : 1))return;
            models.Instance($"TreeWood{variant}",mesh.Trunk,bark,new(basis,at));
            models.Instance($"TreeLeaves{variant}",mesh.Crown,leafMaterials[type],new(basis,at));
            occupied.Add((p,scale));trees.Add((p,scale));{var crown=new Transform3D(basis,at)*mesh.Crown.GetAabb();Crowns.Add((new(crown.GetCenter().X,crown.Position.Y+crown.Size.Y*.42f,crown.GetCenter().Z),(crown.Size.X+crown.Size.Z)*.23f));}
            if(!solid)return;
            covers.Add((p,(type==2 ? .18f : .43f)*scale));
            AddObstacle(new CapsuleShape3D { Radius=(type==2 ? .18f : .43f)*scale,Height=(type==2 ? 3 : 5.5f)*scale },
                new(Basis.Identity,at+Vector3.Up*(type==2 ? 1.4f : 2.4f)*scale));
        }
        foreach(var p in new[]{new Vector2(-12,16),new Vector2(11,18),new Vector2(-17,7),new Vector2(23,7),new Vector2(5,-12)}) Tree(p,0,1.05f);
        foreach(var center in ForestCenters)
            for(int i=0;i<11;i++)
            {
                float angle=rng.Randf()*Mathf.Tau,radius=Mathf.Sqrt(rng.Randf())*7;
                var p=center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                if(Mathf.Abs(p.X)>35 || Mathf.Abs(p.Y)>27) continue;
                Tree(p,i%5==0 ? 2 : i%3==0 ? 1 : 0,rng.RandfRange(.84f,1.22f));
            }
        foreach(var center in OuterForest)
            for(int i=0;i<25;i++)
            {
                float angle=rng.Randf()*Mathf.Tau,radius=Mathf.Sqrt(rng.Randf())*13;
                var p=center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                if(Bounds.HasPoint(p)) Tree(p,i%5==0 ? 2 : i%3==0 ? 1 : 0,rng.RandfRange(.79f,1.28f));
            }
        // Irregular outcrops anchor the north ridge; other edges disappear into wooded slopes.
        var rocks=Enumerable.Range(0,5).Select(i=>NatureModels.Rock(151+i)).ToArray();
        var rockShapes=rocks.Select(mesh=>mesh.CreateConvexShape()).ToArray();
        void Rock(Vector2 p,Vector3 size,int variant,bool solid=true)
        {
            var at=new Vector3(p.X,Water.Bed(p.X,p.Y)+size.Y*.34f,p.Y);
            var basis=Basis.FromEuler(new(.08f,rng.Randf()*Mathf.Tau,.12f)).Scaled(size);
            if(MeadowObstacles.Reserved(p,Mathf.Max(size.X,size.Z)) || MeadowDiscoveries.Reserved(p,Mathf.Max(size.X,size.Z)) || BerryBush.Reserved(p,Mathf.Max(size.X,size.Z)) || Campfire.Reserved(p,Mathf.Max(size.X,size.Z)) || ExpeditionSite.Reserved(p,Mathf.Max(size.X,size.Z)))return;
            models.Instance($"MeadowRocks{variant}",rocks[variant],stone,new(basis,at));
            if(!solid) return;
            occupied.Add((p,Mathf.Max(size.X,size.Z)*1.15f));if(size.Y>.8f && Mathf.Max(size.X,size.Z)<2.6f)covers.Add((p,Mathf.Max(size.X,size.Z)*.55f));
            var shape=new ConvexPolygonShape3D { Points=rockShapes[variant].Points.Select(point=>basis*point).ToArray() };
            AddObstacle(shape,new(Basis.Identity,at));
        }
        foreach(var center in new[]{new Vector2(-59,-43),new Vector2(-74,-42),new Vector2(-41,-49),
            new Vector2(-63,-62),new Vector2(-88,-30),new Vector2(29,14),new Vector2(54,15),new Vector2(85,54)})
            for(int i=0;i<6;i++)
            {
                var p=center+new Vector2(rng.RandfRange(-5,5),rng.RandfRange(-4,4));
                if(RouteDistance(p)<4 || WaterDistance(p)<=1.15f)continue;
                var size=new Vector3(rng.RandfRange(2.2f,4.3f),rng.RandfRange(1.5f,4.8f),rng.RandfRange(2,4));
                float clearance=Mathf.Max(size.X,size.Z)+.5f;
                if(!ruinsFootprint.Grow(clearance).HasPoint(p) && !positions.Any(tree=>tree.DistanceSquaredTo(p)<clearance*clearance))
                    Rock(p,size,i%5);
            }
        // Low remnants leave the interior and both approaches open for a future site.
        var masonry=new BoxMesh();
        foreach(var (x,z,width,length,height) in new (float,float,float,float,float)[]{
            (79,53,1.25f,3.2f,.77f),(79,56,1.25f,2.5f,1.15f),(81,57,2.65f,1.25f,.68f),
            (84,57,1.85f,1.25f,.92f),(85,54,1.2f,2f,.51f),(82,49,2.3f,1.2f,.46f)})
        {
            var size=new Vector3(width,height,length);
            var at=new Vector3(x,Water.Bed(x,z)+height*.32f,z);
            models.Instance("FoundationStone",masonry,stone,new(Basis.Identity.Scaled(size),at));
            AddObstacle(new BoxShape3D { Size=size },new(Basis.Identity,at));
        }
        foreach(var p in new[]{new Vector2(22,-17),new Vector2(25,-21),new Vector2(17,-22),new Vector2(-22,-5),new Vector2(18,3),new Vector2(9,0),new Vector2(-13,13)})
            if(RouteDistance(p)>2.2f) Rock(p,new(rng.RandfRange(.7f,1.6f),rng.RandfRange(.5f,1.3f),rng.RandfRange(.8f,1.5f)),rng.RandiRange(0,4));
        MeadowDiscoveries.Build(root);BerryBush.Build(root);Campfire.Build(root);MeadowAir.Build(root);MeadowRainfall.Build(root);MeadowPuddles.Build(root);MeadowLeaves.Build(root);MeadowGrass.Build(root,MeadowWeather.Ground!);
        foreach(var camp in Campfire.Places)occupied.Add((camp.At,2.5f));
        foreach(var bush in BerryBush.Places)occupied.Add((bush.At,1.2f));
        foreach(var gate in ExpeditionSite.MeadowGates)occupied.Add((gate.At,2.4f));
        occupied.Add((FoxfireMission.Gate,5));
        foreach(var discovery in root.GetChildren().OfType<DiscoveryInterest>())
            occupied.Add((new(discovery.Position.X,discovery.Position.Z),1.75f));
        DressHabitats(models,ForestCover,occupied,positions,ruinsFootprint,AddObstacle,bark,stone);
        MeadowObstacles.Build(root,models,AddObstacle,bark,stone);
        foreach(var body in collisionCells.Values)root.AddChild(body);
        models.Flush();
        GreenhouseArt.MeadowEntrance(root);
        var lights=new FoxfireMission { Name="PlaceMission" };root.AddChild(lights);lights.BuildParts();
        foreach(var (p,size) in new[]{(new Vector3(-101,17,0),new Vector3(2,40,164)),(new Vector3(101,17,0),new Vector3(2,40,164)),
            (new Vector3(0,17,-81),new Vector3(204,40,2)),(new Vector3(0,17,81),new Vector3(204,40,2))})
        {
            var boundary=new StaticBody3D { Name="MeadowBoundary",Position=p }; boundary.SetMeta("no_step",true);
            boundary.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=size } }); root.AddChild(boundary);
        }
    }
}
