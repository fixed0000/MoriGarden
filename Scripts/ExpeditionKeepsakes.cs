using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// Little things a Pet finds on a walk and brings to the player. The first giver and the number of times are remembered.
public enum KeepsakePlace { Meadow, Forest, Water, Trail }
public sealed record Keepsake(string Id,string Title,string Called,string Note,KeepsakePlace Place)
{ public string Model=>"gift-"+Id; }
public static class ExpeditionKeepsakes
{
    public static IReadOnlyList<Keepsake> All { get; }=new Keepsake[]
    {
        new("feather","Blue feather","a blue feather","Which bird has lost it?",KeepsakePlace.Meadow),
        new("clover","Four-leaf clover","a four-leaf clover","One in ten thousand.",KeepsakePlace.Meadow),
        new("heart","Heart stone","a stone like a heart","The river needed a hundred years for it.",KeepsakePlace.Meadow),
        new("acorn","Acorn","an acorn","It still wears its hat.",KeepsakePlace.Forest),
        new("cone","Pine cone","a pine cone","It opens when the weather is dry.",KeepsakePlace.Forest),
        new("leaf","Maple leaf","a red maple leaf","The most beautiful one of the whole tree.",KeepsakePlace.Forest),
        new("pebble","Striped pebble","a striped pebble","Nice and smooth in the paw.",KeepsakePlace.Water),
        new("shell","Snail shell","an empty snail shell","Hold it to your ear!",KeepsakePlace.Water),
        new("glass","River glass","a piece of river glass","Once it was a bottle.",KeepsakePlace.Water),
        new("button","Red button","a red button","Somebody's coat misses it.",KeepsakePlace.Trail),
        new("marble","Glass marble","a glass marble","A whole sky is inside.",KeepsakePlace.Trail),
        new("bell","Little bell","a little bell","It rings very quietly.",KeepsakePlace.Trail)
    };
    public static Keepsake? Find(string id)=>All.FirstOrDefault(k=>k.Id==id);
    public static string Where(KeepsakePlace place)=>place switch{KeepsakePlace.Forest=>"Under the trees",KeepsakePlace.Water=>"Near the water",KeepsakePlace.Trail=>"By the trails",_=>"In the grass"};
    // Mostly something that is not in the journal yet.
    public static Keepsake Choose(ExpeditionProgress progress,KeepsakePlace place,Random random)
    {
        var here=All.Where(k=>k.Place==place).ToArray();var fresh=here.Where(k=>!progress.Keepsakes.ContainsKey(k.Id)).ToArray();
        if(fresh.Length>0 && random.NextDouble()<.8)here=fresh;
        return here[random.Next(here.Length)];
    }
    // True only for the very first one of its kind.
    public static bool Give(ExpeditionProgress progress,string petId,string id)
    {
        if(Find(id)==null || !DiscoveryMemory.ValidId(petId))return false;
        if(progress.Keepsakes.TryGetValue(id,out var record)){record.Times=Math.Min(record.Times+1,9999);return false;}
        progress.Keepsakes[id]=new(){Pet=petId,At=progress.ExplorationSeconds,Times=1};return true;
    }
    public static int Seen(ExpeditionProgress progress)=>All.Count(k=>progress.Keepsakes.ContainsKey(k.Id));
    public static void Validate(ExpeditionProgress progress)
    {
        progress.Keepsakes=(progress.Keepsakes ?? new()).Where(p=>Find(p.Key)!=null && p.Value!=null && DiscoveryMemory.ValidId(p.Value.Pet)).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
        foreach(var record in progress.Keepsakes.Values){record.At=double.IsFinite(record.At) ? Math.Clamp(record.At,0,1e12) : 0;record.Times=Math.Clamp(record.Times,1,9999);}
    }
}
