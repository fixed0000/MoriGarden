using System.Linq;
using Godot;

namespace Mori;

public static class GardenLandscape
{
    internal static readonly Vector3[] IslandSteps={
        new(-20.95f,.095f,-9.75f),new(-19.65f,.125f,-9.68f),
        new(-18.35f,.15f,-9.78f),new(-17.05f,.18f,-9.93f),new(-15.73f,.21f,-10.09f)
    };
    internal static readonly Vector3 IslandBank=new(-22.52f,0,-9.75f);
    internal static readonly Vector3 IslandLanding=new(-14.05f,.32f,-10.22f);
    internal static readonly Vector3[] SouthPillars=MakeSouthPillars();
    // World offset of the Ruined Courtyard complex; every part of it is built in its local frame.
    internal static readonly Vector3 CourtyardOffset=new(-31,0,0);

    private static Vector3[] MakeSouthPillars()
    {
        var pillars=new Vector3[10];
        for (int i=0;i<pillars.Length;i++)
        {
            float angle=i*Mathf.Tau/pillars.Length;
            pillars[i]=new(6+Mathf.Cos(angle)*9,1.70f+(i%3)*.90f,27+Mathf.Sin(angle)*6);
        }
        return pillars;
    }

    public static void Build(Node3D root)
    {
        var rock=GardenSurfaceMaterials.Stone;
        var edge=new StaticBody3D { Name="NorthernMountainBoundary",Position=new(0,18,GardenArt.RearBoundary-3) };
        edge.SetMeta("unclimbable",true); edge.SetMeta("no_step",true);
        edge.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(2*GardenArt.GardenHalfWidth+30,48,6) } });
        root.AddChild(edge);
        foreach(float x in new[]{GardenArt.GardenMinX, GardenArt.GardenHalfWidth})
            GardenHorizon.Fence(root,x,GardenArt.RearBoundary+5,GardenArt.GardenHalfDepth-4);
        GardenHorizon.Build(root);
        ZoneArt.Solid(root,new(11,12,GardenArt.GardenHalfDepth+1),new(130,30,2));
        // Small island and the broken bridge in the main pond.
        var island=GardenArt.Surface(root,new CylinderMesh {
            TopRadius=1.10f, BottomRadius=3.05f, Height=.64f, RadialSegments=32 },
            new(-13.2f,0,-10.8f),Vector3.One,GardenSurfaceMaterials.Island);
        island.CreateConvexCollision();
        Palm(root,new(-13.2f,.32f,-10.8f));
        for (int i=0;i<IslandSteps.Length;i++)
        {
            var top=IslandSteps[i];
            float height=top.Y+.27f;
            var block=GardenArt.Surface(root,new CylinderMesh { BottomRadius=.75f,TopRadius=.43f,
                Height=height,RadialSegments=8 },top-Vector3.Up*height*.5f,Vector3.One,rock);
            block.RotationDegrees=new(0,i*17,0);
            block.CreateConvexCollision();
        }

        // (U.4.5) The whole complex (plaza, columns, fountain, sign, palms) moved 19 m toward the
        // garden centre: offset -12 -> -31, plaza centre (56,-1) -> (37,-1). Columns stay clear of
        // leisure route-2 (x=36); route-0 moved with the complex (same ID).
        var courtyard=new Node3D { Name="RuinedCourtyard",Position=CourtyardOffset }; root.AddChild(courtyard);
        GardenArt.Sign(courtyard,"RUINED COURTYARD",new(49,2,5),GardenArt.Cream);
        // The plaza is walked on as the flat lawn (Tamagochi stand at y=0, no colliders here), so the slab
        // and the paving sit almost flush with it: tops at 1.5 cm and 3 cm instead of 8 and 13.7 cm,
        // which had Tamagochi feet sinking into the tiles.
        GardenArt.Surface(courtyard,new BoxMesh(),new(68,-.025f,-1),new(28,.08f,21),rock);
        // The 84 paving slabs: one MultiMesh with a slight tone per slab (no colliders, as before).
        var paving=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,
            Mesh=new BoxMesh(),InstanceCount=12*7 };
        for (int x=0;x<12;x++)
            for (int z=0;z<7;z++)
            {
                paving.SetInstanceTransform(x*7+z,new Transform3D(Basis.FromScale(new(2.19f,.10f,2.72f)),
                    new(55.4f+x*2.27f,-.02f,-9.8f+z*2.85f)));
                paving.SetInstanceColor(x*7+z,new Color(1.06f,1.05f,1.03f).Darkened(((x+z)%4)*.05f));
            }
        courtyard.AddChild(new MultiMeshInstance3D { Name="CourtyardPaving",Multimesh=paving,MaterialOverride=rock,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
        for (int side=-1;side<=1;side+=2)
            for (int i=0;i<6;i++)
            {
                Vector3 basePos = new(56+i*4.7f,0,side*8.5f-1);
                float height = 2.1f+((i+side+1)%4)*.68f;
                Column(courtyard,basePos+Vector3.Up*.16f,.72f,.28f,rock);
                Column(courtyard,basePos+Vector3.Up*(height/2),.46f,height,rock).CreateConvexCollision();
                Column(courtyard,basePos+Vector3.Up*height,.62f,.24f,rock);
            }
        Column(courtyard,new(68,.23f,-1),3.8f,.42f,rock).CreateConvexCollision();
        WaterArt.Ellipse(courtyard,new(68,.525f,-1),new(3.45f,3.45f),"CourtyardWater");
        Column(courtyard,new(68,1.08f,-1),.51f,1.4f,rock).CreateConvexCollision();
        GardenArt.Ball(courtyard,new(68,1.8f,-1),new(.58f,.38f,.58f),new("568c9b")).MaterialOverride=WaterArt.Material(true,false);
        for (int i=0;i<4;i++)
            Palm(courtyard,new(42+i*7.5f,0,17+Mathf.Sin(i)*3));
        GardenArt.Sign(root,"SOUTH TERRACE",new(4,1.5f,16),GardenArt.Cream);
        foreach (var top in SouthPillars)
        {
            Column(root,new(top.X,top.Y*.5f,top.Z),.65f,top.Y,rock).CreateConvexCollision();
            Column(root,top+Vector3.Down*.06f,.72f,.12f,rock);
        }
        for (int i=0;i<9;i++)
        {
            float height=.16f+(i%4)*.075f;
            var slab=GardenArt.Surface(root,new BoxMesh(),new(1+i*1.1f,height*.5f,18+i*.82f),
                new(2.7f,height,2.1f),rock);
            slab.RotationDegrees=new(0,i*9,0);
            TerraceSlabCollision(root,slab.Position with {Y=0},i*9,new(2.7f,height,2.1f));
        }
        // (U.4.5) The slabs are a walkable terrace. A box collider made each one a 16–38 cm
        // vertical kerb that no Tamagochi body (capsule/sphere radius 0.14–0.17 m) can step onto,
        // while ground navigation still accepted the slab tops: walkers pressed into the edge
        // and slid along it. The collider keeps the slab's top and footprint and bevels its
        // sides at 40°, mostly outside the drawn edge, so the drawn slab is unchanged.
        // The tall boundary cliffs: textured stone with grassy shelves; rounded masses are drawn as
        // chiselled boulders while their colliders keep the old shape.
        for (int i=0;i<28;i++)
        {
            float x = GardenArt.GardenMinX-6+i*(GardenArt.GardenHalfWidth-GardenArt.GardenMinX+12)/27;
            for (int side=-1;side<=1;side+=2)
            {
                Mesh mass = (i%3) switch
                {
                    0 => new PrismMesh { LeftToRight=.18f+i%4*.18f },
                    1 => new SphereMesh { RadialSegments=5,Rings=3 },
                    _ => new CylinderMesh { TopRadius=.24f,BottomRadius=.56f,Height=1,RadialSegments=5 }
                };
                var at=new Vector3(x,side<0 ? 11.5f : 2.1f,side<0 ? GardenArt.RearBoundary-7 : GardenArt.GardenHalfDepth+Mathf.Sin(i)*2);
                var size=new Vector3(14+i%4,side<0 ? 29+i%5*2.2f : 7+i%5*1.8f,side<0 ? 15+i%3 : 8+i%3);
                var turn=new Vector3(0,i*29+side*12,side*(i%4-2)*5);
                if (mass is SphereMesh)
                {
                    GardenArt.RockMass(root,mass,at,size,turn,GardenSurfaceMaterials.Backdrop,i,noStep:true);
                    continue;
                }
                var cliff=GardenArt.Surface(root,mass,at,size,GardenSurfaceMaterials.Backdrop);
                cliff.RotationDegrees=turn;
                GardenArt.StoneCollision(cliff);
                foreach(var body in cliff.GetChildren().OfType<StaticBody3D>()) body.SetMeta("no_step",true);
            }
        }
    }

    public static void BuildCoastal(Node3D root) => CoastalCove.Build(root);

    internal const string WalkableRampMeta="walkable_ramp";
    internal const float TerraceBevelDegrees=40, TerraceBevelOutside=.7f;
    private static void TerraceSlabCollision(Node3D root,Vector3 center,float yawDegrees,Vector3 size)
    {
        float run=size.Y/Mathf.Tan(Mathf.DegToRad(TerraceBevelDegrees));
        float outside=run*TerraceBevelOutside, inside=run-outside;
        float hx=size.X*.5f, hz=size.Z*.5f;
        var points=new[]
        {
            new Vector3(-hx-outside,-.02f,-hz-outside),new Vector3(hx+outside,-.02f,-hz-outside),
            new Vector3(hx+outside,-.02f,hz+outside),new Vector3(-hx-outside,-.02f,hz+outside),
            new Vector3(-hx+inside,size.Y,-hz+inside),new Vector3(hx-inside,size.Y,-hz+inside),
            new Vector3(hx-inside,size.Y,hz-inside),new Vector3(-hx+inside,size.Y,hz-inside),
        };
        var body=new StaticBody3D{Name="TerraceSlabCollision",Position=center,RotationDegrees=new(0,yawDegrees,0)};
        body.SetMeta(WalkableRampMeta,true);
        body.AddChild(new CollisionShape3D{Shape=new ConvexPolygonShape3D{Points=points}});
        root.AddChild(body);
    }

    private static MeshInstance3D Column(Node3D parent,Vector3 at,float radius,float height,Material material) =>
        GardenArt.Surface(parent,new CylinderMesh { TopRadius=radius,BottomRadius=radius,Height=height,RadialSegments=24 },
            at,Vector3.One,material);

    private static void Palm(Node3D root,Vector3 position)
    {
        var trunk = GardenArt.Surface(root,new CylinderMesh { TopRadius=.17f,BottomRadius=.31f,Height=5.1f,RadialSegments=10 },
            position+Vector3.Up*2.55f,Vector3.One,GardenSurfaceMaterials.PalmBark);
        trunk.RotationDegrees = new(0,0,-8);
        trunk.CreateConvexCollision();
        for (int i=0;i<7;i++)
        {
            float angle=i*Mathf.Tau/7;
            var frond=GardenArt.Surface(root,new SphereMesh { RadialSegments=14,Rings=7 },
                position+new Vector3(Mathf.Sin(angle)*1.28f+.35f,5.05f,Mathf.Cos(angle)*1.28f),
                new(.56f,.16f,2.78f),GardenSurfaceMaterials.Crown);
            frond.Rotation = new(.25f,angle,0);
        }
    }
}
