using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Mori.VillageBuilder;

namespace Mori;

// The village: a square, an aqueduct and a few buildings of a people nobody remembers, a grove and a spring. The Pets
// came first and moved into the low corners; much later people found them there and began to mend the roofs.
internal static class VillageArt
{
    internal const float Width=VillagePlan.Radius,Depth=35.5f;
    internal static Vector3 Keep(Vector3 at)=>VillagePlan.Keep(at);
    private static readonly Vector2[][] Trails=
    {
        NatureTerrain.SmoothPath(new(0,35),new(0,28),new(.9f,21),new(-.3f,14),new(0,7)),NatureTerrain.SmoothPath(new(0,-6),new(-1.0f,-8),new(-1.6f,-10)),NatureTerrain.SmoothPath(new(1,-7),new(4.2f,-8),new(5.2f,-10)),
        NatureTerrain.SmoothPath(new(-6.5f,-1.4f),new(-9.6f,-2.5f),new(-12.3f,-4.2f)),NatureTerrain.SmoothPath(new(6.5f,-1),new(9.6f,-3.2f),new(12.2f,-5.6f)),NatureTerrain.SmoothPath(new(-5,4.6f),new(-9.5f,7),new(-14.2f,7.6f)),
        NatureTerrain.SmoothPath(new(6,3.2f),new(9.4f,5.2f),new(12.2f,6.4f)),NatureTerrain.SmoothPath(new(-13,10.4f),new(-14.4f,16),new(-17.4f,18.0f),new(-21.4f,18.4f)),NatureTerrain.SmoothPath(new(-14.4f,16.6f),new(-9,18.2f),new(-3.8f,16.2f),new(-.2f,14.2f)),
        NatureTerrain.SmoothPath(new(-7.6f,-3),new(-8.8f,-10),new(-10.6f,-15.4f)),NatureTerrain.SmoothPath(new(.4f,14),new(6,14.6f),new(11.4f,15.8f),new(18,15.4f),new(24.4f,15.4f)),NatureTerrain.SmoothPath(new(9.3f,15.0f),new(9.5f,16.4f),new(9.1f,17.6f)),NatureTerrain.SmoothPath(new(5.4f,-8.2f),new(10.4f,-13.4f),new(17.6f,-16.6f),new(24,-14.8f))
    };
    private static float Trail(Vector2 p)=>NatureTerrain.PathDistance(p,Trails);
    // Distance to the nearest wall or floor: nothing grows nearer than that.
    internal static float Built(Vector2 p)
    {
        static float Box(Transform3D t,Vector2 p,float x0,float x1,float z0,float z1){var l=t.AffineInverse()*new Vector3(p.X,0,p.Y);float dx=MathF.Max(MathF.Max(x0-l.X,l.X-x1),0),dz=MathF.Max(MathF.Max(z0-l.Z,l.Z-z1),0);return MathF.Sqrt(dx*dx+dz*dz);}
        float d=Box(VillagePlan.Hall,p,-7.9f,7.9f,-5.6f,7.1f);d=MathF.Min(d,MathF.Max(0,p.DistanceTo(new(VillagePlan.Tower.X,VillagePlan.Tower.Z))-4.9f));d=MathF.Min(d,Box(VillagePlan.Half,p,-4.9f,4.9f,-3.7f,3.7f));d=MathF.Min(d,Box(VillagePlan.OldWall,p,-6.8f,6.8f,-1.1f,1.5f));
        d=MathF.Min(d,Box(VillagePlan.Ruin,p,-3.4f,3.4f,-3,3));d=MathF.Min(d,Box(VillagePlan.Slab,p,-1.9f,2.1f,-1.3f,1.3f));d=MathF.Min(d,Box(VillagePlan.Workshop,p,-2.9f,4.6f,-2.3f,2.3f));d=MathF.Min(d,MathF.Max(0,p.DistanceTo(new(VillagePlan.GreatTree.X+1,VillagePlan.GreatTree.Z))-2.9f));
        d=MathF.Min(d,MathF.Max(0,p.DistanceTo(new(VillagePlan.Centre.Origin.X,VillagePlan.Centre.Origin.Z))-5.1f));d=MathF.Min(d,Box(VillagePlan.Centre,p,-11.4f,-3,-4.1f,2.5f));d=MathF.Min(d,Box(VillagePlan.Centre,p,-1.7f,1.7f,4,6.5f));
        return d;
    }
    private static float Clear(Vector2 p)=>MathF.Min(MathF.Min(Built(p),Trail(p)-.9f),MathF.Min(p.Length()-8.4f,p.DistanceTo(VillagePlan.Pool)-4.6f));

