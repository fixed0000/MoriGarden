using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mori;

// Engine-free navigation rules shared by every ground walker. Nothing here is
// saved: all state lives only in the runtime executor that owns it.

public enum NavigationOutcome { None, Reached, Replanned, CancelledSafely, TimedOut, InvalidTarget }

/// <summary>A point on the walking plane (world X/Z).</summary>
public readonly record struct GroundPoint(float X,float Z)
{
    public float DistanceTo(GroundPoint other)=>MathF.Sqrt((X-other.X)*(X-other.X)+(Z-other.Z)*(Z-other.Z));
}

/// <summary>
/// Watches actual progress toward the current sub-target (a detour waypoint,
/// a leisure waypoint or a wander goal). It reports a stall only after the
/// actor intended to move for a whole observation window without getting at
/// least <see cref="MinimumProgress"/> closer. Turning on the spot does not
/// accumulate stall time, and a detour that temporarily moves away from the
/// final destination is measured against its own waypoint instead.
/// </summary>
public sealed class ChaoNavigationProgress
{
    public const float Window=2.5f, MinimumProgress=.10f, TurnRate=.6f;
    private GroundPoint target;
    private float best=float.MaxValue, lastYaw;
    private bool tracking, yawKnown;
    public float StallTime { get; private set; }
    public float Progress { get; private set; }
    public bool Tracking=>tracking;

    public void Begin(GroundPoint subTarget,GroundPoint at)
    {
        target=subTarget;tracking=true;best=at.DistanceTo(subTarget);StallTime=0;Progress=0;yawKnown=false;
    }
    public void Clear(){tracking=false;StallTime=0;Progress=0;best=float.MaxValue;yawKnown=false;}

    /// <returns>True once a real stall was detected.</returns>
    public bool Observe(GroundPoint at,float yaw,float dt,bool intendsToMove)
    {
        if(!tracking || dt<=0)return false;
        float turn=yawKnown ? MathF.Abs(AngleDifference(lastYaw,yaw))/dt : 0;
        lastYaw=yaw;yawKnown=true;
        float distance=at.DistanceTo(target);
        if(distance<=best-MinimumProgress){Progress+=best-distance;best=distance;StallTime=0;return false;}
        // Standing on purpose and turning in place are not failures.
        if(!intendsToMove || turn>TurnRate)return false;
        StallTime+=dt;
        return StallTime>=Window;
    }
    private static float AngleDifference(float from,float to)
    {
        float d=(to-from)%(MathF.PI*2);
        if(d>MathF.PI)d-=MathF.PI*2;else if(d<-MathF.PI)d+=MathF.PI*2;
        return d;
    }
}

/// <summary>
/// Remembers which side an obstacle is being passed on. A side is held for at
/// least <see cref="MinimumHold"/> seconds, and alternating sides repeatedly
/// (left, right, left...) without progress marks the attempt as oscillating.
/// </summary>
public sealed class ChaoDetourSide
{
    public const float MinimumHold=.88f, SwitchMemory=6f, ClearBeforeRelease=.25f;
    public const int OscillationSwitches=3;
    private float hold, clear, memory;
    public int Side { get; private set; }
    public int Switches { get; private set; }
    public bool Oscillating=>Switches>=OscillationSwitches;
    public bool Holding=>Side!=0 && hold>0;

    public void Tick(float dt)
    {
        hold=MathF.Max(0,hold-dt);
        if(memory>0){memory-=dt;if(memory<=0)Switches=0;}
    }
    /// <summary>The side to try first: the committed one, else the preferred one.</summary>
    public int FirstChoice(int preferred)=>RecentSide!=0 ? RecentSide : preferred>=0 ? 1 : -1;
    public void Commit(int side)
    {
        if(side==0)return;
        int previous=RecentSide;
        if(previous!=0 && side!=previous){Switches++;memory=SwitchMemory;}
        if(side!=Side || hold<=0)hold=MinimumHold;
        Side=side;clear=0;
    }
    /// <summary>The straight line looked clear this frame; release after it stays clear briefly.</summary>
    public bool ObserveClear(float dt)
    {
        if(Side==0)return true;
        if(hold>0)return false;
        clear+=dt;
        if(clear<ClearBeforeRelease)return false;
        // Remember the last side for SwitchMemory seconds so an immediate
        // return to the opposite side still counts as a switch.
        lastSide=Side;Side=0;clear=0;if(memory<=0)memory=SwitchMemory;
        return true;
    }
    private int lastSide;
    /// <summary>The side used most recently, kept briefly after release so a return to the obstacle reuses it.</summary>
    public int RecentSide=>Side!=0 ? Side : memory>0 ? lastSide : 0;
    public void ObserveBlocked(){clear=0;}
    public void Reset(){Side=0;lastSide=0;Switches=0;hold=clear=memory=0;}
}

