using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.6: the dances of MoriGarden, without the engine. A dance is a chain of original moves counted in
// beats of its own inner pulse (no music, no clock of its own: the executor hands in its active time).
// Two dance families (Meadow Sway, Pebble Path) use the one mastery scale of every creative skill:
//  · Length       – how many beats the dance has;
//  · Complexity   – which moves may appear in it;
//  · Accuracy     – how exactly paws and footprints are placed;
//  · Rhythm       – how evenly the moves follow the beat;
//  · Confidence   – the size of the steps, the pauses between moves, whether it looks at its own feet;
//  · Expressiveness – how far paws, head and body open, and the ending.
// Every move brings both feet back to the mark where the dance began, so any dance ends where it
// started. Footprints are fixed on the ground: the body moves over them, a foot moves only while lifted.
// The same dance is always the same (it depends on the Pet's stable id and the dance's number only).

// A paw: Raise forward and up, Open to the side, Cross toward the other paw (radians).
public readonly record struct DancePaw(float Raise,float Open,float Cross)
{
    internal static DancePaw Lerp(DancePaw a,DancePaw b,float k)=>new(a.Raise+(b.Raise-a.Raise)*k,a.Open+(b.Open-a.Open)*k,a.Cross+(b.Cross-a.Cross)*k);
}
// Everything a move does above the feet. Roll leans to the right (+X), Pitch bows forward, Yaw turns right to +X.
public readonly record struct DanceGesture(float Roll,float Pitch,float Twist,float Bob,float HeadPitch,float HeadYaw,float HeadRoll,DancePaw Left,DancePaw Right)
{
    internal static DanceGesture Lerp(DanceGesture a,DanceGesture b,float k)
    {
        float L(float x,float y)=>x+(y-x)*k;
        return new(L(a.Roll,b.Roll),L(a.Pitch,b.Pitch),L(a.Twist,b.Twist),L(a.Bob,b.Bob),L(a.HeadPitch,b.HeadPitch),L(a.HeadYaw,b.HeadYaw),L(a.HeadRoll,b.HeadRoll),
            DancePaw.Lerp(a.Left,b.Left,k),DancePaw.Lerp(a.Right,b.Right,k));
    }
    internal DanceGesture Mirror()=>new(-Roll,Pitch,-Twist,Bob,HeadPitch,-HeadYaw,-HeadRoll,Right,Left);
}
// One step: the foot leaves the ground at Start and stands on its new mark at End (beats of the move).
// A mark is where the body's middle would be if this foot stood at its resting place under it.
public readonly record struct DanceStep(bool Right,float Start,float End,float X,float Z,float Yaw);
public sealed record DanceMove(string Id,string Title,int Beats,float Complexity,bool NeedsFeet,DanceStep[] Steps,Func<float,DanceGesture> Gesture);

public readonly record struct DanceFoot(float X,float Z,float Yaw,float Lift,bool Planted);
// The whole Pet at one moment, in the frame of the dance's first mark (model units, +Z ahead, +X right).
public readonly record struct DanceSample(float X,float Z,float Yaw,DanceGesture Body,DanceFoot Left,DanceFoot Right,string Move,int MoveIndex,float Beat,bool Pausing);

public sealed record DancePart(DanceMove Move,bool Mirrored,int Phrase,float Start,float Seconds,float Pause,float PawError);

public sealed class DancePerformance
{
    internal sealed record Swing(float Start,float End,DanceFoot From,DanceFoot To);
    public string Family { get; init; }="";
    public int Level { get; init; }
    public bool Sitting { get; init; }
    public CreativeMastery Mastery { get; init; }=TamagochiCreativeSkills.Mastery(0);
    public IReadOnlyList<DancePart> Parts { get; init; }=Array.Empty<DancePart>();
    public float Seconds { get; init; }
    public float BeatSeconds { get; init; }
    public int Beats=>Parts.Sum(p=>p.Move.Beats);
    public int Phrases=>Parts.Select(p=>p.Phrase).Distinct().Count();
    public string Title=>TamagochiDanceBook.FamilyTitle(Family);
    // How far the body's middle ever leaves the first mark (model units).
    public float Travel { get; internal set; }
    internal List<Swing> LeftSwings=new(),RightSwings=new();
    internal float Wobble;
    public DanceSample At(float seconds)=>TamagochiDanceBook.Sample(this,seconds);
}