    internal static void Build(Node3D world)
    {
        VillageHomes.Lamps.Clear();
        var village=new Node3D{Name="TamagochiVillage"};world.AddChild(village);
        Ground(village);Plaza(village);Aqueduct(village);Spring(village);
        VillageHomes.Hall(village);VillageHomes.Tower(village);VillageHomes.Half(village);VillageHomes.OldWall(village);VillageHomes.Ruin(village);VillageHomes.Slab(village);VillageHomes.Roots(village);VillageHomes.Workshop(village);VillageCentre.Build(village);
        Plots(village);Gate(village);Growth(village);Edge(village);
        // Real trees with real fruit, close to where they sleep; fruit that waits on the low steps indoors.
        foreach(var (at,dwarf) in VillagePlan.Orchard)world.AddChild(new FruitTree{Position=new(at.X,0,at.Y),Rotation=new(0,at.X,0),Dwarf=dwarf});
        village.AddChild(new VillageLarder{Name="VillageLarder",Field=world});
        Toy(world,new ToyCar{Name="VillageBall",IsBeachBall=true},new(4.1f,.05f,18.9f));Toy(world,new ToyCar{Name="VillageRattle",IsRattle=true},VillagePlan.In(VillagePlan.Hall,-1.6f,-.9f)+Vector3.Up*.03f);Toy(world,new ToyCar{Name="VillageCar"},VillagePlan.Round(-.35f,1.5f)+Vector3.Up*.03f);Toy(world,new ToyCar{Name="VillageDrums",IsDrums=true},new(4.2f,.03f,4.4f));
        world.AddChild(new BuildingBlocks{Site=VillagePlan.In(VillagePlan.Hall,3.3f,.9f)});
        village.AddChild(new VillagePapers{Name="OfficePapers"});
        village.AddChild(new VillageWorks{Name="VillageWorks"});
        village.AddChild(new VillageCaretaker{Name="VillageCaretaker",Position=VillagePlan.Keeper,Rotation=new(0,-.9f,0)});
        village.AddChild(new VillageEvening{Name="VillageEvening"});
    }
    private static void Toy(Node3D world,ToyCar toy,Vector3 at){world.AddChild(toy);toy.Position=at;}

