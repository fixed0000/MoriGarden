using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The coat its genes give a Pet: the colour of its egg (null: Normal), one tone or two, shiny or matt.
internal readonly record struct TamagochiCoat(Color? Pigment,bool TwoTone,bool Shiny)
{
    internal static readonly TamagochiCoat Default=new(null,true,false);
    // Black is lifted a little: a picture on a body cannot glow, and its round shapes must still be seen.
    internal Color Own=>Pigment is {} c ? c.Luminance<.02f ? new Color("22232b") : c : ImportedTamagochi.DefaultSkin;
}

// The design of a grown Pet: which head it has (Tools/tamagochi_forms.py), its colours and the light over it. It is
// decided in a cocoon by the specialization and the Alignment of that moment, and stays until the next cocoon. An adult
// looks like its specialization; the Chaos form has three looks of its own, one for each Alignment.
internal readonly record struct TamagochiLook(string Stage,string Type,string Mood)
{
    internal static readonly TamagochiLook Child=new(PetState.Child,"","Neutral");
    internal static TamagochiLook Of(PetState state)=>!state.Grown ? Child : new(state.InChaosForm ? PetState.Chaos : PetState.Adult,state.Specialization,state.FormAlignment);
    internal bool Grown=>Stage!=PetState.Child;
    internal string Head=>Stage==PetState.Chaos ? "HeadChaos"+Mood : "Head"+Type+Mood;
    internal string? Light=>!Grown ? null : Mood=="Light" ? "LightStar" : Mood=="Dark" ? "LightMoon" : null;
    // The colour of the crest of a Pet without an egg colour of its own.
    private Color Accent=>new(Type switch{"Swim"=>"3f9fc4","Fly"=>"9a78dc","Run"=>"5fae5c","Power"=>"dd6a3c",_=>"eeb04e"});
    // The last colour of a patterned crest: only the Neutral Chaos form has a pattern.
    internal Color? Tip(TamagochiCoat coat)=>Stage!=PetState.Chaos || Mood!="Neutral" ? null : !coat.TwoTone ? coat.Pigment==null ? ImportedTamagochi.DefaultSkin.Lerp(Colors.White,.45f) : null : Accent.Lerp(new Color(Type is "Normal" or "Power" ? "f7d774" : "b9f0ea"),.75f);
    // Body, paws, crest. Only a Normal Pet changes its colour with its Alignment; one of another colour keeps it whatever
    // it grows into. Mono-tone is that one colour all over, Two-tone adds a second one to paws and crest: cream for a
    // child, the colour of the specialization for a grown Pet.
    internal (Color Main,Color Paws,Color Crest) Colours(TamagochiCoat coat,float mood=0)
    {
        bool chaos=Stage==PetState.Chaos;Color accent=Accent;
        if(coat.Pigment is {} own)
        {
            if(!coat.TwoTone)return (own,own,own);
            own=coat.Own;
            if(!Grown)return (own,Apart(own,new Color("fff1e6"),new Color("e6b892")),own);
            accent=Mood switch{"Light"=>accent.Lerp(Colors.White,.35f),"Dark"=>accent.Darkened(.30f),_=>accent};
            accent=Apart(own,accent,accent.Lerp(accent.Luminance>.35f ? Colors.Black : Colors.White,.50f));
            return (own,accent.Lerp(own.Luminance>.75f ? accent : Colors.White,.15f),accent);
        }
        Color main=!Grown ? ImportedTamagochi.DefaultSkin : Mood switch
        {
            "Light"=>new Color(chaos ? "efe8e2" : "f0d9d6"),"Dark"=>new Color(chaos ? "3d3953" : "6d4d68"),_=>ImportedTamagochi.DefaultSkin // pink as it was born
        };
        // A child of the ordinary colour turns towards its Alignment little by little.
        if(!Grown && mood!=0)main=main.Lerp(mood>0 ? new Color("f4e6e2") : new Color("8d6784"),.55f*Mathf.Abs(mood));
        if(!coat.TwoTone)return (main,main,main);
        if(!Grown)return (main,ImportedTamagochi.DefaultPaws,main);
        return Mood switch
        {
            "Light"=>(main,accent.Lerp(Colors.White,.45f),accent.Lerp(Colors.White,.12f)),
            "Dark"=>(main,accent.Darkened(.30f),accent.Darkened(.12f)),
            _=>(main,accent.Lerp(Colors.White,.28f),accent)
        };
    }
    // The second colour, unless it can hardly be told from the first.
    private static Color Apart(Color own,Color second,Color instead)
    {
        float r=own.R-second.R,g=own.G-second.G,b=own.B-second.B;return r*r+g*g+b*b<.085f ? instead : second;
    }
}

