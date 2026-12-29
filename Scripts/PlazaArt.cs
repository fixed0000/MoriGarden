using Godot;

namespace Mori;

internal static class PlazaArt
{
    internal static void Build(Node3D root)
    {
        Color ash=new("a49d88"), tile=new("aeb4a1"), oak=new("695844"), trim=new("c8bea2");
        void Piece(Vector3 at,Vector3 size,Color color,bool solid=false)
        {
            var mesh=GardenArt.Shape(root,new BoxMesh(),at,size,color);
            if(solid)mesh.CreateConvexCollision();
        }
        Piece(new(0,-.10f,0),new(27,.20f,25),tile);
        for(int x=-6;x<=6;x++)
        for(int z=-5;z<=5;z++)
            Piece(new(x*2,.005f,z*2),new(1.97f,.018f,1.97f),tile.Darkened(.025f*((x*x+z*z)%4)));
        GardenArt.Cylinder(root,new(0,.024f,0),3.2f,.016f,new("858f7d"));
        GardenArt.Cylinder(root,new(0,.034f,0),2.85f,.016f,new("c4b895"));
        GardenArt.Cylinder(root,new(0,.044f,0),2.48f,.016f,new("a7ac92"));

        foreach(int side in new[]{-1,1})
        {
            Piece(new(side*13.2f,2.7f,0),new(.65f,5.4f,25),ash,true);
            Piece(new(0,2.7f,side*12.3f),new(27,5.4f,.65f),ash,true);
            Piece(new(side*13f,.7f,0),new(.86f,1.4f,25),new("798576"));
            Piece(new(0,.7f,side*12.1f),new(27,1.4f,.86f),new("798576"));
            Piece(new(side*12.91f,1.43f,0),new(.20f,.14f,25),trim);
            Piece(new(0,1.43f,side*11.98f),new(27,.14f,.20f),trim);
            Piece(new(side*13.0f,5.58f,0),new(.9f,.32f,25),oak);
            Piece(new(0,5.58f,side*12.1f),new(27,.32f,.9f),oak);
            foreach(float x in new[]{-9f,-3f,3f,9f})
            {
                Piece(new(x,3.35f,side*11.88f),new(.64f,3.75f,.32f),ash.Darkened(.13f));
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
                Piece(new(side*11.9f,3.2f,z),new(.16f,.36f,.27f),trim);
                root.AddChild(new OmniLight3D{Position=new(side*11.55f,3.3f,z),
                    LightColor=new("f2d6a1"),LightEnergy=.42f,OmniRange=7});
            }
        }
        foreach(int side in new[]{-1,1})
        foreach(float z in new[]{-10.2f,10.1f})
        {
            float x=side*10.6f;
            GardenArt.Cylinder(root,new(x,.34f,z),.8f,.68f,new("777d6c")).CreateConvexCollision();
            for(int leaf=0;leaf<8;leaf++)
            {
                float angle=leaf*Mathf.Tau/8;
                var foliage=GardenArt.Shape(root,new SphereMesh{RadialSegments=10,Rings=5},
                    new(x+Mathf.Cos(angle)*.39f,.89f+leaf%3*.14f,z+Mathf.Sin(angle)*.39f),
                    new(.38f,.84f,.29f),new Color("627a55").Lightened(.045f*(leaf%3)));
                foliage.Rotation=new(.38f,angle,.32f);
            }
        }
        var limestone=new PortalArt.Style(3.25f,3.8f,.50f,.86f,ash,new("80afa0"));
        PortalArt.Build(root,new(0,0,-10),0,"Mori Garden",limestone);
        PortalArt.Build(root,ZoneArt.PlazaCoastalGate,0,"Coastal Cove",limestone with{Tint=new("74aeb6")});
        PortalArt.Build(root,new(0,0,10),Mathf.Pi,"Marble Isle",limestone with{Masonry=new("efece4"),Tint=new("8fc4d6")});
        PortalArt.Build(root,ZoneArt.PlazaStadiumPad,0,"Star Stadium",
            limestone with{Masonry=oak,Tint=new("bda674"),CrownRatio=.78f});
        // G.3A: the Tamagochi Academy, a warm timber arch on the west side.
        PortalArt.Build(root,ZoneArt.PlazaAcademyGate,0,"Tamagochi Academy",
            limestone with{Masonry=new("8a6a4c"),Tint=new("d8b77c"),CrownRatio=.86f});
        Piece(ZoneArt.PlazaShop+new Vector3(0,.47f,0),new(2.45f,.92f,1.16f),oak,true);
        Piece(ZoneArt.PlazaShop+new Vector3(0,.98f,0),new(2.55f,.13f,1.27f),trim);
        root.AddChild(new Label3D{Text="Egg Shop",Position=ZoneArt.PlazaShop+Vector3.Up*1.67f,
            Billboard=BaseMaterial3D.BillboardModeEnum.Enabled,FontSize=50,PixelSize=.009f,
            OutlineSize=9,Modulate=GardenArt.Cream});
    }
}