    private static void Ground(Node3D root)
    {
        float Dip(float x,float z)
        {
            // The floors lie exactly on the walking ground; the grass is taken away under them.
            var p=new Vector2(x,z);var h=p-new Vector2(VillagePlan.Hall.Origin.X,VillagePlan.Hall.Origin.Z);if(MathF.Abs(h.X)<7 && h.Y is >-4.8f and <5.4f)return .3f;
            if(p.DistanceTo(new(VillagePlan.Tower.X,VillagePlan.Tower.Z))<4)return .25f;var c=VillagePlan.Centre.AffineInverse()*new Vector3(x,0,z);if(new Vector2(c.X,c.Z).Length()<4.45f || c.X is >-10.95f and <-3 && c.Z is >-3.65f and <2.05f)return .25f;foreach(var (t,x0,x1,z1) in new[]{(VillagePlan.Half,4.2f,4.2f,3f),(VillagePlan.Ruin,2.7f,2.7f,2.4f)}){var l=t.AffineInverse()*new Vector3(x,0,z);if(l.X>-x0 && l.X<(t==VillagePlan.Half ? .4f : x1) && MathF.Abs(l.Z)<z1)return .12f;}
            return 0;
        }
        const int n=160;const float step=.5f,half=n*step*.5f;var at=new Vector3[(n+1)*(n+1)];var normal=new Vector3[at.Length];var paint=new Color[at.Length];var index=new List<int>();
        float High(float x,float z)
        {
            // Along the seam the fine grid follows the coarse one behind it.
            if(MathF.Abs(MathF.Abs(x)-half)<.01f){float a=MathF.Floor(z/4)*4;return Mathf.Lerp(VillagePlan.Water.Bed(x,a),VillagePlan.Water.Bed(x,a+4),(z-a)/4);}
            if(MathF.Abs(MathF.Abs(z)-half)<.01f){float a=MathF.Floor(x/4)*4;return Mathf.Lerp(VillagePlan.Water.Bed(a,z),VillagePlan.Water.Bed(a+4,z),(x-a)/4);}
            return VillagePlan.Water.Bed(x,z);
        }
        for(int j=0;j<=n;j++)for(int i=0;i<=n;i++)
        {
            float x=i*step-half,z=j*step-half;int k=j*(n+1)+i;var p=new Vector2(x,z);float h=High(x,z);at[k]=new(x,h-Dip(x,z),z);normal[k]=new Vector3(High(x-step,z)-High(x+step,z),2*step,High(x,z-step)-High(x,z+step)).Normalized();
            float wave=.22f*MathF.Sin(x*1.7f+z*.9f)+.16f*MathF.Sin(x*.8f-z*2.1f),path=1-Mathf.SmoothStep(.55f,1.55f,Trail(p)+wave);
            foreach(var (place,inner,outer) in new[]{(new Vector2(-14.2f,7.4f),.6f,3.2f),(new(-21.8f,18.4f),.4f,2.2f),(new(-6.2f,13.6f),.3f,2.0f),(new(4.1f,18.9f),.6f,3.0f),(new(8.9f,16.6f),.6f,2.4f),(new(0,0),6.6f,9.6f),(new(16.9f,-17.4f),.8f,3.0f),(new(12.9f,-5.6f),.8f,3.2f)})path=MathF.Max(path,(1-Mathf.SmoothStep(inner,outer,p.DistanceTo(place)+wave*1.4f))*.85f);
            float sand=1-Mathf.SmoothStep(VillagePlan.PoolRadius+.1f,VillagePlan.PoolRadius+1.5f,p.DistanceTo(VillagePlan.Pool)+wave);
            paint[k]=new(path*(1-sand),Mathf.SmoothStep(.35f,.72f,1-normal[k].Y+.25f),sand);
        }
        for(int j=0;j<n;j++)for(int i=0;i<n;i++){int k=j*(n+1)+i;foreach(int v in new[]{k,k+1,k+n+1,k+1,k+n+2,k+n+1})index.Add(v);}
        var skin=GardenSurfaceMaterials.Terrain(new("c3cf9c"),new("8f8a74"));
        void Show(string name,Vector3[] a,Vector3[] m,Color[] c,List<int> order){var data=new Godot.Collections.Array();data.Resize((int)Mesh.ArrayType.Max);data[(int)Mesh.ArrayType.Vertex]=a;data[(int)Mesh.ArrayType.Normal]=m;data[(int)Mesh.ArrayType.Color]=c;data[(int)Mesh.ArrayType.Index]=order.ToArray();var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,data);root.AddChild(new MeshInstance3D{Name=name,Mesh=mesh,MaterialOverride=skin});}
        Show("VillageGround",at,normal,paint,index);
        // The country around: one coarse frame, nobody walks there.
        const float wide=4;const int far=27;var b=new List<Vector3>();var bn=new List<Vector3>();var bc=new List<Color>();var bo=new List<int>();float Hill(float x,float z)=>VillagePlan.Relief(x,z);
        for(int j=-far;j<far;j++)for(int i=-far;i<far;i++)
        {
            float x=i*wide,z=j*wide;if(x>=-half && x<half && z>=-half && z<half)continue;int k=b.Count;
            foreach(var (dx,dz) in new[]{(0,0),(1,0),(0,1),(1,1)}){float px=x+dx*wide,pz=z+dz*wide;b.Add(new(px,Hill(px,pz),pz));var m=new Vector3(Hill(px-wide,pz)-Hill(px+wide,pz),2*wide,Hill(px,pz-wide)-Hill(px,pz+wide)).Normalized();bn.Add(m);bc.Add(new(0,Mathf.SmoothStep(.35f,.72f,1-m.Y+.25f),0));}
            foreach(int v in new[]{k,k+1,k+2,k+1,k+3,k+2})bo.Add(v);
        }
        Show("VillageHills",b.ToArray(),bn.ToArray(),bc.ToArray(),bo);
        // What carries the feet: flat under the houses, the real bed in the spring, the first rise at the edge.
        var faces=new List<Vector3>();const int w=40;
        for(int z=-w;z<w;z++)for(int x=-w;x<w;x++){Vector3 V(int a,int c)=>new(a,VillagePlan.Relief(a,c),c);faces.Add(V(x,z));faces.Add(V(x+1,z));faces.Add(V(x,z+1));faces.Add(V(x+1,z));faces.Add(V(x+1,z+1));faces.Add(V(x,z+1));}
        var body=new StaticBody3D{Name="GroundBody"};body.AddChild(new CollisionShape3D{Shape=new ConcavePolygonShape3D{Data=faces.ToArray()}});root.AddChild(body);
    }

    // The square: rings of great worn stones, grass between them, a sign in the middle, columns that lost their roof.
    private static void Plaza(Node3D root)
    {
        var b=new VillageBuilder(root,"OldSquare",Transform3D.Identity,5003);
        for(int ring=0;ring<10;ring++)
        {
            float inner=.55f+ring*.78f,mid=inner+.39f;int n=(int)(MathF.Tau*mid/b.R(.95f,1.35f));bool pale=ring is 2 or 6;
            for(int i=0;i<n;i++)
            {
                float a=(i+.5f*(ring%2))*MathF.Tau/n;var p=new Vector3(MathF.Sin(a)*mid,0,MathF.Cos(a)*mid);float worn=MathF.Sin(a*3+ring)*.5f+MathF.Sin(a*7-ring*2)*.5f;if(ring>6 && worn>(9.6f-ring)*.33f || ring>3 && b.Maybe(.06f))continue;
                (pale ? b.Floor : b.Dark).Block(T(p.X,-.055f+b.R(-.006f,.012f),p.Z,a+b.R(-.02f,.02f),b.R(-.008f,.008f),b.R(-.008f,.008f)),new(MathF.Tau*mid/n-b.R(.03f,.08f),.15f,.78f-b.R(.03f,.07f)),b.StoneShade(),.045f);
            }
        }
        b.Floor.Turned(T(0,-.05f,0),new[]{(0f,.085f),(.44f,.085f),(.50f,.06f),(.50f,0f)},b.StoneShade(),20);
        for(int i=0;i<12;i++){float a=i*MathF.Tau/12;b.Stone.Block(T(MathF.Sin(a)*.30f,.032f,MathF.Cos(a)*.30f,a),new(.05f,.02f,.15f),new("8a8474"),.008f);}
        // Column stumps around it, no two alike; one lies across the grass.
        int k=0;foreach(var (turn,high) in new[]{(.62f,2.9f),(1.25f,.8f),(2.25f,1.5f),(3.75f,2.2f),(4.35f,.55f),(5.55f,3.6f)})
        {
            var at=new Vector3(MathF.Sin(turn)*8.9f,0,MathF.Cos(turn)*8.9f);b.Stone.Block(T(at.X,.10f,at.Z,turn),new(1.05f,.26f,1.05f),b.StoneShade(),.06f);
            b.Stone.Turned(T(at.X,.2f,at.Z,turn,0,b.R(-.03f,.03f)),new[]{(.46f,0f),(.46f,.10f),(.36f,.18f),(.345f,high*.55f),(.325f,high-.06f),(.27f,high+.02f),(.12f,high-.07f),(0,high-.05f)},b.StoneShade(),20,(a,y)=>y>.2f ? .035f*MathF.Cos(a*12)+(y>high-.15f ? .10f*MathF.Sin(a*2+k) : 0) : 0);b.Solid(new CylinderShape3D{Radius=.40f,Height=high+.3f},T(at.X,(high+.3f)*.5f,at.Z));k++;
        }
        for(int i=0;i<4;i++){float u=-1.9f+i*1.18f;var pose=new Transform3D(new Basis(Vector3.Up,.5f)*new Basis(Vector3.Back,MathF.PI/2+b.R(-.03f,.03f)),new Vector3(-6.6f,.34f,5.9f)+new Basis(Vector3.Up,.5f)*new Vector3(u,0,b.R(-.06f,.06f)));b.Stone.Turned(pose,new[]{(0f,-.54f),(.34f,-.54f),(.36f,-.5f),(.36f,.5f),(.34f,.54f),(0,.54f)},b.StoneShade(),18,(a,_)=>.035f*MathF.Cos(a*12));}
        b.Solid(new CapsuleShape3D{Radius=.36f,Height=5.0f},new(new Basis(Vector3.Up,.5f)*new Basis(Vector3.Back,MathF.PI/2),new(-6.7f,.34f,5.95f)));
        b.Treasure(new(-5.0f,0,5.9f),.2f,7);b.Finish();
    }

    // The water came along here once. Most arches still stand, two of them shelter somebody.
    private static void Aqueduct(Node3D root)
    {
        var b=new VillageBuilder(root,"Aqueduct",Transform3D.Identity,5107);const float x=VillagePlan.Aqueduct,spring=2.35f,bay=5,pier=1.15f;
        for(int i=0;i<9;i++)
        {
            float z=-22+i*bay;if(i==0){b.Wall(b.Dark,Line(new(x-.95f,0,z),new(x+.95f,0,z)),1.9f,pier,_=>2.2f,Array.Empty<Gap>(),course:.44f,block:.8f);continue;}
            bool stump=i==4;float high=stump ? 2.6f : 5.3f;
            for(float y=0;y<high;){float course=MathF.Min(b.R(.40f,.52f),high-y);if(course<.1f)break;bool wide=y<.7f;float w=wide ? 2.25f : 1.9f,d=wide ? pier+.28f : pier;float zz=-d*.5f;int n=b.Maybe(.5f) ? 2 : 1;for(int q=0;q<n;q++)foreach(int s in new[]{-1,1})b.Dark.Block(T(x+s*w*.25f,y+course*.5f,z+(n==1 ? 0 : (q-.5f)*d*.5f),b.R(-.012f,.012f)),new(w*.5f-.016f,course-.014f,d/n-.016f),b.StoneShade(),.045f);y+=course;_=zz;}
            b.SolidBox(new(x,high*.5f,z),new(2.0f,high,pier));if(stump)for(int q=0;q<4;q++)b.Dark.Block(T(x+b.R(-.8f,.8f),high+.15f,z+b.R(-.4f,.4f),b.R(0,6)),new(.5f,.35f,.45f),b.StoneShade(),.08f);
            bool span=i<8 && i!=4 && i!=3;if(!span)continue;
            // An arch of wedge stones, the wall above it, the channel on top.
            float half=(bay-pier)*.5f,mid=z+bay*.5f;int wedges=15;
            for(int q=0;q<wedges;q++){float t=MathF.PI*(q+.5f)/wedges;foreach(int s in new[]{-1,1})b.Stone.Block(new(new Basis(Vector3.Right,-(t-MathF.PI/2)),new(x+s*.475f,spring+MathF.Sin(t)*(half+.19f),mid+MathF.Cos(t)*(half+.19f))),new(.93f,.40f,MathF.PI*(half+.19f)/wedges-.014f),b.StoneShade(),.035f);}
            for(float y=spring;y<5.3f;y+=.42f)for(float u=-half-.02f;u<half;u+=.64f){float c=u+.32f;float over=MathF.Sqrt(c*c+(y+.2f-spring)*(y+.2f-spring));if(over<half+.48f)continue;b.Dark.Block(T(x,y+.21f,mid+c,b.R(-.01f,.01f)),new(1.82f,.405f,.625f),b.StoneShade(),.04f);}
            b.SolidBox(new(x,4.9f,mid),new(1.9f,.8f,bay-pier));
            for(float u=0;u<bay-.1f;u+=1.0f){foreach(int s in new[]{-1,1})b.Stone.Block(T(x+s*.75f,5.55f+b.R(-.02f,.03f),z+.5f+u,b.R(-.02f,.02f)),new(.38f,b.R(.42f,.58f),.97f),b.StoneShade(),.05f);b.Dark.Block(T(x,5.34f,z+.5f+u),new(1.9f,.12f,.98f),b.StoneShade(),.03f);}
        }
        // A side arm leans out to the spring and still drips.
        const float az=8;b.Wall(b.Dark,Line(new(20.9f,0,az),new(21.9f,0,az)),1.0f,1.0f,_=>3.0f,Array.Empty<Gap>(),course:.42f,block:.7f);
        for(float u=20.5f;u<26;u+=.92f){b.Dark.Block(T(u+.45f,3.10f+(u-20.5f)*.34f,az,0,0,.33f),new(.95f,.20f,1.1f),b.StoneShade(),.04f);foreach(int s in new[]{-1,1})b.Stone.Block(T(u+.45f,3.33f+(u-20.5f)*.34f,az+s*.45f,0,0,.33f),new(.94f,.30f,.22f),b.StoneShade(),.04f);}
        b.Wall(b.Dark,Line(new(23.6f,0,az),new(24.4f,0,az)),.8f,.95f,_=>4.0f,Array.Empty<Gap>(),course:.42f,block:.7f);b.Solid(new BoxShape3D{Size=new(6.2f,.35f,1.1f)},T(23.3f,4.05f,az,0,0,.33f));
        foreach(var (z,sd) in new[]{(15.5f,1),(-14.5f,2)})
        {
            // Fallen stones closed the far side; grass and leaves did the rest.
            for(int i=0;i<15;i++)b.Dark.Block(T(x+1.15f+b.R(-.25f,.3f),.28f+(i/5)*.50f,z-1.55f+(i%5)*.78f+b.R(-.1f,.1f),b.R(-.3f,.3f),b.R(-.12f,.12f),b.R(-.12f,.12f)),new(.75f,.55f,.80f),b.StoneShade(),.09f);b.SolidBox(new(x+1.2f,.8f,z),new(.9f,1.6f,3.9f));
            b.Nest(new(x+.2f,0,z),.82f,mossy:sd==1);b.Treasure(new(x-.4f,0,z+1.25f),.2f,8);b.Toy(new(x-.75f,0,z-1.0f),sd==1 ? 1 : 0,1);for(int i=0;i<16;i++)b.Leaf(new(x+b.R(-1.6f,.6f),.02f,z+b.R(-1.6f,1.6f)),b.R(.05f,.1f),b.Maybe(.5f) ? "b0813f" : "8b9a4a");for(int i=0;i<4;i++)b.Fruit(new(x-.55f+(i%2)*.14f,0,z-.35f+(i/2)*.14f),.06f,i%2==0 ? "cf5b45" : "9fb64a");
        }
        for(int i=0;i<26;i++){float z=i%2==0 ? b.R(-5.8f,2.2f) : b.R(-9,1);b.Dark.Block(T(x+b.R(-2.4f,2.0f),b.R(.1f,.3f),z,b.R(0,6),b.R(-.35f,.35f),b.R(-.35f,.35f)),new(b.R(.4f,1.0f),b.R(.3f,.6f),b.R(.4f,.8f)),b.StoneShade(),.09f);}
        b.Furniture(new(x,0,-.5f),new(3.6f,3.6f),0,1);b.Finish();
    }
    private static void Spring(Node3D root)
    {
        WaterArt.Build(root,VillagePlan.Water);
        var b=new VillageBuilder(root,"Spring",new(Basis.Identity,new(VillagePlan.Pool.X,0,VillagePlan.Pool.Y)),5209);
        for(int i=0;i<30;i++)
        {
            float a=i*MathF.Tau/30+b.R(-.05f,.05f),far=VillagePlan.PoolRadius-.35f*MathF.Sin(a*3+.6f)+b.R(.05f,.35f);bool way=MathF.Abs(Mathf.Wrap(a-MathF.PI,-MathF.PI,MathF.PI))<.62f;if(way && i%2==0)continue;
            var size=way ? new Vector3(b.R(.3f,.45f),.05f,b.R(.25f,.4f)) : new(b.R(.45f,.85f),b.R(.16f,.34f),b.R(.4f,.65f));(i%3==0 ? b.Dark : b.Stone).Lump(T(MathF.Cos(a)*far,way ? .0f : size.Y*.28f,MathF.Sin(a)*far,b.R(0,6)),size,b.StoneShade(),10,6,.72f);
            if(!way)b.Solid(new SphereShape3D{Radius=size.Y+.12f},T(MathF.Cos(a)*far,0,MathF.Sin(a)*far));
        }
        for(int i=0;i<26;i++){float a=b.R(0,MathF.Tau),q=b.R(0,VillagePlan.PoolRadius-.6f);b.Pebble(new(MathF.Cos(a)*q,VillagePlan.Relief(VillagePlan.Pool.X+MathF.Cos(a)*q,VillagePlan.Pool.Y+MathF.Sin(a)*q)-.02f,MathF.Sin(a)*q),b.R(.05f,.12f),b.Maybe(.5f) ? "9aa39a" : "b8ab90");}
        b.Finish(false);
        // The thin fall from the old channel.
        var fall=new SurfaceTool();fall.Begin(Mesh.PrimitiveType.Triangles);const int n=14;Vector3 P(int i,float side){float t=i/(float)n;return new(20.45f-.75f*MathF.Sqrt(t),3.16f-3.24f*t*t*.96f-.05f*t,8+side*(.30f-.08f*t));}
        for(int i=0;i<n;i++)foreach(var v in new[]{P(i,-1),P(i+1,-1),P(i,1),P(i,1),P(i+1,-1),P(i+1,1)})fall.AddVertex(v);fall.GenerateNormals();
        root.AddChild(new MeshInstance3D{Name="OldFall",Mesh=fall.Commit(),MaterialOverride=WaterArt.Material(waterfall:true),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
        root.AddChild(new CpuParticles3D{Name="FallSpray",Amount=22,Lifetime=.7f,Position=new(19.75f,-.05f,8),EmissionShape=CpuParticles3D.EmissionShapeEnum.Box,EmissionBoxExtents=new(.1f,.02f,.22f),Direction=Vector3.Up,Spread=42,InitialVelocityMin=.6f,InitialVelocityMax=1.3f,Gravity=new(0,-4.5f,0),ScaleAmountMin=.5f,ScaleAmountMax=1,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,Mesh=new SphereMesh{Radius=.018f,Height=.036f,RadialSegments=6,Rings=3,Material=new StandardMaterial3D{AlbedoColor=new(.85f,.93f,.95f,.6f),Transparency=BaseMaterial3D.TransparencyEnum.Alpha}}});
    }
    // Two old foundations with nothing on them: one day the people may build here.
    private static void Plots(Node3D root)
    {
        int seed=0;foreach(var (at,size,yaw) in VillagePlan.Plots)
        {
            var b=new VillageBuilder(root,"OldFoundation"+seed,new(new Basis(Vector3.Up,yaw),new(at.X,0,at.Y)),5303+seed++);float x=size.X*.5f,z=size.Y*.5f;
            foreach(var (p,q) in new[]{(new Vector3(-x,0,-z),new Vector3(x,0,-z)),(new(x,0,-z),new(x,0,z)),(new(x,0,z),new(-x,0,z)),(new(-x,0,z),new(-x,0,-z))}){float l=p.DistanceTo(q);b.Wall(b.Dark,Line(p,q),l,.55f,u=>.14f+.13f*MathF.Sin(u*1.3f+seed)+.10f*MathF.Sin(u*3.1f),new Gap[]{new(l*.5f,1.8f,0,3)},course:.22f,block:.9f,solid:false);}
            b.Paving(b.Dark,-x+.3f,x-.3f,-z+.3f,z-.3f,keep:p=>MathF.Sin(p.X*2.1f+seed)*MathF.Cos(p.Y*1.7f)+.3f*MathF.Sin(p.X*7+p.Y*5)>.18f,size:.95f,y:.015f);b.Finish();
        }
    }
    // The old gate stands round the modern arch to the plaza.
    private static void Gate(Node3D root)
    {
        ZoneArt.Portal(root,VillagePlan.Gate,"Garden Plaza",new("a99c7e"),yaw:MathF.PI,view:"plaza");
        var b=new VillageBuilder(root,"OldGate",new(Basis.Identity,VillagePlan.Gate),5407);
        foreach(int s in new[]{-1,1}){b.Wall(b.Dark,Line(new(s*(s>0 ? 2.5f : 5.4f),0,.1f),new(s*(s>0 ? 5.4f : 2.5f),0,.1f)),2.9f,1.3f,u=>(s>0 ? 4.1f-.95f*u : 1.2f+1.05f*u)+.25f*MathF.Sin(u*4),Array.Empty<Gap>(),course:.44f,block:.85f);}
        for(int i=0;i<8;i++){float s=i%2==0 ? -1 : 1;b.Dark.Block(T(s*b.R(3.1f,5.6f),.15f,b.R(-2.6f,-1.1f),b.R(0,6),b.R(-.3f,.3f),b.R(-.3f,.3f)),new(b.R(.4f,.8f),.45f,b.R(.4f,.7f)),b.StoneShade(),.08f);}
        b.Finish();
    }
    private static void Growth(Node3D root)
    {
        var random=new RandomNumberGenerator{Seed=25061};var models=new NatureModels(root,16);Basis Turn(float size)=>new Basis(Vector3.Up,random.Randf()*MathF.Tau).Scaled(Vector3.One*size);
        var grass=NatureModels.Foliage(new("84a04c"));var pale=NatureModels.Foliage(new("a3a95a"));var fern=NatureModels.Foliage(new("648a3f"));var shrub=NatureModels.Foliage(new("57793a"));var flowers=new[]{"f1ead2","e9b7c6","e8cf6a","b9a6dc"}.Select(c=>NatureModels.Foliage(new(c))).ToArray();
        for(int i=0;i<5200;i++)
        {
            float a=random.Randf()*MathF.Tau,q=MathF.Sqrt(random.Randf())*37;var p=new Vector2(MathF.Cos(a)*q,MathF.Sin(a)*q);float free=Clear(p);if(free<.12f)continue;if(p.DistanceTo(new(4.1f,18.9f))<1.8f)continue;
            models.Instance("VillageGrass"+i%2,NatureModels.Understory(0),i%4==0 ? pale : grass,new(Turn(random.RandfRange(.6f,1.25f)*(free<.8f ? 1.15f : .85f)),new(p.X,VillagePlan.Relief(p.X,p.Y)-.01f,p.Y)));
        }
        // Between the stones of the square and along every old wall.
        for(int i=0;i<620;i++){float a=random.Randf()*MathF.Tau,q=2.5f+MathF.Sqrt(random.Randf())*6.4f;var p=new Vector2(MathF.Cos(a)*q,MathF.Sin(a)*q);if(Trail(p)<.7f && q>7)continue;models.Instance("VillageGrassPlaza",NatureModels.Understory(0),grass,new(Turn(random.RandfRange(.28f,.62f)),new(p.X,.0f,p.Y)));}
        for(int i=0;i<420;i++)
        {
            float a=random.Randf()*MathF.Tau,q=MathF.Sqrt(random.Randf())*35;var p=new Vector2(MathF.Cos(a)*q,MathF.Sin(a)*q);float built=Built(p);if(Trail(p)<1.3f || p.Length()<8.8f || p.DistanceTo(VillagePlan.Pool)<4.7f || built<.15f)continue;
            if(built<1.3f || i%4==0){models.Instance("VillageFernGrass",NatureModels.Understory(1),fern,new(Turn(random.RandfRange(.7f,1.35f)),new(p.X,VillagePlan.Relief(p.X,p.Y),p.Y)));continue;}
            models.Instance("VillageFlowers"+i%4,NatureModels.Understory(3),flowers[i%4],new(Turn(random.RandfRange(.8f,1.2f)),new(p.X,VillagePlan.Relief(p.X,p.Y),p.Y)));
        }
        foreach(var p in new Vector2[]{new(-10.2f,-26.2f),new(-18.4f,-17.2f),new(-7.9f,-22.4f),new(10.2f,-20.4f),new(22.5f,-9.4f),new(21.8f,-1.2f),new(-22.8f,4.4f),new(-20.9f,11.9f),new(6.4f,24.4f),new(13.6f,26.6f),new(-3.2f,30.4f),new(4.4f,30),new(-24.4f,-16.8f),new(23.2f,11.8f),new(-11.6f,1.9f),new(20.6f,3.4f),new(-22.9f,-1.8f)})
        {if(Built(p)<.5f)continue;var pose=new Transform3D(Turn(random.RandfRange(.75f,1.25f)),new(p.X,VillagePlan.Relief(p.X,p.Y),p.Y));models.Instance("VillageShrubs",NatureModels.Understory(2),shrub,pose);Barrier.Bush(root,pose);}
        // Ivy hangs over the old stones; the mended walls keep only a little.
        void Ivy(Transform3D wall,float x0,float x1,float top,float z,int strands,float down)
        {for(int i=0;i<strands;i++){float x=random.RandfRange(x0,x1),y=top;for(int k=0;k<(int)(down*7);k++){y-=random.RandfRange(.08f,.16f);x+=random.RandfRange(-.07f,.07f);if(y<.25f)break;var at=wall*new Vector3(x,y,z+random.RandfRange(.0f,.07f));models.Instance("IvyGrass",Leaf(),shrub,new(Basis.FromEuler(new(random.RandfRange(.9f,1.5f),random.Randf()*.8f-.4f,0)).Scaled(Vector3.One*random.RandfRange(.10f,.19f)),at));}}}
        Ivy(VillagePlan.OldWall,-5.6f,-2.2f,3.9f,.99f,16,2.2f);Ivy(VillagePlan.OldWall,2.4f,5.4f,3.3f,.99f,13,2.1f);Ivy(VillagePlan.Ruin,-3.2f,.5f,2.9f,-.0f,0,1);Ivy(VillagePlan.Half,1.1f,4.2f,2.3f,-2.95f,9,1.4f);
        foreach(float z in new[]{-17f,-12f,8f,13f,18f})Ivy(new(new Basis(Vector3.Up,-MathF.PI/2),new(VillagePlan.Aqueduct-.97f,0,z)),-.5f,.5f,5.3f,0,7,3.4f);
        Ivy(VillagePlan.Centre,-11.2f,-9.9f,4.5f,2.43f,9,2.4f);Ivy(VillagePlan.Centre,-6.4f,-4.9f,4.4f,2.43f,7,1.5f);
        // Reeds and lilies at the spring, mushrooms with a faint light in the damp corners.
        for(int i=0;i<46;i++){float a=random.RandfRange(-1.9f,1.7f),q=VillagePlan.PoolRadius+random.RandfRange(-.25f,.55f);var p=VillagePlan.Pool+new Vector2(MathF.Cos(a),MathF.Sin(a))*q;if(MathF.Abs(p.Y-8)<.8f && p.X>18.5f)continue;models.Instance("SpringGrass",NatureModels.Understory(0),grass,new(Turn(1).Scaled(new(1.3f,random.RandfRange(1.9f,2.9f),1.3f)),new(p.X,-.1f,p.Y)));}
        var glow=new StandardMaterial3D{AlbedoColor=new("a9d8c6"),EmissionEnabled=true,Emission=new("7fe0c0"),EmissionEnergyMultiplier=.35f,Roughness=.7f};var stem=GardenSurfaceMaterials.Decor(new("e6e0cc"));
        foreach(var (c,s) in new[]{(new Vector2(-23.8f,16.2f),6),(VillagePoint(VillagePlan.Ruin,-2.4f,2.0f),4),(VillagePoint(VillagePlan.OldWall,6.1f,1.5f),5),(new(25.4f,13.4f),5),(new(25.3f,-12.3f),4)})for(int i=0;i<s;i++){var p=c+new Vector2(random.RandfRange(-.35f,.35f),random.RandfRange(-.35f,.35f));float h=random.RandfRange(.07f,.15f);models.Instance("GlowStem",new CylinderMesh{TopRadius=.011f,BottomRadius=.016f,Height=1,RadialSegments=6},stem,new(Basis.Identity.Scaled(new(1,h,1)),new(p.X,h*.5f,p.Y)));models.Instance("GlowCap",new SphereMesh{Radius=1,Height=1.1f,RadialSegments=12,Rings=6,IsHemisphere=true},glow,new(Basis.Identity.Scaled(Vector3.One*h*.42f),new(p.X,h*.92f,p.Y)));}
        models.Flush();
    }
    private static Vector2 VillagePoint(Transform3D t,float x,float z){var p=VillagePlan.In(t,x,z);return new(p.X,p.Z);}
    private static Mesh Leaf(){if(GodotObject.IsInstanceValid(leaf))return leaf!;var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);NatureModels.Leaf(s,Vector3.Zero,1,0,0,new(.9f,1,.85f));s.GenerateNormals();return leaf=s.Commit();}
    private static Mesh? leaf;
    // Woods on the slopes, rocks at their foot, far towers of the same old people.
    private static void Edge(Node3D root)
    {
        var random=new RandomNumberGenerator{Seed=90125};var models=new NatureModels(root,30);var trees=Enumerable.Range(0,6).Select(i=>NatureModels.Tree(i%3==2 ? 1 : 0,620+i)).ToArray();var crowns=new[]{"5f8442","6f8f46","517a44","8a9447"}.Select(c=>NatureModels.Foliage(new(c))).ToArray();var bark=GardenArt.Material(new("66533f"));
        var stand=new List<Vector2>();
        for(int i=0;i<1400 && stand.Count<185;i++)
        {
            float a=random.Randf()*MathF.Tau,q=random.RandfRange(33.8f,78);var p=new Vector2(MathF.Cos(a),MathF.Sin(a))*q;if(p.Y>0 && MathF.Abs(p.X)<7.5f && p.Y<46 || MathF.Abs(p.X-VillagePlan.Aqueduct)<3.4f && MathF.Abs(p.Y)<26 || stand.Any(s=>s.DistanceSquaredTo(p)<16))continue;
            stand.Add(p);int kind=random.RandiRange(0,5);float size=random.RandfRange(.72f,1.1f)*(q>45 ? 1.15f : 1);var pose=new Transform3D(new Basis(Vector3.Up,random.Randf()*6).Scaled(Vector3.One*size),new(p.X,VillagePlan.Relief(p.X,p.Y)-.1f,p.Y));
            models.Instance("RimWood"+kind,trees[kind].Trunk,bark,pose);models.Instance("RimCrown"+kind+"_"+i%4,trees[kind].Crown,crowns[i%4],pose);
        }
        foreach(var (x,z,size) in new[]{(-28.6f,8.4f,.8f),(-28.2f,-18.5f,.9f),(-4.6f,-28.4f,.85f),(9.4f,-28.6f,.8f),(29.6f,-25.4f,.9f),(30.4f,21.4f,.8f),(-20.4f,-24.6f,.75f)})
        {var p=new Vector2(x,z);var pose=new Transform3D(new Basis(Vector3.Up,x).Scaled(Vector3.One*size),new(x,VillagePlan.Relief(x,z)-.08f,z));models.Instance("InnerWood",trees[1].Trunk,bark,pose);models.Instance("InnerCrown",trees[1].Crown,crowns[2],pose);if(p.Length()<33)ExpeditionSite.Solid(root,new CylinderShape3D{Radius=.34f*size,Height=5},new(Basis.Identity,new(x,2.4f,z)));}
        models.Flush();
        for(int i=0;i<30;i++)
        {
            float a=i*MathF.Tau/30+random.RandfRange(-.07f,.07f);var p=new Vector2(MathF.Cos(a),MathF.Sin(a))*random.RandfRange(34.2f,36.5f);if(p.Y>0 && MathF.Abs(p.X)<6.4f)continue;var size=new Vector3(random.RandfRange(2.2f,4.6f),random.RandfRange(1.3f,3.4f),random.RandfRange(2.0f,3.8f));
            var rock=new MeshInstance3D{Name="RimRock",Mesh=GardenRockMesh.Boulder(i),MaterialOverride=VillageSkin.Dark,Transform=new(new Basis(Vector3.Up,a).Scaled(size),new(p.X,VillagePlan.Relief(p.X,p.Y)+size.Y*.16f,p.Y))};root.AddChild(rock);
        }
        var b=new VillageBuilder(root,"FarTowers",Transform3D.Identity,5511);
        foreach(var (x,z,r,h) in new[]{(-44f,-47f,3.4f,15f),(39f,-55f,2.8f,19f),(58f,8f,3.2f,13f)})b.Wall(b.Dark,Ring(new(x,VillagePlan.Relief(x,z)-1,z),r,0),MathF.Tau*r,.9f,u=>h*(.72f+.28f*MathF.Sin(u*.5f+x)),new Gap[]{new(r*2,1.5f,h*.35f,h*.55f,true,false)},course:.9f,block:1.7f,solid:false);
        b.Finish();
        // Nobody climbs out between the rocks.
        var fence=new StaticBody3D{Name="VillageEdge"};fence.SetMeta("no_step",true);root.AddChild(fence);
        for(int i=0;i<40;i++){float a=(i+.5f)*MathF.Tau/40;var p=new Vector3(MathF.Cos(a)*33.3f,0,MathF.Sin(a)*33.3f);if(p.Z>0 && MathF.Abs(p.X)<3.6f)continue;fence.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=new(1,14,5.5f)},Transform=new(new Basis(Vector3.Up,-a),p+Vector3.Up*4)});}
        foreach(int s in new[]{-1,1})fence.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=new(1,14,6)},Position=new(s*4.1f,4,35)});fence.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=new(10,14,1)},Position=new(0,4,37.2f)});
    }
}