internal static class TamagochiForms
{
    private static Dictionary<string,Mesh>? meshes;
    internal static Mesh Mesh(string name)
    {
        if(meshes==null)
        {
            // Read like the model itself: straight from the file, so nothing has to be imported first.
            var document=new GltfDocument();var state=new GltfState();
            if(document.AppendFromFile(ProjectSettings.GlobalizePath("res://Assets/tamagochi-forms.glb"),state)!=Error.Ok)throw new InvalidOperationException("Could not load the forms of the Tamagochi");
            var all=new Dictionary<string,Mesh>();var scene=document.GenerateScene(state);
            void Visit(Node node){if(node is MeshInstance3D {Mesh:{} mesh})all[node.Name.ToString()]=mesh;foreach(var child in node.GetChildren())Visit(child);}
            Visit(scene);scene.Free();meshes=all;
        }
        return meshes[name];
    }
    // Pictures that colour a default Pet. The body: across from its colour to that of the paws. The head: up along the
    // crest to its colour, across the distance to the mark on the forehead. "tip" (the Neutral Chaos form) adds the pattern: a
    // band round the paws and the crest, and the crest goes over into a third colour at its end.
    // Shiny: the same colours under a smooth skin that catches the light and the sky.
    internal static StandardMaterial3D Gloss(StandardMaterial3D skin,bool shiny)
    {
        if(!shiny)return skin;
        skin.Roughness=.13f;skin.MetallicSpecular=.95f;skin.Metallic=.22f;skin.RimEnabled=true;skin.Rim=.75f;skin.RimTint=.35f;return skin;
    }
    private static readonly Dictionary<(bool,Color,Color,Color?,bool),StandardMaterial3D> skins=new();
    internal static StandardMaterial3D Skin(bool head,Color main,Color second,Color? tip,bool shiny=false)
    {
        if(skins.TryGetValue((head,main,second,tip,shiny),out var known))return known;
        const int size=128;var image=Image.CreateEmpty(size,head ? size : 1,false,Image.Format.Rgb8);
        Color a=main.SrgbToLinear(),b=second.SrgbToLinear();
        static float Band(float t,float from,float to)=>Mathf.Clamp((t-from)*60+.5f,0,1)*Mathf.Clamp((to-t)*60+.5f,0,1);
        Color Along(float t)
        {
            var c=a.Lerp(b,Mathf.SmoothStep(0,.9f,t));if(tip is not {} end)return c;
            c=c.Lerp(end.SrgbToLinear(),Mathf.SmoothStep(.62f,.95f,t));return c.Lerp(a.Lerp(Colors.White,.55f),Band(t,.40f,.50f));
        }
        for(int j=0;j<image.GetHeight();j++)for(int i=0;i<size;i++)
        {
            float x=i/(size-1f);
            var c=!head ? a.Lerp(b,x).Lerp(a.Lerp(Colors.White,.55f),tip==null ? 0 : Band(x,.50f,.68f)) : Along(j/(size-1f)).Lerp(b,Mathf.Clamp((x-.5f)*40+.5f,0,1));
            image.SetPixel(i,j,c.LinearToSrgb());
        }
        return skins[(head,main,second,tip,shiny)]=Gloss(new StandardMaterial3D{AlbedoTexture=ImageTexture.CreateFromImage(image),Roughness=.85f,MetallicSpecular=.15f,TextureRepeat=false},shiny);
    }
}

