using System.Collections.Generic;
using Godot;

namespace Mori;

// The Mori Garden's texture files (Assets/Textures/Garden, made by Tools/garden_textures.py).
// Each picture is read once, gets mipmaps, and is shared by every material that uses it.
internal static class GardenTextureLibrary
{
    internal const string Folder="res://Assets/Textures/Garden/";
    private static readonly Dictionary<string,Texture2D> cache=new();

    internal static Texture2D Get(string name)
    {
        if (cache.TryGetValue(name,out var known)) return known;
        string path=Folder+name+".png";
        Texture2D? texture=null;
        // Running from the project: read the PNG directly (no import step needed).
        string file=ProjectSettings.GlobalizePath(path);
        if (System.IO.File.Exists(file))
        {
            var image=Image.LoadFromFile(file);
            if (image!=null && !image.IsEmpty())
            {
                if (!image.HasMipmaps()) image.GenerateMipmaps();
                texture=ImageTexture.CreateFromImage(image);
            }
        }
        // Exported builds: the editor-imported texture.
        if (texture==null && ResourceLoader.Exists(path)) texture=ResourceLoader.Load<Texture2D>(path);
        if (texture==null)
        {
            GD.PushWarning($"Garden texture missing: {path}");
            var flat=Image.CreateEmpty(4,4,false,Image.Format.Rgba8);
            flat.Fill(name.EndsWith("_normal") ? new Color(.5f,.5f,1f) : new Color(.6f,.6f,.6f));
            texture=ImageTexture.CreateFromImage(flat);
        }
        cache[name]=texture;
        return texture;
    }
}
