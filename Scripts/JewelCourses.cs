using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Mori;

// What stands in the way on a Jewel course, besides water, walls and air.
public enum RaceTaskKind { Hop,Push,Fork,Pick,Echo,Trap }
// At: metres from the start line. Answer: which way, altar or bell is the right one.
public sealed record RaceTask(RaceTaskKind Kind,float At,int[] Answer)
{
    // The stretch of the course the task takes up.
    public float Span=>Kind switch{RaceTaskKind.Hop=>1.1f,RaceTaskKind.Push=>2.8f,RaceTaskKind.Fork=>6.4f,RaceTaskKind.Pick=>2.6f,RaceTaskKind.Echo=>2.6f,_=>.9f};
    // Longer than anybody can need; only for the closing time of a race.
    public float Worst=>Kind switch{RaceTaskKind.Hop=>4,RaceTaskKind.Push=>18,RaceTaskKind.Fork=>40,RaceTaskKind.Pick=>32,RaceTaskKind.Echo=>75,_=>12};
}
public sealed class JewelShape
{
    public required Vector3[] Anchors { get; init; }
    public required RaceSurface[] Surfaces { get; init; }
    // For a flight: the road below it, for those whose wings do not carry them across (by section).
    public Dictionary<int,Vector3[]> Lower { get; }=new();
    // Metres a second along the course that the water moves by itself (by section); against the swimmers when negative.
    public Dictionary<int,float> Current { get; }=new();
    public List<RaceTask> Tasks { get; }=new();
    // The Fly ability that carries a Pet across a whole gap of this course, and the wind in the valleys (metres a second, for everybody).
    public Dictionary<int,int> Wings { get; }=new();
    public float Wind { get; init; }
    // The sections whose road is built, not ground: terraces, bridges, halls.
    public HashSet<int> Built { get; }=new();
    // Which part of the world a section belongs to (only the Diamond course has several).
    public string[] Places { get; init; }=Array.Empty<string>();
}