public partial class ImportedTamagochi
{
    // The head that is drawn for a grown Pet. The child's head stays in its place unseen: the face hangs on it, and what
    // touches the floor, a hand or a ball meets that round head; the crest is soft.
    internal const string CrestedHead="CrestedHead";
    private TamagochiLook look=TamagochiLook.Child;
    private TamagochiCoat coat=TamagochiCoat.Default;
    internal TamagochiLook Look=>look;
    private void TakeLook(TamagochiLook next)
    {
        if(FirstModel || look==next)return;
        look=next;DrawLook();
    }
    // Given once when the model is made (null: a Normal Pet).
    internal static void SetCoat(Node3D art,Color? color,bool twoTone,bool shiny)
    {
        if(art is not ImportedTamagochi model || FirstModel)return;
        model.coat=new(color,twoTone,shiny);model.DrawLook();
    }
    internal TamagochiCoat Coat=>coat;
    private void DrawLook()
    {
        if(FindChild("HeadPivot",true,false) is not Node3D pivot || pivot.GetNodeOrNull<MeshInstance3D>("Head_1") is not {} plain)return;
        var (main,paws,crest)=look.Colours(coat,sproutTint/(float)TintSteps);
        var crested=pivot.GetNodeOrNull<MeshInstance3D>(CrestedHead);
        if(look.Grown)
        {
            if(crested==null){crested=new MeshInstance3D{Name=CrestedHead,Transform=plain.Transform};pivot.AddChild(crested);}
            crested.Mesh=TamagochiForms.Mesh(look.Head);
        }
        else if(crested!=null){pivot.RemoveChild(crested);crested.QueueFree();}
        plain.Layers=look.Grown ? 0u : 1u;
        // The skin: an ordinary child keeps the paint it was made with; one colour all over needs no picture.
        bool plainCoat=coat.Pigment!=null && !coat.TwoTone;
        var skin=plainCoat ? PigmentPaint(main,coat.Shiny) : look.Grown || coat!=TamagochiCoat.Default || sproutTint!=0 && coat.Pigment==null ? TamagochiForms.Skin(false,main,paws,look.Tip(coat),coat.Shiny) : null;
        if(crested!=null && look.Grown)crested.MaterialOverride=plainCoat ? skin : TamagochiForms.Skin(true,main,crest,look.Tip(coat),coat.Shiny);
        foreach(var part in FindChild("HeadPivot",true,false).GetParent().FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>())
            if(IsSkin(part))part.MaterialOverride=skin;
        if(coat.Pigment==null)ink.AlbedoColor=main.Luminance<.40f ? new Color("efe3cd") : new Color("2c2733"); // light lines on dark skin
        // The light over the head tells the Alignment: a drop, a star, a crescent.
        if(GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb) is {} orb && orb.LightMesh is {} light){light.Mesh=look.Light is {} name ? TamagochiForms.Mesh(name) : DropMesh();light.CastShadow=look.Grown ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;}
    }
    private static StandardMaterial3D PigmentPaint(Color color,bool shiny)
    {
        var paint=GardenArt.Material(color);
        if(color.IsEqualApprox(GardenEgg.Pigment("Black"))){paint.EmissionEnabled=true;paint.Emission=new Color("343743");paint.EmissionEnergyMultiplier=.6f;}
        return TamagochiForms.Gloss(paint,shiny);
    }
    private static readonly HashSet<string> SkinParts=new(){"Head_1","Body_1","PaddleL","PaddleR","PaddleLMesh","PaddleRMesh","FootL","FootR","FootLMesh","FootRMesh","Wings","WingsL","WingsR"};
    private static bool IsSkin(MeshInstance3D part)=>SkinParts.Contains(part.Name.ToString());
}
