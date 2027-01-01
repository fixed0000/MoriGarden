using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

internal static class FloodedStation
{
    internal static readonly Vector3 Arrival = new(-4, .02f, 19);
    internal const float SeaLevel = -2.15f;
    internal static readonly (string Name, Vector3 Position)[] Ground = {
        ("ArrivalPlatform", Arrival), ("PlatformCrossing", new(1,0,13)),
        ("EastGallery", new(8,0,13)), ("EncounterCourt", new(15,0,10)),
        ("BrokenGallery", new(15,0,3)), ("TidalBridge", new(15,0,-5)),
        ("NorthArcade", new(15,0,-14)), ("OldStair", new(15,0,-19.4f)),
        ("ShorePath", new(15,-1.18f,-26.6f)), ("OuterTerrace", new(18,-1.18f,-31)),
        ("CoastExit", new(22,-.38f,-40))
    };
    internal static readonly Vector3 Encounter = new(16.8f,.16f,9);
    internal static readonly NaturalWaterBody Water = new("StationSea",new(-36,-85,155,151),SeaLevel,
        Seabed,true);

    private static float Seabed(float x,float z)
    {
        float offshore=-2.5f-Mathf.Clamp((x-10)*.13f,0,12)-Mathf.Clamp((Mathf.Abs(z)-29)*.14f,0,4);
        float reef=1-Mathf.SmoothStep(0,4.8f,Mathf.Abs(x-26.5f-Mathf.Sin(z*.24f)*1.6f));
        float headland=(1-Mathf.SmoothStep(-43,-24,z))*Mathf.SmoothStep(-53,-46,z);
        return Mathf.Lerp(offshore,SeaLevel+.49f+Mathf.Sin(z*.61f)*.35f,reef*headland);
    }
    internal static readonly NavigationContext GroundContext=new(false,null,Water:p=>Water.Contains(p));
    internal static readonly GroundMap Map=new(Ground.Select(node=>node.Position).ToArray(),
        Enumerable.Range(0,Ground.Length-1).Select(i=>(i,i+1)).ToArray(),Array.Empty<GroundPlace>(),
        Ground.Select((node,i)=>(node.Name,i)).ToDictionary(node=>node.Name,node=>node.i));

    internal static Vector3 Constrain(Vector3 p) => new(Mathf.Clamp(p.X,-32,65),p.Y,Mathf.Clamp(p.Z,-61,42));

    internal static void Build(Node3D root) => new Architecture(root).Build();

    private sealed class Architecture
    {
        private readonly Node3D root;
        private readonly Random rng = new(8159);
        private readonly BoxMesh cube = new() { Size=Vector3.One };
        private readonly Dictionary<(Material Material,int X,int Z),List<Transform3D>> details = new();
        private readonly Material stone=GardenSurfaceMaterials.Stone;
        private readonly Material cliff=GardenSurfaceMaterials.Backdrop;
        private readonly Material trim=Paint("9a9179",.82f);
        private readonly Material dark=Paint("4d5350",.88f);
        private readonly Material darkWet=Paint("435c55",.55f);
        private readonly Material seam=Paint("756b58",.9f);
        private readonly Material bronze=Paint("587b72",.52f,.48f);
        private readonly Material silver=Paint("c2c8c3",.26f,.67f);
        private readonly Material stripe=Paint("285c78",.41f,.27f);
        private readonly Material window=Paint("273e47",.26f,.32f);
        private readonly Material glass=new StandardMaterial3D
        {
            AlbedoColor=new(.32f,.50f,.56f,.32f),Roughness=.20f,
            Transparency=BaseMaterial3D.TransparencyEnum.Alpha,CullMode=BaseMaterial3D.CullModeEnum.Disabled
        };
        private readonly Material blue=Paint("25476d",.82f);
        private readonly Material white=Paint("e0e3d7",.52f);
        private readonly Material yellow=Paint("c9aa57",.64f);
        private readonly Material floor=Paint("686a60",.8f);
        private readonly Material rail=Paint("777e7b",.36f,.78f);
        private readonly Material moss=Paint("526c42",.92f);
        private readonly Material leaf=Paint("779053",.94f);
        private readonly Material leafShade=Paint("3b6348",.94f);

        internal Architecture(Node3D world)
        {
            root=new Node3D { Name="FloodedStation" };
            world.AddChild(root);
        }

        private static StandardMaterial3D Paint(string color,float roughness,float metal=0) =>
            new() { AlbedoColor=new(color), Roughness=roughness, Metallic=metal };

        private Node3D Group(string name,Node3D? parent=null,Vector3 at=default,float yaw=0)
        {
            var node=new Node3D { Name=name,Position=at,Rotation=new(0,yaw,0) };
            (parent ?? root).AddChild(node);
            return node;
        }