// For the editor: the dance somebody is doing right now (the runtime stage fills it in).
public sealed record DanceProgress(string Title,string Phase,float Progress,int Level,bool Sitting,int Watchers);

public static class TamagochiDanceBook
{
    public static Func<string,DanceProgress?>? InProgress;
    public static string LevelText(int level)=>level switch
    {
        <=0=>"Cannot dance yet.",
        1=>"Sways, pats its paws and tries a step or two, with shy pauses.",
        2=>"Joins a few steps together, a little steadier.",
        3=>"Dances a whole simple phrase: side steps, changes of direction and paws that go along.",
        4=>"Confident combinations with flowing changes and a bow.",
        _=>"A little performance of several phrases with a variation and a clear ending."
    };
    public const string Meadow="meadow", Pebble="pebble";
    public static readonly IReadOnlyList<string> Families=new[]{Meadow,Pebble};
    public static string FamilyTitle(string id)=>id==Pebble ? "Pebble Path" : "Meadow Sway";
    public const float BeatSeconds=.6f, FullBeats=48;
    // One step to the side (model units). With one foot on the new mark and one on the old, the body's
    // middle is half a step from both: inside the shared limit of a foot under the body.
    internal const float Side=.036f, Ahead=.07f, StepLift=.026f;
    private const float Tau=MathF.PI*2;