/// <summary>Goals that recently failed are avoided for a short while.</summary>
public sealed class ChaoProblemGoals
{
    public const float Cooldown=20f, Radius=.9f;
    public const int Capacity=6;
    private readonly List<(GroundPoint At,float Until)> entries=new();
    public int Count=>entries.Count;
    public void Mark(GroundPoint at,float now)
    {
        entries.RemoveAll(e=>e.Until<=now);
        if(entries.Count>=Capacity)entries.RemoveAt(0);
        entries.Add((at,now+Cooldown));
    }
    public bool Avoid(GroundPoint at,float now)
    {
        foreach(var e in entries)if(e.Until>now && e.At.DistanceTo(at)<Radius)return true;
        return false;
    }
    public void Clear()=>entries.Clear();
}

/// <summary>
/// Weighted choice among already validated candidates. It neither always
/// takes the farthest nor the nearest: every candidate keeps a fair chance and
/// longer walks are only mildly favoured, so wandering keeps its variety.
/// </summary>
public static class ChaoGoalChoice
{
    public static int Choose(IReadOnlyList<float> distances,float radius,Func<float> random)
    {
        if(distances.Count==0)return -1;
        float total=0;
        Span<float> w=distances.Count<=32 ? stackalloc float[distances.Count] : new float[distances.Count];
        for(int i=0;i<distances.Count;i++){w[i]=.6f+.4f*Math.Clamp(distances[i]/MathF.Max(radius,.01f),0,1);total+=w[i];}
        float pick=Math.Clamp(random(),0,.99999f)*total;
        for(int i=0;i<w.Length;i++){pick-=w[i];if(pick<0)return i;}
        return w.Length-1;
    }
}

/// <summary>Bounded retry policy for one navigation goal.</summary>
public sealed class ChaoReplanBudget
{
    public const int MaximumReplans=2;
    public int Replans { get; private set; }
    public bool Exhausted=>Replans>=MaximumReplans;
    /// <returns>True when another replan is allowed.</returns>
    public bool TryReplan(){if(Exhausted)return false;Replans++;return true;}
    public void Reset()=>Replans=0;
}

/// <summary>A short runtime list of local detour waypoints (never saved).</summary>
public sealed class ChaoDetourRoute
{
    public const int MaximumWaypoints=3;
    private readonly List<GroundPoint> points=new(MaximumWaypoints);
    public int Count=>points.Count;
    public bool Active=>points.Count>0;
    public GroundPoint Current=>points[0];
    public int Added { get; private set; }
    /// <returns>False when the bounded chain is already full for this goal.</returns>
    public bool TryAdd(GroundPoint at)
    {
        if(Added>=MaximumWaypoints)return false;
        points.Insert(0,at);Added++;return true;
    }
    public void Advance(){if(points.Count>0)points.RemoveAt(0);}
    public void Clear(){points.Clear();Added=0;}
}

public sealed class ChaoNavigationStats
{
    public int Attempts { get; internal set; }
    public int Reached { get; internal set; }
    public int SafeCancellations { get; internal set; }
    public int InvalidTargets { get; internal set; }
    public int Replans { get; internal set; }
    public int Detours { get; internal set; }
    public int Stalls { get; internal set; }
    public float LongestStall { get; internal set; }
    public string LastFailure { get; internal set; }="None";
    public string LastCompleted { get; internal set; }="None";
}

/// <summary>Read-only diagnostic snapshot; marked so it can never reach a save.</summary>
public sealed record ChaoNavigationSnapshot(string Owner,string Target,string Waypoint,int RemainingWaypoints,float TargetDistance,
    float Progress,string Detour,int DetourSide,float BlockedTime,float StallTime,int Replans,string LastFailure,string LastCompleted,
    int Reached,int SafeCancellations,int Attempts);

public sealed partial class PetState
{
    [JsonIgnore] public ChaoNavigationSnapshot? Navigation { get; internal set; }
}
