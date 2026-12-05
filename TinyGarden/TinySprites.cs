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
    public const float ChaoHeight=118; // on-screen height of a Chao frame, whatever the PNG size
    private readonly List<string> roots=new();
    private readonly Dictionary<string,Texture2D?> cache=new();
    public int ReplacedPictures {get;private set;}
    public Color ChaoColour {get;}
    public TinySprites(Color chaoColour,string? extraRoot=null)
    {
        ChaoColour=chaoColour;
        string env=extraRoot ?? OS.GetEnvironment("MORI_TINY_ART");
        if(!string.IsNullOrWhiteSpace(env))roots.Add(env);
        roots.Add("user://tiny-garden/art");roots.Add("res://TinyGarden/Art");
    }
    public IReadOnlyList<string> Roots=>roots;
    // The artist's picture for a name such as "chao/walk_side_0.png", or null.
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
    public Texture2D Picture(string name,Func<Image> placeholder)=>Find(name) ?? ImageTexture.CreateFromImage(placeholder());

    // Frames for one state and direction: <state>_<direction>_<n>.png (n from 0), or <state>.png.
    // Missing directions fall back to front; missing states to the placeholder.
    public (List<Texture2D> Frames,bool Replaced) ChaoFrames(string state,string direction)
    {
        foreach(string dir in direction=="front" ? new[]{"front"} : new[]{direction,"front"})
        {
            var list=new List<Texture2D>();
            for(int i=0;i<24;i++){var t=Find($"chao/{state}_{dir}_{i}.png");if(t==null)break;list.Add(t);}
            if(list.Count>0)return (list,true);
        }
        if(Find($"chao/{state}.png") is {} single)return (new(){single},true);
        var drawn=new List<Texture2D>();int count=TinyPlaceholders.FrameCount(state);
        for(int i=0;i<count;i++)drawn.Add(ImageTexture.CreateFromImage(TinyPlaceholders.Chao(state,direction,i,ChaoColour)));
        return (drawn,false);
    }
    public static float Fps(string state)=>state switch{"walk"=>8,"eat"=>4,"happy"=>6,"sleep"=>1.5f,"sad"=>2,"sit"=>1.5f,_=>2};
    public SpriteFrames BuildFrames(out int replacedAnimations)
    {
        var frames=new SpriteFrames();replacedAnimations=0;frames.RemoveAnimation("default");
        foreach(string state in States)foreach(string dir in Directions)
        {
            string anim=state+"_"+dir;frames.AddAnimation(anim);frames.SetAnimationLoop(anim,true);frames.SetAnimationSpeed(anim,Fps(state));
            var (list,replaced)=ChaoFrames(state,dir);if(replaced)replacedAnimations++;
            foreach(var t in list)frames.AddFrame(anim,t);
        }
        // Optional single blink frame per direction (idle eyes closed); placeholders provide one.
        foreach(string dir in Directions)
        {
            string anim="blink_"+dir;frames.AddAnimation(anim);frames.SetAnimationLoop(anim,false);
            var t=Find($"chao/blink_{dir}_0.png") ?? (dir!="front" ? Find("chao/blink_front_0.png") : null) ?? ImageTexture.CreateFromImage(TinyPlaceholders.Chao("blink",dir,0,ChaoColour));
            frames.AddFrame(anim,t);
        }
        return frames;
    }
}
