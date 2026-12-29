using System;
using System.Linq;
using Godot;
using NVector3=System.Numerics.Vector3;

namespace Mori;

internal static class StadiumRaceArt
{
    internal static Vector3 V(NVector3 v)=>new(v.X,v.Y,v.Z);
    internal static MeshInstance3D Surface(Node3D root,SurfaceTool tool,Color tint,bool collision=true)
    {
        tool.GenerateNormals();var node=GardenArt.Shape(root,tool.Commit(),Vector3.Zero,Vector3.One,tint);
        var material=GardenArt.Material(tint);material.VertexColorUseAsAlbedo=true;material.CullMode=BaseMaterial3D.CullModeEnum.Disabled;node.MaterialOverride=material;
        if(collision)node.CreateTrimeshCollision();return node;
    }
    private static void Quad(SurfaceTool s,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color)
    {foreach(var p in new[]{a,b,c,b,d,c}){s.SetColor(color*(.96f+.04f*Mathf.Sin(p.X*.7f+p.Z*.55f)));s.AddVertex(p);}}
    // How each course looks: grass tint, rock tint, how close and high the valley sides rise.
    private readonly record struct Look(Color Grass,Color Rock,float WallFrom,float WallTo,float WallHeight,int Trees,bool Palms,bool Mushrooms);
    private static Look Style(RaceCourse course)=>course.Key switch
    {
        "crab-pool"=>new(new("e8f2d2"),new("b9a587"),18,58,8,150,true,false),
        "block-canyon"=>new(new("d9e0b8"),new("9c7a5e"),9,34,17,70,false,false),
        "mushroom-forest"=>new(new("c8dcb0"),new("857a6a"),16,56,10,260,false,true),
        _=>new(new("dcefc4"),new("8d8a78"),15,55,11,220,false,false)
    };
    private static readonly FastNoiseLite relief=new(){Seed=7781,Frequency=.035f};
    private static readonly System.Collections.Generic.Dictionary<RaceCourse,(float X,float Z,float Y)[]> ground=new();
    // Ground route points of a course (never the flight line in the air), in plan.
    private static (float X,float Z,float Y)[] Ground(RaceCourse course)
    {
        if(!ground.TryGetValue(course,out var points))
            ground[course]=points=course.Samples.Where(s=>s.Point.Surface!=RaceSurface.Fly).Select(s=>(s.Point.Position.X,s.Point.Position.Z,s.Point.Position.Y)).ToArray();
        return points;
    }
    // The crab pool's water surface: under the dry shore at both ends (terrain there is about -.035,
    // the running track .015 above it), so the water's edge always meets land instead of hanging in the air.
    internal const float PoolLevel=-.08f;
    private static bool InPoolBasin(RaceCourse course,float z)=>course.Key=="crab-pool" && z>6 && z<50;
    internal static float TerrainHeight(RaceCourse course,float x,float z)
    {
        // Nearest ground route point in plan, so ground under a curving lane matches that lane's road height.
        var points=Ground(course);float best=float.MaxValue;(float X,float Z,float Y) closest=points[0];
        foreach(var p in points){float d=(p.X-x)*(p.X-x)+(p.Z-z)*(p.Z-z);if(d<best){best=d;closest=p;}}
        float y=closest.Y-.035f,across=Mathf.Abs(x-closest.X);
        // The crab pool's basin and the stream between the stumps (their banks shelve, not step).
        if(InPoolBasin(course,z))y=Mathf.Lerp(-.48f,y,Mathf.SmoothStep(5.2f,7.6f,across));
        if(course.Key=="stump-valley")
        {
            // A winding stream bed between the stumps, with shelving banks.
            float bed=1-Mathf.SmoothStep(4.6f,6.6f,Mathf.Abs(z-24.6f-Mathf.Sin(x*.13f)*1.8f));
            // Between the stumps, around the racing lanes, the bed keeps its full depth right up to both
            // stumps (the swim and the fallback climb happen there); the winding banks start further out.
            if(z>18.1f && z<31)bed=Mathf.Max(bed,1-Mathf.SmoothStep(7,11,across));
            y=Mathf.Lerp(y,-.55f,bed);
        }
        float edge=Mathf.SmoothStep(3.5f,15,across);
        y+=edge*(1.2f+Mathf.Sin(z*.24f+x*.4f)*.5f);
        // Beyond the trackside banks the land rises into the valley's sides (hills, then rock), which
        // close the course in instead of leaving it on a platform in empty space. Ends close in too.
        var look=Style(course);float n=relief.GetNoise2D(x,z),broad=relief.GetNoise2D(x*.31f+40,z*.31f-17);
        float side=Mathf.SmoothStep(look.WallFrom,look.WallTo,across+n*4);
        float ends=Mathf.SmoothStep(-6,-34,z)+Mathf.SmoothStep(course.Anchors[^1].Z+12,course.Anchors[^1].Z+40,z);
        return y+(side+ends*.8f)*look.WallHeight*(1+.35f*broad)+Mathf.Max(0,side-.6f)*n*5;
    }
    private static float[] Lines(params (float From,float To,float Step)[] spans)
    {
        var lines=new System.Collections.Generic.List<float>();
        foreach(var (from,to,step) in spans)for(float v=from;v<to-.001f;v+=step)if(lines.Count==0 || v>lines[^1]+.001f)lines.Add(v);
        lines.Add(spans[^1].To);return lines.ToArray();
    }
    internal static void Build(Node3D root,RaceCourse course)
    {
        var look=Style(course);
        // One rectilinear grid (no cracks between fine and coarse parts): half-metre rows along the course
        // so a hill's chord never rises above the road, coarser out on the valley sides.
        float zEnd=course.Anchors[^1].Z+14;
        var xs=Lines((-120,-26,6),(-26,26,2),(26,120,6));
        var zs=Lines((-80,-8,4),(-8,zEnd,.5f),(zEnd,zEnd+80,4));
        var heights=new float[xs.Length,zs.Length];
        for(int i=0;i<xs.Length;i++)for(int j=0;j<zs.Length;j++)heights[i,j]=TerrainHeight(course,xs[i],zs[j]);
        var terrain=new SurfaceTool();terrain.Begin(Mesh.PrimitiveType.Triangles);
        Color Weights(int i,int j)
        {
            float slope=0;
            if(i>0 && i<xs.Length-1)slope=Mathf.Max(slope,Mathf.Abs(heights[i+1,j]-heights[i-1,j])/(xs[i+1]-xs[i-1]));
            if(j>0 && j<zs.Length-1)slope=Mathf.Max(slope,Mathf.Abs(heights[i,j+1]-heights[i,j-1])/(zs[j+1]-zs[j-1]));
            var near=Ground(course).MinBy(p=>(p.X-xs[i])*(p.X-xs[i])+(p.Z-zs[j])*(p.Z-zs[j]));float across=Mathf.Abs(xs[i]-near.X);
            float path=1-Mathf.SmoothStep(2.9f,4.6f,across);
            float rock=Mathf.SmoothStep(.75f,1.25f,slope);
            float sand=heights[i,j]<.12f && (course.Key=="crab-pool" || course.Key=="stump-valley") ? 1-Mathf.SmoothStep(-.05f,.12f,heights[i,j]) : 0;
            return new(path*(1-rock),rock,sand*(1-rock));
        }
        for(int i=0;i+1<xs.Length;i++)for(int j=0;j+1<zs.Length;j++)
        {
            void Vertex(int a,int b){terrain.SetColor(Weights(a,b));terrain.AddVertex(new(xs[a],heights[a,b],zs[b]));}
            Vertex(i,j);Vertex(i+1,j);Vertex(i,j+1);Vertex(i+1,j);Vertex(i+1,j+1);Vertex(i,j+1);
        }
        terrain.GenerateNormals();
        var land=new MeshInstance3D{Name="RaceValley",Mesh=terrain.Commit(),MaterialOverride=GardenSurfaceMaterials.Terrain(look.Grass,look.Rock)};
        root.AddChild(land);land.CreateTrimeshCollision();
        var road=new SurfaceTool();road.Begin(Mesh.PrimitiveType.Triangles);
        var walls=new SurfaceTool();walls.Begin(Mesh.PrimitiveType.Triangles);bool hasWalls=false;
        var water=new SurfaceTool();water.Begin(Mesh.PrimitiveType.Triangles);bool hasWater=false;
        for(int i=1;i<course.Samples.Count;i++)
        {
            var a=course.Samples[i-1];var b=course.Samples[i];var type=b.Point.Surface;
            if(type==RaceSurface.Fly)continue;
            Vector3 Edge(float distance,float side)=>V(course.Position(distance,side*RaceCourse.Width*.5f,null))+Vector3.Up*.015f;
            var al=Edge(a.Distance,-1);var ar=Edge(a.Distance,1);var bl=Edge(b.Distance,-1);var br=Edge(b.Distance,1);
            // Water fills the whole basin (also over the shore ramps, which run down into it), not only the
            // swim samples: a sheet cut off at the first swim sample hung over the dug-out basin.
            if(type==RaceSurface.Swim || InPoolBasin(course,a.Point.Position.Z) && InPoolBasin(course,b.Point.Position.Z))
            {
                var sideways=(ar-al).Normalized();var wl=al-sideways*5;var wr=ar+sideways*5;var vl=bl-sideways*5;var vr=br+sideways*5;
                wl.Y=wr.Y=vl.Y=vr.Y=PoolLevel;Quad(water,wl,wr,vl,vr,Colors.White);hasWater=true;
            }
            if(type==RaceSurface.Power){Quad(walls,al,ar,bl,br,Colors.White);hasWalls=true;}
            else if(type!=RaceSurface.Swim)Quad(road,al,ar,bl,br,new(1,0,0));
        }
        // The running track: packed earth (the same earth as the garden's trails).
        road.GenerateNormals();var track=new MeshInstance3D{Name="RaceTrack",Mesh=road.Commit(),MaterialOverride=GardenSurfaceMaterials.Terrain(look.Grass,look.Rock)};
        root.AddChild(track);track.CreateTrimeshCollision();
        if(hasWalls){var wall=Surface(root,walls,new("8f8d78"));wall.MaterialOverride=new ShaderMaterial{Shader=new Shader{Code="""
            shader_type spatial;
            render_mode cull_disabled;
            varying vec3 at;
            void vertex(){at=VERTEX;}
            void fragment(){float layers=sin(at.y*17.0+sin(at.x*2.5)*1.5)*.025;float cells=sin(at.x*31.0+at.y*19.0)*sin(at.y*29.0)*.015;float cracks=smoothstep(.95,1.0,sin(at.x*3.2+sin(at.y*1.7)))*.09;
                // Climbing face: weathered stone with darker hand-hold ledges every half metre.
                float holds=smoothstep(.86,.97,sin(at.y*12.6+sin(at.x*4.0)*.8))*.10;
                ALBEDO=vec3(.52,.44,.34)+layers+cells-cracks-holds;ROUGHNESS=.95;}
            """}};}
        if(hasWater){var liquid=Surface(root,water,Colors.White,false);liquid.MaterialOverride=WaterArt.Material();}
        if(course.Key=="stump-valley")
        {
            // A stream across the whole valley floor; the terrain's own banks give it its shoreline.
            var stream=GardenArt.Shape(root,new PlaneMesh{Size=new(70,13)},new(.5f,-.08f,24.6f),Vector3.One,Colors.White);stream.MaterialOverride=WaterArt.Material();
            foreach(var point in new[]{course.Anchors[2],course.Anchors[3]})
            {
                var p=V(point);var stump=GardenArt.Cylinder(root,new(p.X,p.Y*.5f-.04f,p.Z),3.05f,p.Y+.1f,new("795c3f"));stump.CreateConvexCollision();
                stump.MaterialOverride=GardenSurfaceMaterials.Bark;
                GardenArt.Cylinder(root,p+Vector3.Down*.025f,3.05f,.05f,new("c2a67b"));
                for(int ring=0;ring<5;ring++)GardenArt.Shape(root,new TorusMesh{InnerRadius=.5f+ring*.43f,OuterRadius=.52f+ring*.43f},p+Vector3.Up*.007f,Vector3.One,new("9d7c56"));
                // The rim where flights leave (first stump) and land (second): a pale band, so the edge reads.
                GardenArt.Shape(root,new TorusMesh{InnerRadius=2.9f,OuterRadius=3.04f,Rings=48,RingSegments=6},p+Vector3.Up*.008f,new(1,.18f,1),new(point==course.Anchors[2] ? "e8cf86" : "e4dcc6"));
                // Roots spreading into the ground, so the stump stands in the valley instead of on it.
                for(int r=0;r<7;r++){float a=r*Mathf.Tau/7+.3f;var rootAt=p*new Vector3(1,0,1)+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*3.15f;
                    var limb=GardenArt.Shape(root,new CylinderMesh{TopRadius=.18f,BottomRadius=.42f,Height=1.6f,RadialSegments=7},rootAt+Vector3.Up*.25f,Vector3.One,new("6d523a"));
                    limb.MaterialOverride=GardenSurfaceMaterials.Bark;limb.Rotation=new(0,-a,1.15f);}
            }
        }
        SectionMarkers(root,course);
        Decorate(root,course);Gate(root,V(course.Anchors[0]),false);Gate(root,V(course.Anchors[^1]),true);Podium(root,V(course.Anchors[^1])+new Vector3(0,0,5));
        // Distant valleys, forests and clouds shared with the garden (FIX.1), lit by the same day cycle.
        GardenHorizon.Build(root);
    }
    // Each obstacle section is announced at its start by a pair of flags in its colour and a sign:
    // blue water (swim), orange stone (climb), yellow sky (fly).
    private static void SectionMarkers(Node3D root,RaceCourse course)
    {
        float start=0;
        for(int i=0;i<course.Surfaces.Length;i++)
        {
            var surface=course.Surfaces[i];
            if(surface is RaceSurface.Swim or RaceSurface.Power or RaceSurface.Fly && (i==0 || course.Surfaces[i-1]!=surface))
            {
                var (color,word)=surface switch{RaceSurface.Swim=>(new Color("4f9fd8"),"SWIM"),RaceSurface.Power=>(new Color("e0703a"),"CLIMB"),_=>(new Color("f2c94c"),"FLY")};
                float at=Mathf.Max(0,start-(surface==RaceSurface.Power ? .9f : 1.6f));
                foreach(int side in new[]{-1,1})
                {
                    var foot=V(course.Position(at,side*(RaceCourse.Width*.5f+.7f),null));foot.Y=surface==RaceSurface.Fly ? V(course.Anchors[i]).Y : TerrainHeight(course,foot.X,foot.Z);
                    GardenArt.Cylinder(root,foot+Vector3.Up*1.05f,.05f,2.1f,new("e8e1cc"));
                    // A pennant hanging from the pole, outward from the course.
                    GardenArt.Shape(root,new BoxMesh(),foot+new Vector3(side*.36f,1.82f,0),new(.68f,.42f,.03f),color);
                    if(side>0)Lettering(root,word,foot+new Vector3(0,2.3f,0),color.Darkened(.25f),false,.006f);
                }
            }
            start+=course.Lengths[i];
        }
    }
    private static void Decorate(Node3D root,RaceCourse course)
    {
        var look=Style(course);var random=new Random(451+course.Key.Length);var batch=new NatureModels(root,24);
        var leaves=NatureModels.Foliage(course.Key=="block-canyon" ? new("7b9a4f") : new("55904c"));var wood=GardenSurfaceMaterials.Bark;
        var trees=new[]{NatureModels.Tree(0,154),NatureModels.Tree(2,211),NatureModels.Tree(1,377)};var palm=NatureModels.Palm(23);
        var stone=NatureModels.StoneMaterial();var grassTuft=NatureModels.Understory(0);var shrub=NatureModels.Understory(2);var flowers=NatureModels.Understory(3);
        var grassLeaves=NatureModels.Foliage(look.Grass.Lerp(new("6fa257"),.6f));var flowerLeaves=NatureModels.Foliage(new("e9c6d6"));
        float Clearance(float x,float z){var g=Ground(course);float best=float.MaxValue;foreach(var p in g)best=Mathf.Min(best,(p.X-x)*(p.X-x)+(p.Z-z)*(p.Z-z));return Mathf.Sqrt(best);}
        float Slope(float x,float z)=>Mathf.Abs(TerrainHeight(course,x+1,z)-TerrainHeight(course,x-1,z))*.5f+Mathf.Abs(TerrainHeight(course,x,z+1)-TerrainHeight(course,x,z-1))*.5f;
        bool Wet(float x,float z)=>course.Key=="stump-valley" && z>17 && z<32 && TerrainHeight(course,x,z)<.05f || course.Key=="crab-pool" && TerrainHeight(course,x,z)<.04f;
        float zMax=course.Anchors[^1].Z+40;
        // Woods on the valley floor and lower slopes, thinning out higher up (clumped by noise).
        for(int i=0,placed=0;i<look.Trees*8 && placed<look.Trees;i++)
        {
            float x=(float)(random.NextDouble()*2-1)*70,z=-30+(float)random.NextDouble()*(zMax+30);
            float clear=Clearance(x,z);if(clear<6.5f || Wet(x,z) || Slope(x,z)>.8f)continue;
            if(relief.GetNoise2D(x*1.7f,z*1.7f)<-.15f+clear*.004f)continue;
            float y=TerrainHeight(course,x,z);float scale=.7f+(float)random.NextDouble()*.7f;
            var pose=new Transform3D(Basis.FromEuler(new(0,(float)random.NextDouble()*Mathf.Tau,0)).Scaled(Vector3.One*scale),new(x,y-.05f,z));
            if(look.Palms && random.NextDouble()<.55){batch.Instance("RacePalmTrunks",palm.Trunk,GardenSurfaceMaterials.PalmBark,pose);batch.Instance("RacePalmCrowns",palm.Crown,leaves,pose);}
            else{var t=trees[placed%trees.Length];batch.Instance("RaceTrunks"+placed%3,t.Trunk,wood,pose);batch.Instance("RaceCanopies"+placed%3,t.Crown,leaves,pose);}
            placed++;
        }
        // Rock outcrops on the valley sides, boulders along the banks (outside the racing lanes).
        for(int i=0;i<90;i++)
        {
            float x=(float)(random.NextDouble()*2-1)*80,z=-30+(float)random.NextDouble()*(zMax+30);float clear=Clearance(x,z);
            if(clear<5.2f || Wet(x,z) && clear<9)continue;
            float s=clear<12 ? .5f+(float)random.NextDouble()*.7f : 1.5f+(float)random.NextDouble()*3.5f;
            var pose=new Transform3D(Basis.FromEuler(new(0,(float)random.NextDouble()*Mathf.Tau,0)).Scaled(new(s*1.3f,s*.8f,s)),new(x,TerrainHeight(course,x,z)+s*.15f,z));
            batch.Instance("RaceRocks",NatureModels.Rock(i%5+20),stone.WithTint(look.Rock),pose);
        }
        // Grass tufts, shrubs and flowers along the track sides and water edges.
        for(int i=0;i<900;i++)
        {
            float x=(float)(random.NextDouble()*2-1)*28,z=-10+(float)random.NextDouble()*(zMax-20);float clear=Clearance(x,z);
            if(clear<3.4f || Wet(x,z) || Slope(x,z)>1.1f)continue;
            var pose=new Transform3D(Basis.FromEuler(new(0,(float)random.NextDouble()*Mathf.Tau,0)).Scaled(Vector3.One*(.8f+(float)random.NextDouble()*.9f)),new(x,TerrainHeight(course,x,z),z));
            int kind=i%9;
            if(kind<6)batch.Instance("RaceGrass",grassTuft,grassLeaves,pose);
            else if(kind<8)batch.Instance("RaceShrubs",shrub,leaves,pose);
            else batch.Instance("RaceFlowers",flowers,flowerLeaves,pose);
        }
        batch.Flush();
        if(look.Mushrooms)for(int i=0;i<40;i++)
        {
            float z=-2+i*1.7f;int side=i%2==0 ? -1 : 1;var near=Ground(course).MinBy(p=>Mathf.Abs(p.Z-z));
            float x=near.X+side*(4.2f+(float)random.NextDouble()*6);Mushroom(root,new(x,TerrainHeight(course,x,z),z),.7f+(float)random.NextDouble()*1.3f,i);
        }
        if(course.Key=="block-canyon")for(int side=-1;side<=1;side+=2)for(int i=0;i<13;i++)
        {
            // The canyon's own rock buttresses beside the course (solid, as before).
            float z=2+i*4.5f;float y=TerrainHeight(course,side*6,z);var cliff=GardenArt.Shape(root,NatureModels.Rock(i+67),new(side*6.8f,y+1.4f,z),new(3,2.6f,3),new(i%2==0 ? "a98168" : "b9967a"));
            cliff.MaterialOverride=NatureModels.StoneMaterial().WithTint(look.Rock);cliff.CreateConvexCollision();
        }
    }
    private static void Mushroom(Node3D root,Vector3 at,float scale,int variant)
    {
        GardenArt.Cylinder(root,at+Vector3.Up*scale*.65f,.15f*scale,scale*1.3f,new("d7cdb7"));
        GardenArt.Shape(root,new SphereMesh{Radius=.7f,Height=1.4f,RadialSegments=16,Rings=8},at+Vector3.Up*scale*1.3f,new(scale,scale*.38f,scale),new(variant%4==0 ? "b36aa5" : "c27875"));
        for(int i=0;i<6;i++){float a=i*Mathf.Tau/6;GardenArt.Shape(root,new SphereMesh{Radius=.055f,Height=.11f},at+new Vector3(Mathf.Cos(a)*.4f,1.54f,Mathf.Sin(a)*.4f)*scale,new Vector3(1,.35f,1)*scale,new("f3ddc0"));}
    }
    internal static void Lettering(Node3D root,string text,Vector3 at,Color color,bool back=false,float pixels=.0032f)
    {root.AddChild(new Label3D{Text=text,Position=at,Rotation=new(0,back ? Mathf.Pi : 0,0),FontSize=56,PixelSize=pixels,OutlineSize=0,Modulate=color});}
    internal static void Gate(Node3D root,Vector3 at,bool finish)
    {
        var gate=new Node3D{Position=at};root.AddChild(gate);
        foreach(int side in new[]{-1,1})GardenArt.Cylinder(gate,new(side*3.2f,1.1f,0),.12f,2.2f,new("b5b5a2"));
        GardenArt.Shape(gate,new BoxMesh(),new(0,2.2f,0),new(6.7f,.28f,.15f),new(finish ? "cfad65" : "94b9c0"));Lettering(gate,finish ? "FINISH" : "TAMAGOCHI RACE",new(0,2.2f,finish ? -.10f : .10f),GardenArt.Ink,finish);
        var colors=new[]{"e78785","ecb477","dfce78","9ebd7f","7fbfc1","83a8d4","b093c9","dba3c2"};
        if(!finish)for(int i=0;i<8;i++)
        {
            float x=(i-3.5f)*RaceCourse.LaneSpacing;
            GardenArt.Shape(gate,new BoxMesh(),new(x,.46f,-.62f),new(.49f,.90f,.10f),new(colors[i]));
            GardenArt.Shape(gate,new BoxMesh(),new(x,.012f,.12f),new(.51f,.025f,1.2f),new(colors[i]));Lettering(gate,(i+1).ToString(),new(x,.47f,-.54f),Colors.White);
        }
        else for(int i=0;i<16;i++)GardenArt.Shape(gate,new BoxMesh(),new((i%8-3.5f)*.62f,.012f,(i/8)*.35f),new(.62f,.025f,.35f),i%2==i/8 ? Colors.White : new("405553"));
    }
    internal static void Podium(Node3D root,Vector3 at)
    {
        var podium=new Node3D{Name="RacePodium",Position=at};root.AddChild(podium);
        GardenArt.Cylinder(podium,new(0,.015f,0),2.5f,.10f,new("b8b49a"));
        GardenArt.Shape(podium,new BoxMesh(),new(0,1.25f,1.1f),new(5.2f,2.6f,.16f),new("b8c6b4"));
        foreach(float x in new[]{-.85f,0,.85f}){var arch=GardenArt.Shape(podium,new TorusMesh{InnerRadius=.43f,OuterRadius=.48f,Rings=16,RingSegments=12},new(x,1.05f,.98f),new(1,1,1.35f),new("e4d7b0"));arch.Rotation=new(Mathf.Pi/2,0,0);}
        GardenArt.Shape(podium,new BoxMesh(),new(0,2.5f,1.0f),new(5.45f,.12f,.24f),new("cfb572"));
        for(int place=1;place<=3;place++)
        {
            float x=place==1 ? 0 : place==2 ? -.85f : .85f;float height=place==1 ? .8f : place==2 ? .48f : .28f;
            GardenArt.Cylinder(podium,new(x,height*.5f,0),.39f,height,new(place==1 ? "c7b36f" : place==2 ? "a0b2b0" : "b68c70"));Lettering(podium,place.ToString(),new(x,height*.5f,-.4f),Colors.White,true);
        }
        foreach(int side in new[]{-1,1}){GardenArt.Cylinder(podium,new(side*2.1f,1,0),.12f,2,new("d1bc85"));GardenArt.Shape(podium,new SphereMesh{Radius=.17f,Height=.34f},new(side*2.1f,2,0),Vector3.One,new("e6c874"));}
        Lettering(podium,"CONGRATULATIONS!",new(0,1.82f,.2f),GardenArt.Ink,true,.0045f);
    }
}
