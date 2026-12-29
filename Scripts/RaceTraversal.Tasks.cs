using System;
using System.Collections.Generic;
using System.Numerics;

namespace Mori;

// What a racer has done at one task of a Jewel course; the view moves blocks, slats and floor tiles by it.
public sealed class RaceTaskState
{
    public float Moved {get;internal set;}      // a block pushed away, a slat risen: 0…1
    public bool Fell {get;internal set;}
    public float PitAge {get;internal set;}=-1; // since the floor gave way
    public int Mistakes {get;internal set;}
    public bool Done {get;internal set;}
}

// The tasks of the Jewel courses. Nothing here knows who the player is: ability and the racer's own luck decide, in the
// same way for everybody, and a mistake costs the time it takes to walk there and back.
public sealed partial class RaceTraversal
{
    // One movement of a task, from a place to a place. Along: how far the racer counts as having come.
    private sealed record Beat(RaceObstaclePhase Phase,float Seconds,Vector3 From,Vector3 To,float Along,float Lift=0,int Stone=-1);
    private readonly Queue<Beat> beats=new();
    private Beat? beat;
    private Vector3 spot;
    public RaceTaskState[] Tasks {get;private set;}=Array.Empty<RaceTaskState>();
    // The task being done now, and the altar or bell that is being touched.
    public int TaskIndex=>active is {Task:>=0} gate ? gate.Task : -1;
    public int Stone=>beat?.Stone ?? -1;
    // Where to look while the course itself does not say it.
    public Vector3 Facing=>beat is {} now && Vector3.DistanceSquared(now.From,now.To)>.0004f && now.Phase!=RaceObstaclePhase.PitFall ? now.To-now.From : Vector3.Zero;

    // ---- What ability does ----
    // How often a question is understood: steep where a Pet begins to understand, flat for a scholar.
    private static float Understands(PetState pet)=>1/(1+MathF.Exp(-(pet.IntelligenceAbility-430)/125f));
    private static float Share(int ability,float most=900)=>Math.Clamp(ability/most,0,1);
    public static float ForkChance(PetState pet)=>.12f+.84f*Understands(pet)+.03f*Share(pet.LuckAbility);
    public static float PickChance(PetState pet,int left)=>Math.Clamp(1f/left+(1-1f/left)*.98f*Understands(pet),0,1);
    public static float EchoChance(PetState pet)=>.62f+.37f*Understands(pet);
    public static float TrapChance(PetState pet)=>.80f-.72f*Share(pet.LuckAbility);
    public static float HopFailure(PetState pet)=>.20f*MathF.Pow(1-Share(pet.RunAbility),1.5f);
    public static float ThinkSeconds(PetState pet)=>4.0f-3.7f*Share(pet.IntelligenceAbility);
    public static float PushSpeed(PetState pet)=>.20f+pet.PowerAbility*.0021f;
    public static float HopSeconds(PetState pet)=>.92f-.48f*Share(pet.RunAbility);

