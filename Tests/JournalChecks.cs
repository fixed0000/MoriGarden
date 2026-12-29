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
        TamagochiFindPlan Felt(TamagochiFindFeeling feeling,float liking)=>new(feeling,liking,Array.Empty<TamagochiFindBeat>(),Array.Empty<TamagochiFindBeat>());
        check(ExpeditionJournal.Page(progress,"meadow/a")==JournalPage.Unknown && progress.Discoveries.Count==0,"Looking into the journal creates no memories");
        progress.Memory("one").Notice("meadow/a",5);
        check(ExpeditionJournal.Page(progress,"meadow/a")==JournalPage.Noticed,"A find seen from afar is not a found one");
        progress.Memory("two").Complete(item,state,10,Felt(TamagochiFindFeeling.Scared,-.7f));progress.Memory("one").Complete(item,state,20,Felt(TamagochiFindFeeling.Loves,.8f));
        check(ExpeditionJournal.Page(progress,"meadow/a")==JournalPage.Studied,"One visit fills the page");
        var said=ExpeditionJournal.Opinions(progress,"meadow/a",new[]{("two","Pip"),("one","Fern"),("three","Mori")});
        check(said.Count==2 && said[0].Name=="Fern" && said[1].Name=="Pip","Only Pets that were there have an opinion, the warmest first");
        check(Enum.GetValues<TamagochiFindFeeling>().Select(f=>ExpeditionJournal.Thinks(new("a","A",f,0,1,0))).Distinct().Count()==Enum.GetValues<TamagochiFindFeeling>().Length,"Each feeling has its own words");
        check(ExpeditionJournal.Thinks(new("a","A",TamagochiFindFeeling.Likes,0,3,0)).Contains("3 visits"),"Repeated visits are counted");
        var known=new HashSet<string>();var ids=new[]{"meadow/a","meadow/b"};
        check(ExpeditionJournal.Fresh(progress,ids,known).SequenceEqual(new[]{"meadow/a"}) && ExpeditionJournal.Fresh(progress,ids,known).Count==0,"A new page is announced once");
        // One Pet as an explorer, and what a walk was about.
        var many=new[]{"meadow/a","meadow/b","meadow/c","meadow/d"};var place=new DiscoveryDefinition("meadow/b",DiscoveryKind.Water,new(0,0,0),10,1,DiscoveryReaction.Inspect);
        progress.ExplorationSeconds=100;var walk=ExpeditionJournal.Begin(progress,many);
        check(walk.Known.SetEquals(new[]{"meadow/a"}) && ExpeditionJournal.Story(progress,walk,many,new[]{("one","Fern")}) is {Visits:0,Fresh.Count:0,Moments.Count:0},"A walk where nothing was studied has no story");
        progress.Memory("one").Complete(place,state,130,Felt(TamagochiFindFeeling.Bored,.1f));progress.Memory("one").Complete(place with{Id="meadow/c",Kind=DiscoveryKind.Sound},state,140,Felt(TamagochiFindFeeling.Scared,-.8f));
        progress.Memory("one").Complete(place with{Id="berry/x"},state,150,Felt(TamagochiFindFeeling.Loves,1));progress.ExplorationSeconds=400;
        var story=ExpeditionJournal.Story(progress,walk,many,new[]{("one","Fern"),("two","Pip")});
        check(story.Fresh.SequenceEqual(new[]{"meadow/b","meadow/c"}) && story.Visits==2 && Math.Abs(story.Seconds-300)<.01,"The story counts the new pages and the time, not the berries");
        check(story.Moments.Count==1 && story.Moments[0].Name=="Fern" && story.Moments[0].Taste is {Id:"meadow/c",Feeling:TamagochiFindFeeling.Scared},"The strongest moment of a Pet is told, and nothing about a Pet that saw nothing");
        check(story.Stamps.Count==0 && story.Gifts.Count==0 && !story.Empty && ExpeditionJournal.Story(progress,ExpeditionJournal.Begin(progress,many) with{Began=500},many,Array.Empty<(string,string)>()).Empty,"Nothing new, nothing to tell");
        var gifted=new ExpeditionProgress();ExpeditionMoments.Mark(gifted,"one","rainbow");var stroll=ExpeditionJournal.Begin(gifted,many);ExpeditionMoments.Mark(gifted,"one","rainbow");ExpeditionMoments.Mark(gifted,"one","puddle");ExpeditionKeepsakes.Give(gifted,"one","clover");
        var tale=ExpeditionJournal.Story(gifted,stroll,many,new[]{("one","Fern")});check(tale.Stamps.SequenceEqual(new[]{"puddle"}) && tale.Gifts.SequenceEqual(new[]{"clover"}) && !tale.Empty,"First moments and presents of a walk belong to its story");
        var self=ExpeditionJournal.Profile(progress,"one",many);
        check(self.Found==3 && self.Rank=="Explorer" && self.Loves.Single().Id=="meadow/a" && self.Avoids.Single().Id=="meadow/c" && self.Interests.Count>0 && self.Interests[0].Level<=1,"A Pet's page tells what it loves and what it keeps away from");
        int pets=progress.Discoveries.Count;check(ExpeditionJournal.Profile(progress,"nobody",many).Found==0 && progress.Discoveries.Count==pets,"Looking at a Pet that stayed at home creates no memory");
        check(new[]{0,1,5,12,23}.Select(n=>ExpeditionJournal.Rank(n,23)).Distinct().Count()==5,"Every stretch of the way has its own name");
        foreach(int i in Enumerable.Range(0,DiscoveryMemory.Capacity))foreach(string who in new[]{"one","two"})progress.Memory(who).Notice("other/"+i,100+i);
        check(progress.Memory("one").Find("meadow/a")==null && ExpeditionJournal.Page(progress,"meadow/a")==JournalPage.Studied,"A page stays filled after the visit itself is forgotten");
        var walkers=new ExpeditionProgress{ExplorationSeconds=77};
        check(ExpeditionMoments.All.Count==20 && ExpeditionMoments.All.Select(m=>m.Id).Distinct().Count()==20 && ExpeditionMoments.All.Select(m=>m.Title).Distinct().Count()==20,"Twenty different moments");
        check(ExpeditionMoments.Mark(walkers,"one","rainbow") && !ExpeditionMoments.Mark(walkers,"two","rainbow") && walkers.Moments["rainbow"] is {Pet:"one",At:77,Times:2},"The stamp belongs to the first one; later times are only counted");
        check(!ExpeditionMoments.Mark(walkers,"one","nonsense") && !ExpeditionMoments.Mark(walkers,"","puddle") && ExpeditionMoments.Seen(walkers)==1,"Unknown moments and nameless Pets leave no stamp");
        walkers.Moments["old-idea"]=new(){Pet="one",Times=3};walkers.Moments["puddle"]=new(){Pet="one",At=double.NaN,Times=-4};walkers.Moments["story"]=null!;walkers.Validate();
        check(walkers.Moments.Count==2 && walkers.Moments["puddle"] is {At:0,Times:1},"Validation keeps the good stamps and repairs their numbers");
        var older=System.Text.Json.JsonSerializer.Deserialize<ExpeditionProgress>("{\"ExplorationSeconds\":5}")!;older.Validate();check(older.Moments.Count==0,"A save from before the stamps opens with an empty page");
        var again=System.Text.Json.JsonSerializer.Deserialize<ExpeditionProgress>(System.Text.Json.JsonSerializer.Serialize(walkers))!;again.Validate();check(again.Moments["rainbow"] is {Pet:"one",At:77,Times:2},"The stamps are saved");
        check(ExpeditionMoments.All.All(m=>ExpeditionMoments.Says(m,"Fern").Contains("Fern") && ExpeditionMoments.Says(m,null).Contains("A Pet")),"Every stamp names its Pet, also one that has left");
        var box=new ExpeditionProgress{ExplorationSeconds=31};var luck=new System.Random(5);
        check(ExpeditionKeepsakes.All.Count==12 && ExpeditionKeepsakes.All.Select(k=>k.Id).Distinct().Count()==12 && System.Enum.GetValues<KeepsakePlace>().All(p=>ExpeditionKeepsakes.All.Count(k=>k.Place==p)==3),"Twelve gifts, three for each kind of place");
        check(ExpeditionKeepsakes.Give(box,"one","acorn") && !ExpeditionKeepsakes.Give(box,"two","acorn") && box.Keepsakes["acorn"] is {Pet:"one",At:31,Times:2} && !ExpeditionKeepsakes.Give(box,"one","treasure") && !ExpeditionKeepsakes.Give(box,"","leaf"),"The first giver is remembered, the next ones only count");
        int fresh=Enumerable.Range(0,400).Count(_=>ExpeditionKeepsakes.Choose(box,KeepsakePlace.Forest,luck).Id!="acorn");check(fresh is >330 and <400,"Mostly something new is found, but not only");
        box.Keepsakes["gold"]=new(){Pet="one",Times=1};box.Keepsakes["leaf"]=new(){Pet="two",At=double.PositiveInfinity,Times=0};box.Keepsakes["cone"]=null!;box.Validate();check(box.Keepsakes.Count==2 && box.Keepsakes["leaf"] is {At:0,Times:1},"Validation keeps the good gifts");
        var plain=System.Text.Json.JsonSerializer.Deserialize<ExpeditionProgress>("{\"ExplorationSeconds\":5,\"Keepsakes\":null}")!;plain.Validate();check(ExpeditionKeepsakes.Seen(plain)==0,"An older save has an empty box");
        var packed=System.Text.Json.JsonSerializer.Deserialize<ExpeditionProgress>(System.Text.Json.JsonSerializer.Serialize(box))!;packed.Validate();check(packed.Keepsakes["acorn"] is {Pet:"one",Times:2},"Gifts survive a save");
        var life=new TamagochiMemory();life.Record(TamagochiMemoryKind.Pleasant,"wind-ride","windfall-meadow","Rode on the wind.",.6f,.3f);life.Seconds=300;life.Record(TamagochiMemoryKind.Pleasant,"puddle-jump","windfall-meadow","Jumped in the puddles.",.6f,.3f);life.Record(TamagochiMemoryKind.Pleasant,"something-else","windfall-meadow","Slept well.",.6f,.9f);
        check(ExpeditionJournal.Ways(life).SequenceEqual(new[]{"Jumps in puddles","Rides the wind"}) && ExpeditionJournal.Ways(life,1).Count==1 && ExpeditionJournal.Ways(new()).Count==0,"Habits come from what a Pet has really done, the latest first");
    }
}