// The six Jewel courses. Everything here is measured in metres from the start line; the course looks towards +Z.
public static class JewelCourses
{
    public const float WaterLine=-.30f;
    private static readonly Dictionary<string,JewelShape> known=new();
    public static JewelShape? Of(string key)
    {
        if(known.TryGetValue(key,out var shape))return shape;
        shape=key switch{"aquamarine"=>Aquamarine(),"topaz"=>Topaz(),"peridot"=>Peridot(),"garnet"=>Garnet(),"onyx"=>Onyx(),"diamond"=>Diamond(),_=>null};
        if(shape!=null)known[key]=shape;return shape;
    }
    // A course is told as a walk: from here, by this means, to there.
    private sealed class Walk
    {
        internal readonly List<Vector3> At=new();internal readonly List<RaceSurface> By=new();internal readonly List<string> Where=new();
        internal readonly List<(int Section,float Share,RaceTaskKind Kind,int[] Answer)> Tasks=new();internal readonly Dictionary<int,float> Current=new();internal readonly HashSet<int> Built=new(),Ravines=new();
        internal string Place="";
        internal Walk(float x,float y,float z){At.Add(new(x,y,z));}
        internal Walk To(RaceSurface by,float x,float y,float z){At.Add(new(x,y,z));By.Add(by);Where.Add(Place);return this;}
        internal Walk Run(float x,float y,float z)=>To(RaceSurface.Run,x,y,z);
        internal Walk Deck(float x,float y,float z){To(RaceSurface.Run,x,y,z);Built.Add(By.Count-1);return this;}
        internal Walk Swim(float x,float z,float current=0){To(RaceSurface.Swim,x,WaterLine,z);if(current!=0)Current[By.Count-1]=current;return this;}
        // Straight up, in the direction the road had.
        internal Walk Climb(float rise)
        {
            var d=At[^1]-At[^2];d.Y=0;d=Vector3.Normalize(d)*.4f;var to=At[^1]+d+Vector3.UnitY*rise;return To(RaceSurface.Power,to.X,to.Y,to.Z);
        }
        // A gap, and the Fly ability that carries across the whole of it.
        internal readonly Dictionary<int,int> Wings=new();
        internal Walk Fly(float x,float y,float z,int wings){To(RaceSurface.Fly,x,y,z);Ravines.Add(By.Count-1);Wings[By.Count-1]=wings;return this;}
        internal Walk Task(RaceTaskKind kind,float share,params int[] answer){Tasks.Add((By.Count-1,share,kind,answer));return this;}
        internal JewelShape Done(float valley=0,float wind=0)
        {
            var shape=new JewelShape{Anchors=At.ToArray(),Surfaces=By.ToArray(),Places=Where.ToArray(),Wind=wind};foreach(var p in Wings)shape.Wings[p.Key]=p.Value;
            foreach(int i in Built)shape.Built.Add(i);foreach(var p in Current)shape.Current[p.Key]=p.Value;
            foreach(int i in Ravines)shape.Lower[i]=Ravine(At[i],At[i+1],valley,i%2==0 ? 1 : -1);
            var lengths=RaceCourse.Measure(shape);
            foreach(var (section,share,kind,answer) in Tasks)shape.Tasks.Add(new(kind,lengths.Take(section).Sum()+lengths[section]*share,answer));
            return shape;
        }
    }
    // The low road under a flight: down in the valley it swings far out to one side and climbs there to the far edge.
    private static Vector3[] Ravine(Vector3 a,Vector3 b,float ground,int side)
    {
        var d=b-a;d.Y=0;float far=d.Length();d/=far;var right=new Vector3(d.Z,0,-d.X)*side;
        Vector3 At(float along,float across,float y){var p=a+d*along+right*across;p.Y=y;return p;}
        // Bends are wide enough for eight lanes. The gap itself stays open: the road leaves it below the near edge, climbs beside it, and comes back along the far edge.
        var fine=new List<Vector3>();const float turn=2.6f,wide=16.5f,foot=6,brow=3.4f;float top=b.Y-.10f;
        float leg=wide-foot-turn+turn*MathF.PI/2,side1=far-4*turn,climb=leg+side1+turn*MathF.PI/2+(wide-turn-brow),gone=0;
        float Rise(float way){float t=Math.Clamp(way/climb,0,1);return float.Lerp(ground,top,t*t*(3-2*t)*.35f+t*.65f);}
        void Line(float a0,float c0,float a1,float c1,int steps,bool up)
        {float whole=MathF.Sqrt((a1-a0)*(a1-a0)+(c1-c0)*(c1-c0));for(int i=0;i<steps;i++){float t=i/(float)steps;fine.Add(At(float.Lerp(a0,a1,t),float.Lerp(c0,c1,t),Rise(up ? gone+whole*t : gone)));}if(up)gone+=whole;}
        void Arc(float along,float across,float from,float to,bool up)
        {float whole=turn*MathF.Abs(to-from);for(int i=0;i<20;i++){float w=float.Lerp(from,to,i/20f);fine.Add(At(along+turn*MathF.Cos(w),across+turn*MathF.Sin(w),Rise(up ? gone+whole*i/20f : gone)));}if(up)gone+=whole;}
        Line(-.5f,0,0,0,4,false);Arc(0,turn,-MathF.PI/2,0,false);Line(turn,turn,turn,foot,8,false);Line(turn,foot,turn,wide-turn,16,true);
        Arc(2*turn,wide-turn,MathF.PI,MathF.PI/2,true);Line(2*turn,wide,far-2*turn,wide,24,true);Arc(far-2*turn,wide-turn,MathF.PI/2,0,true);
        Line(far-turn,wide-turn,far-turn,brow,20,true);Line(far-turn,brow,far-turn,turn,4,true);Arc(far,turn,MathF.PI,MathF.PI*1.5f,true);
        fine.Add(b);var length=new float[fine.Count];for(int i=1;i<fine.Count;i++)length[i]=length[i-1]+Vector3.Distance(fine[i],fine[i-1]);
        const int count=120;var even=new Vector3[count+1];int j=0;
        for(int i=0;i<=count;i++){float want=length[^1]*i/count;while(j+2<fine.Count && length[j+1]<want)j++;even[i]=Vector3.Lerp(fine[j],fine[j+1],Math.Clamp((want-length[j])/Math.Max(.0001f,length[j+1]-length[j]),0,1));}
        return even;
    }

