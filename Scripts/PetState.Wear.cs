using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mori;

// The names a save may hold; what they are and look like is in TamagochiWear.
internal static class WearIds
{
    internal const int Limit=9;
    internal static readonly string[] Shoes={"Sneakers","RainBoots","Sandals","BunnySlippers","SnowBoots"},
        Hats={"StrawHat","Beanie","LeafHat","FlowerCrown","ExplorerHat","PartyHat"};
}
public sealed partial class PetState
{
    // On the garden's owner: shoes and hats in the bag. On every Pet: what it wears.
    public Dictionary<string,int> WearBag { get; set; }=new();
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? Shoes { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? Hat { get; set; }
    public int WearCount(string id)=>WearBag.TryGetValue(id,out int n) ? n : 0;
    public void AddWear(string id,int amount){int n=Math.Clamp(WearCount(id)+amount,0,WearIds.Limit);if(n==0)WearBag.Remove(id);else WearBag[id]=n;}
    private void CheckWear()
    {
        WearBag??=new();foreach(var id in WearBag.Keys.ToArray())if(!WearIds.Hats.Contains(id) && !WearIds.Shoes.Contains(id) || WearBag[id]<=0)WearBag.Remove(id);else WearBag[id]=Math.Min(WearBag[id],WearIds.Limit);
        if(Hat==null || !WearIds.Hats.Contains(Hat))Hat=null;if(Shoes==null || !WearIds.Shoes.Contains(Shoes))Shoes=null;
    }
}