    // ---- The moves --------------------------------------------------------------------------------
    private static float Sin(float x)=>MathF.Sin(x);
    private static float Smooth(float x){x=Math.Clamp(x,0,1);return x*x*(3-2*x);}
    // Up and down with every beat: lowest on the beat's middle.
    private static float Pulse(float b)=>-.011f*(.5f-.5f*MathF.Cos(Tau*b));
    private static readonly DancePaw Low=new(.40f,.22f,.05f);
    private static DanceStep R(float a,float b,float x=0,float z=0,float yaw=0)=>new(true,a,b,x,z,yaw);
    private static DanceStep L(float a,float b,float x=0,float z=0,float yaw=0)=>new(false,a,b,x,z,yaw);
    private static readonly DanceStep[] Still=Array.Empty<DanceStep>();
    private static DanceStep[] Travel(int steps)
    {
        var list=new List<DanceStep>();
        for(int i=0;i<steps;i++){list.Add(R(i,i+.45f,Side*(i+1)));list.Add(L(i+.5f,i+.95f,Side*(i+1)));}
        for(int i=0;i<steps;i++){list.Add(L(steps+i,steps+i+.45f,Side*(steps-1-i)));list.Add(R(steps+i+.5f,steps+i+.95f,Side*(steps-1-i)));}
        return list.ToArray();
    }
    private static DanceStep[] Round(int steps)
    {
        var list=new List<DanceStep>();
        for(int i=0;i<steps;i++){float yaw=Tau*(i+1)/steps;list.Add(R(i,i+.45f,0,0,yaw));list.Add(L(i+.5f,i+.95f,0,0,yaw));}
        return list.ToArray();
    }
    // Leans over the leading foot and opens the paw on that side while travelling out, then back.
    private static DanceGesture SideGesture(float b,float half)
    {
        float way=Math.Clamp((half-b)*2,-1,1);
        float open=.75f*Math.Clamp(way,0,1),other=.75f*Math.Clamp(-way,0,1);
        return new(.10f*way,.02f,.05f*way,Pulse(b),0,.22f*way,-.06f*way,new(.55f+.35f*other,.25f+other,.05f),new(.55f+.35f*open,.25f+open,.05f));
    }
    private static readonly DanceMove[] Moves=
    {
        // Swaying from foot to foot, the paws following like grass in the wind.
        new("sway","Grass sway",4,0,false,Still,b=>new(.13f*Sin(MathF.PI*b),.01f,.05f*Sin(MathF.PI*b),Pulse(b),0,.16f*Sin(MathF.PI*b),-.08f*Sin(MathF.PI*b),
            new(.55f-.30f*Sin(MathF.PI*b),.35f-.20f*Sin(MathF.PI*b),.05f),new(.55f+.30f*Sin(MathF.PI*b),.35f+.20f*Sin(MathF.PI*b),.05f))),
        // Two pats of the paws in front of the belly.
        new("pat","Paw pats",2,.05f,false,Still,b=>{float together=MathF.Pow(.5f-.5f*MathF.Cos(Tau*b),2);var paw=new DancePaw(1.15f,.42f-.50f*together,.10f+.62f*together);
            return new(0,.05f*together,0,Pulse(b),.06f*together,0,.05f*Sin(MathF.PI*b),paw,paw);}),
        // Knocking on the air, one paw after the other.
        new("knock","Little knocks",2,.10f,false,Still,b=>{float k=Sin(Tau*b);return new(.05f*k,.03f,.09f*k,Pulse(b),.03f,.10f*k,.04f*k,
            new(.95f-.55f*k,.20f,.12f),new(.95f+.55f*k,.20f,.12f));}),
        // Toes try the ground ahead and come home, right then left.
        new("tap","Toe tries",4,.15f,true,new[]{R(0,.45f,0,.05f),R(1,1.45f),L(2,2.45f,0,.05f),L(3,3.45f)},b=>{float s=b<2 ? 1 : -1;float u=Sin(MathF.PI*(b%2)/2);
            return new(-.07f*s*u,-.03f*u,.06f*s*u,Pulse(b),.10f*u,.10f*s*u,0,new(.45f+(s<0 ? 0 : .55f)*u,.25f,.10f),new(.45f+(s<0 ? .55f : 0)*u,.25f,.10f));}),
        // A step forward and back, the body rocking over it.
        new("rock","Stream rock",4,.30f,true,new[]{R(0,.45f,0,Ahead),L(.5f,.95f,0,Ahead),R(1.5f,1.95f),L(2,2.45f),L(2.5f,2.95f,0,-Ahead*.6f),L(3.4f,3.85f)},
            b=>{float s=Sin(Tau*b/4);return new(0,.10f*s,0,Pulse(b),-.08f*s,0,.05f*Sin(MathF.PI*b),new(.65f+.45f*s,.35f-.20f*s,.05f),new(.65f+.45f*s,.35f-.20f*s,.05f));}),
        // Two small side steps out, two back: the change of direction.
        new("side","Side steps",4,.35f,true,Travel(2),b=>SideGesture(b,2)),
        // Paws roll round each other in front, the head nodding along.
        new("mill","Paw mill",4,.50f,false,Still,b=>{float s=Sin(Tau*b/2),c=MathF.Cos(Tau*b/2);return new(.05f*s,.02f,.08f*s,Pulse(b),.05f*c,.08f*s,.06f*s,
            new(1.05f+.40f*s,.22f+.30f*c,.25f),new(1.05f-.40f*s,.22f-.30f*c,.25f));}),
        // Four side steps out and four back with a wave of the leading paw.
        new("travel","Long side walk",8,.60f,true,Travel(4),b=>{var g=SideGesture(b,4);float wave=.22f*Sin(Tau*b);
            return g with{Left=g.Left with{Raise=g.Left.Raise+(b>4 ? wave : 0)},Right=g.Right with{Raise=g.Right.Raise+(b<4 ? wave : 0)},Bob=Pulse(b)*1.1f};}),
        // Steps the body round to the side and home again.
        new("look","Look-around steps",4,.62f,true,new[]{R(0,.45f,0,0,.35f),L(.5f,.95f,0,0,.35f),R(1,1.45f,0,0,.70f),L(1.5f,1.95f,0,0,.70f),L(2,2.45f,0,0,.35f),R(2.5f,2.95f,0,0,.35f),L(3,3.45f),R(3.5f,3.95f)},
            b=>{float u=Sin(MathF.PI*b/4);return new(.04f*Sin(MathF.PI*b),-.03f*u,.08f*u,Pulse(b),-.05f*u,.25f*u,.05f*u,new(.60f+.25f*u,.35f+.45f*u,.05f),new(.60f+.60f*u,.35f+.15f*u,.05f));}),
        // A wave that runs from one paw over the head to the other paw.
        new("ripple","Ripple",4,.70f,false,Still,b=>{float a=Sin(MathF.PI*Math.Clamp(b/2,0,1)),m=Sin(MathF.PI*Math.Clamp((b-1)/2,0,1)),z=Sin(MathF.PI*Math.Clamp((b-2)/2,0,1));
            return new(-.09f*a+.09f*z,-.04f*m,-.05f*a+.05f*z,Pulse(b)+.004f*m,-.14f*m,-.15f*a+.15f*z,.10f*a-.10f*z,new(.45f+.75f*a,.25f+1.20f*a,.05f),new(.45f+.75f*z,.25f+1.20f*z,.05f));}),
        // A zigzag path over stepping stones, forward and home.
        new("zigzag","Stepping stones",8,.80f,true,new[]{R(0,.45f,Side,Ahead),L(.5f,.95f,Side,Ahead),L(1,1.45f,0,Ahead*1.6f),R(1.5f,1.95f,0,Ahead*1.6f),L(2,2.45f,-Side,Ahead*1.0f),R(2.5f,2.95f,-Side,Ahead*1.0f),R(3,3.45f,0,Ahead*1.6f),L(3.5f,3.95f,0,Ahead*1.6f),
                R(4,4.45f,Side,Ahead*.8f),L(4.5f,4.95f,Side,Ahead*.8f),L(5,5.45f,0,0),R(5.5f,5.95f,0,0),L(6,6.45f,-Side,-Ahead*.5f),R(6.5f,6.95f,-Side,-Ahead*.5f),R(7,7.45f),L(7.5f,7.95f)},
            b=>{float s=Sin(MathF.PI*b);return new(.09f*s,.03f,.06f*s,Pulse(b),.03f,.14f*s,-.05f*s,new(.70f-.40f*s,.45f-.35f*s,.05f),new(.70f+.40f*s,.45f+.35f*s,.05f));}),
        // The paws gather at the chest and open like a flower, the head rising with them.
        new("bloom","Bloom",4,.85f,false,Still,b=>{float gather=Sin(MathF.PI*Math.Clamp(b/2,0,1)),open=Smooth((b-1.4f)/1.0f)*(1-Smooth((b-3.4f)/.6f));
            var paw=new DancePaw(.50f+.70f*gather+.75f*open,.22f+1.30f*open,.05f+.55f*gather*(1-open));
            return new(.04f*Sin(MathF.PI*b)*open,.12f*gather*(1-open)-.05f*open,0,Pulse(b)*(1-open)+.004f*open,.16f*gather*(1-open)-.20f*open,0,.06f*Sin(MathF.PI*b)*open,paw,paw);}),
        // A whole round in eight little steps on the spot, paws held out for balance.
        new("round","Little round",8,.90f,true,Round(8),b=>{float u=Smooth(b)*(1-Smooth(b-7));return new(.05f*Sin(MathF.PI*b),.01f,.06f*u,Pulse(b),-.03f*u,.18f*u,.05f*Sin(MathF.PI*b),
            new(.55f+.15f*Sin(MathF.PI*b),.30f+.75f*u,.05f),new(.55f-.15f*Sin(MathF.PI*b),.30f+.75f*u,.05f));}),
    };
    // The endings: a shy nod, open paws, a bow with a flourish. Each says clearly that the dance is over.
    private static readonly DanceMove[] Endings=
    {
        new("end-nod","Shy nod",2,0,false,Still,b=>{float u=Sin(MathF.PI*Math.Clamp(b/1.8f,0,1));return new(0,.05f*u,0,-.006f*u,.22f*u,0,0,new(.40f+.15f*u,.22f,.05f+.20f*u),new(.40f+.15f*u,.22f,.05f+.20f*u));}),
        new("end-open","Open paws",3,.60f,false,Still,b=>{float u=Smooth(b/1.0f)*(1-Smooth((b-2.4f)/.6f));return new(0,-.04f*u,0,-.004f*u,-.12f*u,0,0,new(.40f+.65f*u,.22f+.85f*u,.05f),new(.40f+.65f*u,.22f+.85f*u,.05f));}),
        new("end-bow","Flourish and bow",4,.80f,false,Still,b=>{float up=Smooth(b/.8f)*(1-Smooth((b-1.3f)/.6f)),bow=Smooth((b-1.4f)/.8f)*(1-Smooth((b-3.1f)/.8f));
            return new(0,-.06f*up+.24f*bow,0,-.010f*bow,-.18f*up+.20f*bow,0,0,new(.40f+1.00f*up+.25f*bow,.22f+.95f*up+.30f*bow,.05f),new(.40f+1.00f*up+.45f*bow,.22f+.95f*up-.20f*bow,.05f+.45f*bow));}),
    };
    // Waiting for the courage to go on: paws low, a look at its own feet.
    private static readonly Func<float,DanceGesture> Hesitate=b=>new(.02f*Sin(b*2.1f),.03f,0,0,.20f,.10f*Sin(b*1.7f),0,Low,Low);
    public static DanceMove Move(string id)=>Moves.Concat(Endings).First(m=>m.Id==id);
    public static IReadOnlyList<DanceMove> AllMoves=>Moves.Concat(Endings).ToArray();
    // The phrases of each family in their order.
    private static readonly Dictionary<string,string[][]> Phrases=new()
    {
        [Meadow]=new[]{new[]{"sway","pat","tap","side"},new[]{"travel","mill","look"},new[]{"ripple","round","bloom"}},
        [Pebble]=new[]{new[]{"knock","tap","sway","rock"},new[]{"side","mill","look"},new[]{"zigzag","bloom","ripple"}}
    };

