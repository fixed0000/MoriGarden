using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

internal static partial class WindfallMeadow
{
    private enum Habitat { Glade, Woodland, Bank, Highland }

    private static void DressHabitats(NatureModels models,Func<Vector2,float> forest,List<(Vector2 Position,float Radius)> occupied,
        List<Vector2> trees,Rect2 ruins,Action<Shape3D,Transform3D> obstacle,Material bark,Material stone)
    {
        var random=new RandomNumberGenerator { Seed=805123 };
        var groundCover=Enumerable.Range(0,5).Select(NatureModels.Understory).ToArray();
        var grass=NatureModels.Foliage(new("798849"));
        var fern=NatureModels.Foliage(new("486f4b"));
        var flowers=NatureModels.Foliage(new("e0cc9a"));
        var violets=NatureModels.Foliage(new("a79abb"));
        var reeds=NatureModels.Foliage(Colors.White);
        var timber=NatureModels.Stiff(Colors.White);
        var groundLeaves=NatureModels.Foliage(new("bb8050"));
        var shrub=NatureModels.Foliage(new("62804d"));
        var rock=NatureModels.Rock(413);
        var rushMesh=MeadowRushes();
        var fungi=MeadowFungi();
        var hollow=MeadowWood(true);
        var stump=MeadowWood(false);
        var fruit=new SphereMesh { Radius=.105f,Height=.24f,RadialSegments=8,Rings=4 };
        var fruitColor=GardenArt.Material(new("b5864e"));
        var featureTree=NatureModels.Tree(0,954,feature:true);
        var edge=new Rect2(-98,-78,196,156);
        var spots=new HashSet<Vector2I>();
        var mushroomPatches=new List<(Transform3D Pose,float Suitability)>();
        Vector2 Offset(float radius)
        {
            float angle=random.Randf()*Mathf.Tau;
            return new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
        }
        float Slope(Vector2 p)=>new Vector2(Water.Bed(p.X+.5f,p.Y)-Water.Bed(p.X-.5f,p.Y),
            Water.Bed(p.X,p.Y+.5f)-Water.Bed(p.X,p.Y-.5f)).Length();
        float Bank(Vector2 p)=>Mathf.Min(PondDistance(p),WaterDistance(p));
        bool Clear(Vector2 p,float radius,float trail)
        {
            if(!edge.HasPoint(p) || MeadowObstacles.Reserved(p,radius) || ruins.Grow(radius).HasPoint(p) ||
                (Mathf.Abs(p.X)<7 && p.Y>20 && p.Y<32) ||
                (Mathf.Abs(p.X-3)<8 && p.Y>-28 && p.Y<-16) || RouteDistance(p)<trail ||
                Water.Depth(p)>.012f || Slope(p)>.53f) return false;
            return !occupied.Any(other=>p.DistanceSquaredTo(other.Position)<Mathf.Pow(other.Radius+radius,2));
        }
        void Place(string key,Mesh mesh,Material material,Vector2 p,Vector3 size,float bury=0)
        {
            var basis=Basis.FromEuler(new(0,random.Randf()*Mathf.Tau,0)).Scaled(size);
            var pose=new Transform3D(basis,new(p.X,Water.Bed(p.X,p.Y)-bury,p.Y));models.Instance(key,mesh,material,pose);if(key=="MeadowDetailShrub")Barrier.Bush(models.Root,pose);
        }
        // Silhouettes beside the trails leave a clear apron facing the object.
        foreach(var (hint,kind) in new (Vector2,int)[] {
            (new(-62,13),0),(new(-75,2),1),(new(-49,48),2),(new(-52,-54),3),
            (new(-38,-5),4),(new(-61,30),0),(new(-80,-20),1),(new(75,23),2)
        })
        {
            for(int attempt=0;attempt<48;attempt++)
            {
                var p=hint+Offset(3.5f+attempt/12f);
                if(!Clear(p,2.2f,3.2f) || Bank(p)<1.33f || (kind==0 && Slope(p)>.22f))continue;
                var at=new Vector3(p.X,Water.Bed(p.X,p.Y)-.05f,p.Y);
                var facing=(hint-p).Normalized();
                var basis=Basis.FromEuler(new(0,Mathf.Atan2(facing.X,facing.Y),0));
                if(kind is 0 or 1)
                {
                    models.Instance(kind==0 ? "MeadowHollow" : "MeadowStump",kind==0 ? hollow : stump,timber,new(basis,at));
                    if(kind==0)
                        obstacle(new BoxShape3D { Size=new(.96f,.88f,2.5f) },new(basis,at+basis*new Vector3(0,.40f,-.27f)));
                    else obstacle(new CylinderShape3D { Height=.64f,Radius=.5f },new(Basis.Identity,at+Vector3.Up*.31f));
                }
                else if(kind==2)
                {
                    for(int i=0;i<7;i++)
                        Place("MeadowDetailLeaves",groundCover[4],groundLeaves,p+Offset(i*.14f),Vector3.One*(1.7f-i*.13f));
                }
                else if(kind==3)
                {
                    var shapeBasis=Basis.Identity.Scaled(new(1.25f,.84f,.88f));
                    var center=at+Vector3.Up*.3f;
                    models.Instance("MeadowScenicStone",rock,stone,new(shapeBasis,center));
                    var source=rock.CreateConvexShape();
                    obstacle(new ConvexPolygonShape3D { Points=source.Points.Select(v=>shapeBasis*v).ToArray() },new(Basis.Identity,center));
                }
                else
                {
                    var (trunk,crown)=featureTree;
                    models.Instance("MeadowShelterWood",trunk,bark,new(basis,at));
                    models.Instance("MeadowShelterCrown",crown,fern,new(basis,at));
                    for(int fruitIndex=0;fruitIndex<3;fruitIndex++)
                    {
                        var hang=new Vector3((fruitIndex-1)*.095f,1.49f+fruitIndex*.018f,1.22f+fruitIndex*.12f);
                        models.Instance("MeadowBranchFruit",fruit,fruitColor,new(basis,at+basis*hang));
                    }
                    obstacle(new CapsuleShape3D { Radius=.39f,Height=4.8f },new(Basis.Identity,at+Vector3.Up*2.33f));
                }
                occupied.Add((p,2.05f));
                break;
            }
        }
        // A sparse set of patches biases each cluster by canopy, rock exposure and distance to water.
        for(int i=0;i<2900;i++)
        {
            var center=new Vector2(random.RandfRange(-98,98),random.RandfRange(-78,78));
            float bank=Bank(center),cover=forest(center);
            var habitat=bank is >.89f and <1.45f ? Habitat.Bank : cover>.43f ? Habitat.Woodland :
                Water.Bed(center.X,center.Y)>7.5f ? Habitat.Highland : Habitat.Glade;
            float acceptance=habitat switch { Habitat.Bank=>.95f,Habitat.Woodland=>.7f,Habitat.Highland=>.22f,_=>.78f };
            if(random.Randf()>acceptance) continue;
            int count=habitat switch { Habitat.Bank=>6,Habitat.Woodland=>4,Habitat.Highland=>3,_=>5 };
            bool flowerPatch=habitat==Habitat.Glade && random.Randf()<.28f;
            bool pale=random.Randf()<.68f;
            for(int j=0;j<count;j++)
            {
                var p=center+Offset(random.RandfRange(0,habitat==Habitat.Bank ? 1.8f : 2.9f));
                var cell=new Vector2I(Mathf.FloorToInt(p.X*1.8f),Mathf.FloorToInt(p.Y*1.8f));
                if(spots.Contains(cell) || !Clear(p,.38f,1.53f) || (Bank(p)<1.14f && habitat!=Habitat.Bank))continue;
                if(habitat==Habitat.Bank && (Bank(p)>1.48f || Water.Bed(p.X,p.Y)-Water.LevelAt(p)>.68f))continue;
                spots.Add(cell);
                float scale=random.RandfRange(.65f,1.25f);
                var size=Vector3.One*scale;
                switch(habitat)
                {
                    case Habitat.Bank:
                        if(j==0) Place("MeadowDetailPebbles",rock,stone,p,new(.29f,.18f,.33f),.04f);
                        else Place("MeadowDetailRushes",rushMesh,reeds,p,size,.025f);
                        break;
                    case Habitat.Woodland:
                        if(j==0)
                        {
                            float yaw=random.Randf()*Mathf.Tau;
                            float shade=forest(p);
                            float moisture=1-Mathf.SmoothStep(1.1f,3.3f,Bank(p));
                            bool nearWood=trees.Any(tree=>tree.DistanceSquaredTo(p)<12) ||
                                occupied.Any(wood=>wood.Radius==2.05f && wood.Position.DistanceSquaredTo(p)<14);
                            // Stable variation leaves pockets of unoccupied woodland even in good habitat.
                            float variation=.5f+.5f*Mathf.Sin(p.X*17.13f+p.Y*9.21f);
                            mushroomPatches.Add((new(Basis.FromEuler(new(0,yaw,0)).Scaled(size),
                                new(p.X,Water.Bed(p.X,p.Y),p.Y)),(nearWood ? .74f : 0)+shade*.25f+moisture*.3f+variation*.65f));
                        }
                        else if(j==1) Place("MeadowDetailFern",groundCover[1],fern,p,size);
                        else Place("MeadowDetailLeafLitter",groundCover[4],groundLeaves,p,size*1.35f);
                        break;
                    case Habitat.Highland:
                        if(j==0) Place("MeadowDetailPebbles",rock,stone,p,new(.29f,.18f,.33f),.05f);
                        else Place("MeadowDetailGrass",groundCover[0],grass,p,size*.66f);
                        break;
                    default:
                        if(flowerPatch) Place(pale ? "MeadowDetailFlowersGold" : "MeadowDetailFlowersLilac",groundCover[3],pale ? flowers : violets,p,size);
                        else if(j==0 && i%7==0)Place("MeadowDetailShrub",groundCover[2],shrub,p,size);
                        else Place("MeadowDetailGrass",groundCover[0],grass,p,size);
                        break;
                }
            }
        }
        foreach(var patch in mushroomPatches.OrderByDescending(p=>p.Suitability).Take(Mathf.RoundToInt(mushroomPatches.Count*.30f)))
            models.Instance("MeadowDetailFungi",fungi,timber,patch.Pose);
        models.Root.SetMeta("mushroom_candidate_clusters",mushroomPatches.Count);
    }

