using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Mori;

public readonly record struct RaceRoutePoint(Vector3 Position,RaceSurface Surface,int Section,float Fraction);
public sealed class RaceCourse
{
    public string Key {get;}
    public Vector3[] Anchors {get;}
    public RaceSurface[] Surfaces {get;}
    public Vector2[] Points=>Anchors.Select(p=>new Vector2(p.X,p.Z)).ToArray();
    public float[] Lengths {get;}
    public float Length {get;}
    public const float Width=5.2f,LaneSpacing=.55f;
    private readonly List<(float Distance,RaceRoutePoint Point)> samples=new();
    public IReadOnlyList<(float Distance,RaceRoutePoint Point)> Samples=>samples;
    // What only the Jewel courses have: a low road under the flights, currents, tasks, slopes that count.
    public JewelShape? Shape {get;}
    public IReadOnlyList<RaceTask> Tasks=>Shape?.Tasks ?? (IReadOnlyList<RaceTask>)Array.Empty<RaceTask>();
    internal static float[] Measure(JewelShape shape)=>new RaceCourse("",shape).Lengths;
    public RaceCourse(SportsEvent competition):this(competition.Course.Length>0 ? competition.Course : "mushroom-forest",JewelCourses.Of(competition.Course)){}
    private RaceCourse(string key,JewelShape? shape)
    {
        Key=key;Shape=shape;
        (Anchors,Surfaces)=shape!=null ? (shape.Anchors,shape.Surfaces) : Key switch {
            // The swim line lies 22 cm under the pool surface (StadiumRaceArt.PoolLevel, kept below the dry shore).
            "crab-pool"=>(new Vector3[]{new(0,0,0),new(0,0,5),new(0,-.30f,9),new(2,-.30f,30),new(-1,-.30f,46),new(0,0,51),new(0,.1f,57)},new[]{RaceSurface.Run,RaceSurface.Run,RaceSurface.Swim,RaceSurface.Swim,RaceSurface.Run,RaceSurface.Run}),
            "stump-valley"=>(new Vector3[]{new(0,0,0),new(0,.4f,8),new(1,3.2f,18),new(0,2.4f,32),new(-2,2.6f,44),new(0,2.7f,57)},new[]{RaceSurface.Run,RaceSurface.Run,RaceSurface.Fly,RaceSurface.Run,RaceSurface.Run}),
            "block-canyon"=>(new Vector3[]{new(0,0,0),new(1,0,12),new(1,3.2f,12.4f),new(-2,3.2f,28),new(-2,5.8f,28.4f),new(0,5.8f,43),new(0,6,53)},new[]{RaceSurface.Run,RaceSurface.Power,RaceSurface.Run,RaceSurface.Power,RaceSurface.Run,RaceSurface.Run}),
            _=>(new Vector3[]{new(0,0,0),new(0,.1f,8),new(3,.5f,20),new(-2,1.1f,33),new(2,1.8f,47),new(0,2.4f,61)},new[]{RaceSurface.Run,RaceSurface.Run,RaceSurface.Run,RaceSurface.Run,RaceSurface.Run})};
        Lengths=new float[Surfaces.Length];float distance=0;Vector3 previous=Anchors[0];samples.Add((0,new(previous,Surfaces[0],0,0)));
        for(int section=0;section<Surfaces.Length;section++)for(int i=1;i<=40;i++)
        {
            float t=i/40f;var at=Curve(section,t);float delta=Vector3.Distance(previous,at);distance+=delta;Lengths[section]+=delta;
            samples.Add((distance,new(at,Surfaces[section],section,t)));previous=at;
        }
        Length=distance;
    }
    public const float StumpRadius=3.05f;
    private static bool Curved(RaceSurface surface)=>surface is RaceSurface.Run or RaceSurface.Swim;
    private Vector3 Flat(int section)
    {
        var d=Anchors[section+1]-Anchors[section];d.Y=0;return d.LengthSquared()<.0025f ? Vector3.Zero : Vector3.Normalize(d);
    }
    private Vector3 Curve(int section,float t)
    {
        var a=Anchors[section];var b=Anchors[section+1];
        if(!Curved(Surfaces[section]))return Vector3.Lerp(a,b,t);
        // Neighbouring curved sections share one tangent; a straight wall or flight line hands over its own
        // horizontal heading, so lanes never swing sideways at a join.
        var chord=b-a;float reach=new Vector2(chord.X,chord.Z).Length();
        Vector3 Heading(int other)=>Flat(other)*reach+new Vector3(0,chord.Y,0);
        // Run-to-run joins keep their original Catmull-Rom tangents; a join into or out of water uses the same
        // direction scaled to this section, so a short shore section cannot loop back on itself.
        Vector3 Shared(int other,Vector3 span)=>Surfaces[section]==RaceSurface.Run && Surfaces[other]==RaceSurface.Run ? span*.5f : Vector3.Normalize(span)*chord.Length();
        var tangentA=section>0 && Curved(Surfaces[section-1]) ? Shared(section-1,b-Anchors[section-1]) : section>0 && Flat(section-1)!=Vector3.Zero ? Heading(section-1) : chord;
        var tangentB=section+1<Surfaces.Length && Curved(Surfaces[section+1]) ? Shared(section+1,Anchors[section+2]-a) : section+1<Surfaces.Length && Flat(section+1)!=Vector3.Zero ? Heading(section+1) : chord;
        var point=(2*t*t*t-3*t*t+1)*a+(t*t*t-2*t*t+t)*tangentA+(-2*t*t*t+3*t*t)*b+(t*t*t-t*t)*tangentB;
        if(Key=="stump-valley" && section+1<Surfaces.Length && Surfaces[section+1]==RaceSurface.Fly)
        {
            // The approach climbs a hill that tops out at the stump's rim instead of running into its trunk.
            float rim=StumpRadius+.35f,left=new Vector2(point.X-b.X,point.Z-b.Z).Length();
            float u=Math.Clamp((reach-left)/Math.Max(.5f,reach-rim),0,1);point.Y=a.Y+(b.Y-a.Y)*u*u*(3-2*u);
        }
        return point;
    }
    public (int Section,float Fraction) Locate(float distance)
    {
        var point=Sample(distance);return(point.Section,point.Fraction);
    }
    public RaceRoutePoint Sample(float distance)
    {
        distance=Math.Clamp(distance,0,Length);int lo=0,hi=samples.Count-1;
        while(lo+1<hi){int middle=(lo+hi)/2;if(samples[middle].Distance<distance)lo=middle;else hi=middle;}
        var a=samples[lo];var b=samples[hi];float t=(distance-a.Distance)/Math.Max(.00001f,b.Distance-a.Distance);
        // A section boundary belongs to the segment being entered.
        return new(Vector3.Lerp(a.Point.Position,b.Point.Position,t),b.Point.Surface,b.Point.Section,a.Point.Section==b.Point.Section ? float.Lerp(a.Point.Fraction,b.Point.Fraction,t) : b.Point.Fraction*t);
    }
    public Vector2 At(float distance,float lane){var point=Position(distance,lane,null);return new(point.X,point.Z);}
    public Vector3 Tangent(float distance)
    {
        var delta=Sample(Math.Min(Length,distance+.08f)).Position-Sample(Math.Max(0,distance-.08f)).Position;
        if(delta.LengthSquared()<.00001f)delta=Vector3.UnitZ;return Vector3.Normalize(delta);
    }
    // Weak fliers come down at this share of the flight section (Fly ability scale, full flight at 450).
    // The gaps of the Jewel courses are wider: they have a measure of their own, and every point of Fly carries further.
    private float JewelLanding(PetState pet,int section)=>.08f+.60f*Math.Clamp(pet.FlyAbility/(float)Shape!.Wings.GetValueOrDefault(section,450),0,1);
    // Whether the wings carry across this gap; without a section, across every gap of the course.
    public bool Crosses(PetState pet,int section=-1)=>Shape is not {} jewel ? TamagochiTraversalProfile.CompletesRaceFlight(pet) : section<0 ? jewel.Wings.Values.All(need=>pet.FlyAbility>=need) : pet.FlyAbility>=jewel.Wings.GetValueOrDefault(section,450);
    // A flight section starts on top of a platform (the stump): the Tamagochi runs across it and leaves the
    // ground at its rim in its own lane, not at the platform's middle. Lane offset is sideways from the line.
    public const float TakeoffMargin=.3f;
    public float TakeoffFraction(int section,float lane)
    {
        if(section<0 || section>=Surfaces.Length || Surfaces[section]!=RaceSurface.Fly || Key!="stump-valley")return 0;
        var span=Anchors[section+1]-Anchors[section];float across=MathF.Max(.5f,new Vector2(span.X,span.Z).Length());
        float rim=MathF.Sqrt(MathF.Max(0,StumpRadius*StumpRadius-lane*lane));
        return Math.Clamp((rim-TakeoffMargin)/across,0,.5f);
    }
    // Where the leap has cleared the platform's rim in this lane (a body's width outside it).
    public float RimClearFraction(int section,float lane)
    {
        float takeoff=TakeoffFraction(section,lane);if(takeoff<=0)return 0;
        var span=Anchors[section+1]-Anchors[section];float across=MathF.Max(.5f,new Vector2(span.X,span.Z).Length());
        return Math.Max(takeoff+.01f,MathF.Sqrt(MathF.Max(0,(StumpRadius+.2f)*(StumpRadius+.2f)-lane*lane))/across);
    }
    // Where a weak flier is down: its Fly reach, but always some way past the rim it leapt from.
    public float FlightLanding(PetState pet,int section,float lane=0)=>Shape!=null ? JewelLanding(pet,section) : Math.Max(TamagochiTraversalProfile.RaceFlightLanding(pet),RimClearFraction(section,lane)+.06f);
    public float MovementScale(float distance,PetState pet)
    {
        float a=Math.Max(0,distance-.015f),b=Math.Min(Length,distance+.015f);return Math.Clamp(Vector3.Distance(Position(a,0,pet),Position(b,0,pet))/Math.Max(.001f,b-a),.3f,8);
    }
    public RaceSurface TravelSurface(float distance,PetState pet,float lane=0)
    {
        var point=Sample(distance);if(point.Surface!=RaceSurface.Fly)return point.Surface;
        if(Shape!=null)return Crosses(pet,point.Section) || point.Fraction<FlightLanding(pet,point.Section) ? RaceSurface.Fly : RaceSurface.Run;
        // Still on the platform top before the rim: a run-up at the Tamagochi's Run pace.
        if(point.Fraction<TakeoffFraction(point.Section,lane))return RaceSurface.Run;
        if(TamagochiTraversalProfile.CompletesRaceFlight(pet) || point.Fraction<FlightLanding(pet,point.Section,lane))return RaceSurface.Fly;
        return point.Fraction is >=.78f and <.95f ? RaceSurface.Power : point.Fraction>=.95f ? RaceSurface.Run : RaceSurface.Swim;
    }
    private Vector3 Side(int section){var d=Flat(section);return d==Vector3.Zero ? Vector3.UnitX : new(d.Z,0,-d.X);}
    private Vector3 FallbackWall(int section,float lane)
    {
        var top=Anchors[section+1];return top+Side(section)*lane-Flat(section)*(MathF.Sqrt(StumpRadius*StumpRadius-lane*lane)+.16f);
    }
    // The low road of a flight section: a point of it by its share, in a lane.
    public Vector3 LowRoad(int section,float share,float lane)
    {
        var road=Shape!.Lower[section];float f=Math.Clamp(share,0,1)*(road.Length-1);int i=Math.Min((int)f,road.Length-2);var at=Vector3.Lerp(road[i],road[i+1],f-i);
        Vector3 Way(int k){var w=road[Math.Min(road.Length-1,k+2)]-road[Math.Max(0,k-2)];w.Y=0;return w.LengthSquared()<.0001f ? Flat(section) : Vector3.Normalize(w);}
        var d=Vector3.Normalize(Vector3.Lerp(Way(i),Way(i+1),f-i));
        // Where it reaches the far edge it has turned into the line of the course.
        float turn=Math.Clamp((f-(road.Length-1)*.94f)/((road.Length-1)*.06f),0,1);d=Vector3.Normalize(Vector3.Lerp(d,Flat(section),turn));
        return at+new Vector3(d.Z,0,-d.X)*lane;
    }
    // Slopes tell on a Jewel course: a trained runner minds them less, and downhill everybody is quicker.
    public float Ease(float distance,PetState pet)
    {
        if(Shape==null)return 1;var a=Position(Math.Max(0,distance-.12f),0,pet);var b=Position(Math.Min(Length,distance+.12f),0,pet);
        float flat=new Vector2(b.X-a.X,b.Z-a.Z).Length();if(flat<.02f)return 1;float slope=Math.Clamp((b.Y-a.Y)/flat,-.6f,.6f);
        return slope>0 ? 1/(1+slope*(2.4f-1.4f*Math.Min(1,pet.RunAbility/900f))) : 1-slope*.45f;
    }
    // What moves a Pet besides itself, by where it is.
    public float Carry(RaceSurface surface,float distance,PetState pet,float pace)=>Shape==null ? pace :
        surface switch{RaceSurface.Swim=>Drift(distance,pet,pace),RaceSurface.Run=>pace*Ease(distance,pet),RaceSurface.Fly=>pace+Shape.Wind,_=>pace};
    // Moving water: against the swimmer it takes something off, less from a strong one; with the swimmer it carries everybody alike.
    public float Drift(float distance,PetState pet,float pace)
    {
        if(Shape==null || !Shape.Current.TryGetValue(Sample(distance).Section,out float current))return pace;
        return current>0 ? pace+current : Math.Max(pace*.35f,pace+current*(1.15f-.75f*Math.Min(1,pet.SwimAbility/900f)));
    }
    public Vector3 Position(float distance,float lane,PetState? pet)
    {
        if(Shape!=null && pet!=null && Sample(distance) is {Surface:RaceSurface.Fly} air && !Crosses(pet,air.Section))
        {
            float landing=FlightLanding(pet,air.Section);if(air.Fraction>=landing)return LowRoad(air.Section,air.Fraction,lane);
            var from=Anchors[air.Section]+Side(air.Section)*lane;var down=LowRoad(air.Section,landing,lane);float u=air.Fraction/landing;
            var glide=Vector3.Lerp(from,down,u);glide.Y=float.Lerp(from.Y,down.Y,MathF.Pow(u,1.6f))+MathF.Sin(u*MathF.PI)*.3f;return glide;
        }
        var p=Sample(distance);var at=p.Position;var tangent=Shape!=null ? Sample(Math.Min(Length,distance+.7f)).Position-Sample(Math.Max(0,distance-.7f)).Position : Tangent(distance);var flat=new Vector3(tangent.X,0,tangent.Z);
        if(flat.LengthSquared()<.001f)flat=Vector3.UnitZ;flat=Vector3.Normalize(flat);at+=new Vector3(flat.Z,0,-flat.X)*lane;
        float takeoff=p.Surface==RaceSurface.Fly ? TakeoffFraction(p.Section,lane) : 0;
        // The run-up across the platform top, at its own height.
        if(p.Surface==RaceSurface.Fly && p.Fraction<takeoff)at.Y=Anchors[p.Section].Y;
        else if(p.Surface==RaceSurface.Fly && pet!=null)
        {
            float u=(p.Fraction-takeoff)/MathF.Max(.01f,1-takeoff);
            if(Crosses(pet,p.Section))at.Y=TamagochiTraversalProfile.RaceFlightHeight(Anchors[p.Section].Y,Anchors[p.Section+1].Y,u);
            else
            {
                float landing=FlightLanding(pet,p.Section,lane);float landingHeight=-.30f;var side=Side(p.Section);
                // A weak flier leaves the rim with a small lift of its wings, then its glide gives out and it drops
                // (faster the lower its Fly) to the water below.
                float rimHeight=Anchors[p.Section].Y;
                // The leap carries it over the rim with a small lift (never down into the platform), then it drops.
                float clear=RimClearFraction(p.Section,lane);
                if(p.Fraction<landing)at.Y=TamagochiTraversalProfile.RaceShortFlightHeight(rimHeight,landingHeight,p.Fraction,takeoff,clear,landing);
                else if(p.Fraction<.78f){float t=(p.Fraction-landing)/(.78f-landing);var from=Vector3.Lerp(Anchors[p.Section],Anchors[p.Section+1],landing)+side*lane;var ground=Vector3.Lerp(from,FallbackWall(p.Section,lane),t);at.X=ground.X;at.Z=ground.Z;at.Y=landingHeight;}
                else if(p.Fraction<.95f){var wall=FallbackWall(p.Section,lane);at.X=wall.X;at.Z=wall.Z;at.Y=float.Lerp(landingHeight,Anchors[p.Section+1].Y,(p.Fraction-.78f)/.17f);}
                else {var wall=FallbackWall(p.Section,lane);var end=Anchors[p.Section+1]+side*lane;var surface=Vector3.Lerp(wall,end,(p.Fraction-.95f)/.05f);at.X=surface.X;at.Z=surface.Z;at.Y=end.Y;}
            }
        }
        if(pet!=null)
        {
            float start=0;
            for(int i=0;i<Surfaces.Length;i++)
            {
                float end=start+Lengths[i];
                if(Surfaces[i]==RaceSurface.Power)
                {
                    float Smooth(float a,float b){float t=Math.Clamp((distance-a)/(b-a),0,1);return t*t*(3-2*t);}
                    var forward=Anchors[i+1]-Anchors[i];forward.Y=0;forward=Vector3.Normalize(forward);
                    at-=forward*.16f*Smooth(start-.60f,start-.16f)*(1-Smooth(end-.15f,end+.35f));
                }
                start=end;
            }
        }
        return at;
    }
}
