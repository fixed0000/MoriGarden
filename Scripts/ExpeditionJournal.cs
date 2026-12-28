using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public enum JournalPage { Unknown, Noticed, Studied }
public sealed record JournalOpinion(string PetId,string Name,ChaoFindFeeling? Feeling,float Liking,int Visits,double At);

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
    public static string Thinks(JournalOpinion opinion)
    {
        string what=opinion.Feeling switch
        {
            ChaoFindFeeling.Loves=>"loves it",ChaoFindFeeling.Likes=>"likes it",ChaoFindFeeling.Amazed=>"cannot stop wondering",
            ChaoFindFeeling.Unsure=>"has not decided yet",ChaoFindFeeling.Dislikes=>"wants nothing to do with it",ChaoFindFeeling.Scared=>"is afraid of it",
            ChaoFindFeeling.Bored=>"finds it boring",ChaoFindFeeling.Proud=>"is proud of it",ChaoFindFeeling.Puzzled=>"is still puzzled",_=>"took a look"
        };
        return what+(opinion.Visits>1 ? $" · {opinion.Visits} visits" : "");
    }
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
