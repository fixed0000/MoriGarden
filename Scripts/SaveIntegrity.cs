using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Mori;

// All-or-nothing validation: a malformed resident must never become a newly
// generated hatchling, disappear from a filtered roster, or receive a random ID.
internal static class SaveIntegrity
{
    internal static void Prepare(JsonObject pet,int depth=0)
    {
        if(depth>16 || !new[]{"Name","Form","Fullness","IsEgg","Swim","Statistics","AgeSeconds"}.Any(pet.ContainsKey))
            throw new ArgumentException("Missing or invalid Tamagochi record. The original save was kept.");
        if(pet["ActivityHabits"] is JsonObject habits && habits["SchemaVersion"] is JsonValue schema &&
            schema.TryGetValue<int>(out int version) && version!=1)throw new UnsupportedActivityHabitsSchemaException();
        PetState.SeparateCharacters(pet);
        if(!pet.ContainsKey("GardenEggs"))pet["GardenEggs"]=new JsonArray();
        if(pet["GardenEggs"] is not JsonArray eggs)throw new ArgumentException("Invalid saved Tamagochi list.");
        var ids=new HashSet<string>(StringComparer.Ordinal){"main"};
        int index=0;
        foreach(var item in eggs)
        {
            if(item is not JsonObject egg)throw new ArgumentException("Invalid entry in saved Tamagochi list.");
            if(!egg.ContainsKey("Id"))
            {
                // Only pre-ID formats are assigned a stable migration identity.
                string material=index+":"+egg.ToJsonString();
                egg["Id"]="legacy-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material)))[..24].ToLowerInvariant();
            }
            if(egg["Id"] is not JsonValue idValue || !idValue.TryGetValue<string>(out var id))throw new ArgumentException("Invalid saved Tamagochi identity.");
            if(string.IsNullOrWhiteSpace(id) || !ids.Add(id))throw new ArgumentException("Missing or duplicate saved Tamagochi identity.");
            bool hatched=false;
            if(egg.ContainsKey("Hatched") && (egg["Hatched"] is not JsonValue flag || !flag.TryGetValue<bool>(out hatched)))throw new ArgumentException("Invalid saved hatchling flag.");
            if(egg["Tamagochi"] is JsonObject child)Prepare(child,depth+1);
            else if(hatched || egg["Tamagochi"]!=null)throw new ArgumentException("A saved hatchling has no readable Tamagochi record. Nothing was removed.");
            index++;
        }
    }
    internal static void Validate(PetState pet,int depth=0)
    {
        if(depth>16)throw new ArgumentException("Invalid nested Tamagochi data.");
        pet.Validate();var ids=new HashSet<string>(StringComparer.Ordinal){"main"};
        foreach(var egg in pet.GardenEggs)
        {
            if(string.IsNullOrWhiteSpace(egg.Id) || !ids.Add(egg.Id) || egg.Hatched && egg.Tamagochi==null)
                throw new ArgumentException("Incomplete Tamagochi roster. Saving was stopped to protect existing pets.");
            if(egg.ParentIds is {} parents && (parents.Length!=2 || parents.Any(id=>!DiscoveryMemory.ValidId(id) || id==egg.Id) || parents[0]==parents[1] || egg.Tamagochi==null))
                throw new ArgumentException("Invalid saved lineage. Existing Tamagochi were kept.");
            if(egg.Tamagochi!=null)Validate(egg.Tamagochi,depth+1);
        }
        if(pet.VillageResidents!=null)
        {
            if(depth!=0 || pet.VillageResidents.Count>TamagochiVillage.Homes.Length)
                throw new ArgumentException("Invalid village roster. Existing Pets were kept.");
            foreach(var local in pet.VillageResidents)
            {
                if(local==null || !TamagochiVillage.Owns(local.Id) || !ids.Add(local.Id) ||
                    local.Home!=WorldCatalog.Village || !local.Hatched || local.Tamagochi==null ||
                    !float.IsFinite(local.X) || !float.IsFinite(local.Y) || !float.IsFinite(local.Z))
                    throw new ArgumentException("Invalid village resident. Existing Pets were kept.");
                Validate(local.Tamagochi,depth+1);
            }
        }
        if(depth==0)TamagochiGenome.Settle(pet);
        foreach(var shell in pet.GardenEggShells)
        foreach(var half in new[]{shell.Lower,shell.Upper})
            if(half?.OwnerId is {} owner && (!ids.Contains(owner) || half.WornAtSeconds>pet.GardenSeconds ||
                (owner=="main" ? pet.IsEgg : pet.GardenEggs.Concat(pet.VillageResidents ?? new()).First(e=>e.Id==owner).Tamagochi is not {IsEgg:false})))
                throw new ArgumentException("Invalid eggshell owner or equipped time. Existing garden was kept.");
    }
}

public sealed class SaveLoadException : System.IO.IOException
{
    public SaveLoadException(string message,Exception? cause=null):base(message,cause){}
}