    // ---- Which dance ------------------------------------------------------------------------------
    public static string Favourite(string id)=>TamagochiCreativeSkills.Individual(id,"dance/family")<.5f ? Meadow : Pebble;
    // A Pet mostly dances its favourite; every third dance is the other one. Not a random draw.
    public static string FamilyFor(string id,int number)=>number%3==2 ? Families.First(f=>f!=Favourite(id)) : Favourite(id);
    private static float Noise(string key)=>TamagochiCreativeSkills.Individual(key,"dance/noise")*2-1;

    // A dance of the garden: its own length, tempo and pauses.
    public static DancePerformance Perform(string family,int level,string id,int number=0,bool sitting=false)
    {
        var m=TamagochiCreativeSkills.Mastery(level);
        float target=FullBeats*m.Length;
        var ending=Endings.Last(e=>e.Complexity<=m.Complexity);
        var other=Families.First(f=>f!=family);
        bool startMirrored=TamagochiCreativeSkills.Individual(number+"/"+id,"dance/side")<.5f;
        // The family's phrases; then again to the other side. A master dances the middle phrase as a
        // variation to the other side and answers with a phrase of the other family.
        var order=new List<(string Move,bool Mirror,int Phrase)>();
        int phrase=0;
        void Add(string[] moves,bool mirror){foreach(var move in moves)order.Add((move,mirror,phrase));phrase++;}
        if(m.Complexity>=.99f){Add(Phrases[family][0],startMirrored);Add(Phrases[family][2],startMirrored);Add(Phrases[family][1],!startMirrored);}
        else foreach(var p in Phrases[family])Add(p,startMirrored);
        if(m.Complexity>=.8f)Add(Phrases[other][0],!startMirrored);
        for(int i=0;i<3;i++)foreach(var p in Phrases[family])Add(p,(i%2==0)!=startMirrored);
        var chosen=new List<(DanceMove Move,bool Mirror,int Phrase)>();
        float beats=ending.Beats;
        foreach(var (name,mirror,p) in order)
        {
            var move=Move(name);
            if(move.Complexity>m.Complexity || sitting && move.NeedsFeet && move.Id is not ("side" or "travel") || beats+move.Beats>target+.7f)continue;
            chosen.Add((move,mirror,p));beats+=move.Beats;
        }
        chosen.Add((ending,startMirrored,chosen[^1].Phrase));
        return Build(family,level,m,id+"/"+number,chosen,sitting,shared:false,BeatSeconds*(1+.06f*(TamagochiCreativeSkills.Individual(id,"dance/tempo")*2-1)));
    }
    // The lesson's phrase: the teacher shows it, the pupils repeat it together on the shared beat, each
    // at its own level: a move that is still too hard becomes a sway of the same length.
    private static readonly string[][] LessonPhrases=
    {
        new[]{"sway","side","pat","ripple","end-open"},new[]{"knock","rock","mill","look","end-open"},
        new[]{"pat","tap","travel","end-bow"},new[]{"sway","zigzag","pat","end-bow"},new[]{"knock","side","bloom","pat","end-bow"}
    };
    public static int LessonCount=>LessonPhrases.Length;
    public static DancePerformance PerformLesson(int round,int level,string id,bool sitting=false)
    {
        var m=TamagochiCreativeSkills.Mastery(level);
        var chosen=LessonPhrases[round%LessonPhrases.Length].Select((name,i)=>
        {
            var move=Move(name);
            bool can=move.Complexity<=m.Complexity && !(sitting && move.NeedsFeet && move.Id is not ("side" or "travel"));
            if(!can)
            {
                var easy=name.StartsWith("end-") ? Endings[0] : Move("sway");
                move=easy with{Beats=move.Beats};
            }
            return (move,false,0);
        }).ToList();
        return Build(round%2==0 ? Meadow : Pebble,level,m,id+"/lesson/"+round,chosen,sitting,shared:true,BeatSeconds);
    }

