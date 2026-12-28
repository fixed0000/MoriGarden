using System;
using System.Linq;
using System.Text.Json;
using Mori;

// What Pets make of the things they find: pure rules, nothing here needs a scene.
internal static class FindReactionChecks
{
    private static PetState Pet(int kindness=0,int carefree=0,int energetic=0,int curious=0,int bold=0,int naive=0)=>new()
    {Fullness=80,Energy=80,Joy=60,Fun=60,SocialNeed=30,Aggressiveness=bold,Personality=new(){Kindness=kindness,Carefree=carefree,Energetic=energetic,Curious=curious,Naive=naive}};
    private static DiscoveryDefinition Item(DiscoveryKind kind,string id="test/thing")=>new(id,kind,new(0,0,0),10,1.2f,DiscoveryReaction.Inspect,LookHeight:.3f);
    internal static void Run(Action<bool,string> check)
    {
        var kinds=Enum.GetValues<DiscoveryKind>();var pets=Enumerable.Range(0,300).Select(i=>"pet-"+i).ToArray();
        // Taste is a stable property of the Pet.
        var plain=Pet();var flower=Item(DiscoveryKind.Plant);
        check(pets.All(id=>ChaoFindReactions.Liking(id,plain,flower)==ChaoFindReactions.Liking(id,plain,flower)),"The same Pet keeps its taste");
        var likes=pets.Select(id=>ChaoFindReactions.Liking(id,plain,flower)).ToArray();
        check(likes.All(x=>x is >=-1 and <=1) && likes.Count(x=>x>.3f)>40 && likes.Count(x=>x<-.16f)>30,"Among ordinary Pets some love the flower and some cannot stand it");
        check(pets.Average(id=>ChaoFindReactions.Liking(id,Pet(80),flower))>pets.Average(id=>ChaoFindReactions.Liking(id,Pet(-80),flower))+.2,"Kind Pets are fonder of flowers");
        check(pets.Average(id=>ChaoFindReactions.Liking(id,Pet(carefree:80),Item(DiscoveryKind.Vista)))>pets.Average(id=>ChaoFindReactions.Liking(id,Pet(carefree:-80),Item(DiscoveryKind.Vista)))+.2,"Easy-going Pets enjoy a view more");
        float once=ChaoFindReactions.Liking("a",plain,flower);
        check(Math.Abs(ChaoFindReactions.Liking("a",plain,flower,-.9f)-(-.9f))<Math.Abs(once+.9f)+1e-5f,"An opinion once formed weighs more than the first impression");

        // Fear depends on character and on the thing; it wears off with visits.
        int Scared(PetState p,DiscoveryKind kind,int visits=0){var r=new Random(5);return Enumerable.Range(0,1000).Count(_=>ChaoFindReactions.Feel(p,Item(kind),0,visits,r)==ChaoFindFeeling.Scared);}
        var timid=Pet(kindness:20,energetic:-90,bold:-60);var brave=Pet(carefree:70,energetic:70,bold:60);
        check(Scared(timid,DiscoveryKind.Shelter)>Scared(brave,DiscoveryKind.Shelter)+100,"Timid Pets are frightened by a dark hollow more often");
        check(Scared(timid,DiscoveryKind.Plant)==0 && Scared(timid,DiscoveryKind.Stone)==0,"Nobody is afraid of a flower or a stone");
        check(Scared(timid,DiscoveryKind.Shelter,3)<Scared(timid,DiscoveryKind.Shelter),"Fear wears off with visits");
        int Amazed(PetState p,int visits=0){var r=new Random(6);return Enumerable.Range(0,1000).Count(_=>ChaoFindReactions.Feel(p,Item(DiscoveryKind.Plant),.2f,visits,r)==ChaoFindFeeling.Amazed);}
        check(Amazed(Pet(naive:90,curious:60))>Amazed(plain)+100 && Amazed(Pet(naive:90),1)==0,"Naive and curious Pets are amazed, only the first time");

        // A plan always plays something, and it matches the feeling.
        var random=new Random(9);var seen=kinds.ToDictionary(k=>k,_=>new System.Collections.Generic.HashSet<ChaoFindFeeling>());bool sane=true,matches=true;
        foreach(var kind in kinds)foreach(string id in pets)foreach(var p in new[]{plain,timid,brave})
        {
            var plan=ChaoFindReactions.Plan(id,p,Item(kind),null,random);seen[kind].Add(plan.Feeling);
            sane&=plan.Examine.Count>0 && plan.Verdict.Count>0 && plan.ExamineSeconds is >=2 and <=8 && plan.VerdictSeconds is >=2 and <=5 && plan.Examine.Concat(plan.Verdict).All(b=>b.Seconds>.5f);
            var gestures=plan.Verdict.Select(b=>b.Gesture).ToArray();
            bool glad=gestures.Any(g=>g is ChaoFindGesture.Twirl or ChaoFindGesture.Cheer or ChaoFindGesture.Smile),bad=gestures.Any(g=>g is ChaoFindGesture.Queasy or ChaoFindGesture.ShakeOff or ChaoFindGesture.CoverEars or ChaoFindGesture.Cower);
            matches&=plan.Feeling switch{ChaoFindFeeling.Loves or ChaoFindFeeling.Likes=>glad && !bad,ChaoFindFeeling.Scared=>bad && !glad,ChaoFindFeeling.Dislikes=>!glad,_=>!glad && !bad};
        }
        check(sane,"Every plan has a sensible length");check(matches,"The gestures say what the Pet feels");
        check(kinds.All(k=>seen[k].Count>=5),"Every kind of find gets at least five different reactions across Pets");
        check(seen[DiscoveryKind.Plant].Contains(ChaoFindFeeling.Loves) && seen[DiscoveryKind.Plant].Contains(ChaoFindFeeling.Dislikes) && seen[DiscoveryKind.Plant].Contains(ChaoFindFeeling.Amazed),"A flower can be loved, disliked or marvelled at");
        var some=ChaoFindReactions.Plan("a",plain,flower,null,random);
        check(ChaoFindPlan.At(some.Examine,0).Index==0 && ChaoFindPlan.At(some.Examine,99).Index==some.Examine.Count-1 && ChaoFindPlan.At(some.Examine,99).At<=some.Examine[^1].Seconds,"The running gesture follows the time");

        // Every feeling has words.
        check(Enum.GetValues<ChaoFindFeeling>().All(f=>kinds.All(k=>ChaoFindReactions.Says(f,k).Length is >3 and <28 && ChaoFindReactions.Remembers(f,"x").EndsWith("."))),"Every feeling has a short text");
        check(ChaoFindReactions.Learned(ChaoFindFeeling.Loves,DiscoveryKind.Plant)=="Interest in plants ++" && ChaoFindReactions.Learned(ChaoFindFeeling.Dislikes,DiscoveryKind.Plant)=="Interest in plants -" && ChaoFindReactions.Learned(ChaoFindFeeling.Bored,DiscoveryKind.Plant)=="","What was learned is stated honestly");

        // Memory: the opinion is kept, the interest moves with it, old saves stay as they were.
        ChaoFindPlan Felt(ChaoFindFeeling f,float liking)=>new(f,liking,some.Examine,some.Verdict);
        var glad2=new DiscoveryMemory();glad2.Notice(flower.Id,1);var sad=new DiscoveryMemory();sad.Notice(flower.Id,1);sad.Affinity[DiscoveryKind.Plant]=.2f;
        check(glad2.Complete(flower,plain,2,Felt(ChaoFindFeeling.Loves,.8f)) && glad2.Affinity[DiscoveryKind.Plant]>.06f && glad2.Find(flower.Id) is {Liking:.8f,Feeling:ChaoFindFeeling.Loves},"A loved find raises the interest");
        check(sad.Complete(flower,plain,2,Felt(ChaoFindFeeling.Dislikes,-.6f)) && sad.Affinity[DiscoveryKind.Plant]<.2f,"A disliked find lowers it");
        string json=JsonSerializer.Serialize(new DiscoveryRecord{Id="x"});check(!json.Contains("Liking") && !json.Contains("Feeling"),"A record without an opinion is saved exactly as before");
        var back=JsonSerializer.Deserialize<DiscoveryRecord>(JsonSerializer.Serialize(glad2.Find(flower.Id)))!;check(back is {Liking:.8f,Feeling:ChaoFindFeeling.Loves},"The opinion survives saving");
        var broken=new DiscoveryMemory();broken.Notice("x",1);broken.Find("x")!.Liking=float.NaN;broken.Find("x")!.Feeling=(ChaoFindFeeling)99;broken.Validate();check(broken.Find("x") is {Liking:null,Feeling:null},"A damaged opinion is dropped");

        var happy=Pet();ChaoExperience.Study(happy,flower,false,null,Felt(ChaoFindFeeling.Loves,.8f),"Bellflowers");var hurt=Pet();ChaoExperience.Study(hurt,flower,false,null,Felt(ChaoFindFeeling.Dislikes,-.6f),"Bellflowers");
        check(happy.History.Events.Single() is {Valence:>.8f,Description:"Fell in love with the bellflowers."} && hurt.History.Events.Single() is {Valence:<0} bad2 && bad2.Description.Contains("did not like",StringComparison.OrdinalIgnoreCase),"The memory says how it felt");
        check(happy.History.ObjectBias(flower.Id,flower.AreaId)>hurt.History.ObjectBias(flower.Id,flower.AreaId),"A Pet is drawn back to what it loved");
    }
}