        private void Mesh(Node3D parent,Mesh mesh,Material mat,Vector3 p,Vector3 scale,Vector3 turn=default)
        {
            var view=new MeshInstance3D { Mesh=mesh,MaterialOverride=mat,Position=p,Scale=scale,Rotation=turn };
            parent.AddChild(view);
        }

        private void Box(Node3D parent,Vector3 p,Vector3 size,Material mat,bool solid=false,Vector3 turn=default)
        {
            var basis=Basis.FromEuler(turn);
            var shape=new Transform3D(basis.ScaledLocal(size),p);
            Batch(mat,root.GlobalTransform.AffineInverse()*parent.GlobalTransform*shape);
            if(!solid)return;
            var body=new StaticBody3D { Position=p,Rotation=turn };
            body.SetMeta("no_step",true);
            body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=size } });
            parent.AddChild(body);
        }

        private void Detail(Vector3 p,Vector3 scale,Material mat,float yaw=0)
        {
            Batch(mat,new(new Basis(Vector3.Up,yaw).ScaledLocal(scale),p));
        }

        private void Batch(Material material,Transform3D transform)
        {
            var cell=(material,Mathf.FloorToInt(transform.Origin.X/14),Mathf.FloorToInt(transform.Origin.Z/14));
            if(!details.TryGetValue(cell,out var batch))details[cell]=batch=new();
            batch.Add(transform);
        }

        private float Rand(float a,float b) => a+(b-a)*rng.NextSingle();

        private void Marker(Node3D parent,string name,Vector3 at,Vector3? target=null)
        {
            var marker=new Marker3D { Name=name,Position=at };
            parent.AddChild(marker);
            if(target.HasValue)marker.LookAt(target.Value);
        }

        internal void Build()
        {
            Platforms();
            Vaults();
            Track();
            Train();
            Ocean();
            Dressing();
            var markers=Group("Markers");
            var ground=Group("GroundRoute",markers);
            foreach(var (name,p) in Ground)Marker(ground,name,p);
            Marker(markers,"HeroArrival",Arrival);
            Marker(markers,"FirstEncounter",Encounter);
            var flight=Group("FlightRoute",markers);
            Marker(flight,"LiftFromShelter",Encounter+new Vector3(0,2,0));
            Marker(flight,"OverBrokenArch",new(18,6,1));
            Marker(flight,"CrossTheInlet",new(24,5,-9));
            Marker(flight,"AboveNorthWall",new(17,7,-22));
            Marker(flight,"CoastBeacon",new(25,3,-38));
            var cameras=Group("CameraStudies",markers);
            Marker(cameras,"StationOverview",new(31,13,32),new(2,1,-8));
            Marker(cameras,"InsideTheCarriage",new(-8.5f,1.55f,25.6f),new(-8.24f,.98f,10));
            Marker(cameras,"TrainArrival",new(.5f,2.3f,26),new(-6,1.4f,7));
            Marker(cameras,"FloodedUndercroft",new(7.45f,-.98f,-.6f),new(8.8f,-1.4f,-9.4f));
            Marker(cameras,"OceanTerrace",new(12,2,16),new(38,0,-9));
            Marker(cameras,"EncounterOverShoulder",new(11.8f,1.6f,12),Encounter);
            Marker(cameras,"EncounterReverse",new(18.4f,1.4f,7.2f),new(14,.3f,11));
            Marker(cameras,"Bridge",new(20,3.5f,3),new(14,-.25f,-11));
            Marker(cameras,"CoastExit",new(17.9f,2.8f,-39.2f),new(29,-.6f,-51));

            foreach(var (material,items) in details)
            {
                var batch=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=cube,InstanceCount=items.Count };
                for(int i=0;i<items.Count;i++)batch.SetInstanceTransform(i,items[i]);
                root.AddChild(new MultiMeshInstance3D { Multimesh=batch,MaterialOverride=material.Material });
            }
        }

        private void Deck(Node3D parent,float x1,float x2,float z1,float z2,float top,float depth=.62f)
        {
            float width=x2-x1,length=z2-z1;
            Box(parent,new((x1+x2)/2,top-depth/2,(z1+z2)/2),new(width,depth,length),stone,true);
            for(float z=z1+.55f;z<z2-.1f;z+=1.62f)
            {
                float j=Rand(-.09f,.09f);
                Detail(new(x1+.23f,top+.007f,z+j),new(.36f,.02f,1.46f),trim);
                Detail(new(x2-.23f,top+.007f,z-j),new(.36f,.02f,1.46f),trim);
                Detail(new((x1+x2)/2,top+.012f,z),new(width-.92f,.006f,.022f),seam);
                for(float x=x1+1.4f+Rand(0,.8f);x<x2-.75f;x+=1.75f)
                    Detail(new(x,top+.012f,z+.8f),new(.024f,.007f,1.58f),seam);
            }
        }

        private void Ramp(Node3D parent,Vector3 from,Vector3 to,float width)
        {
            Vector3 delta=to-from;
            float pitch=Mathf.Atan2(-delta.Y,delta.Z);
            var turn=new Vector3(pitch,0,0);
            var center=(from+to)/2-new Basis(Vector3.Right,pitch)*new Vector3(0,.29f,0);
            Box(parent,center,new(width,.58f,delta.Length()),stone,true,turn);
            for(int i=1;i<9;i++)
            {
                Vector3 at=from.Lerp(to,i/9f)+new Vector3(0,.017f,0);
                Box(parent,at,new(width-.18f,.035f,.12f),i%2==0 ? trim : seam,false,turn);
            }
        }

        private void Platforms()
        {
            var decks=Group("PlatformAndTerraces");
            Deck(decks,-7.02f,5.5f,-26,34,0,1.15f);
            Deck(decks,5.5f,11,7,18,0);
            Deck(decks,11,21.5f,1,19,0,.78f);
            Deck(decks,12,18,-10,1,0,1.3f);
            Deck(decks,9,21,-20,-10,0,.85f);
            Ramp(decks,new(15,-1.18f,-26),new(15,0,-20),5.5f);
            // A second slab under the stair starts at the exposed shore level.
            Deck(decks,11.8f,23.4f,-34,-26,-1.18f);
            Ramp(decks,new(21,-.38f,-41),new(21,-1.18f,-34),5.6f);
            Deck(decks,18.2f,26,-47,-41,-.38f);
            Deck(decks,20.5f,26,-50,-47,-.38f);
            Ramp(decks,new(24,.39f,-55),new(24,-.38f,-50),4f);
            Deck(decks,22,26,-58,-55,.39f,1.15f);
            Deck(decks,-21,-10,-29,34,-.43f,1.2f);
            Deck(decks,-10,-7.02f,27.5f,33.5f,-.43f);
            for(int step=1;step<=3;step++)
            {
                float height=.43f*step/3;
                Box(decks,new(-8.25f+step*.35f,-.43f+height/2,31.1f),new(.36f,height,3.6f),stone,true);
            }
            // The flooded service gallery can be visited and left by the ramp beside the main terrace.
            Deck(decks,5.5f,9.6f,6,7,-.02f);
            Ramp(decks,new(7.55f,-2.65f,-4),new(7.55f,-.02f,6),3.45f);
            Deck(decks,5.55f,9.8f,-10,-4,-2.65f);
            Deck(decks,-13,-5.98f,-38,34,-1.15f,.9f);
            Deck(decks,9.8f,11.3f,-10,6,-2.65f);
            Deck(decks,9.5f,20,-17,-10,-2.62f);

            for(int i=0;i<8;i++)
            {
                float z=-23+i*7.1f;
                Box(decks,new(.5f,-2.1f,z),new(9.9f,1.9f,1.5f),darkWet,true);
                Detail(new(5.3f,-1.66f,z),new(.42f,.42f,1.8f),darkWet);
            }
            for(int i=0;i<8;i++)
            {
                float height=1.18f-.1475f*i;
                Box(decks,new(19,-1.18f+height*.5f,-20.37f-i*.70f),new(2.4f,height,.70f),stone,true);
            }
            for(int i=0;i<120;i++)
            {
                float z=-25+i*.49f;
                Detail(new(-6.68f,.018f,z),new(.25f,.022f,.29f),yellow);
            }
        }

        // Individual voussoirs share a ring profile but have independent faces and recessed mortar joints.
        private void Ring(Node3D parent,float radius,float spring,float thickness,float depth,int first,int last,int segments,bool solid=false)
        {
            var surfaces=new SurfaceTool();
            surfaces.Begin(Godot.Mesh.PrimitiveType.Triangles);
            for(int i=first;i<last;i++)
            {
                float a=(i+.027f)*Mathf.Pi/segments,b=(i+.973f)*Mathf.Pi/segments;
                var shade=new Color(Rand(.76f,1),Rand(.79f,1),Rand(.74f,.96f));
                Vector3 Point(float r,float t,float z) => new(r*Mathf.Cos(t),spring+r*Mathf.Sin(t),z);
                Vector3[] p={
                    Point(radius,a,-depth/2),Point(radius,b,-depth/2),
                    Point(radius+thickness,b,-depth/2),Point(radius+thickness,a,-depth/2),
                    Point(radius,a,depth/2),Point(radius,b,depth/2),
                    Point(radius+thickness,b,depth/2),Point(radius+thickness,a,depth/2)
                };
                void Face(int u,int v,int w,int x)
                {
                    foreach(int index in new[]{u,w,v,u,x,w}){surfaces.SetColor(shade);surfaces.AddVertex(p[index]);}
                }
                Face(0,1,2,3);Face(7,6,5,4);Face(4,5,1,0);Face(3,2,6,7);Face(0,3,7,4);Face(1,5,6,2);
            }
            surfaces.GenerateNormals();
            var mesh=new MeshInstance3D { Mesh=surfaces.Commit(),MaterialOverride=stone };
            parent.AddChild(mesh);
            if(solid)mesh.CreateTrimeshCollision();
        }

        private void Pier(Node3D parent,float x,float z,float spring,float width,float baseY=0)
        {
            Box(parent,new(x,baseY+.19f,z),new(width+.38f,.38f,1.53f),stone,true);
            Box(parent,new(x,baseY+spring/2,z),new(width,spring,1.17f),stone,true);
            Box(parent,new(x,baseY+spring-.21f,z),new(width+.36f,.42f,1.53f),trim);
            Box(parent,new(x,baseY+spring-.51f,z),new(width+.21f,.11f,1.34f),bronze);
            for(float y=baseY+.53f;y<baseY+spring-.44f;y+=.52f)
            {
                Box(parent,new(x,y,z+.593f),new(width,.028f,.019f),seam);
                Box(parent,new(x,y,z-.593f),new(width,.028f,.019f),seam);
            }
        }

        private void Bay(Node3D parent,string name,Vector3 at,float yaw,float radius,float spring,int start=0,int end=13)
        {
            var frame=Group(name,parent,at,yaw);
            if(start==0)Pier(frame,radius+.37f,0,spring,1.08f);
            if(end==13)Pier(frame,-radius-.37f,0,spring,1.08f);
            Ring(frame,radius,spring,.74f,1.14f,start,end,13,true);
            Ring(frame,radius+.59f,spring,.19f,1.32f,start,end,13);
        }

        private void Vaults()
        {
            var hall=Group("HistoricStation");
            int bayIndex=0;
            foreach(float z in new[]{-20f,-11f,-2f,7f,16f,25f})
            {
                Bay(hall,"PlatformBay"+bayIndex,new(-.25f,0,z),0,4.68f,4.22f,0,bayIndex==5 ? 6 : 13);
                if(bayIndex is 0 or 1 or 3)
                    for(int j=1;j<8;j++)
                    {
                        int limit=bayIndex==1 ? 7-j/3 : bayIndex==3 ? 4+j/3 : 12;
                        var slab=Group("VaultRib"+bayIndex+"_"+j,hall,new(-.25f,0,z+j*.91f));
                        Ring(slab,4.72f,4.22f,.34f,.96f,bayIndex==3 ? 1 : 0,limit,13);
                    }
                bayIndex++;
            }
            for(int i=0;i<5;i++)Bay(hall,"SeaColonnade"+i,new(20.0f,0,2.1f+i*3.7f),Mathf.Pi/2,1.27f,2.08f,0,i==1 ? 8 : 13);
            Bay(hall,"TidalGate",new(15,0,-12),0,2.17f,2.7f);
            for(int i=0;i<7;i++)
            {
                float z=2.3f+i*2.48f;
                if(i is 1 or 4)continue;
                Box(hall,new(21.21f,.34f,z),new(.45f,.68f,2.23f),stone,true);
                Box(hall,new(21.21f,.74f,z),new(.60f,.14f,2.23f),trim);
            }
            Bay(hall,"OuterGate",new(15.45f,-1.18f,-28.7f),0,2.37f,2.4f);
            Bay(hall,"TunnelMouth",new(-9.25f,-1.15f,-26),0,2.31f,3.17f);
            Box(hall,new(-9.25f,1.6f,-36.2f),new(5.7f,5.5f,1.3f),dark,true);
            for(int k=0;k<5;k++)
            {
                float z=-27.7f-k*1.7f;
                Ring(Group("TunnelLining"+k,hall,new(-9.25f,-1.15f,z)),2.34f,3.17f,.51f,1.72f,0,13,13);
                foreach(float x in new[]{-11.98f,-6.5f})
                    Box(hall,new(x,.49f,z),new(.75f,3.3f,1.72f),stone,true);
            }
            for(int i=0;i<5;i++)
                Bay(hall,"ConcourseArch"+i,new(-13.8f,-.43f,-23+i*5.3f),Mathf.Pi/2,1.83f,3.65f,0,i==4 ? 8 : 13);
            Wall(hall,-20,-18,1.55f,20,4.8f);
            Wall(hall,-20,1,1.55f,10,3.7f);
            Wall(hall,-17,-23,4.4f,1.45f,4.55f);
            Wall(hall,-17,-12,4.4f,1.45f,2.95f);
            Deck(hall,-20,-14.4f,-29,-20,4.83f,.49f);
            Deck(hall,-20,-15.2f,-19.8f,-14,4.83f,.40f);
            for(int i=0;i<6;i++)
            {
                float z=-24+i*8.25f;
                Box(hall,new(-5.19f,2.1f,z),new(.63f,4.15f,1.24f),stone,true);
                if(i<4)Box(hall,new(-5.12f,4.31f,z+3.2f),new(.91f,.39f,7.0f),trim);
                for(int j=0;j<3;j++)
                    Box(hall,new(-4.866f,1.47f+j*.25f,z),new(.023f,.082f,.29f-j*.054f),bronze);
            }
            Wall(hall,9.6f,-15,1.17f,7,2.6f);
            Wall(hall,20.6f,-16,1.13f,6,2.7f);
            Wall(hall,20.75f,5.9f,1.19f,4.2f,1.55f);
            Wall(hall,18.75f,2.0f,4.6f,1.1f,1.7f);
            Wall(hall,19.2f,16.8f,3.7f,1.1f,1.6f);
            Pier(hall,18.6f,6.2f,2.24f,.99f);
            Pier(hall,18.6f,13.8f,2.24f,.99f);
            var shelter=Group("ShelterVault",hall,new(19.65f,0,7.2f));
            for(int i=0;i<6;i++)
                Ring(Group("ShelterStone"+i,shelter,new(0,0,i*.69f)),1.1f,2.18f,.32f,.72f,3,13-i/2,13);
            for(int i=0;i<7;i++)
            {
                float z=-19+i*3.7f;
                Detail(new(17.89f,-.72f,z),new(.24f,.24f,2.8f),darkWet);
                Detail(new(12.12f,-.87f,z+.1f),new(.22f,.27f,2.2f),trim);
            }
            for(int i=0;i<4;i++)
            {
                float z=-10.2f+i*3.2f;
                Bay(hall,"FloodedArcade"+i,new(8.6f,-2.65f,z),Mathf.Pi/2,.98f,1.64f,0,i==2 ? 6 : 13);
            }
            var relief=Group("SaltWornWaystones",hall,new(11.1f,0,-15));
            Box(relief,new(0,.92f,0),new(.68f,1.84f,.68f),stone,true);
            for(int i=0;i<4;i++)
            {
                float y=.73f+i*.23f;
                Box(relief,new(.351f,y,0),new(.028f,.14f,.14f),bronze,false,new(Mathf.Pi/4,0,0));
                Box(relief,new(.357f,y+.078f,.135f),new(.02f,.02f,.086f),trim);
            }
        }

        private void Wall(Node3D parent,float x,float z,float width,float length,float height)
        {
            Box(parent,new(x,height*.5f,z),new(width,height,length),stone,true);
            bool across=width>length;
            float reach=(across ? width : length)/2;
            for(float p=-reach+.3f;p<reach;p+=.55f)
            {
                float h=Rand(.10f,.81f);
                Detail(new(x+(across?p:0),height+h*.14f,z+(across?0:p)),new(across?.57f:width,h*.3f,across?length:.54f),iStone(),Rand(-.14f,.14f));
            }
            for(float y=.26f;y<height-.12f;y+=.41f)
                foreach(float sign in new[]{-1f,1f})
                    Detail(new(x+(across?0:sign*(width/2+.01f)),y,z+(across?sign*(length/2+.01f):0)),new(across ? width : .026f,.027f,across ? .026f : length),seam);
        }

        private Material iStone() => rng.Next(4) switch {0=>dark,1=>trim,2=>darkWet,_=>stone};

        private void Track()
        {
            var track=Group("RailBed");
            for(int i=0;i<115;i++)
            {
                float z=-36+i*.605f;
                Detail(new(-8.5f,-1.07f,z),new(3.15f,.18f,.19f),dark,Rand(-.03f,.03f));
                for(int j=0;j<4;j++)
                    Detail(new(Rand(-10.8f,-6.22f),-1.09f,z+Rand(-.25f,.25f)),new(Rand(.06f,.22f),Rand(.09f,.19f),Rand(.08f,.23f)),iStone(),Rand(0,3));
            }
            foreach(float x in new[]{-9.14f,-7.86f})
            {
                Box(track,new(x,-.91f,-1),new(.11f,.143f,70),dark);
                Box(track,new(x,-.84f,-1),new(.085f,.03f,70),rail);
            }
        }

        private readonly TorusMesh strap=new() { InnerRadius=.058f,OuterRadius=.081f,Rings=8,RingSegments=6 };

        private void Train()
        {
            var track=Group("StandingCommuterTrain");
            for(int car=0;car<3;car++)
            {
                var shell=Group("Car"+(car+1),track,new(-8.5f,0,20-car*14.68f));
                const float half=1.35f;
                Box(shell,new(0,-.25f,0),new(2.75f,.5f,14.2f),floor,true);
                Box(shell,new(0,2.63f,0),new(2.74f,.20f,14.18f),silver,true);
                Box(shell,new(0,2.80f,0),new(2.43f,.20f,14.02f),silver);
                Box(shell,new(0,2.93f,0),new(1.9f,.12f,13.85f),silver);
                foreach(float z in new[]{-5f,5f})
                {
                    Box(shell,new(0,3.08f,z),new(1.48f,.27f,1.21f),white);
                    for(int vent=0;vent<6;vent++)
                        Box(shell,new(0,3.22f,z-.42f+vent*.168f),new(1.19f,.019f,.05f),dark);
                    Box(shell,new(0,-.6f,z),new(2.43f,.42f,.91f),dark);
                    foreach(float x in new[]{-.91f,.91f})
                        Box(shell,new(x,-.63f,z),new(.22f,.48f,1.1f),rail);
                }
                foreach(float side in new[]{-1f,1f})
                {
                    float x=half*side;
                    bool doorOpen=side>0 && car==0;
                    Box(shell,new(x,2.51f,0),new(.15f,.24f,14.13f),silver);
                    Box(shell,new(x+side*.056f,2.39f,0),new(.044f,.076f,14.13f),stripe);
                    Box(shell,new(x+side*.041f,-.04f,0),new(.07f,.13f,14.13f),rail);
                    Box(shell,new(side*1.11f,2.72f,0),new(.38f,.093f,14.08f),silver,false,new(0,0,-side*.27f));
                    foreach(float z in new[]{-5.8f,-3.35f,0,3.35f,5.8f})
                    {
                        if(z==0 && doorOpen)continue;
                        float length=z==0 ? 1.26f : Math.Abs(z)>5 ? 2.5f : 2.4f;
                        Box(shell,new(x,.60f,z),new(.07f,1.2f,length),silver,true);
                        Box(shell,new(x,2.31f,z),new(.07f,.38f,length),silver,true);
                        foreach(float edge in new[]{-1f,1f})
                            Box(shell,new(x,1.68f,z+edge*(length/2-.038f)),new(.074f,1.0f,.076f),silver,true);
                        Mesh(shell,cube,glass,new(x,1.68f,z),new(.027f,.97f,length-.13f));
                        Box(shell,new(x,1.69f,z+.035f),new(.081f,.98f,.043f),rail);
                        Box(shell,new(x,1.20f,z),new(.087f,.045f,length),window);
                        Box(shell,new(x,2.15f,z),new(.087f,.044f,length),window);
                        Box(shell,new(x-side*.053f,2.31f,z+.12f),new(.030f,.096f,.69f),white);
                        Box(shell,new(x-side*.071f,2.31f,z-.14f),new(.014f,.067f,.13f),stripe);
                        Box(shell,new(x+side*.05f,.93f,z),new(.026f,.16f,length),stripe);
                        Box(shell,new(x+side*.06f,1.25f,z),new(.023f,.038f,length-.09f),rail);
                        Box(shell,new(x-side*.29f,.43f,z),new(.52f,.13f,length-.22f),blue);
                        Box(shell,new(x-side*.12f,.67f,z),new(.135f,.46f,length-.22f),blue);
                    }
                    float[] doors={-4.575f,-1.68f,1.68f,4.575f};
                    foreach(float z in doors)
                    {
                        bool open=doorOpen && Math.Abs(z)<2;
                        if(open)
                        {
                            Box(shell,new(x,2.36f,z),new(.09f,.32f,.94f),silver);
                            Box(shell,new(x,.027f,z),new(.22f,.034f,.94f),yellow,true);
                        }
                        else
                        {
                            Box(shell,new(x,.994f,z),new(.084f,1.99f,.96f),silver,true);
                            Box(shell,new(x+side*.049f,1.57f,z),new(.025f,.69f,.62f),window);
                            Box(shell,new(x+side*.057f,1.02f,z),new(.022f,2.01f,.033f),rail);
                        }
                    }
                    Box(shell,new(side*.84f,2.33f,0),new(.043f,.037f,13.5f),white);
                    Box(shell,new(side*.49f,2.52f,0),new(.19f,.026f,13.4f),white);
                    for(int i=0;i<22;i++)
                    {
                        float z=-6.4f+i*.60f;
                        Box(shell,new(side*.84f,2.26f,z),new(.029f,.16f,.034f),white);
                        Mesh(shell,strap,white,new(side*.84f,2.15f,z),Vector3.One,new(Mathf.Pi/2,0,0));
                    }
                    foreach(float z in doors)
                        Box(shell,new(side*.94f,1.18f,z+.44f),new(.032f,2.35f,.032f),yellow);
                }
                foreach(float z in new[]{-7.10f,7.10f})
                {
                    Box(shell,new(0,1.26f,z),new(2.67f,2.63f,.21f),silver,true);
                    Box(shell,new(0,1.76f,z+Mathf.Sign(z)*.12f),new(2.10f,.94f,.057f),window);
                    Box(shell,new(0,.79f,z+Mathf.Sign(z)*.154f),new(2.65f,.23f,.036f),stripe);
                    Box(shell,new(0,2.27f,z+Mathf.Sign(z)*.15f),new(.93f,.19f,.05f),dark);
                    Box(shell,new(0,1.18f,z-Mathf.Sign(z)*.119f),new(.82f,2.34f,.047f),white);
                    Box(shell,new(0,1.66f,z-Mathf.Sign(z)*.15f),new(.42f,.54f,.031f),window);
                    foreach(float x in new[]{-.99f,.99f})
                        Box(shell,new(x,.52f,z+Mathf.Sign(z)*.16f),new(.32f,.19f,.055f),white);
                }
            }
        }

        private void Ocean()
        {
            var shoreline=Group("TidalLandscape");
            var wind=new AudioStreamPlayer3D { Position=new(25,1,3),Stream=MeadowSounds.Wind,MaxDistance=70,UnitSize=16,VolumeDb=-21,Autoplay=true };
            shoreline.AddChild(wind);
            var water=WaterArt.Build(shoreline,Water,refractive:true);
            var farSea=(Material)water.MaterialOverride;
            foreach(var (left,right,near,far) in new[]{(119f,280f,-250f,250f),(-200f,-36f,-250f,250f),
                (-36f,119f,-250f,-85f),(-36f,119f,66f,250f)})
            {
                var patch=new PlaneMesh { Size=new(right-left,far-near) };
                Mesh(shoreline,patch,farSea,new((left+right)/2,SeaLevel-.018f,(near+far)/2),Vector3.One);
            }
            var bed=new SurfaceTool();
            bed.Begin(Godot.Mesh.PrimitiveType.Triangles);
            for(int x=-30;x<66;x+=2)
                for(int z=-62;z<44;z+=2)
                    foreach(var p in new[]{new Vector2(x,z),new Vector2(x+2,z),new Vector2(x,z+2),
                        new Vector2(x+2,z),new Vector2(x+2,z+2),new Vector2(x,z+2)})
                        bed.AddVertex(new(p.X,Water.Bed(p.X,p.Y),p.Y));
            bed.GenerateNormals();
            Mesh(shoreline,bed.Commit(),darkWet,Vector3.Zero,Vector3.One);
            for(int i=0;i<9;i++)
            {
                float z=-49+i*5.4f;
                Boulder(shoreline,new(-28+Rand(-2,2),1.8f,z),new(Rand(9,14),Rand(7,13),Rand(9,14)),true);
                Boulder(shoreline,new(-27,4.1f,z),new(Rand(8,15),Rand(5,10),Rand(7,11)));
            }
            for(int i=0;i<7;i++)
            {
                float x=-8+i*4.0f;
                Boulder(shoreline,new(x,2f,-48+Rand(-5,1)),new(Rand(5,12),Rand(4,10),Rand(9,17)),true);
            }
            for(int i=0;i<8;i++)
            {
                float z=-43+i*4.2f;
                Boulder(shoreline,new(26+Rand(-2,3),-2.7f,z),new(Rand(3,6),Rand(1.2f,3),Rand(2.3f,5.1f)),true);
                Boulder(shoreline,new(29+Rand(0,4),-3.1f,z+.5f),new(Rand(3.1f,6.5f),Rand(2,4),Rand(2.5f,5.1f)));
            }
            for(int i=0;i<7;i++)
            {
                float x=-27+i*3.6f;
                Boulder(shoreline,new(x,2.0f,-35+Rand(-4,2)),new(Rand(5.3f,10),Rand(6,13),Rand(7,12)),true);
            }
            for(int i=0;i<5;i++)
            {
                float z=-81+i*12.5f;
                float x=68+i*i*1.7f;
                for(int j=0;j<4;j++)
                    Boulder(shoreline,new(x+j*3,-3,z+j*2),new(Rand(11,23),Rand(7,15),Rand(11,20)));
                for(int j=0;j<3;j++)
                    Box(shoreline,new(x+j*3,3.7f,z+j*2),new(1.7f,Rand(7,13),1.6f),dark);
            }
            for(int i=0;i<12;i++)
            {
                float z=-33+i*3.34f;
                Boulder(shoreline,new(-24.6f,Rand(.25f,1.6f),z),new(Rand(3.8f,6.4f),Rand(3.5f,5.4f),Rand(3.6f,7.4f)),true);
            }
            foreach(var p in new[]{new Vector3(20,-.09f,-53.3f),new Vector3(27.9f,.06f,-53.1f),new Vector3(25,.68f,-59.8f)})
                Boulder(shoreline,p,new(3.8f,3.1f,3.8f),true);
            for(int i=0;i<20;i++)
                Boulder(shoreline,new(Rand(26,62),Rand(-4.7f,-2.9f),Rand(-10,34)),new(Rand(1,4),Rand(.8f,2.5f),Rand(1,4)));
        }

        private readonly Mesh[] rocks=Enumerable.Range(0,5).Select(RockMesh).ToArray();

        private static Mesh RockMesh(int seed)
        {
            var variation=new Random(seed*137+8);
            var mesh=new SurfaceTool();
            mesh.Begin(Godot.Mesh.PrimitiveType.Triangles);
            const int sides=9;
            var rings=new Vector3[5,sides];
            float[] heights={-.54f,-.37f,.15f,.39f,.52f};
            float[] radii={.63f,.55f,.47f,.37f,.18f};
            for(int j=0;j<sides;j++)
            {
                float phase=j*Mathf.Tau/sides;
                float side=.83f+variation.NextSingle()*.26f;
                for(int k=0;k<5;k++)
                {
                    float r=radii[k]*side*(.88f+variation.NextSingle()*.19f);
                    rings[k,j]=new(Mathf.Cos(phase)*r+.037f*k,heights[k]+(variation.NextSingle()-.5f)*.21f,Mathf.Sin(phase)*r-.027f*k);
                }
            }
            void Face(Vector3 a,Vector3 b,Vector3 c)
            {
                mesh.AddVertex(a);mesh.AddVertex(c);mesh.AddVertex(b);
            }
            for(int k=0;k<4;k++)
                for(int j=0;j<sides;j++)
                {
                    int next=(j+1)%sides;
                    Face(rings[k,j],rings[k+1,j],rings[k,next]);
                    Face(rings[k+1,j],rings[k+1,next],rings[k,next]);
                }
            for(int j=0;j<sides;j++)Face(rings[4,j],new(.13f,.52f,-.10f),rings[4,(j+1)%sides]);
            mesh.GenerateNormals();
            return mesh.Commit();
        }

        private void Boulder(Node3D parent,Vector3 at,Vector3 size,bool solid=false)
        {
            bool distant=at.X>64 || at.Z< -63;
            var rock=new MeshInstance3D { Mesh=rocks[rng.Next(rocks.Length)],MaterialOverride=distant ? darkWet : cliff,
                Position=at,Scale=size,Rotation=new(Rand(-.24f,.24f),Rand(0,6),Rand(-.22f,.22f)) };
            if(distant)rock.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
            parent.AddChild(rock);
            if(solid)GardenArt.StoneCollision(rock);
        }

        private void Dressing()
        {
            var plants=Group("CoastalSuccession");
            var fill=new OmniLight3D { Position=new(16.7f,2.35f,10.3f),OmniRange=5.8f,LightColor=new("b8dae4"),LightEnergy=.36f,ShadowEnabled=false };
            plants.AddChild(fill);
            var bounce=new OmniLight3D { Position=new(8.1f,-.63f,-3.4f),OmniRange=7f,LightColor=new("73b5ab"),LightEnergy=.55f,ShadowEnabled=false };
            plants.AddChild(bounce);
            foreach(var (center,y,count) in new[]{(new Vector2(19,9),0f,34),(new Vector2(18.7f,15.6f),0f,27),
                (new Vector2(10.5f,-17.1f),0f,33),(new Vector2(21,-33),-1.18f,25),(new Vector2(24,-44),-.38f,38),
                (new Vector2(3.6f,-22),0f,34),(new Vector2(3.3f,30.2f),0f,26)})
            {
                for(int i=0;i<count;i++)
                {
                    var at=new Vector3(center.X+Rand(-.85f,.85f),y,center.Y+Rand(-1.4f,1.4f));
                    Detail(at+Vector3.Up*.029f,new(Rand(.12f,.45f),Rand(.018f,.063f),Rand(.13f,.51f)),moss,Rand(0,6));
                    float h=Rand(.08f,.27f);
                    for(int blade=0;blade<3;blade++)
                        Detail(at+new Vector3(Rand(-.06f,.06f),h*.5f,Rand(-.06f,.06f)),new(.024f,h,.018f),blade==1 ? leaf : leafShade,Rand(0,6));
                }
                for(int i=0;i<6;i++)
                    Boulder(plants,new(center.X+Rand(-1.0f,1.0f),y+.035f,center.Y+Rand(-1.48f,1.48f)),new(Rand(.18f,.69f),Rand(.12f,.34f),Rand(.22f,.74f)));
            }
            Box(plants,Encounter-Vector3.Up*.095f,new(1.04f,.13f,.63f),stone,true,new(0,.24f,0));
            foreach(var p in new[]{new Vector3(19.5f,0,11.5f),new Vector3(19.3f,0,16.4f),new Vector3(10.1f,0,-17.7f),new Vector3(24,-.38f,-44)})
            {
                var tree=NatureModels.Tree(1,rng.Next(),true);
                Mesh(plants,tree.Trunk,GardenSurfaceMaterials.Bark,p,new(.73f,.73f,.73f));
                Mesh(plants,tree.Crown,leafShade,p,new(.73f,.73f,.73f));
            }
        }
    }
}