    // Drowned ruins: long water, islands to run across, and a stream that is against you before it is with you.
    private static JewelShape Aquamarine()=>new Walk(0,.45f,0).Deck(0,.45f,6).Run(1,WaterLine,10).Swim(5,21).Swim(3,32,-.30f).Swim(-4,40,-.30f)
        .Run(-7,.35f,44.5f).Run(-8,.45f,49).Run(-7,WaterLine,53.5f).Swim(-3,63,-.45f).Swim(5,72,-.20f).Run(8,.35f,76.5f).Deck(9,.55f,82).Run(8,WaterLine,87).Swim(2,98,.55f).Swim(-4,109,.55f)
        .Run(-5,.40f,113.5f).Deck(-5,.60f,120).Done();
    // Terraces above a valley, and between them only what is left of the bridges.
    private static JewelShape Topaz()=>new Walk(0,7,0).Deck(0,7,5).Fly(3,6,28,340).Deck(4,6.8f,33).Deck(6,7.6f,38).Fly(11,6.4f,64,570).Deck(11,7.0f,69).Deck(9,7.8f,74).Fly(1,6,102,680).Deck(-1,6.2f,107).Deck(-1,6.2f,112).Done(.6f,2.3f);
    // An old forest road: it winds, climbs, falls, and trees have fallen across it.
    private static JewelShape Peridot()=>new Walk(0,0,0).Run(0,0,7).Task(RaceTaskKind.Hop,.80f).Run(6,.8f,15).Run(11,2.3f,23).Task(RaceTaskKind.Hop,.50f).Run(7,3.5f,32).Run(-3,3.0f,37).Task(RaceTaskKind.Hop,.50f).Run(-10,1.4f,43).Run(-11,.3f,52)
        .Task(RaceTaskKind.Hop,.55f).Run(-3,.6f,59).Run(7,2.2f,64).Task(RaceTaskKind.Hop,.45f).Run(11,3.9f,72).Run(7,4.4f,81).Task(RaceTaskKind.Hop,.55f).Run(-3,2.8f,86).Run(-8,.9f,93).Task(RaceTaskKind.Hop,.55f).Run(-4,.4f,102)
        .Run(0,.3f,109).Task(RaceTaskKind.Hop,.45f).Run(0,.3f,117).Done();
    // A red canyon: walls to climb and blocks to push out of the way.
    private static JewelShape Garnet()=>new Walk(0,0,0).Run(0,0,6.5f).Task(RaceTaskKind.Push,.50f).Climb(4.0f).Run(2,2.8f,13.5f).Task(RaceTaskKind.Push,.40f).Climb(4.2f).Run(4,5.6f,19.5f).Climb(4.0f).Run(4,8.0f,27).Task(RaceTaskKind.Push,.42f)
        .Climb(4.0f).Run(1,10.4f,34).Climb(4.2f).Run(-2,13.0f,41).Task(RaceTaskKind.Push,.42f).Climb(3.8f).Run(-2,15.2f,48.5f).Task(RaceTaskKind.Push,.40f).Climb(4.0f).Run(0,19.0f,54).Run(0,19.0f,60).Done();
    // A temple that asks questions. Whoever thinks before walking is through it first; the floor asks nobody.
    private static JewelShape Onyx()=>new Walk(0,0,0).Deck(0,0,24).Task(RaceTaskKind.Fork,.20f,1).Task(RaceTaskKind.Trap,.54f).Task(RaceTaskKind.Pick,.68f,2).Deck(6,0,34).Deck(6,0,60).Task(RaceTaskKind.Trap,.05f).Task(RaceTaskKind.Echo,.16f,0,2,1,3)
        .Task(RaceTaskKind.Fork,.36f,-1).Task(RaceTaskKind.Trap,.68f).Task(RaceTaskKind.Pick,.80f,0).Deck(0,0,70).Deck(0,0,96).Task(RaceTaskKind.Echo,.05f,3,0,2,1).Task(RaceTaskKind.Trap,.22f).Task(RaceTaskKind.Fork,.32f,1).Task(RaceTaskKind.Trap,.64f).Done();
    // Everything at once, from the forest to a peak above the clouds: the longest race there is.
    private static JewelShape Diamond()
    {
        var w=new Walk(0,.6f,0){Place="forest"};w.Run(0,.6f,5.5f).Run(3,1.3f,12).Task(RaceTaskKind.Hop,.60f).Run(0,WaterLine,18);
        w.Place="lagoon";w.Swim(-4,28,-.35f).Swim(-3,39,-.25f).Swim(-1,48);w.Run(0,.5f,52);
        w.Place="canyon";w.Run(1,.8f,57).Task(RaceTaskKind.Push,.30f).Climb(4.4f).Run(2,5.2f,63.5f).Task(RaceTaskKind.Push,.35f).Climb(4.4f);
        w.Place="temple";w.Deck(2,9.6f,68).Deck(2,9.6f,97).Task(RaceTaskKind.Fork,.03f,-1).Task(RaceTaskKind.Trap,.31f).Task(RaceTaskKind.Pick,.42f,1).Task(RaceTaskKind.Echo,.58f,1,3,0,2);
        w.Place="sky";w.Deck(1,10.2f,102).Fly(-3,9.0f,125,360).Deck(-4,9.4f,130).Climb(4.4f).Deck(-3,13.8f,135.5f).Fly(1,12.2f,157,440).Deck(2,12.4f,162).Deck(2,12.4f,167);return w.Done(2.2f,1.2f);
    }
}
