using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace Mori.Tiny;

// Replaceable art. Every picture is looked up by name in these folders, first match wins:
//   1. $MORI_TINY_ART (checks, or an artist's working folder on a PC)
//   2. user://tiny-garden/art/   (works on phones too: copy PNGs into the app's data folder)
//   3. res://TinyGarden/Art/     (pictures shipped with the game)
// Missing pictures are drawn as soft placeholders, so the garden always runs.
// Names are listed in docs/tiny-garden-prototype.md and TinyGarden/Art/README.md.
public sealed class TinySprites
{
    public static readonly string[] States={"idle","walk","sit","sleep","eat","happy","sad"};
    public static readonly string[] Directions={"front","back","side"};
    public const float TamagochiHeight=118; // on-screen height of a Tamagochi frame, whatever the PNG size
    private readonly List<string> roots=new();
    private readonly Dictionary<string,Texture2D?> cache=new();
    public int ReplacedPictures {get;private set;}
    public Color TamagochiColour {get;}
    public TinySprites(Color tamagochiColour,string? extraRoot=null)
    {
        TamagochiColour=tamagochiColour;
        string env=extraRoot ?? OS.GetEnvironment("MORI_TINY_ART");
        if(!string.IsNullOrWhiteSpace(env))roots.Add(env);
        roots.Add("user://tiny-garden/art");roots.Add("res://TinyGarden/Art");
    }
    public IReadOnlyList<string> Roots=>roots;
    // The artist's picture for a name such as "tamagochi/walk_side_0.png", or null.
    public Texture2D? Find(string name)
    {
        if(cache.TryGetValue(name,out var known))return known;
        Texture2D? found=null;
        foreach(string root in roots)
        {
            string path=root.TrimEnd('/','\\')+"/"+name;
            try
            {
                if(path.StartsWith("res://") && ResourceLoader.Exists(path)){found=ResourceLoader.Load<Texture2D>(path);}
                else
                {
                    string file=path.StartsWith("res://") || path.StartsWith("user://") ? ProjectSettings.GlobalizePath(path) : path;
                    if(File.Exists(file)){var image=Image.LoadFromFile(file);if(image!=null && !image.IsEmpty())found=ImageTexture.CreateFromImage(image);}
                }
            }
            catch(Exception error){GD.PushWarning($"Tiny Garden could not read {path}: {error.Message}");}
            if(found!=null){ReplacedPictures++;break;}
        }
        cache[name]=found;return found;
    }
    // Built-in pictures are drawn once and reused (never re-created per frame or per object).
    private readonly Dictionary<string,Texture2D> drawn=new();
    public Texture2D Picture(string name,Func<Image> placeholder)
    {
        if(Find(name) is {} found)return found;
        if(!drawn.TryGetValue(name,out var texture))drawn[name]=texture=ImageTexture.CreateFromImage(placeholder());
        return texture;
    }
    // Old Tiny Garden file names still replace the matching new pictures.
    private static readonly Dictionary<string,string> Legacy=new()
    {
        ["shared/plants/tree_fruit_0"]="garden/tree_0.png",["shared/plants/tree_fruit_1"]="garden/tree_1.png",
        ["shared/plants/flower_0"]="garden/flower_0.png",["shared/plants/flower_1"]="garden/flower_1.png",
        ["shared/plants/flower_2"]="garden/flower_2.png",["shared/plants/flower_3"]="garden/flower_3.png",
        ["areas/garden/rest_spot"]="garden/rest_spot.png"
    };
    // An object picture by art key ("shared/plants/palm"): the artist's PNG, an old-name PNG, or the built-in one.
    public Texture2D? Art(string key)
    {
        if(Find(key+".png") is {} own)return own;
        if(Legacy.TryGetValue(key,out var old) && Find(old) is {} legacy)return legacy;
        return TinyArt.Prop(key) is null ? null : Picture(key+".png",()=>TinyArt.Prop(key)!);
    }
    // A ground tile as an image (for composing the ground of a map once when it loads).
    public Image Tile(TinySurface surface)
    {
        var texture=Find(TinyArt.TileFile(surface));
        if(texture?.GetImage() is {} image && !image.IsEmpty()){image=(Image)image.Duplicate();if(image.IsCompressed())image.Decompress();image.Convert(Image.Format.Rgba8);return image;}
        return TinyArt.Ground(surface);
    }
    // Player frames: player/<state>_<direction>_<n>.png, like the Tamagochi.
    public SpriteFrames PlayerFrames()
    {
        var frames=new SpriteFrames();frames.RemoveAnimation("default");
        foreach(string state in TinyArt.PlayerStates)foreach(string dir in Directions)
        {
            string anim=state+"_"+dir;frames.AddAnimation(anim);frames.SetAnimationLoop(anim,true);frames.SetAnimationSpeed(anim,state=="walk" ? 8 : 2);
            int found=0;for(int i=0;i<24;i++){var t=Find($"player/{state}_{dir}_{i}.png");if(t==null)break;frames.AddFrame(anim,t);found++;}
            if(found==0)for(int i=0;i<TinyArt.PlayerFrames(state);i++){var (st,d,n)=(state,dir,i);frames.AddFrame(anim,Picture($"player/{st}_{d}_{n}.png",()=>TinyArt.Player(st,d,n)));}
        }
        return frames;
    }
    // Creature frames: creatures/<kind>_<n>.png.
    public SpriteFrames CreatureFrames(string kind)
    {
        var frames=new SpriteFrames();frames.RemoveAnimation("default");frames.AddAnimation("move");frames.SetAnimationLoop("move",true);frames.SetAnimationSpeed("move",kind is "dragonfly" ? 14 : kind is "songbird" or "parrot" ? 8 : 5);
        int found=0;for(int i=0;i<24;i++){var t=Find($"creatures/{kind}_{i}.png");if(t==null)break;frames.AddFrame("move",t);found++;}
        if(found==0)for(int i=0;i<2;i++){int n=i;frames.AddFrame("move",Picture($"creatures/{kind}_{n}.png",()=>TinyArt.Creature(kind,n)));}
        return frames;
    }

