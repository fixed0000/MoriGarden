using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public enum JournalPage { Unknown, Noticed, Studied }
public sealed record JournalTaste(string Id,TamagochiFindFeeling Feeling,float Liking);
// One Pet as an explorer: how much it has found, what it loves and what it keeps away from.
public sealed record JournalProfile(int Found,string Rank,IReadOnlyList<JournalTaste> Loves,IReadOnlyList<JournalTaste> Avoids,IReadOnlyList<(DiscoveryKind Kind,float Level)> Interests);
// A walk is only a moment to look back to: when it began and which pages were filled by then.
public sealed record JournalWalk(double Began,IReadOnlySet<string> Known,IReadOnlySet<string> Stamps,IReadOnlySet<string> Gifts);
public sealed record JournalStory(double Seconds,IReadOnlyList<string> Fresh,IReadOnlyList<(string PetId,string Name,JournalTaste Taste)> Moments,int Visits,IReadOnlyList<string> Stamps,IReadOnlyList<string> Gifts)
{ public bool Empty=>Visits==0 && Stamps.Count==0 && Gifts.Count==0; }
public sealed record JournalOpinion(string PetId,string Name,TamagochiFindFeeling? Feeling,float Liking,int Visits,double At);

// What the expedition journal knows about a find. It is read from the memories of the Pets and stores nothing itself.
public static class ExpeditionJournal
{
    public static JournalPage Page(ExpeditionProgress progress,string id)
    {
        var page=JournalPage.Unknown;
        foreach(var memory in progress.Discoveries.Values)
        {
            // An old visit may have been pushed out of a full memory, but the first reward stays on record.
            if(memory.Rewarded.Contains(id) || memory.Find(id) is {Visits:>0})return JournalPage.Studied;
            if(memory.Find(id)!=null)page=JournalPage.Noticed;
        }
        return page;
    }
    // The opinions of the Pets that live here now, the warmest first.
    public static IReadOnlyList<JournalOpinion> Opinions(ExpeditionProgress progress,string id,IEnumerable<(string Id,string Name)> pets)=>
        pets.Where(p=>progress.Discoveries.ContainsKey(p.Id)).Select(p=>(Pet:p,Record:progress.Discoveries[p.Id].Find(id))).Where(p=>p.Record is {Visits:>0})
            .Select(p=>new JournalOpinion(p.Pet.Id,p.Pet.Name,p.Record!.Feeling,p.Record.Liking ?? 0,p.Record.Visits,p.Record.StudiedAt))
            .OrderByDescending(o=>o.Liking).ThenBy(o=>o.Name,StringComparer.Ordinal).ToArray();
    public static string Rank(int found,int all)=>found<=0 ? "Has not studied anything yet" : found*5<all ? "Newcomer" : found*2<all ? "Rambler" : found<all ? "Explorer" : "Pathfinder";
    // The rank counts the finds of the meadow; the tastes also know those of the beach ("also").
    public static JournalProfile Profile(ExpeditionProgress progress,string pet,IReadOnlyCollection<string> ids,IReadOnlyCollection<string>? also=null)
    {
        if(!progress.Discoveries.TryGetValue(pet,out var memory))return new(0,Rank(0,ids.Count),Array.Empty<JournalTaste>(),Array.Empty<JournalTaste>(),Array.Empty<(DiscoveryKind,float)>());
        int found=ids.Count(id=>memory.Rewarded.Contains(id) || memory.Find(id) is {Visits:>0});
        var tastes=memory.Objects.Where(r=>r.Visits>0 && r.Feeling!=null && (ids.Contains(r.Id) || also?.Contains(r.Id)==true)).Select(r=>new JournalTaste(r.Id,r.Feeling!.Value,r.Liking ?? 0)).ToArray();
        float most=Math.Max(.15f,memory.Affinity.Values.DefaultIfEmpty(0).Max());
        return new(found,Rank(found,ids.Count),
            tastes.Where(t=>t.Feeling is TamagochiFindFeeling.Loves or TamagochiFindFeeling.Likes or TamagochiFindFeeling.Amazed or TamagochiFindFeeling.Proud && t.Liking>0).OrderByDescending(t=>t.Liking).ThenBy(t=>t.Id,StringComparer.Ordinal).ToArray(),
            tastes.Where(t=>t.Feeling is TamagochiFindFeeling.Dislikes or TamagochiFindFeeling.Scared).OrderBy(t=>t.Liking).ThenBy(t=>t.Id,StringComparer.Ordinal).ToArray(),
            memory.Affinity.Where(a=>a.Value>.001f).OrderByDescending(a=>a.Value).ThenBy(a=>a.Key).Take(4).Select(a=>(a.Key,Math.Clamp(a.Value/most,0,1))).ToArray());
    }
    public static JournalWalk Begin(ExpeditionProgress progress,IEnumerable<string> ids)=>
        new(progress.ExplorationSeconds,ids.Where(id=>Page(progress,id)==JournalPage.Studied).ToHashSet(StringComparer.Ordinal),
            progress.Moments.Keys.ToHashSet(StringComparer.Ordinal),progress.Keepsakes.Keys.ToHashSet(StringComparer.Ordinal));
    // What a walk was about: the new pages and, for each Pet, the one find that moved it most.
    public static JournalStory Story(ExpeditionProgress progress,JournalWalk walk,IReadOnlyCollection<string> ids,IEnumerable<(string Id,string Name)> pets)
    {
        var moments=new List<(string,string,JournalTaste)>();int visits=0;
        foreach(var (id,name) in pets)
        {
            if(!progress.Discoveries.TryGetValue(id,out var memory))continue;
            var seen=memory.Objects.Where(r=>r.Visits>0 && r.StudiedAt>=walk.Began && ids.Contains(r.Id)).ToArray();visits+=seen.Length;
            if(seen.Where(r=>r.Feeling!=null).OrderByDescending(r=>r.Feeling switch{TamagochiFindFeeling.Bored or TamagochiFindFeeling.Unsure=>0,TamagochiFindFeeling.Loves or TamagochiFindFeeling.Scared=>.5f,_=>.25f}+Math.Abs(r.Liking ?? 0)).ThenBy(r=>r.StudiedAt).FirstOrDefault() is {} top)
                moments.Add((id,name,new(top.Id,top.Feeling!.Value,top.Liking ?? 0)));
        }
        return new(Math.Max(0,progress.ExplorationSeconds-walk.Began),ids.Where(id=>!walk.Known.Contains(id) && Page(progress,id)==JournalPage.Studied).ToArray(),moments,visits,
            ExpeditionMoments.All.Select(m=>m.Id).Where(id=>progress.Moments.ContainsKey(id) && !walk.Stamps.Contains(id)).ToArray(),ExpeditionKeepsakes.All.Select(k=>k.Id).Where(id=>progress.Keepsakes.ContainsKey(id) && !walk.Gifts.Contains(id)).ToArray());
    }
    public static string Thinks(JournalOpinion opinion)
    {
        string what=opinion.Feeling switch
        {
            TamagochiFindFeeling.Loves=>"loves it",TamagochiFindFeeling.Likes=>"likes it",TamagochiFindFeeling.Amazed=>"cannot stop wondering",
            TamagochiFindFeeling.Unsure=>"has not decided yet",TamagochiFindFeeling.Dislikes=>"wants nothing to do with it",TamagochiFindFeeling.Scared=>"is afraid of it",
            TamagochiFindFeeling.Bored=>"finds it boring",TamagochiFindFeeling.Proud=>"is proud of it",TamagochiFindFeeling.Puzzled=>"is still puzzled",_=>"took a look"
        };
        return what+(opinion.Visits>1 ? $" · {opinion.Visits} visits" : "");
    }
    // What a Pet has shown of itself on the walks, the latest first.
    private static readonly (string Source,string Says)[] ways=
    {
        ("rain-dance","Dances in the rain"),("rain-shelter","Waits for the rain to stop"),("wind-ride","Rides the wind"),("wind-smell","Smells the wind"),("wind-brace","Holds on in the wind"),
        ("puddle-jump","Jumps in puddles"),("wave-tag","Runs from the waves"),("sea-glow","Has seen the sea shine"),("sand-built","Builds in the sand"),("birds-rush","Runs at birds"),("birds-watch","Watches birds"),("birds-friend","Birds trust it"),("fish-leap","Leaps like a fish"),("fish-wave","Waves to fish"),("fish-watch","Looks for fish"),("star-wish","Wishes on falling stars"),("star-catch","Jumps after falling stars"),("chase-butterfly","Chases butterflies"),
        ("chase-firefly","Chases fireflies"),("hid-too-well","Hides very well"),("gift","Brings presents")
    };
    public static IReadOnlyList<string> Ways(TamagochiMemory memory,int most=2)=>memory.Events.OrderByDescending(e=>e.LastAt).ThenByDescending(e=>e.Importance)
        .Select(e=>ways.FirstOrDefault(w=>w.Source==e.Source).Says).Where(s=>s!=null).Distinct().Take(most).ToArray()!;
    public static string Kind(DiscoveryKind kind)=>kind switch
    {
        DiscoveryKind.Plant=>"Plant",DiscoveryKind.Stone=>"Stone",DiscoveryKind.Shelter=>"Hideout",DiscoveryKind.Vista=>"View",DiscoveryKind.Water=>"Water",
        DiscoveryKind.Sound=>"Sound",DiscoveryKind.Hidden=>"Hidden thing",DiscoveryKind.Animal=>"Animal",_=>"Mystery"
    };
    // Which pages were filled since the last look: "New in the journal" is said once for each.
    public static IReadOnlyList<string> Fresh(ExpeditionProgress progress,IEnumerable<string> ids,HashSet<string> known)
    {
        var fresh=ids.Where(id=>!known.Contains(id) && Page(progress,id)==JournalPage.Studied).ToArray();
        known.UnionWith(fresh);return fresh;
    }
}
