using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// What a Pet makes of something it finds on an expedition. The taste belongs to the Pet: its character, its own
// quirk for that kind of thing and what it remembers. The whole reaction is decided once, when it reaches the
// object; the session then only plays it.
public enum TamagochiFindFeeling { Loves, Likes, Amazed, Unsure, Dislikes, Scared, Bored, Proud, Puzzled }
public enum TamagochiFindGesture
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
public readonly record struct TamagochiFindBeat(TamagochiFindGesture Gesture,float Seconds);
public sealed record TamagochiFindPlan(TamagochiFindFeeling Feeling,float Liking,IReadOnlyList<TamagochiFindBeat> Examine,IReadOnlyList<TamagochiFindBeat> Verdict)
{
    public float ExamineSeconds=>Examine.Sum(b=>b.Seconds);
    public float VerdictSeconds=>Verdict.Sum(b=>b.Seconds);
    // The gesture running at a moment of one of the two parts, with its own time.
    public static (TamagochiFindBeat Beat,float At,int Index) At(IReadOnlyList<TamagochiFindBeat> beats,float time)
    {
        for(int i=0;i<beats.Count-1;i++){if(time<beats[i].Seconds)return (beats[i],time,i);time-=beats[i].Seconds;}
        return (beats[^1],Math.Min(time,beats[^1].Seconds),beats.Count-1);
    }
}
public static class TamagochiFindReactions
{
    private static float Own(string id,string what)=>TamagochiCreativeSkills.Individual(id,what)*2-1;
    public static TamagochiTemper Temper(PetState p)=>TamagochiConflictPolicy.Temper(p);