// The lamps of the people come on with the dusk.
internal partial class VillageEvening : Node3D
{
    private float wait;
    public override void _Process(double delta)
    {
        if((wait-=(float)delta)>0)return;wait=.25f;if(GetTree().CurrentScene is not GardenGame game)return;
        float dark=1-GardenDayCycle.Evaluate(game.CurrentGardenSeconds).DaylightIntensity;float lit=Mathf.SmoothStep(.35f,.8f,dark);
        foreach(var (light,glow) in VillageHomes.Lamps)if(IsInstanceValid(light)){light.LightEnergy=.15f+2.1f*lit;glow.EmissionEnergyMultiplier=.25f+1.9f*lit;}
    }
}

// Fruit that lies ready: windfalls under the trees and what somebody carried home to the low steps. Whatever is eaten
// is replaced after a while, so nobody in the village depends on the player.
internal partial class VillageLarder : Node
{
    internal Node3D Field { get; init; }=null!;
    internal const float Refill=50;
    private static readonly Vector3[] Spots=
    {
        VillagePlan.In(VillagePlan.Hall,5.5f,-2.5f),VillagePlan.In(VillagePlan.Hall,5.5f,-1.9f),VillagePlan.In(VillagePlan.Hall,5.5f,-1.3f),VillagePlan.Round(.85f,3.0f),VillagePlan.Round(1.05f,3.0f),VillagePlan.In(VillagePlan.Half,-.05f,-1.6f),
        VillagePlan.In(VillagePlan.OldWall,3.0f,2.0f),new(-8.1f,0,21.9f),new(-12.3f,0,22.0f),new(-4.4f,0,22.9f),new(-9.2f,0,14.3f),new(-15.8f,0,21.4f)
    };
    private readonly FruitTree?[] fruit=new FruitTree?[Spots.Length];private readonly float[] wait=new float[Spots.Length];private float tick;
    internal int Ready=>fruit.Count(f=>IsInstanceValid(f) && f!.HasFruitOnGround);
    public override void _Process(double delta)
    {
        if((tick+=(float)delta)<.5f)return;float passed=tick;tick=0;
        for(int i=0;i<Spots.Length;i++)
        {
            if(IsInstanceValid(fruit[i]) && !fruit[i]!.IsQueuedForDeletion()){wait[i]=Refill;continue;}
            if((wait[i]-=passed)>0)continue;
            var at=Spots[i];float step=i<5 ? .075f : .02f;
            Field.AddChild(fruit[i]=new FruitTree{Name="VillageFruit"+i,IsFeeder=true,SingleUse=true,Position=new(at.X,VillagePlan.Floor(at.X,at.Z)+step,at.Z)});wait[i]=Refill;
        }
    }
}
