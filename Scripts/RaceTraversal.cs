using System;
using System.Collections.Generic;
using System.Numerics;

namespace Mori;

public enum RaceObstaclePhase { Run, Prepare, EnterWater, Swim, LeaveWater, Takeoff, Glide, FailedFlight, Climb, Mount, Land, Hop, Brace, Push, Think, Walk, Touch, Right, Wrong, PitFall, PitWait, PitClimb }

// Transient per-athlete choreography. Distance remains the race result coordinate;
// a gate owns that coordinate until its physical action has finished.
public sealed partial class RaceTraversal
{
    private readonly record struct Gate(float At,float End,RaceObstaclePhase Phase,float Seconds,int Task=-1);
    private readonly List<Gate> gates=new();
    private int next;
    private Gate? active;
    private bool initialized;
    public RaceObstaclePhase Phase {get;private set;}
    public float Age {get;private set;}
    public float Progress=>active is {} gate ? Math.Clamp(Age/(beat is {} now ? now.Seconds : gate.Seconds),0,1) : 0;
    public bool OwnsMovement=>active!=null;
    private bool AtNextGate(float distance)=>next<gates.Count && distance>=gates[next].At-.0001f;
    internal bool BlocksCheer(float distance)=>OwnsMovement || AtNextGate(distance)
        || Phase is RaceObstaclePhase.Prepare or RaceObstaclePhase.Takeoff or RaceObstaclePhase.Mount or RaceObstaclePhase.Land;
    public int CompletedActions {get;private set;}
    public float Travelled {get;private set;}
    public Vector3 Position {get;private set;}
    private void Initialize(RaceCourse course,PetState pet,float lane)
    {
        float start=0;
        for(int i=0;i<course.Surfaces.Length;i++)
        {
            float end=start+course.Lengths[i];var surface=course.Surfaces[i];
            if(surface==RaceSurface.Swim && (i==0 || course.Surfaces[i-1]!=surface))gates.Add(new(start-.20f,start+.20f,RaceObstaclePhase.EnterWater,.45f));
            if(surface==RaceSurface.Swim && (i+1==course.Surfaces.Length || course.Surfaces[i+1]!=surface))gates.Add(new(end-.12f,end+.22f,RaceObstaclePhase.LeaveWater,.55f));
            if(surface is RaceSurface.Power or RaceSurface.Fly)
            {
                // A flight leaves from the platform's rim in this lane (after the run-up), a climb from its foot.
                float leave=start+course.Lengths[i]*course.TakeoffFraction(i,lane);
                gates.Add(new(leave-.18f,leave-.18f,RaceObstaclePhase.Prepare,.36f));
                if(surface==RaceSurface.Fly)
                {
                    gates.Add(new(leave-.02f,leave+.35f,RaceObstaclePhase.Takeoff,.34f));
                    if(course.Shape!=null && !course.Crosses(pet,i))
                    {float down=start+course.Lengths[i]*course.FlightLanding(pet,i);gates.Add(new(down,down,RaceObstaclePhase.Land,.42f));}
                    else if(course.Shape==null && !TamagochiTraversalProfile.CompletesRaceFlight(pet))
                    {
                        float landing=start+course.Lengths[i]*course.FlightLanding(pet,i,lane);
                        gates.Add(new(landing,landing,RaceObstaclePhase.Land,.42f));
                        float wall=start+course.Lengths[i]*.78f;
                        gates.Add(new(wall,wall,RaceObstaclePhase.Prepare,.36f));
                        float top=start+course.Lengths[i]*.95f;
                        gates.Add(new(top-.08f,top+.12f,RaceObstaclePhase.Mount,TamagochiTraversalProfile.MountSeconds(pet)));
                    }
                    else gates.Add(new(end-.18f,end+.12f,RaceObstaclePhase.Land,.38f));
                }
                else gates.Add(new(end-.20f,end+.18f,RaceObstaclePhase.Mount,TamagochiTraversalProfile.MountSeconds(pet)));
            }
            start=end;
        }
        for(int i=0;i<course.Tasks.Count;i++)gates.Add(new(course.Tasks[i].At,course.Tasks[i].At+course.Tasks[i].Span,RaceObstaclePhase.Think,1,i));
        Tasks=new RaceTaskState[course.Tasks.Count];for(int i=0;i<Tasks.Length;i++)Tasks[i]=new();
        gates.Sort((a,b)=>a.At.CompareTo(b.At));initialized=true;
    }
    public float Limit(RaceCourse course,RaceEntrant racer,float proposed)
    {
        if(!initialized)Initialize(course,racer.Pet,racer.Lane);
        return next<gates.Count ? Math.Min(proposed,gates[next].At) : proposed;
    }
    public bool Tick(RaceCourse course,RaceEntrant racer,float dt)
    {
        if(!initialized)Initialize(course,racer.Pet,racer.Lane);
        if(active==null && AtNextGate(racer.Distance)){active=gates[next++];Age=0;if(active is {Task:>=0} asked)Begin(course,racer,asked.Task);}
        if(active is not {} gate)
        {
            var here=course.Sample(racer.Distance);float takeoff=course.TakeoffFraction(here.Section,racer.Lane);
            // A weak flier's glide fails over the last third of its way down.
            bool failing=course.Shape!=null ? !course.Crosses(racer.Pet,here.Section) && here.Fraction>course.FlightLanding(racer.Pet,here.Section)*.65f :
                TamagochiTraversalProfile.RaceFlightIsFailing(racer.Pet,here.Fraction,takeoff,course.FlightLanding(racer.Pet,here.Section,racer.Lane));
            Phase=course.TravelSurface(racer.Distance,racer.Pet,racer.Lane) switch {RaceSurface.Swim=>RaceObstaclePhase.Swim,RaceSurface.Power=>RaceObstaclePhase.Climb,RaceSurface.Fly=>failing ? RaceObstaclePhase.FailedFlight : RaceObstaclePhase.Glide,_=>RaceObstaclePhase.Run};
            return false;
        }
        if(gate.Task>=0){if(Work(course,racer,gate.Task,dt)){active=null;beat=null;CompletedActions++;}return true;}
        Phase=gate.Phase;Age+=dt;float t=Math.Clamp(Age/gate.Seconds,0,1);float smooth=t*t*(3-2*t);
        racer.Distance=gate.At==gate.End ? gate.At : gate.At+(gate.End-gate.At)*smooth;
        racer.Speed=0;racer.BoostRemaining=0;
        if(t>=1){active=null;CompletedActions++;}
        return true;
    }
    public void Place(RaceCourse course,RaceEntrant racer,float lane)
    {
        var at=beat!=null ? spot : course.Position(racer.Distance,lane,racer.Pet);
        if(Phase==RaceObstaclePhase.Takeoff && OwnsMovement)at.Y+=MathF.Sin(Progress*MathF.PI)*.16f;
        Travelled+=Vector3.Distance(Position,at);Position=at;
    }
}