    private void Begin(RaceCourse course,RaceEntrant racer,int index)
    {
        beats.Clear();var task=course.Tasks[index];var state=Tasks[index];var pet=racer.Pet;var random=racer.Random;float lane=racer.Lane;
        // Between altars and bells nobody runs: a walk, at most a quick one.
        float pace=Math.Clamp(TamagochiRace.Pace(pet,RaceSurface.Run,racer.Winded ? 0 : racer.Fatigue/racer.Capacity)*racer.Form*.85f,.35f,1.5f);
        Vector3 On(float along,float across)=>course.Position(Math.Min(course.Length,task.At+along),across,null);
        var here=On(0,lane);float reached=0;
        void Stay(RaceObstaclePhase phase,float seconds,int stone=-1)=>beats.Enqueue(new(phase,seconds,here,here,reached,0,stone));
        void Go(float along,float across,RaceObstaclePhase phase=RaceObstaclePhase.Walk,float speed=0,float lift=0,float counts=-1,int stone=-1)
        {
            var to=On(along,across);float far=Vector3.Distance(here,to);if(counts>=0)reached=Math.Max(reached,counts);
            beats.Enqueue(new(phase,Math.Max(.05f,far/(speed>0 ? speed : pace)),here,to,reached,lift,stone));here=to;
        }
        switch(task.Kind)
        {
            case RaceTaskKind.Hop:
                bool clean=random.NextDouble()>=HopFailure(pet);
                Go(task.Span,lane,RaceObstaclePhase.Hop,task.Span/HopSeconds(pet),.42f,task.Span);
                if(!clean){state.Mistakes=1;}
                break;
            case RaceTaskKind.Push:
                // The block slides until it falls into its groove and becomes part of the road.
                Stay(RaceObstaclePhase.Brace,.35f);Go(2.45f,lane,RaceObstaclePhase.Push,PushSpeed(pet),0,2.45f);Go(task.Span,lane,RaceObstaclePhase.Walk,0,0,task.Span);
                break;
            case RaceTaskKind.Fork:
                {
                    int right=task.Answer[0];float narrow=lane*.34f;Stay(RaceObstaclePhase.Think,ThinkSeconds(pet));
                    if(random.NextDouble()>=ForkChance(pet))
                    {
                        state.Mistakes++;Go(1.3f,-right*1.45f+narrow);Go(4.4f,-right*1.45f+narrow);Stay(RaceObstaclePhase.Wrong,.8f);
                        Go(1.3f,-right*1.45f+narrow);Go(.35f,lane*.5f);
                    }
                    Go(1.3f,right*1.45f+narrow,counts:1.3f);Go(5.1f,right*1.45f+narrow,counts:5.1f);Go(task.Span,lane,counts:task.Span);
                    break;
                }
            case RaceTaskKind.Pick:
                {
                    // Three altars; the picture on the wall shows which gift is meant.
                    var left=new List<int>{0,1,2};int right=task.Answer[0];Stay(RaceObstaclePhase.Think,ThinkSeconds(pet));
                    while(true)
                    {
                        int choice=right;if(left.Count>1 && random.NextDouble()>=PickChance(pet,left.Count)){var wrong=left.FindAll(k=>k!=right);choice=wrong[random.Next(wrong.Count)];}
                        Go(.75f,(choice-1)*1.65f+lane*.32f);Stay(RaceObstaclePhase.Touch,.45f,choice);
                        if(choice==right){Stay(RaceObstaclePhase.Right,.40f,choice);break;}
                        state.Mistakes++;left.Remove(choice);Stay(RaceObstaclePhase.Wrong,.75f,choice);
                    }
                    // On between the altars, by the gap that is nearest.
                    float gap=(lane<0 ? -.825f : .825f)+lane*.12f;Go(1.35f,gap,counts:1.35f);Go(1.75f,gap,counts:1.75f);Go(task.Span,lane,counts:task.Span);
                    break;
                }
            case RaceTaskKind.Echo:
                {
                    // Four bells ring one after the other; they want to be struck in the same order.
                    Stay(RaceObstaclePhase.Think,ThinkSeconds(pet)+.5f);
                    for(int attempt=0;;attempt++)
                    {
                        bool good=true;
                        for(int k=0;k<task.Answer.Length && good;k++)
                        {
                            // Nobody forgets for ever: every round makes the order a little clearer.
                            good=attempt>=4 || random.NextDouble()<Math.Min(1,EchoChance(pet)+attempt*.05f);int bell=task.Answer[k];if(!good)bell=(bell+1+random.Next(3))%4;
                            Go(.75f,(bell-1.5f)*1.2f+lane*.16f);Stay(RaceObstaclePhase.Touch,.18f,bell);
                        }
                        if(good){Stay(RaceObstaclePhase.Right,.35f);break;}
                        state.Mistakes++;Stay(RaceObstaclePhase.Wrong,.65f);
                    }
                    Go(1.35f,lane,counts:1.35f);Go(task.Span,lane,counts:task.Span);
                    break;
                }
            default:
                if(random.NextDouble()<TrapChance(pet))
                {
                    state.Fell=true;state.Mistakes=1;const float deep=.62f;var pit=On(.45f,lane)-Vector3.UnitY*deep;
                    beats.Enqueue(new(RaceObstaclePhase.PitFall,.34f,here,pit,.45f));reached=.45f;here=pit;Stay(RaceObstaclePhase.PitWait,1.0f);
                    var rim=On(.86f,lane);beats.Enqueue(new(RaceObstaclePhase.PitClimb,.45f+deep/TamagochiTraversalProfile.ClimbSpeed(pet)*.7f,pit,rim,.86f));reached=.86f;here=rim;
                }
                Go(task.Span,lane,counts:task.Span);
                break;
        }
        beat=beats.Dequeue();Age=0;spot=beat.From;Phase=beat.Phase;
    }
    // One step of the task; true when it is over.
    private bool Work(RaceCourse course,RaceEntrant racer,int index,float dt)
    {
        var task=course.Tasks[index];var state=Tasks[index];racer.Speed=0;racer.BoostRemaining=0;Age+=dt;
        while(beat is {} now && Age>=now.Seconds)
        {
            racer.Distance=Math.Max(racer.Distance,Math.Min(course.Length,task.At+now.Along));spot=now.To;
            if(now.Phase==RaceObstaclePhase.Push)state.Moved=1;
            if(beats.Count==0)
            {
                state.Done=true;state.Moved=1;racer.Distance=Math.Min(course.Length,task.At+task.Span);
                if(task.Kind==RaceTaskKind.Hop && state.Mistakes>0)TamagochiRace.Stumble(racer);
                Phase=RaceObstaclePhase.Run;return true;
            }
            Age-=now.Seconds;beat=beats.Dequeue();if(beat.Phase==RaceObstaclePhase.PitFall)state.PitAge=0;
        }
        var at=beat!;Phase=at.Phase;float t=Math.Clamp(Age/at.Seconds,0,1);if(state.PitAge>=0)state.PitAge+=dt;
        spot=Vector3.Lerp(at.From,at.To,t);
        if(at.Phase==RaceObstaclePhase.PitFall)spot=Vector3.Lerp(at.From,at.To,t) with{Y=float.Lerp(at.From.Y,at.To.Y,t*t)};
        else if(at.Phase==RaceObstaclePhase.PitClimb){var up=at.From with{Y=at.To.Y};spot=t<.75f ? Vector3.Lerp(at.From,up,t/.75f) : Vector3.Lerp(up,at.To,(t-.75f)/.25f);}
        else if(at.Lift>0)spot.Y+=MathF.Sin(t*MathF.PI)*at.Lift;
        if(at.Phase==RaceObstaclePhase.Push)state.Moved=t;
        else if(task.Kind is RaceTaskKind.Pick or RaceTaskKind.Echo && at.Phase==RaceObstaclePhase.Right)state.Moved=t;
        return false;
    }
}