    private static DancePerformance Build(string family,int level,CreativeMastery m,string key,List<(DanceMove Move,bool Mirror,int Phrase)> chosen,bool sitting,bool shared,float beat)
    {
        float unsteady=1-m.RhythmStability,shy=1-m.Confidence,inexact=1-m.Accuracy;
        var lengths=chosen.Select((c,i)=>c.Move.Beats*beat*(1+.30f*unsteady*Noise(i+"/time/"+key))).ToArray();
        // In class everybody keeps to the shared phrase: the moves are uneven, their sum is not.
        if(shared){float fit=chosen.Sum(c=>c.Move.Beats)*beat/lengths.Sum();for(int i=0;i<lengths.Length;i++)lengths[i]*=fit;}
        var parts=new List<DancePart>();float t=0;
        for(int i=0;i<chosen.Count;i++)
        {
            // An unsure dancer stops between moves: after every one at first, after every second one later.
            bool stops=!shared && i<chosen.Count-1 && (level==1 || level==2 && i%2==1);
            float pause=stops ? 1.05f*shy*(.8f+.2f*Noise(i+"/pause/"+key)) : 0;
            parts.Add(new(chosen[i].Move,chosen[i].Mirror,chosen[i].Phrase,t,lengths[i],pause,inexact*Noise(i+"/paw/"+key)));
            t+=lengths[i]+pause;
        }
        var dance=new DancePerformance{Family=family,Level=level,Sitting=sitting,Mastery=m,Parts=parts,Seconds=t,BeatSeconds=beat,Wobble=shy};
        if(!sitting)LaySteps(dance,key,inexact);
        float far=0;
        for(float at=0;at<=t;at+=.05f){var s=Sample(dance,at);far=Math.Max(far,MathF.Sqrt(s.X*s.X+s.Z*s.Z));}
        dance.Travel=far;
        return dance;
    }
    private static void LaySteps(DancePerformance dance,string key,float inexact)
    {
        // Shy steps are shorter; an inexact foot lands a little beside its mark (never adding up: marks
        // are absolute, and the last step of every move goes home exactly).
        float size=.70f+.30f*dance.Mastery.Confidence,turned=0;
        var left=new DanceFoot(0,0,0,0,true);var right=left;int count=0;
        foreach(var part in dance.Parts)
        {
            float beats=part.Move.Beats;
            foreach(var step in part.Move.Steps)
            {
                bool rightFoot=step.Right!=part.Mirrored;float flip=part.Mirrored ? -1 : 1;
                bool home=step.X==0 && step.Z==0 && (step.Yaw==0 || Math.Abs(step.Yaw-Tau)<.001f);
                float ex=home ? 0 : .0075f*inexact*Noise($"{count}/step-x/{key}"),ez=home ? 0 : .014f*inexact*Noise($"{count}/step-z/{key}");
                var to=new DanceFoot(step.X*flip*size+ex,step.Z*size+ez,turned+step.Yaw*flip,0,true);
                float start=part.Start+part.Seconds*Warp(step.Start/beats*beats,beats,dance)/beats,end=part.Start+part.Seconds*Warp(step.End,beats,dance)/beats;
                if(rightFoot){dance.RightSwings.Add(new(start,end,right,to));right=to;}
                else {dance.LeftSwings.Add(new(start,end,left,to));left=to;}
                count++;
            }
            // A whole round goes on from its new heading (the body never unwinds).
            if(part.Move.Id=="round")turned+=part.Mirrored ? -Tau : Tau;
        }
    }
    // Where the beat is felt inside a move: an unsteady dancer hurries one beat and drags the next.
    // Warp maps beats to felt time; both ends of a move stay where they are.
    private static float Warp(float b,float beats,DancePerformance d)=>b+.20f*(1-d.Mastery.RhythmStability)*Sin(MathF.PI*b)*Sin(MathF.PI*Math.Clamp(b/beats,0,1));
    private static float Unwarp(float felt,float beats,DancePerformance d)
    {
        float b=felt;
        for(int i=0;i<6;i++)b=Math.Clamp(b-(Warp(b,beats,d)-felt),0,beats);
        return b;
    }
    private static DanceFoot FootAt(List<DancePerformance.Swing> swings,float t,float lift)
    {
        var at=new DanceFoot(0,0,0,0,true);
        foreach(var s in swings)
        {
            if(t<s.Start)break;
            if(t>=s.End){at=s.To;continue;}
            float u=(t-s.Start)/Math.Max(.001f,s.End-s.Start),k=Smooth(u);
            return new(s.From.X+(s.To.X-s.From.X)*k,s.From.Z+(s.To.Z-s.From.Z)*k,s.From.Yaw+(s.To.Yaw-s.From.Yaw)*k,lift*Sin(MathF.PI*u),false);
        }
        return at;
    }

