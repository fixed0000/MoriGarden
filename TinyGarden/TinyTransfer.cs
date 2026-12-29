using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mori.Tiny;

public enum TransferVerdict { Ready, UnsupportedFormat, Corrupt, NotATamagochi, AlreadyHere, OlderThanHere, NewTamagochi }

// Groundwork for a future Tamagochi Transporter (see docs/tiny-garden-sync-design.md).
// A package carries ONE Tamagochi as ordinary PetState JSON plus identity and integrity data.
// Only creating and inspecting packages exists; nothing here moves a Tamagochi between gardens yet.
public static class TinyTransfer
{
    public const string Format="mori-tamagochi-transfer";
    public const int FormatVersion=1;
    public static string Export(PetState garden,string tamagochiId,string device,DateTime utcNow)
    {
        var tamagochi=tamagochiId=="main" ? garden : garden.GardenEggs.FirstOrDefault(e=>e.Id==tamagochiId)?.Tamagochi ?? throw new ArgumentException("Unknown Tamagochi identity.");
        var copy=SaveStore.Snapshot(tamagochi);
        if(tamagochiId=="main")copy.GardenEggs.Clear(); // a transferred main Tamagochi never carries the other residents
        string tamagochiJson=JsonSerializer.Serialize(copy);
        var package=new JsonObject
        {
            ["Format"]=Format,["FormatVersion"]=FormatVersion,["PetVersion"]=copy.Version,["TamagochiId"]=tamagochiId,
            ["Device"]=device,["ExportedUtc"]=utcNow.ToString("O"),["AgeSeconds"]=copy.AgeSeconds,
            ["Sha256"]=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tamagochiJson))),["Tamagochi"]=JsonNode.Parse(tamagochiJson)
        };
        return package.ToJsonString(new JsonSerializerOptions{WriteIndented=true});
    }
    // Decides what importing the package into `garden` would mean, without changing it.
    public static TransferVerdict Inspect(string packageJson,PetState garden,out string tamagochiId)
    {
        tamagochiId="";
        JsonObject package;
        try{package=JsonNode.Parse(packageJson) as JsonObject ?? throw new JsonException();}catch(JsonException){return TransferVerdict.Corrupt;}
        if((string?)package["Format"]!=Format)return TransferVerdict.NotATamagochi;
        if((int?)package["FormatVersion"]!=FormatVersion || (int?)package["PetVersion"]!=1)return TransferVerdict.UnsupportedFormat;
        tamagochiId=(string?)package["TamagochiId"] ?? "";
        if(package["Tamagochi"] is not JsonObject tamagochiNode || string.IsNullOrWhiteSpace(tamagochiId))return TransferVerdict.Corrupt;
        string tamagochiJson=tamagochiNode.ToJsonString();
        PetState incoming;
        try
        {
            if(!string.Equals((string?)package["Sha256"],Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tamagochiJson))),StringComparison.OrdinalIgnoreCase))return TransferVerdict.Corrupt;
            SaveIntegrity.Prepare(tamagochiNode);incoming=tamagochiNode.Deserialize<PetState>() ?? throw new JsonException();SaveIntegrity.Validate(incoming);
        }
        catch(Exception error) when(error is JsonException or ArgumentException or InvalidOperationException){return TransferVerdict.Corrupt;}
        string id=tamagochiId;var here=id=="main" ? garden : garden.GardenEggs.FirstOrDefault(e=>e.Id==id)?.Tamagochi;
        if(here==null)return TransferVerdict.NewTamagochi;
        if(incoming.AgeSeconds<here.AgeSeconds)return TransferVerdict.OlderThanHere;
        var mine=SaveStore.Snapshot(here);if(id=="main")mine.GardenEggs.Clear();
        if(incoming.AgeSeconds==here.AgeSeconds && JsonSerializer.Serialize(mine)==JsonSerializer.Serialize(incoming))return TransferVerdict.AlreadyHere;
        return TransferVerdict.Ready;
    }
}