    private static SurfaceTool MeadowMesh()
    {
        var mesh=new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        return mesh;
    }

    private static Mesh MeadowRushes()
    {
        var mesh=MeadowMesh();
        mesh.SetUV(Vector2.Zero);
        for(int i=0;i<7;i++)
        {
            float a=i*2.39996f,h=.43f+i*.092f;
            var spread=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            var foot=spread*.12f;
            var tip=foot+spread*.10f+Vector3.Up*h;
            mesh.SetColor(new("697c45"));
            NatureModels.Tube(mesh,foot,tip,.014f,.010f,4);
            NatureModels.Leaf(mesh,foot+Vector3.Up*h*.39f,.27f,a,.93f,new("7f904f"));
            if(i%2==0)
            {
                mesh.SetColor(new("77543d"));
                NatureModels.Tube(mesh,tip-Vector3.Up*.1f,tip+Vector3.Up*.07f,.032f,.026f,5);
            }
        }
        mesh.GenerateNormals();
        return mesh.Commit();
    }

    private static Mesh MeadowFungi()
    {
        var mesh=MeadowMesh();
        for(int i=0;i<4;i++)
        {
            float a=i*2.39996f,h=.12f+i*.045f;
            var foot=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(.06f+i*.07f);
            mesh.SetColor(new("c1a784"));
            NatureModels.Tube(mesh,foot,foot+Vector3.Up*h,.031f,.025f,5);
            mesh.SetColor(i%2==0 ? new("ae7851") : new("cf9c63"));
            NatureModels.Tube(mesh,foot+Vector3.Up*(h-.015f),foot+Vector3.Up*(h+.065f),h*.51f,.022f,8);
        }
        mesh.GenerateNormals();
        return mesh.Commit();
    }