    internal static DanceSample Sample(DancePerformance d,float seconds)
    {
        if(d.Parts.Count==0)return default;
        float t=Math.Clamp(seconds,0,d.Seconds);
        int index=0;while(index<d.Parts.Count-1 && t>=d.Parts[index+1].Start)index++;
        var part=d.Parts[index];
        float inside=t-part.Start;bool pausing=inside>=part.Seconds && part.Pause>0;
        float beat=pausing ? part.Move.Beats : Unwarp(Math.Clamp(inside/part.Seconds,0,1)*part.Move.Beats,part.Move.Beats,d);
        DanceGesture Of(DancePart p,float b){var g=p.Move.Gesture(b);return p.Mirrored ? g.Mirror() : g;}
        var body=Of(part,beat);
        // Moves flow into each other over half a beat; a pause takes over and gives back in the same way.
        const float flow=.5f;
        if(!pausing && beat<flow)
        {
            var from=index==0 ? new DanceGesture(0,0,0,0,0,0,0,Low,Low) : d.Parts[index-1].Pause>0 ? Hesitate(d.Parts[index-1].Pause) : Of(d.Parts[index-1],d.Parts[index-1].Move.Beats+beat);
            body=DanceGesture.Lerp(from,body,Smooth(beat/flow));
        }
        if(pausing)
        {
            float p=inside-part.Seconds;
            body=DanceGesture.Lerp(Of(part,part.Move.Beats),Hesitate(p),Smooth(p/Math.Min(.3f,part.Pause)));
        }
        // Confidence and expressiveness decide how far everything opens; accuracy how even the paws are.
        float open=.36f+.28f*d.Mastery.Confidence+.50f*d.Mastery.Expressiveness;
        float wobble=d.Wobble*(.6f*Sin(t*7.3f)+.4f*Sin(t*11.1f));
        DancePaw Paw(DancePaw p,float error)=>new(Low.Raise+(p.Raise-Low.Raise)*open*(1+.5f*error)+.05f*wobble,Low.Open+(p.Open-Low.Open)*open*(1+.4f*error),Low.Cross+(p.Cross-Low.Cross)*(.55f+.45f*open)*(1+.3f*error));
        float lift=StepLift*(.72f+.28f*d.Mastery.Confidence);
        var left=FootAt(d.LeftSwings,t,lift);var right=FootAt(d.RightSwings,t,lift);
        // The weight goes over the standing foot while the other one is lifted.
        float shift=(left.Lift-right.Lift)/StepLift*.035f;
        body=new(body.Roll*open+shift+.012f*wobble,body.Pitch*open,body.Twist*open,body.Bob*(.6f+.4f*open),
            body.HeadPitch*open+.13f*d.Wobble,body.HeadYaw*open,body.HeadRoll*open,Paw(body.Left,part.PawError),Paw(body.Right,-part.PawError));
        return new((left.X+right.X)/2,(left.Z+right.Z)/2,(left.Yaw+right.Yaw)/2,body,left,right,part.Move.Id,index,beat,pausing);
    }
}
