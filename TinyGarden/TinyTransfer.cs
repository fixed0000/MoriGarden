using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mori.Tiny;

public enum TransferVerdict { Ready, UnsupportedFormat, Corrupt, NotAChao, AlreadyHere, OlderThanHere, NewChao }

// Groundwork for a future Chao Transporter (see docs/tiny-garden-sync-design.md).
// A package carries ONE Chao as ordinary PetState JSON plus identity and integrity data.
// Only creating and inspecting packages exists; nothing here moves a Chao between gardens yet.
public static class TinyTransfer
{
    public const string Format="mori-chao-transfer";
    public const int FormatVersion=1;
    public static string Export(PetState garden,string chaoId,string device,DateTime utcNow)
    {
        var chao=chaoId=="main" ? garden : garden.GardenEggs.FirstOrDefault(e=>e.Id==chaoId)?.Chao ?? throw new ArgumentException("Unknown Chao identity.");
        var copy=SaveStore.Snapshot(chao);
        if(chaoId=="main")copy.GardenEggs.Clear(); // a transferred main Chao never carries the other residents
        string chaoJson=JsonSerializer.Serialize(copy);
        var package=new JsonObject
        {
            ["Format"]=Format,["FormatVersion"]=FormatVersion,["PetVersion"]=copy.Version,["ChaoId"]=chaoId,
            ["Device"]=device,["ExportedUtc"]=utcNow.ToString("O"),["AgeSeconds"]=copy.AgeSeconds,
            ["Sha256"]=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(chaoJson))),["Chao"]=JsonNode.Parse(chaoJson)
        };
        return package.ToJsonString(new JsonSerializerOptions{WriteIndented=true});
    }
    // Decides what importing the package into `garden` would mean, without changing it.
    public static TransferVerdict Inspect(string packageJson,PetState garden,out string chaoId)
    {
        chaoId="";
        JsonObject package;
        try{package=JsonNode.Parse(packageJson) as JsonObject ?? throw new JsonException();}catch(JsonException){return TransferVerdict.Corrupt;}
        if((string?)package["Format"]!=Format)return TransferVerdict.NotAChao;
        if((int?)package["FormatVersion"]!=FormatVersion || (int?)package["PetVersion"]!=1)return TransferVerdict.UnsupportedFormat;
        chaoId=(string?)package["ChaoId"] ?? "";
        if(package["Chao"] is not JsonObject chaoNode || string.IsNullOrWhiteSpace(chaoId))return TransferVerdict.Corrupt;
        string chaoJson=chaoNode.ToJsonString();
        PetState incoming;
        try
        {
            if(!string.Equals((string?)package["Sha256"],Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(chaoJson))),StringComparison.OrdinalIgnoreCase))return TransferVerdict.Corrupt;
            SaveIntegrity.Prepare(chaoNode);incoming=chaoNode.Deserialize<PetState>() ?? throw new JsonException();SaveIntegrity.Validate(incoming);
        }
        catch(Exception error) when(error is JsonException or ArgumentException or InvalidOperationException){return TransferVerdict.Corrupt;}
        string id=chaoId;var here=id=="main" ? garden : garden.GardenEggs.FirstOrDefault(e=>e.Id==id)?.Chao;
        if(here==null)return TransferVerdict.NewChao;
        if(incoming.AgeSeconds<here.AgeSeconds)return TransferVerdict.OlderThanHere;
        var mine=SaveStore.Snapshot(here);if(id=="main")mine.GardenEggs.Clear();
        if(incoming.AgeSeconds==here.AgeSeconds && JsonSerializer.Serialize(mine)==JsonSerializer.Serialize(incoming))return TransferVerdict.AlreadyHere;
        return TransferVerdict.Ready;
    }
}