    // Frames for one state and direction: <state>_<direction>_<n>.png (n from 0), or <state>.png.
    // Missing directions fall back to front; missing states to the placeholder.
    public (List<Texture2D> Frames,bool Replaced) TamagochiFrames(string state,string direction)
    {
        foreach(string dir in direction=="front" ? new[]{"front"} : new[]{direction,"front"})
        {
            var list=new List<Texture2D>();
            for(int i=0;i<24;i++){var t=Find($"tamagochi/{state}_{dir}_{i}.png");if(t==null)break;list.Add(t);}
            if(list.Count>0)return (list,true);
        }
        if(Find($"tamagochi/{state}.png") is {} single)return (new(){single},true);
        var drawn=new List<Texture2D>();int count=TinyPlaceholders.FrameCount(state);
        for(int i=0;i<count;i++)drawn.Add(ImageTexture.CreateFromImage(TinyPlaceholders.Tamagochi(state,direction,i,TamagochiColour)));
        return (drawn,false);
    }
    public static float Fps(string state)=>state switch{"walk"=>8,"eat"=>4,"happy"=>6,"sleep"=>1.5f,"sad"=>2,"sit"=>1.5f,_=>2};
    public SpriteFrames BuildFrames(out int replacedAnimations)
    {
        var frames=new SpriteFrames();replacedAnimations=0;frames.RemoveAnimation("default");
        foreach(string state in States)foreach(string dir in Directions)
        {
            string anim=state+"_"+dir;frames.AddAnimation(anim);frames.SetAnimationLoop(anim,true);frames.SetAnimationSpeed(anim,Fps(state));
            var (list,replaced)=TamagochiFrames(state,dir);if(replaced)replacedAnimations++;
            foreach(var t in list)frames.AddFrame(anim,t);
        }
        // Optional single blink frame per direction (idle eyes closed); placeholders provide one.
        foreach(string dir in Directions)
        {
            string anim="blink_"+dir;frames.AddAnimation(anim);frames.SetAnimationLoop(anim,false);
            var t=Find($"tamagochi/blink_{dir}_0.png") ?? (dir!="front" ? Find("tamagochi/blink_front_0.png") : null) ?? ImageTexture.CreateFromImage(TinyPlaceholders.Tamagochi("blink",dir,0,TamagochiColour));
            frames.AddFrame(anim,t);
        }
        return frames;
    }
}
