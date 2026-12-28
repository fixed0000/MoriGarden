using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// The first time something special happened on a walk: to which Pet, when, and how often since.
public sealed class MomentRecord
{
    public string Pet { get; set; }="";
    public double At { get; set; }
    public int Times { get; set; }
}
public sealed record ExpeditionMoment(string Id,string Title,string Hint,string Text,string Color);

// The stamps of the journal. A hint tells where to look for a moment that has not come yet; nothing forces it to happen.
public static class ExpeditionMoments
{
    public static IReadOnlyList<ExpeditionMoment> All { get; }=new ExpeditionMoment[]
    {
        new("rainbow","Under the rainbow","When the rain is over...","{0} looked up at the rainbow","6fa8c9"),
        new("rain-dance","Dancing in the rain","Some Pets love a shower","{0} danced in the rain","5b86b8"),
        new("shelter","A dry place","Others would rather stay dry","{0} waited under a tree","5f8f5a"),
        new("puddle","Both feet!","The trails are wet after rain","{0} jumped in a puddle","4f9aa6"),
        new("butterfly","A guest on the head","Something flutters by in the daytime","A butterfly sat down on {0}","d08a4e"),
        new("firefly","A light on the head","Something glows by at night","A firefly sat down on {0}","6a62a6"),
        new("song","A song by the fire","Sit down with a Pet that can sing","{0} sang for everybody","c8553d"),
        new("story","A story by the fire","Sit down together after some finds","{0} told about a find","b5703a"),
        new("berries","First berries","A hungry Pet looks at the bushes","{0} picked berries","b0486a"),
        new("night","It glows!","Some finds are different after dark","{0} found something shining","4c5f9e"),
        new("bridge","Over the gap","The old bridge has a hole in it","{0} jumped over the gap","8a6a45"),
        new("stones","From stone to stone","There is another way over the river","{0} hopped across the river","6f8794"),
        new("dared","Dared at last","Give a timid Pet time at the river","{0} was scared and jumped","cf9a2e"),
        new("animal","Somebody lives here","Walk quietly near the wild animals","{0} met an animal","8c8a4a"),
        new("called","Come and see!","Go along when a Pet calls you","{0} showed you a find","d0776a"),
        new("together","Two heads are better","Friends like to look together","{0} studied a find with a friend","9a6fae"),
        new("wind","Riding the wind","A gust runs over the meadow","{0} spread its arms in the wind","6fa08c"),
        new("photo","All in one picture","Press P and call everybody","{0} was in a picture with you","c98452"),
        new("seek","Found you!","Press O and close your eyes","You found {0}","6d9a50"),
        new("well-hidden","Where can it be?","Some Pets hide very, very well","Nobody could find {0}","8574b0")
    };
    public static ExpeditionMoment? Find(string id)=>All.FirstOrDefault(m=>m.Id==id);
    // True only for the very first time.
    public static bool Mark(ExpeditionProgress progress,string petId,string id)
    {
        if(Find(id)==null || !DiscoveryMemory.ValidId(petId))return false;
        if(progress.Moments.TryGetValue(id,out var record)){record.Times=Math.Min(record.Times+1,9999);return false;}
        progress.Moments[id]=new(){Pet=petId,At=progress.ExplorationSeconds,Times=1};return true;
    }
    public static int Seen(ExpeditionProgress progress)=>All.Count(m=>progress.Moments.ContainsKey(m.Id));
    public static string Says(ExpeditionMoment moment,string? name)=>string.Format(System.Globalization.CultureInfo.InvariantCulture,moment.Text,string.IsNullOrWhiteSpace(name) ? "A Pet" : name);
    public static void Validate(ExpeditionProgress progress)
    {
        progress.Moments=(progress.Moments ?? new()).Where(p=>Find(p.Key)!=null && p.Value!=null && DiscoveryMemory.ValidId(p.Value.Pet)).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
        foreach(var record in progress.Moments.Values){record.At=double.IsFinite(record.At) ? Math.Clamp(record.At,0,1e12) : 0;record.Times=Math.Clamp(record.Times,1,9999);}
    }
}
