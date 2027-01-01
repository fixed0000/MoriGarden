using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mori;

public static class SaveStore
{
    public static PetState Load(string path, out string message)
    {
        message = "";
        if (!File.Exists(path) && !File.Exists(path+".bak") && !HasExistingData(path)) return PetState.FirstEgg();
        try { return Read(path); }
        catch (Exception ex) when(ex is UnsupportedPersonalitySchemaException or UnsupportedLearnedPreferencesSchemaException or UnsupportedActivityHabitsSchemaException)
        { throw new SaveLoadException(ex.Message,ex); }
        catch (Exception ex) when (ex is IOException or JsonException or ArgumentException or UnauthorizedAccessException)
        {
            try
            {
                var backup = Read(path + ".bak");
                message = "The main save could not be read. A backup was loaded.";
                return backup;
            }
            catch (Exception schemaError) when(schemaError is UnsupportedPersonalitySchemaException or UnsupportedLearnedPreferencesSchemaException or UnsupportedActivityHabitsSchemaException)
            { throw new SaveLoadException(schemaError.Message,schemaError); }
            catch
            {
                throw new SaveLoadException("The garden could not be loaded. Original files were kept; no replacement Tamagochi was created. Recover a verified copy before saving.",ex);
            }
        }
    }

    private static bool HasExistingData(string path)
    {
        string folder=Path.GetDirectoryName(Path.GetFullPath(path))!;
        return File.Exists(path+".tmp") || File.Exists(path+".damaged") || Directory.Exists(folder) && Directory.EnumerateFiles(folder,"*-editor-state.json").Any() ||
            Directory.Exists(Path.Combine(folder,"slots")) && Directory.EnumerateFiles(Path.Combine(folder,"slots"),"slot-*.json*").Any();
    }

    public static PetState? LoadSlot(string path)
    {
        foreach (var candidate in new[]{path,path+".bak"})
        {
            if (!File.Exists(candidate)) continue;
            try { return Read(candidate); }
            catch (Exception ex) when(ex is UnsupportedPersonalitySchemaException or UnsupportedLearnedPreferencesSchemaException or UnsupportedActivityHabitsSchemaException) { return null; }
            catch (Exception ex) when (ex is IOException or JsonException or ArgumentException or UnauthorizedAccessException) { }
        }
        return null;
    }

    public static PetState Snapshot(PetState pet) { pet.EnsureStatisticsTree();pet.EnsurePersonalityTree();return JsonSerializer.Deserialize<PetState>(JsonSerializer.SerializeToUtf8Bytes(pet))!; }

    // Gardens saved before the Pets were called Tamagochi have the former word in keys, places and names. Only reading
    // knows it; the file itself changes with the next ordinary save, and its .bak keeps the old one.
    private static readonly System.Text.RegularExpressions.Regex former=new("([Cc])h\u0061o(?![a-z])");
    internal static string PresentNames(string json)=>former.Replace(json,m=>m.Groups[1].Value=="C" ? "Tamagochi" : "tamagochi");
    private static PetState Read(string path)
    {
        string json=PresentNames(File.ReadAllText(path));
        var root=JsonNode.Parse(json) as JsonObject ?? throw new ArgumentException("Invalid garden record");
        SaveIntegrity.Prepare(root);
        var pet = root.Deserialize<PetState>()
                  ?? throw new ArgumentException("Empty save");
        SaveIntegrity.Validate(pet);
        pet.CheckEarnedType();foreach(var egg in pet.GardenEggs)egg.Tamagochi?.CheckEarnedType();
        using(var document=JsonDocument.Parse(json))
        {
            if(!document.RootElement.TryGetProperty("History",out var history) || history.ValueKind!=JsonValueKind.Object)pet.History.PastUnknown=true;
            if(document.RootElement.TryGetProperty("GardenEggs",out var eggs) && eggs.ValueKind==JsonValueKind.Array)
            {
                int index=0;foreach(var egg in eggs.EnumerateArray())
                {
                    if(index<pet.GardenEggs.Count && pet.GardenEggs[index].Tamagochi is {} tamagochi && egg.TryGetProperty("Tamagochi",out var child) && child.ValueKind==JsonValueKind.Object &&
                        (!child.TryGetProperty("History",out var childHistory) || childHistory.ValueKind!=JsonValueKind.Object))tamagochi.History.PastUnknown=true;
                    index++;
                }
            }
        }
        return pet;
    }

    public static void Save(string path, PetState pet)
    {
        WriteSnapshot(path,CaptureSnapshot(pet));
    }

    // Capture on the simulation thread. The immutable string is safe to hand to a disk worker.
    internal static string CaptureSnapshot(PetState pet)
    {
        SaveIntegrity.Validate(pet);
        return JsonSerializer.Serialize(pet, new JsonSerializerOptions { WriteIndented = true });
    }

    internal static void WriteSnapshot(string path,string snapshot)
    {
        // Never overwrite a file that we cannot fully read, even if another
        // caller tries to save a fresh or partially recovered garden over it.
        if(File.Exists(path))
        {
            try{Read(path);}
            catch(Exception ex) when(ex is IOException or JsonException or ArgumentException or UnauthorizedAccessException)
            {throw new SaveLoadException("Existing save is unreadable. It was not overwritten; choose a separate recovery copy.",ex);}
        }
        else if(File.Exists(path+".bak"))
        {
            try{Read(path+".bak");}
            catch(Exception ex) when(ex is IOException or JsonException or ArgumentException or UnauthorizedAccessException)
            {throw new SaveLoadException("The only backup is unreadable. Saving a replacement garden was stopped.",ex);}
        }
        else if(File.Exists(path+".tmp") || File.Exists(path+".damaged"))
            throw new SaveLoadException("Unresolved save data exists. Keep it and recover to a separate folder first.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", snapshot);
        if (File.Exists(path))
        {
            // Не заменяем хорошую резервную копию повреждённым файлом.
            try { Read(path); File.Copy(path, path + ".bak", true); }
            catch (Exception ex) when (ex is IOException or JsonException or ArgumentException) { }
        }
        File.Move(path + ".tmp", path, true);
    }
}
