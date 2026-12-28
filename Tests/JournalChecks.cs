using System;
using System.Collections.Generic;
using System.Linq;
using Mori;

// The expedition journal reads the memories of the Pets and never writes them.
internal static class JournalChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var state=new PetState();var progress=new ExpeditionProgress();var item=new DiscoveryDefinition("meadow/a",DiscoveryKind.Plant,new(0,0,0),10,1,DiscoveryReaction.Inspect);
        ChaoFindPlan Felt(ChaoFindFeeling feeling,float liking)=>new(feeling,liking,Array.Empty<ChaoFindBeat>(),Array.Empty<ChaoFindBeat>());
        check(ExpeditionJournal.Page(progress,"meadow/a")==JournalPage.Unknown && progress.Discoveries.Count==0,"Looking into the journal creates no memories");
        progress.Memory("one").Notice("meadow/a",5);
        check(ExpeditionJournal.Page(progress,"meadow/a")==JournalPage.Noticed,"A find seen from afar is not a found one");
        progress.Memory("two").Complete(item,state,10,Felt(ChaoFindFeeling.Scared,-.7f));progress.Memory("one").Complete(item,state,20,Felt(ChaoFindFeeling.Loves,.8f));
        check(ExpeditionJournal.Page(progress,"meadow/a")==JournalPage.Studied,"One visit fills the page");
        var said=ExpeditionJournal.Opinions(progress,"meadow/a",new[]{("two","Pip"),("one","Fern"),("three","Mori")});
        check(said.Count==2 && said[0].Name=="Fern" && said[1].Name=="Pip","Only Pets that were there have an opinion, the warmest first");
        check(Enum.GetValues<ChaoFindFeeling>().Select(f=>ExpeditionJournal.Thinks(new("a","A",f,0,1,0))).Distinct().Count()==Enum.GetValues<ChaoFindFeeling>().Length,"Each feeling has its own words");
        check(ExpeditionJournal.Thinks(new("a","A",ChaoFindFeeling.Likes,0,3,0)).Contains("3 visits"),"Repeated visits are counted");
        var known=new HashSet<string>();var ids=new[]{"meadow/a","meadow/b"};
        check(ExpeditionJournal.Fresh(progress,ids,known).SequenceEqual(new[]{"meadow/a"}) && ExpeditionJournal.Fresh(progress,ids,known).Count==0,"A new page is announced once");
        foreach(int i in Enumerable.Range(0,DiscoveryMemory.Capacity))foreach(string who in new[]{"one","two"})progress.Memory(who).Notice("other/"+i,100+i);
        check(progress.Memory("one").Find("meadow/a")==null && ExpeditionJournal.Page(progress,"meadow/a")==JournalPage.Studied,"A page stays filled after the visit itself is forgotten");
    }
}
