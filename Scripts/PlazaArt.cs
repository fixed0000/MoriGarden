using System.Linq;
using Godot;

namespace Mori;

internal static class PlazaArt
{
    internal static void Build(Node3D root)
    {
        Color plaster=new("e6d9ba"),oak=new("876649"),trim=new("d9c9a2"),teal=new("3f6f6b");
        MeshInstance3D Piece(Vector3 at,Vector3 size,Color color,bool solid=false)
        {
            var mesh=GardenArt.Shape(root,new BoxMesh(),at,size,color);
            if(solid)mesh.CreateConvexCollision();return mesh;
        }
        foreach(int side in new[]{-1,1})
        {
            Piece(new(side*13.2f,2.7f,0),new(.65f,5.4f,25),plaster,true);
            Piece(new(0,2.7f,side*12.3f),new(27,5.4f,.65f),plaster,true);
            Piece(new(side*13f,.7f,0),new(.86f,1.4f,25),teal);
            Piece(new(0,.7f,side*12.1f),new(27,1.4f,.86f),teal);
            Piece(new(side*12.91f,1.43f,0),new(.20f,.14f,25),trim);
            Piece(new(0,1.43f,side*11.98f),new(27,.14f,.20f),trim);
            Piece(new(side*13.0f,5.58f,0),new(.9f,.32f,25),oak);
            Piece(new(0,5.58f,side*12.1f),new(27,.32f,.9f),oak);
            foreach(float x in new[]{-9f,-3f,3f,9f})
            {
                Piece(new(x,3.35f,side*11.88f),new(.64f,3.75f,.32f),plaster.Darkened(.10f));
                Piece(new(x,5.02f,side*11.75f),new(.89f,.21f,.48f),trim);
                Piece(new(x,2.1f,side*11.73f),new(.92f,.14f,.57f),trim);
            }
            // The four ceiling strips leave a central skylight above the compass floor.
            Piece(new(side*9.3f,6.45f,0),new(8,.36f,25),oak);
            Piece(new(0,6.45f,side*9f),new(10.6f,.36f,7),oak);
            foreach(float z in new[]{-9f,-3f,3f,9f})
            {
                Piece(new(side*12.65f,3.15f,z),new(.56f,6.3f,.58f),oak);
                Piece(new(side*8.9f,6.15f,z),new(8.05f,.5f,.38f),oak);
                root.AddChild(new OmniLight3D{Position=new(side*10.6f,4.4f,z),
                    LightColor=new("ffdca3"),LightEnergy=1.15f,OmniRange=9.5f});
            }
        }
        var limestone=new PortalArt.Style(3.25f,3.8f,.50f,.86f,new("b9ae92"),new("80afa0"));
        PortalArt.Build(root,ZoneArt.PlazaGardenGate,0,"Mori Garden",limestone with{View="garden"});
        PortalArt.Build(root,ZoneArt.PlazaCoastalGate,-Mathf.Pi/2,"Coastal Cove",limestone with{Masonry=new("d9c69c"),Tint=new("74aeb6"),View="coastal-cove"});
        PortalArt.Build(root,ZoneArt.PlazaIsleGate,Mathf.Pi,"Marble Isle",limestone with{Masonry=new("efece4"),Tint=new("8fc4d6"),View=WorldCatalog.Isle});
        PortalArt.Build(root,WorldTravel.Point(WorldCatalog.Default.Routes.Single(route=>route.Id=="plaza-village").Entrance),
            -Mathf.Pi/2,"Tamagochi Village",limestone with{Masonry=new("b29a74"),Tint=new("a7ad76")});
        PortalArt.Build(root,ZoneArt.PlazaStadiumPad,-Mathf.Pi/2,"Star Stadium",
            limestone with{Masonry=new("8d4a3c"),Tint=new("e0b65a"),CrownRatio=.78f,View="stadium"});
        // G.3A: the Tamagochi Academy, a warm timber arch on the west side.
        PortalArt.Build(root,ZoneArt.PlazaAcademyGate,Mathf.Pi/2,"Tamagochi Academy",
            limestone with{Masonry=new("8a6a4c"),Tint=new("d8b77c"),CrownRatio=.86f,View=WorldCatalog.Academy});
        Piece(ZoneArt.PlazaShop+new Vector3(0,.47f,0),new(2.45f,.92f,1.16f),oak,true);
        Piece(ZoneArt.PlazaShop+new Vector3(0,.98f,0),new(2.55f,.13f,1.27f),trim);
        root.AddChild(new Label3D{Text="Egg Shop",Position=ZoneArt.PlazaShop+Vector3.Up*2.95f,
            Billboard=BaseMaterial3D.BillboardModeEnum.Enabled,FontSize=50,PixelSize=.0068f,
            OutlineSize=9,Modulate=GardenArt.Cream});
        PlazaHall.Build(root);
    }
}
