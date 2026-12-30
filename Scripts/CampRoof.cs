using Godot;

namespace Mori;

// Over every fire of a camp: a cloth on four poles, high enough to stand under, so that the fire goes on burning in the rain.
// Beside it the things of somebody who is on the way: a rucksack with a rolled mat, and firewood kept dry.
internal static class CampRoof
{
    // A pole stops who walks into it, but nobody can hide behind it.
    internal const string Thin="thin_cover";
    internal const float Dry=1.85f,Reach=1.78f;
    private static StandardMaterial3D Skin(string color,float rough=.92f)=>new() { AlbedoColor=new(color),Roughness=rough,MetallicSpecular=.18f };
    internal static void Raise(Campfire fire,CampKind kind)
    {
        var (cloth,edge)=kind switch { CampKind.Shore=>("a89a78","8b7d5e"),CampKind.Mountain=>("8f7a52","75633f"),CampKind.Snow=>("8c6f52","6d553e"),CampKind.Ruins=>("8d8a6c","716e54"),_=>("7b8058","636846") };
        var roof=new Node3D { Name="CampRoof" };fire.AddChild(roof);
        MeshInstance3D Piece(Mesh mesh,Material skin,Transform3D at,bool shadow=true)
        {var part=new MeshInstance3D { Mesh=mesh,MaterialOverride=skin,Transform=at,VisibilityRangeEnd=90,CastShadow=shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };roof.AddChild(part);return part;}
        void Rod(Vector3 a,Vector3 b,float r,Material skin,bool shadow=true){var line=b-a;Piece(new CylinderMesh { TopRadius=r*.8f,BottomRadius=r,Height=line.Length(),RadialSegments=7 },skin,new(new Basis(new Quaternion(Vector3.Up,line.Normalized())),(a+b)*.5f),shadow);}
        var wood=Skin("6d5236");var cord=Skin("b8ac90");var corners=new Vector3[4];int k=0;
        foreach(var (x,z,y) in new[]{(-Reach,-Reach,2.45f),(Reach,-Reach,2.38f),(Reach,Reach,2.86f),(-Reach,Reach,2.92f)})
        {
            corners[k++]=new(x,y,z);Rod(new(x,-.35f,z),new(x,y+.09f,z),.036f,wood);
            Rod(new(x,y,z),new(x*1.34f,.0f,z*1.34f),.006f,cord,false);Rod(new(x*1.34f,-.12f,z*1.34f),new(x*1.36f,.10f,z*1.36f),.016f,wood,false);
            var body=new StaticBody3D { Position=new(x,1.1f,z) };body.AddToGroup(Thin);body.AddChild(new CollisionShape3D { Shape=new CylinderShape3D { Radius=.05f,Height=2.6f } });roof.AddChild(body);
        }
        var tool=new SurfaceTool();tool.Begin(Mesh.PrimitiveType.Triangles);const int n=12;var light=new Color(cloth);var dark=new Color(edge);
        Vector3 On(float u,float v)=>corners[0].Lerp(corners[1],u).Lerp(corners[3].Lerp(corners[2],u),v)+Vector3.Down*(.17f*Mathf.Sin(u*Mathf.Pi)*(.35f+.65f*Mathf.Sin(v*Mathf.Pi))+.03f*Mathf.Sin(u*Mathf.Pi*2)*Mathf.Sin(v*Mathf.Pi));
        for(int i=0;i<n;i++)for(int j=0;j<n;j++)
        {
            float a=(float)i/n,b=(i+1f)/n,c=(float)j/n,d=(j+1f)/n;var color=i is 0 or n-1 || j is 0 or n-1 ? dark : light.Lerp(dark,.12f*((i*5+j*3)%3));
            foreach(var p in new[]{On(a,c),On(b,c),On(b,d),On(a,c),On(b,d),On(a,d)}){tool.SetColor(color);tool.SetSmoothGroup(0);tool.AddVertex(p-Vector3.Up*2.5f);}
        }
        tool.GenerateNormals();
        // Near the camera the cloth gives way, so that it never hides who sits under it.
        var skin=new StandardMaterial3D { VertexColorUseAsAlbedo=true,VertexColorIsSrgb=true,Roughness=.95f,MetallicSpecular=.08f,CullMode=BaseMaterial3D.CullModeEnum.Disabled,BacklightEnabled=true,Backlight=light.Darkened(.55f),
            DistanceFadeMode=BaseMaterial3D.DistanceFadeModeEnum.PixelDither,DistanceFadeMinDistance=2.6f,DistanceFadeMaxDistance=5.2f };
        Piece(tool.Commit(),skin,new(Basis.Identity,Vector3.Up*2.5f)).Name="CampCloth";
        // The rucksack leans against a pole, a rolled mat on top; the firewood lies under the edge of the cloth.
        var pack=new Vector3(-1.50f,0,-1.42f);var lean=new Basis(Vector3.Up,.75f)*new Basis(Vector3.Right,-.16f);
        Piece(new CapsuleMesh { Radius=.18f,Height=.50f,RadialSegments=14,Rings=6 },Skin("6f5a3c"),new(lean.Scaled(new(1,1,.8f)),pack+Vector3.Up*.25f));Piece(new BoxMesh { Size=new(.22f,.15f,.09f) },Skin("87704c"),new(lean,pack+new Vector3(.11f,.18f,.10f)));
        Piece(new CylinderMesh { TopRadius=.075f,BottomRadius=.075f,Height=.42f,RadialSegments=12 },Skin("5f6b62"),new(lean*new Basis(Vector3.Back,Mathf.Pi/2),pack+Vector3.Up*.53f));Barrier.Round(roof,pack,.20f,1.2f);
        for(int i=0;i<6;i++)Piece(new CylinderMesh { TopRadius=.045f,BottomRadius=.05f,Height=.48f,RadialSegments=8 },Skin(i%2==0 ? "6b4f35" : "7c5f41"),new(new Basis(Vector3.Up,.75f+.1f*(i%3))*new Basis(Vector3.Back,Mathf.Pi/2),new Vector3(-1.48f,.05f+(i/3)*.085f,1.40f+(i%3)*.10f)));
    }
}
