using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Mori;

internal sealed record PhotoNote(string Place,string[] Who,string Light,string Taken);

// Pictures are ordinary files next to the saves, one folder for each save slot. The save itself knows nothing of them.
internal static class ExpeditionPhotos
{
    internal const int Width=1200,Height=900;
    internal static string Folder(string savePath)=>Path.Combine(Path.GetDirectoryName(savePath)!,"photos",Path.GetFileNameWithoutExtension(savePath));
    internal static IReadOnlyList<string> List(string folder)=>
        Directory.Exists(folder) ? Directory.GetFiles(folder,"*.jpg").OrderByDescending(p=>Path.GetFileName(p),StringComparer.Ordinal).ToArray() : Array.Empty<string>();
    // The middle of the screen, always in the same format.
    internal static Image Crop(Image screen)
    {
        int w=screen.GetWidth(),h=screen.GetHeight(),wide=Math.Min(w,h*Width/Height),high=Math.Min(h,w*Height/Width);
        var picture=screen.GetRegion(new((w-wide)/2,(h-high)/2,wide,high));picture.Resize(Width,Height,Image.Interpolation.Lanczos);return picture;
    }
    internal static string? Save(string folder,Image picture,PhotoNote note)
    {
        try
        {
            Directory.CreateDirectory(folder);string name=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff",System.Globalization.CultureInfo.InvariantCulture),path=Path.Combine(folder,name+".jpg");
            File.WriteAllBytes(path,picture.SaveJpgToBuffer(.92f));File.WriteAllText(Path.ChangeExtension(path,".json"),JsonSerializer.Serialize(note));return path;
        }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException){GD.PushWarning("The picture could not be saved: "+error.Message);return null;}
    }
    internal static PhotoNote? Note(string path)
    {
        try{return JsonSerializer.Deserialize<PhotoNote>(File.ReadAllText(Path.ChangeExtension(path,".json")));}
        catch(Exception error) when(error is IOException or UnauthorizedAccessException or JsonException){return null;}
    }
    internal static Image? Read(string path)
    {
        try{var image=new Image();return image.LoadJpgFromBuffer(File.ReadAllBytes(path))==Error.Ok ? image : null;}
        catch(Exception error) when(error is IOException or UnauthorizedAccessException){return null;}
    }
    internal static void Remove(string path)
    {
        try{File.Delete(path);File.Delete(Path.ChangeExtension(path,".json"));}
        catch(Exception error) when(error is IOException or UnauthorizedAccessException){GD.PushWarning("The picture could not be removed: "+error.Message);}
    }
    internal static string Caption(PhotoNote? note)=>note==null ? "" : (note.Who ?? Array.Empty<string>()) switch{{Length:0}=>"A walk alone",{Length:1} one=>one[0]+" and I",var many=>string.Join(", ",many)+" and I"};
    internal static string Below(PhotoNote? note)=>note==null ? "" : $"{note.Place}  ·  {note.Light}";
    internal static string Light(double seconds)=>MeadowWeather.Raining ? "in the rain" : MeadowWeather.Rainbow>.5f ? "after the rain" : MeadowNight.IsNight ? "at night" : GardenDayCycle.Evaluate(seconds).Twilight>.45f ? "at sundown" : "a fine day";
}
