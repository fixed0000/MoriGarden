using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// What a Pet makes of something it finds on an expedition. The taste belongs to the Pet: its character, its own
// quirk for that kind of thing and what it remembers. The whole reaction is decided once, when it reaches the
// object; the session then only plays it.
public enum ChaoFindFeeling { Loves, Likes, Amazed, Unsure, Dislikes, Scared, Bored, Proud, Puzzled }
public enum ChaoFindGesture
{
    // finding out
    Spot, Watch, Sniff, Poke, Pat, Knock, Peek, CallInside, Listen, DipPaw, Gaze, Greet,
    // what it thinks of it
    Nuzzle, Twirl, Hug, Cheer, Splash, Wonder, Smile, Sneeze, Queasy, ShakeOff, CoverEars, Recoil, Cower, Yawn, Shrug, Puzzle, Wave,
    // at the berries
    Pick, Munch,
    // after a butterfly
    Leap,
    // in the wind
    Soar, Brace,
    // something for the player
    Rummage, Present
}
public readonly record struct ChaoFindBeat(ChaoFindGesture Gesture,float Seconds);
public sealed record ChaoFindPlan(ChaoFindFeeling Feeling,float Liking,IReadOnlyList<ChaoFindBeat> Examine,IReadOnlyList<ChaoFindBeat> Verdict)
{
    public float ExamineSeconds=>Examine.Sum(b=>b.Seconds);
    public float VerdictSeconds=>Verdict.Sum(b=>b.Seconds);
    // The gesture running at a moment of one of the two parts, with its own time.
    public static (ChaoFindBeat Beat,float At,int Index) At(IReadOnlyList<ChaoFindBeat> beats,float time)
    {
        for(int i=0;i<beats.Count-1;i++){if(time<beats[i].Seconds)return (beats[i],time,i);time-=beats[i].Seconds;}
        return (beats[^1],Math.Min(time,beats[^1].Seconds),beats.Count-1);
    }
}
public static class ChaoFindReactions
{
    private static float Own(string id,string what)=>ChaoCreativeSkills.Individual(id,what)*2-1;
    public static ChaoTemper Temper(PetState p)=>ChaoConflictPolicy.Temper(p);

    // -1 (cannot stand it) .. 1 (loves it). The same Pet always likes the same things; mood only leans on it.
    public static float Liking(string id,PetState p,DiscoveryDefinition item,float? before=null)
    {
        var t=ChaoPersonalityActivityWeights.Normalize(p.Personality);float timid=Temper(p).Timid;
        float character=item.Kind switch
        {
            DiscoveryKind.Plant=>.22f*t.Kindness+.18f*t.Charm-.10f*t.Energetic,
            DiscoveryKind.Stone=>.22f*t.Energetic+.18f*t.Vitality,
            DiscoveryKind.Shelter=>.20f*t.Solitude+.20f*t.Curious-.25f*timid,
            DiscoveryKind.Water=>.35f*p.SwimAbility/990f+.12f*t.Energetic-.15f*timid,
            DiscoveryKind.Sound=>.18f*t.Chatty+.12f*t.Curious-.25f*timid,
            DiscoveryKind.Vista=>.28f*t.Carefree+.12f*t.Curious-.15f*t.Energetic,
            DiscoveryKind.Hidden=>.28f*t.Curious+.15f*t.Kindness,
            DiscoveryKind.Animal=>.32f*t.Kindness-.20f*t.Solitude-.20f*timid,
            _=>.25f*t.Curious
        };
        float first=.14f+.42f*Own(id,"taste/"+item.Kind)+.34f*Own(id,"taste/"+item.Id)+character;
        if(before is {} known)first=.65f*known+.35f*first;
        return Math.Clamp(first+.12f*p.Mood.Snapshot.Valence,-1,1);
    }
    private static float Spook(DiscoveryKind kind)=>kind switch{DiscoveryKind.Sound=>.30f,DiscoveryKind.Shelter=>.32f,DiscoveryKind.Animal=>.22f,DiscoveryKind.Water=>.16f,DiscoveryKind.Hidden=>.14f,_=>0};
    public static ChaoFindFeeling Feel(PetState p,DiscoveryDefinition item,float liking,int visits,Random random)
    {
        var t=ChaoPersonalityActivityWeights.Normalize(p.Personality);var temper=Temper(p);
        double chance=random.NextDouble(),wonder=random.NextDouble();
        float fright=Spook(item.Kind)+.65f*temper.Timid-.30f*temper.Calm-.30f*Math.Max(0,liking)-.22f*visits-.30f;
        if(Spook(item.Kind)>0 && chance<Math.Clamp(fright,0,.75f))return ChaoFindFeeling.Scared;
        if(liking>.50f)return ChaoFindFeeling.Loves;
        if(visits>=2 && Math.Abs(liking)<.42f || t.Curious<-.35f && Math.Abs(liking)<.20f)return ChaoFindFeeling.Bored;
        if(visits==0 && liking>-.15f && wonder<.16f+.30f*Math.Max(0,t.Naive)+.16f*Math.Max(0,t.Curious))return ChaoFindFeeling.Amazed;
        return liking>.10f ? ChaoFindFeeling.Likes : liking>-.16f ? ChaoFindFeeling.Unsure : ChaoFindFeeling.Dislikes;
    }