    private static Mesh MeadowWood(bool hollow)
    {
        var mesh=MeadowMesh();
        const int sides=12;
        for(int i=0;i<sides;i++)
        {
            Vector3 Point(int j,float radius,float depth)
            {
                float a=j*Mathf.Tau/sides;
                var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*radius*(1+.07f*Mathf.Sin(j*2.1f));
                return hollow ? new(radial.X,radial.Z+.43f,depth) : radial+Vector3.Up*depth;
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color)
            {
                mesh.SetColor(color);
                foreach(var v in new[]{a,b,c,a,c,d})mesh.AddVertex(v);
            }
            float front=hollow ? 1 : .53f+(i%3)*.045f;
            float next=hollow ? 1 : .53f+((i+1)%sides%3)*.045f;
            float back=hollow ? -1.5f : -.035f;
            Quad(Point(i,.49f,back),Point(i+1,.49f,back),Point(i+1,.47f,next),Point(i,.47f,front),new("67513d"));
            Quad(Point(i,.47f,front),Point(i+1,.47f,next),Point(i+1,.34f,next-.01f),Point(i,.34f,front-.01f),new("b69665"));
            Quad(Point(i,.34f,front-.01f),Point(i+1,.34f,next-.01f),Point(i+1,.33f,back+.06f),Point(i,.33f,back+.06f),new("3f342b"));
            mesh.SetColor(hollow ? new("362c24") : new("94744f"));
            mesh.AddVertex(Point(i,hollow ? .33f : .34f,hollow ? back+.06f : .46f));
            mesh.AddVertex(Point(i+1,hollow ? .33f : .34f,hollow ? back+.06f : .46f));
            mesh.AddVertex(Point(0,0,hollow ? back+.06f : .46f));
        }
        mesh.GenerateNormals();
        return mesh.Commit();
    }
}