    // -1 (cannot stand it) .. 1 (loves it). The same Pet always likes the same things; mood only leans on it.
    public static float Liking(string id,PetState p,DiscoveryDefinition item,float? before=null)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(p.Personality);float timid=Temper(p).Timid;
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
    public static TamagochiFindFeeling Feel(PetState p,DiscoveryDefinition item,float liking,int visits,Random random)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(p.Personality);var temper=Temper(p);
        double chance=random.NextDouble(),wonder=random.NextDouble();
        float fright=Spook(item.Kind)+.65f*temper.Timid-.30f*temper.Calm-.30f*Math.Max(0,liking)-.22f*visits-.30f;
        if(Spook(item.Kind)>0 && chance<Math.Clamp(fright,0,.75f))return TamagochiFindFeeling.Scared;
        if(liking>.50f)return TamagochiFindFeeling.Loves;
        if(visits>=2 && Math.Abs(liking)<.42f || t.Curious<-.35f && Math.Abs(liking)<.20f)return TamagochiFindFeeling.Bored;
        if(visits==0 && liking>-.15f && wonder<.16f+.30f*Math.Max(0,t.Naive)+.16f*Math.Max(0,t.Curious))return TamagochiFindFeeling.Amazed;
        return liking>.10f ? TamagochiFindFeeling.Likes : liking>-.16f ? TamagochiFindFeeling.Unsure : TamagochiFindFeeling.Dislikes;
    }

    public static TamagochiFindPlan Plan(string id,PetState p,DiscoveryDefinition item,DiscoveryRecord? known,Random random,bool wonder=false)
    {
        float liking=Liking(id,p,item,known is {Visits:>0,Liking:{} before} ? before : null);
        // Something that shines in the dark charms most of them.
        if(wonder)liking=Math.Min(1,liking+.22f);
        var feeling=Feel(p,item,liking,known?.Visits ?? 0,random);
        if(wonder)feeling=feeling switch{TamagochiFindFeeling.Likes when random.NextDouble()<.6=>TamagochiFindFeeling.Amazed,TamagochiFindFeeling.Bored=>TamagochiFindFeeling.Likes,_=>feeling};
        return new(feeling,liking,Examine(p,item,known?.Visits ?? 0,random),Verdict(p,item.Kind,feeling,random));
    }
    // Machines have an outcome instead of a taste.
    public static TamagochiFindPlan Mechanism(bool worked,Random random)=>new(worked ? TamagochiFindFeeling.Proud : TamagochiFindFeeling.Puzzled,worked ? .5f : 0,
        new[]{new TamagochiFindBeat(TamagochiFindGesture.Pat,2)},worked ? new[]{new TamagochiFindBeat(TamagochiFindGesture.Cheer,1.7f),new(TamagochiFindGesture.Smile,1.3f)} : new[]{new TamagochiFindBeat(TamagochiFindGesture.Puzzle,2.6f)});

    private static IReadOnlyList<TamagochiFindBeat> Examine(PetState p,DiscoveryDefinition item,int visits,Random random)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(p.Personality);var temper=Temper(p);var beats=new List<TamagochiFindBeat>();
        void Do(TamagochiFindGesture g,float seconds)=>beats.Add(new(g,seconds));
        // Careful or simple Pets first try it with one paw; the others go straight to it.
        bool careful=random.NextDouble()<.18+.45*temper.Timid+.30*Math.Max(0,t.Naive)-.10*visits;
        switch(item.Kind)
        {
            case DiscoveryKind.Plant:if(careful)Do(TamagochiFindGesture.Poke,2.2f);Do(item.LookHeight>.5f ? TamagochiFindGesture.Gaze : TamagochiFindGesture.Sniff,careful ? 2.4f : 3.2f);break; // a flower above its head it can only look up at
            case DiscoveryKind.Stone:if(careful)Do(TamagochiFindGesture.Poke,2.2f);Do(t.Energetic>.1f || random.NextDouble()<.4 ? TamagochiFindGesture.Knock : TamagochiFindGesture.Pat,2.8f);break;
            case DiscoveryKind.Shelter:Do(TamagochiFindGesture.Peek,2.8f);Do(t.Chatty>-.2f && temper.Timid<.6f ? TamagochiFindGesture.CallInside : TamagochiFindGesture.Listen,2.6f);break;
            case DiscoveryKind.Water:Do(TamagochiFindGesture.Peek,1.8f);Do(TamagochiFindGesture.DipPaw,2.8f);break;
            case DiscoveryKind.Sound:Do(TamagochiFindGesture.Listen,3.4f);if(!careful)Do(TamagochiFindGesture.Pat,1.8f);break;
            case DiscoveryKind.Vista:Do(TamagochiFindGesture.Gaze,4.6f);break;
            case DiscoveryKind.Hidden:if(careful)Do(TamagochiFindGesture.Poke,2);Do(TamagochiFindGesture.Peek,3.2f);break;
            case DiscoveryKind.Animal:Do(TamagochiFindGesture.Greet,2.4f);break;
            default:Do(careful ? TamagochiFindGesture.Poke : TamagochiFindGesture.Pat,2.4f);Do(TamagochiFindGesture.Peek,2);break;
        }
        return beats;
    }
    private static IReadOnlyList<TamagochiFindBeat> Verdict(PetState p,DiscoveryKind kind,TamagochiFindFeeling feeling,Random random)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(p.Personality);var beats=new List<TamagochiFindBeat>();
        void Do(TamagochiFindGesture g,float seconds)=>beats.Add(new(g,seconds));
        bool lively=random.NextDouble()<.5+.4*t.Energetic;
        switch(feeling)
        {
            case TamagochiFindFeeling.Loves:
                Do(kind switch{DiscoveryKind.Plant or DiscoveryKind.Hidden or DiscoveryKind.Animal=>TamagochiFindGesture.Nuzzle,DiscoveryKind.Stone or DiscoveryKind.Shelter=>TamagochiFindGesture.Hug,
                    DiscoveryKind.Water=>TamagochiFindGesture.Splash,_=>TamagochiFindGesture.Wonder},2.2f);
                Do(lively ? TamagochiFindGesture.Twirl : TamagochiFindGesture.Cheer,1.7f);break;
            case TamagochiFindFeeling.Likes:Do(TamagochiFindGesture.Smile,2.6f);break;
            case TamagochiFindFeeling.Amazed:Do(TamagochiFindGesture.Recoil,.8f);Do(TamagochiFindGesture.Wonder,2.6f);break;
            case TamagochiFindFeeling.Unsure:Do(TamagochiFindGesture.Puzzle,2.6f);break;
            case TamagochiFindFeeling.Dislikes:
                if(kind==DiscoveryKind.Plant && random.NextDouble()<.4)Do(TamagochiFindGesture.Sneeze,1.7f);
                Do(kind switch{DiscoveryKind.Plant or DiscoveryKind.Shelter=>TamagochiFindGesture.Queasy,DiscoveryKind.Sound=>TamagochiFindGesture.CoverEars,DiscoveryKind.Vista=>TamagochiFindGesture.Queasy,
                    DiscoveryKind.Animal=>TamagochiFindGesture.Shrug,_=>TamagochiFindGesture.ShakeOff},2.8f);break;
            case TamagochiFindFeeling.Scared:Do(TamagochiFindGesture.Recoil,.9f);Do(TamagochiFindGesture.Cower,2.6f);break;
            case TamagochiFindFeeling.Bored:Do(random.NextDouble()<.5 ? TamagochiFindGesture.Yawn : TamagochiFindGesture.Shrug,2.2f);break;
            case TamagochiFindFeeling.Proud:Do(TamagochiFindGesture.Cheer,2);break;
            default:Do(TamagochiFindGesture.Puzzle,2.4f);break;
        }
        return beats;
    }

    // ---- What the player reads. ----
    public static string Doing(TamagochiFindGesture g)=>g switch
    {
        TamagochiFindGesture.Sniff=>"Sniffs it",TamagochiFindGesture.Poke=>"Pokes it carefully",TamagochiFindGesture.Pat=>"Feels it with a paw",TamagochiFindGesture.Knock=>"Knocks on it",
        TamagochiFindGesture.Peek=>"Takes a close look",TamagochiFindGesture.CallInside=>"Calls inside",TamagochiFindGesture.Listen=>"Listens",TamagochiFindGesture.DipPaw=>"Dips a paw in",
        TamagochiFindGesture.Gaze=>"Takes in the view",TamagochiFindGesture.Greet=>"Says hello",_=>"Studies it"
    };
    public static string Says(TamagochiFindFeeling feeling,DiscoveryKind kind)=>feeling switch
    {
        TamagochiFindFeeling.Loves=>kind switch{DiscoveryKind.Plant=>"Loves the smell!",DiscoveryKind.Stone=>"Loves this stone!",DiscoveryKind.Shelter=>"What a cosy place!",DiscoveryKind.Water=>"Loves the water!",
            DiscoveryKind.Sound=>"Loves the sound!",DiscoveryKind.Vista=>"What a view!",DiscoveryKind.Hidden=>"A treasure!",DiscoveryKind.Animal=>"Best friends!",_=>"Loves it!"},
        TamagochiFindFeeling.Likes=>kind switch{DiscoveryKind.Plant=>"Smells nice",DiscoveryKind.Water=>"Nice and cool",DiscoveryKind.Sound=>"Sounds nice",DiscoveryKind.Vista=>"A pretty view",DiscoveryKind.Animal=>"Likes it",_=>"Likes it"},
        TamagochiFindFeeling.Amazed=>"Wow! What is that?",
        TamagochiFindFeeling.Unsure=>"Not sure about it",
        TamagochiFindFeeling.Dislikes=>kind switch{DiscoveryKind.Plant=>"Yuck! It stinks",DiscoveryKind.Stone=>"Too cold and hard",DiscoveryKind.Shelter=>"Ugh, it is musty",DiscoveryKind.Water=>"Brr! Wet paw",
            DiscoveryKind.Sound=>"Too loud!",DiscoveryKind.Vista=>"Dizzy from the view",DiscoveryKind.Animal=>"Keeps its distance",_=>"Does not like it"},
        TamagochiFindFeeling.Scared=>"Scared of it!",
        TamagochiFindFeeling.Bored=>"Nothing special",
        TamagochiFindFeeling.Proud=>"It worked!",_=>"Nothing happens..."
    };
    public static string KindName(DiscoveryKind kind)=>kind switch{DiscoveryKind.Plant=>"plants",DiscoveryKind.Stone=>"stones",DiscoveryKind.Shelter=>"hideouts",DiscoveryKind.Water=>"water",DiscoveryKind.Sound=>"sounds",
        DiscoveryKind.Vista=>"views",DiscoveryKind.Hidden=>"hidden things",DiscoveryKind.Animal=>"animals",_=>"new things"};
    // How the find changes the interest in this kind of thing (DiscoveryMemory.Affinity). The first time counts most.
    public static float Interest(TamagochiFindFeeling feeling,bool first)=>(first ? 1 : .15f)*feeling switch{TamagochiFindFeeling.Loves=>.07f,TamagochiFindFeeling.Amazed=>.055f,TamagochiFindFeeling.Likes or TamagochiFindFeeling.Proud=>.035f,
        TamagochiFindFeeling.Unsure or TamagochiFindFeeling.Puzzled=>.012f,TamagochiFindFeeling.Bored=>0,TamagochiFindFeeling.Dislikes=>-.025f,_=>-.03f};
    // How much fun it was. Even a fright or a bad smell is better than nothing happening.
    public static float Fun(TamagochiFindFeeling feeling)=>feeling switch{TamagochiFindFeeling.Loves=>16,TamagochiFindFeeling.Amazed=>14,TamagochiFindFeeling.Proud=>12,TamagochiFindFeeling.Likes=>10,TamagochiFindFeeling.Unsure or TamagochiFindFeeling.Puzzled=>6,TamagochiFindFeeling.Bored=>1,_=>3};
    public static string Learned(TamagochiFindFeeling feeling,DiscoveryKind kind)
    {
        float change=Interest(feeling,true);
        return change==0 ? "" : "Interest in "+KindName(kind)+(change>.05f ? " ++" : change>0 ? " +" : " -");
    }
    // The memory of the visit: how it felt and one honest sentence for the Pet's card.
    public static (float Valence,float Importance) Feels(TamagochiFindFeeling feeling)=>feeling switch{TamagochiFindFeeling.Loves=>(.85f,.75f),TamagochiFindFeeling.Amazed=>(.75f,.7f),TamagochiFindFeeling.Likes or TamagochiFindFeeling.Proud=>(.65f,.55f),
        TamagochiFindFeeling.Unsure or TamagochiFindFeeling.Puzzled=>(.25f,.45f),TamagochiFindFeeling.Bored=>(.10f,.30f),TamagochiFindFeeling.Dislikes=>(-.40f,.55f),_=>(-.50f,.60f)};
    public static string Remembers(TamagochiFindFeeling feeling,string title)=>feeling switch{TamagochiFindFeeling.Loves=>$"Fell in love with the {title}.",TamagochiFindFeeling.Amazed=>$"Was amazed by the {title}.",TamagochiFindFeeling.Likes=>$"Liked the {title}.",
        TamagochiFindFeeling.Unsure=>$"Could not make up its mind about the {title}.",TamagochiFindFeeling.Dislikes=>$"Did not like the {title} at all.",TamagochiFindFeeling.Scared=>$"Got scared of the {title}.",
        TamagochiFindFeeling.Bored=>$"Found the {title} rather boring.",TamagochiFindFeeling.Proud=>$"Made the {title} work.",_=>$"Wondered how the {title} works."};
}