    public static ChaoFindPlan Plan(string id,PetState p,DiscoveryDefinition item,DiscoveryRecord? known,Random random,bool wonder=false)
    {
        float liking=Liking(id,p,item,known is {Visits:>0,Liking:{} before} ? before : null);
        // Something that shines in the dark charms most of them.
        if(wonder)liking=Math.Min(1,liking+.22f);
        var feeling=Feel(p,item,liking,known?.Visits ?? 0,random);
        if(wonder)feeling=feeling switch{ChaoFindFeeling.Likes when random.NextDouble()<.6=>ChaoFindFeeling.Amazed,ChaoFindFeeling.Bored=>ChaoFindFeeling.Likes,_=>feeling};
        return new(feeling,liking,Examine(p,item.Kind,known?.Visits ?? 0,random),Verdict(p,item.Kind,feeling,random));
    }
    // Machines have an outcome instead of a taste.
    public static ChaoFindPlan Mechanism(bool worked,Random random)=>new(worked ? ChaoFindFeeling.Proud : ChaoFindFeeling.Puzzled,worked ? .5f : 0,
        new[]{new ChaoFindBeat(ChaoFindGesture.Pat,2)},worked ? new[]{new ChaoFindBeat(ChaoFindGesture.Cheer,1.7f),new(ChaoFindGesture.Smile,1.3f)} : new[]{new ChaoFindBeat(ChaoFindGesture.Puzzle,2.6f)});

