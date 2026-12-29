using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The look of the Tamagochi: which model file is drawn, and the eyes painted on it. "Pelmeshek" (Assets/pelmeshek.glb,
// made for MoriGarden) has the same nodes and joints as the first temporary model, so every pose, prop and check
// works with either; MORI_TAMAGOCHI_MODEL=first shows the first one again.
public partial class ImportedTamagochi
{
    internal static readonly bool FirstModel=OS.GetEnvironment("MORI_TAMAGOCHI_MODEL")=="first";
    private static string ModelFile=>FirstModel ? "res://Assets/baby-tamagochi.glb" : "res://Assets/pelmeshek.glb";
    // (a little deeper than on the approved pictures: the garden light is brighter)
    // The default Tamagochi: pink with cream paws and black two-tone eyes.
    internal static readonly Color DefaultSkin=new("e8adba"), DefaultPaws=new("f8ebe5"), DefaultIris=new("2c2b38");

    // A Tamagochi from a coloured egg is that one colour all over; only its eyes differ.
    internal static Color IrisFor(string eggColor)=>new(eggColor switch
    {
        "Red"=>"2f7f6f", "Orange"=>"1f6f8f", "Yellow"=>"7a3f9a", "Green"=>"c9502f", "Cyan"=>"b8385f", "Blue"=>"e0902a",
        "Purple"=>"3fae8a", "Pink"=>"2f8f5b", "Brown"=>"1f7fa8", "Gray"=>"d9861c", "Black"=>"d9a12c", "White"=>"3d62c9", "Lime Green"=>"8a3f9e", _=>"2c2b38"
    });
    // Parts that keep their own colours when the body is painted.
    internal static bool IsFacePart(string name)=>name.Contains("Eye") || name.Contains("Blush");

    private static readonly Dictionary<(Color,bool),StandardMaterial3D> irisMaterials=new();
    internal static void SetIris(Node3D art,Color iris)
    {
        if(art is not ImportedTamagochi model || FirstModel)return;
        model.irisColor=iris;
        model.ink.AlbedoColor=iris==IrisFor("Black") ? new Color("efe3cd") : new Color("2c2733"); // light lines on black skin
        foreach(var eye in model.FindChildren("*_Eye","MeshInstance3D",true,false).OfType<MeshInstance3D>())
        {
            var material=IrisMaterial(iris,eye.Name.ToString().StartsWith("Left"));
            eye.SetSurfaceOverrideMaterial(0,material);
            if(model.lids.TryGetValue(eye,out var lid))lid.Half.SetShaderParameter("eye_texture",material.AlbedoTexture);
        }
    }
    private static StandardMaterial3D IrisMaterial(Color iris,bool left)
    {
        if(irisMaterials.TryGetValue((iris,left),out var known))return known;
        return irisMaterials[(iris,left)]=new StandardMaterial3D{AlbedoTexture=PaintEye(iris,left),Roughness=.82f,MetallicSpecular=.15f,
            TextureFilter=BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps};
    }
    // For checks: the outer edge of the eye (its rim, or the edge of its picture) is clearly apart from the skin.
    internal static bool EyesStandOut(Node3D art,Color skin)
    {
        foreach(var eye in art.FindChildren("*_Eye","MeshInstance3D",true,false).OfType<MeshInstance3D>())
        {
            if(FirstModel){if(eye.GetChildCount()==0)return false;continue;}
            if((eye.GetActiveMaterial(0) as StandardMaterial3D)?.AlbedoTexture is not {} picture)return false;
            var image=picture.GetImage();var edge=image.GetPixel(image.GetWidth()/2,image.GetHeight()-3);
            if(Mathf.Abs(edge.Luminance-skin.Luminance)<.35f)return false;
        }
        return true;
    }
    // What a drawing of this Tamagochi needs to know (PetLook), read from the model as it is shown.
    internal static void ReadLook(Node3D? art,PetLook look)
    {
        if(art is not ImportedTamagochi model)return;
        look.Iris=model.irisColor.ToHtml(false);look.Size=model.Scale.Y;look.Wide=model.development.X;look.Tall=model.development.Y;
        if(model.look.Grown){look.Crest=model.look.Stage==PetState.Chaos ? PetState.Chaos : model.look.Type;look.Mood=model.look.Mood;}
        if(FirstModel)return;
        var (main,paws,crest)=model.look.Colours(model.coat);look.Body=main.ToHtml(false);look.Paws=paws.ToHtml(false);if(model.look.Grown)look.CrestColour=crest.ToHtml(false);
    }
    private Color irisColor=DefaultIris;
    // TamagochiLookReview: no blinking in still pictures.
    internal void HoldBlink()=>blinkAt=float.MaxValue;
    // The two tones of the default skin: UV.x of the model says how much of the second colour a point has.
    private static StandardMaterial3D? defaultSkin;
    private static StandardMaterial3D DefaultSkinMaterial()
    {
        if(defaultSkin!=null)return defaultSkin;
        const int size=64;var image=Image.CreateEmpty(size,1,false,Image.Format.Rgb8);
        Color main=DefaultSkin.SrgbToLinear(),second=DefaultPaws.SrgbToLinear();
        for(int i=0;i<size;i++)image.SetPixel(i,0,main.Lerp(second,i/(size-1f)).LinearToSrgb());
        return defaultSkin=new StandardMaterial3D{AlbedoTexture=ImageTexture.CreateFromImage(image),Roughness=.85f,MetallicSpecular=.15f,TextureRepeat=false};
    }
    private static void DressDefault(Node scene)
    {
        if(FirstModel)return;
        foreach(var part in scene.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>())
            if(!IsFacePart(part.Name))part.SetSurfaceOverrideMaterial(0,DefaultSkinMaterial());
            else if(part.Name.ToString().Contains("Blush"))part.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
    }
    // The lines of the face (closed, smiling and squeezed eyes, the mouth): drawn on the skin with one ink, thin at
    // the ends. They have no thickness and follow the head.
    private readonly StandardMaterial3D ink=new(){AlbedoColor=new Color("2c2733"),CullMode=BaseMaterial3D.CullModeEnum.Disabled,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded};
    private MeshInstance3D InkLine(Node3D head,Vector3 centre,bool happy,int squint)
    {
        const int steps=28;const float half=.0037f;var surface=FaceSurface(head);
        Vector2 Point(int i)
        {
            float x=-1+2f*i/steps;
            return new Vector2(centre.X,centre.Y)+(squint!=0 ? new Vector2(squint*(Mathf.Abs(x)-.5f)*.040f,x*.022f) :
                happy ? new Vector2(x*.026f,.014f-.030f*MathF.Pow(Mathf.Abs(x),1.6f)) : new Vector2(x*.028f,.015f*x*x-.008f));
        }
        Vector3 On(Vector2 p){float z=surface(p);return new(p.X-centre.X,p.Y-centre.Y,float.IsNegativeInfinity(z) ? 0 : z+.0012f-centre.Z);}
        Vector2 Across(int i)
        {
            float x=-1+2f*i/steps;
            return (Point(Math.Min(steps,i+1))-Point(Math.Max(0,i-1))).Orthogonal().Normalized()*half*MathF.Sqrt(MathF.Max(.05f,1-x*x*x*x));
        }
        var ribbon=new SurfaceTool();ribbon.Begin(Mesh.PrimitiveType.Triangles);
        for(int i=0;i<steps;i++)
        {
            var a=Point(i);var b=Point(i+1);var u=Across(i);var v=Across(i+1);
            foreach(var p in new[]{a-u,b-v,b+v,a-u,b+v,a+u})ribbon.AddVertex(On(p));
        }
        ribbon.GenerateNormals();
        return new(){Name="FaceLine",Mesh=ribbon.Commit(),MaterialOverride=ink,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
    }
    // The light over the head: a small drop.
    private static ArrayMesh? drop;
    private static ArrayMesh DropMesh()
    {
        if(drop!=null)return drop;
        const int around=20,rings=18;var shape=new SurfaceTool();shape.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 At(int ring,int k)
        {
            float t=ring*Mathf.Pi/rings,a=k*Mathf.Tau/around,r=.031f*Mathf.Sin(t);
            if(t>Mathf.Pi/2)r*=1-.62f*Mathf.Pow((t-Mathf.Pi/2)/(Mathf.Pi/2),1.2f);
            float y=-.031f*Mathf.Cos(t);if(y>0)y*=1.75f;
            return new(r*Mathf.Cos(a),y,r*Mathf.Sin(a));
        }
        shape.SetSmoothGroup(0);
        for(int i=0;i<rings;i++)for(int k=0;k<around;k++)
            foreach(var p in new[]{At(i,k),At(i+1,k+1),At(i,k+1),At(i,k),At(i+1,k),At(i+1,k+1)})shape.AddVertex(p);
        shape.Index();shape.GenerateNormals();return drop=shape.Commit();
    }
    // White around, the iris in two tones (dark above, light below) and one highlight. In the space of the eye:
    // -1..1 across and up. The irises look a little towards the nose; the highlight is on the same side of both.
    private static ImageTexture PaintEye(Color iris,bool left)
    {
        const int size=192;var image=Image.CreateEmpty(size,size,true,Image.Format.Rgb8);
        Color dark=Shade(iris,.50f),light=Shade(iris,1.25f,.03f),white=new("fdfdfa");
        float nose=left ? -.06f : .06f;
        static float Inside(float x,float y,float rx,float ry)
        {
            float r=MathF.Sqrt(x*x/(rx*rx)+y*y/(ry*ry));
            return Mathf.Clamp((1-r)*MathF.Min(rx,ry)*size/2+.5f,0,1); // one texel of soft edge
        }
        for(int j=0;j<size;j++)for(int i=0;i<size;i++)
        {
            float x=(i+.5f)/size*2-1,y=1-(j+.5f)/size*2;
            var tone=light.Lerp(dark,Mathf.SmoothStep(.03f,.12f,y));
            var c=white.Lerp(tone,Inside(x-nose,y,.76f,.76f));
            image.SetPixel(i,j,c.Lerp(Colors.White,Inside(x+.25f-nose,y-.30f,.21f,.19f)));
        }
        image.GenerateMipmaps();return ImageTexture.CreateFromImage(image);
    }
    // Brightness in linear light, as the shades were mixed for the approved pictures.
    private static Color Shade(Color c,float k,float add=0)
    {
        var l=c.SrgbToLinear();return new Color(MathF.Min(1,l.R*k+add),MathF.Min(1,l.G*k+add),MathF.Min(1,l.B*k+add)).LinearToSrgb();
    }
}