    private static IReadOnlyList<ChaoFindBeat> Examine(PetState p,DiscoveryKind kind,int visits,Random random)
    {
        var t=ChaoPersonalityActivityWeights.Normalize(p.Personality);var temper=Temper(p);var beats=new List<ChaoFindBeat>();
        void Do(ChaoFindGesture g,float seconds)=>beats.Add(new(g,seconds));
        // Careful or simple Pets first try it with one paw; the others go straight to it.
        bool careful=random.NextDouble()<.18+.45*temper.Timid+.30*Math.Max(0,t.Naive)-.10*visits;
        switch(kind)
        {
            case DiscoveryKind.Plant:if(careful)Do(ChaoFindGesture.Poke,2.2f);Do(ChaoFindGesture.Sniff,careful ? 2.4f : 3.2f);break;
            case DiscoveryKind.Stone:if(careful)Do(ChaoFindGesture.Poke,2.2f);Do(t.Energetic>.1f || random.NextDouble()<.4 ? ChaoFindGesture.Knock : ChaoFindGesture.Pat,2.8f);break;
            case DiscoveryKind.Shelter:Do(ChaoFindGesture.Peek,2.8f);Do(t.Chatty>-.2f && temper.Timid<.6f ? ChaoFindGesture.CallInside : ChaoFindGesture.Listen,2.6f);break;
            case DiscoveryKind.Water:Do(ChaoFindGesture.Peek,1.8f);Do(ChaoFindGesture.DipPaw,2.8f);break;
            case DiscoveryKind.Sound:Do(ChaoFindGesture.Listen,3.4f);if(!careful)Do(ChaoFindGesture.Pat,1.8f);break;
            case DiscoveryKind.Vista:Do(ChaoFindGesture.Gaze,4.6f);break;
            case DiscoveryKind.Hidden:if(careful)Do(ChaoFindGesture.Poke,2);Do(ChaoFindGesture.Peek,3.2f);break;
            case DiscoveryKind.Animal:Do(ChaoFindGesture.Greet,2.4f);break;
            default:Do(careful ? ChaoFindGesture.Poke : ChaoFindGesture.Pat,2.4f);Do(ChaoFindGesture.Peek,2);break;
        }
        return beats;
    }
    private static IReadOnlyList<ChaoFindBeat> Verdict(PetState p,DiscoveryKind kind,ChaoFindFeeling feeling,Random random)
    {
        var t=ChaoPersonalityActivityWeights.Normalize(p.Personality);var beats=new List<ChaoFindBeat>();
        void Do(ChaoFindGesture g,float seconds)=>beats.Add(new(g,seconds));
        bool lively=random.NextDouble()<.5+.4*t.Energetic;
        switch(feeling)
        {
            case ChaoFindFeeling.Loves:
                Do(kind switch{DiscoveryKind.Plant or DiscoveryKind.Hidden or DiscoveryKind.Animal=>ChaoFindGesture.Nuzzle,DiscoveryKind.Stone or DiscoveryKind.Shelter=>ChaoFindGesture.Hug,
                    DiscoveryKind.Water=>ChaoFindGesture.Splash,_=>ChaoFindGesture.Wonder},2.2f);
                Do(lively ? ChaoFindGesture.Twirl : ChaoFindGesture.Cheer,1.7f);break;
            case ChaoFindFeeling.Likes:Do(ChaoFindGesture.Smile,2.6f);break;
            case ChaoFindFeeling.Amazed:Do(ChaoFindGesture.Recoil,.8f);Do(ChaoFindGesture.Wonder,2.6f);break;
            case ChaoFindFeeling.Unsure:Do(ChaoFindGesture.Puzzle,2.6f);break;
            case ChaoFindFeeling.Dislikes:
                if(kind==DiscoveryKind.Plant && random.NextDouble()<.4)Do(ChaoFindGesture.Sneeze,1.7f);
                Do(kind switch{DiscoveryKind.Plant or DiscoveryKind.Shelter=>ChaoFindGesture.Queasy,DiscoveryKind.Sound=>ChaoFindGesture.CoverEars,DiscoveryKind.Vista=>ChaoFindGesture.Queasy,
                    DiscoveryKind.Animal=>ChaoFindGesture.Shrug,_=>ChaoFindGesture.ShakeOff},2.8f);break;
            case ChaoFindFeeling.Scared:Do(ChaoFindGesture.Recoil,.9f);Do(ChaoFindGesture.Cower,2.6f);break;
            case ChaoFindFeeling.Bored:Do(random.NextDouble()<.5 ? ChaoFindGesture.Yawn : ChaoFindGesture.Shrug,2.2f);break;
            case ChaoFindFeeling.Proud:Do(ChaoFindGesture.Cheer,2);break;
            default:Do(ChaoFindGesture.Puzzle,2.4f);break;
        }
        return beats;
    }

    // ---- What the player reads. ----
    public static string Doing(ChaoFindGesture g)=>g switch
    {
        ChaoFindGesture.Sniff=>"Sniffs it",ChaoFindGesture.Poke=>"Pokes it carefully",ChaoFindGesture.Pat=>"Feels it with a paw",ChaoFindGesture.Knock=>"Knocks on it",
        ChaoFindGesture.Peek=>"Takes a close look",ChaoFindGesture.CallInside=>"Calls inside",ChaoFindGesture.Listen=>"Listens",ChaoFindGesture.DipPaw=>"Dips a paw in",
        ChaoFindGesture.Gaze=>"Takes in the view",ChaoFindGesture.Greet=>"Says hello",_=>"Studies it"
    };
    public static string Says(ChaoFindFeeling feeling,DiscoveryKind kind)=>feeling switch
    {
        ChaoFindFeeling.Loves=>kind switch{DiscoveryKind.Plant=>"Loves the smell!",DiscoveryKind.Stone=>"Loves this stone!",DiscoveryKind.Shelter=>"What a cosy place!",DiscoveryKind.Water=>"Loves the water!",
            DiscoveryKind.Sound=>"Loves the sound!",DiscoveryKind.Vista=>"What a view!",DiscoveryKind.Hidden=>"A treasure!",DiscoveryKind.Animal=>"Best friends!",_=>"Loves it!"},
        ChaoFindFeeling.Likes=>kind switch{DiscoveryKind.Plant=>"Smells nice",DiscoveryKind.Water=>"Nice and cool",DiscoveryKind.Sound=>"Sounds nice",DiscoveryKind.Vista=>"A pretty view",DiscoveryKind.Animal=>"Likes it",_=>"Likes it"},
        ChaoFindFeeling.Amazed=>"Wow! What is that?",
        ChaoFindFeeling.Unsure=>"Not sure about it",
        ChaoFindFeeling.Dislikes=>kind switch{DiscoveryKind.Plant=>"Yuck! It stinks",DiscoveryKind.Stone=>"Too cold and hard",DiscoveryKind.Shelter=>"Ugh, it is musty",DiscoveryKind.Water=>"Brr! Wet paw",
            DiscoveryKind.Sound=>"Too loud!",DiscoveryKind.Vista=>"Dizzy from the view",DiscoveryKind.Animal=>"Keeps its distance",_=>"Does not like it"},
        ChaoFindFeeling.Scared=>"Scared of it!",
        ChaoFindFeeling.Bored=>"Nothing special",
        ChaoFindFeeling.Proud=>"It worked!",_=>"Nothing happens..."
    };
    public static string KindName(DiscoveryKind kind)=>kind switch{DiscoveryKind.Plant=>"plants",DiscoveryKind.Stone=>"stones",DiscoveryKind.Shelter=>"hideouts",DiscoveryKind.Water=>"water",DiscoveryKind.Sound=>"sounds",
        DiscoveryKind.Vista=>"views",DiscoveryKind.Hidden=>"hidden things",DiscoveryKind.Animal=>"animals",_=>"new things"};
    // How the find changes the interest in this kind of thing (DiscoveryMemory.Affinity). The first time counts most.
    public static float Interest(ChaoFindFeeling feeling,bool first)=>(first ? 1 : .15f)*feeling switch{ChaoFindFeeling.Loves=>.07f,ChaoFindFeeling.Amazed=>.055f,ChaoFindFeeling.Likes or ChaoFindFeeling.Proud=>.035f,
        ChaoFindFeeling.Unsure or ChaoFindFeeling.Puzzled=>.012f,ChaoFindFeeling.Bored=>0,ChaoFindFeeling.Dislikes=>-.025f,_=>-.03f};
    // How much fun it was. Even a fright or a bad smell is better than nothing happening.
    public static float Fun(ChaoFindFeeling feeling)=>feeling switch{ChaoFindFeeling.Loves=>16,ChaoFindFeeling.Amazed=>14,ChaoFindFeeling.Proud=>12,ChaoFindFeeling.Likes=>10,ChaoFindFeeling.Unsure or ChaoFindFeeling.Puzzled=>6,ChaoFindFeeling.Bored=>1,_=>3};
    public static string Learned(ChaoFindFeeling feeling,DiscoveryKind kind)
    {
        float change=Interest(feeling,true);
        return change==0 ? "" : "Interest in "+KindName(kind)+(change>.05f ? " ++" : change>0 ? " +" : " -");
    }
    // The memory of the visit: how it felt and one honest sentence for the Pet's card.
    public static (float Valence,float Importance) Feels(ChaoFindFeeling feeling)=>feeling switch{ChaoFindFeeling.Loves=>(.85f,.75f),ChaoFindFeeling.Amazed=>(.75f,.7f),ChaoFindFeeling.Likes or ChaoFindFeeling.Proud=>(.65f,.55f),
        ChaoFindFeeling.Unsure or ChaoFindFeeling.Puzzled=>(.25f,.45f),ChaoFindFeeling.Bored=>(.10f,.30f),ChaoFindFeeling.Dislikes=>(-.40f,.55f),_=>(-.50f,.60f)};
    public static string Remembers(ChaoFindFeeling feeling,string title)=>feeling switch{ChaoFindFeeling.Loves=>$"Fell in love with the {title}.",ChaoFindFeeling.Amazed=>$"Was amazed by the {title}.",ChaoFindFeeling.Likes=>$"Liked the {title}.",
        ChaoFindFeeling.Unsure=>$"Could not make up its mind about the {title}.",ChaoFindFeeling.Dislikes=>$"Did not like the {title} at all.",ChaoFindFeeling.Scared=>$"Got scared of the {title}.",
        ChaoFindFeeling.Bored=>$"Found the {title} rather boring.",ChaoFindFeeling.Proud=>$"Made the {title} work.",_=>$"Wondered how the {title} works."};
}
