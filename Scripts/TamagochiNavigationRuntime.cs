using System;
using System.Collections.Generic;
using System.Numerics;

namespace Mori;

// Pure runtime helpers shared by garden walkers (no Godot types, so the plain test
// project can exercise them). None of this is stored in PetState or JSON.

internal enum NavigationProgressState { Idle, Moving, Stalled, NoRouteProgress }

// Progress monitor for one walker. Distinguishes intentional standing, turning in place
// and slow detours from a body that truly cannot advance.
internal sealed class TamagochiNavigationProgress
{
    internal const float Window=2.5f, MinimumMove=.10f, MinimumTurn=.35f, RouteWindow=8f, RouteImprovement=.35f;
    private Vector2 anchor, subGoal;
    private bool anchored;
    private float anchorYaw, windowTime, routeTime, bestRemaining=float.MaxValue;
    internal float StallTime { get; private set; }
    internal float NoProgressTime => routeTime;
    internal NavigationProgressState State { get; private set; }

    internal void Reset()
    {
        windowTime=routeTime=StallTime=0;bestRemaining=float.MaxValue;anchored=false;State=NavigationProgressState.Idle;
    }

    // `goal` is the point currently steered toward (a safe detour point or the next
    // waypoint), so a correct detour that briefly moves away from the final goal is fine.
    internal NavigationProgressState Update(Vector2 position,float yaw,Vector2 goal,bool intent,float dt,float pace=.4f)
    {
        if (!intent) { windowTime=StallTime=0;anchored=false;return State=NavigationProgressState.Idle; }
        if (Vector2.DistanceSquared(goal,subGoal)>.0025f) { subGoal=goal;bestRemaining=float.MaxValue;routeTime=0; }
        if (!anchored) { anchor=position;anchorYaw=yaw;windowTime=0;anchored=true; }
        float travel=Math.Clamp(pace*Window*.35f,.025f,MinimumMove);
        float improvement=Math.Clamp(pace*RouteWindow*.35f,.055f,RouteImprovement);
        windowTime+=dt;
        if (Vector2.Distance(position,anchor)>=travel || MathF.Abs(AngleDifference(anchorYaw,yaw))>=MinimumTurn)
        { anchor=position;anchorYaw=yaw;windowTime=StallTime=0; }
        else if (windowTime>=Window) StallTime+=dt;
        float remaining=Vector2.Distance(position,goal);
        if (remaining<bestRemaining-improvement) { bestRemaining=remaining;routeTime=0; }
        else routeTime+=dt;
        return State=windowTime>=Window ? NavigationProgressState.Stalled
            : routeTime>=RouteWindow ? NavigationProgressState.NoRouteProgress : NavigationProgressState.Moving;
    }

    internal static float AngleDifference(float from,float to)
    {
        float difference=(to-from)%MathF.Tau;
        return (2*difference)%MathF.Tau-difference;
    }
}

internal enum TamagochiRouteStatus { Idle, Planning, Moving, Arrived, Unreachable, Cancelled }

/// <summary>Runtime state for a single movement owner. Geometry and physics remain with its caller.</summary>
internal sealed class TamagochiRoute<T> where T : struct
{
    private readonly Func<T,Vector3> coordinates;
    private readonly List<T> points=new();
    private int next;
    private float clock;
    internal const int RetryLimit=2;
    internal TamagochiRoute(Func<T,Vector3> coordinates) => this.coordinates=coordinates;
    internal TamagochiNavigationProgress Progress { get; }=new();
    internal ProblemGoalMemory Problems { get; }=new();
    internal DetourSideMemory Sides { get; }=new();
    internal T? Goal { get; private set; }
    internal T? Waypoint => next<points.Count ? points[next] : null;
    internal int Remaining => points.Count-next;
    internal int Retries { get; private set; }
    internal TamagochiRouteStatus Status { get; private set; }
    internal string ReplanReason { get; private set; }="";
    internal string CancelReason { get; private set; }="";
    internal string Failure { get; private set; }="";
    internal float RemainingDistance(T position)
    {
        float distance=0;
        for(int i=next;i<points.Count;i++)
        {
            distance+=Vector2.Distance(Map(position),Map(points[i]));
            position=points[i];
        }
        return distance;
    }

    internal bool SetGoal(T goal,float tolerance=.05f)
    {
        if(Goal is T current && Near(current,goal,tolerance))return false;
        if(Goal.HasValue)Cancel("goal changed");
        Goal=goal;
        Retries=0;
        ReplanReason="new goal";
        Status=TamagochiRouteStatus.Planning;
        return true;
    }

    // The goal of a walk in progress has moved on (it follows somebody): the feet keep to the old path
    // until the new one is ready, so nobody stops at every step of the one ahead.
    internal bool Shift(T goal)
    {
        if(Status!=TamagochiRouteStatus.Moving || !Goal.HasValue)return false;
        Goal=goal;Retries=0;ReplanReason="moving goal";return true;
    }

    internal void SetPath(IEnumerable<T> route)
    {
        points.Clear();
        points.AddRange(route);
        next=0;
        Progress.Reset();
        Status=TamagochiRouteStatus.Moving;
    }

    internal T? Aim(T position,float radius,bool advance=true)
    {
        if(advance)
            while(next<points.Count && Near(position,points[next],radius)) next++;
        return Waypoint;
    }

    // A transient occupant can block an intermediate waypoint even when the next
    // segment is safe. Leave the destination and recovery counters alone.
    internal bool TryBypassWaypoint(Func<T,T,bool> canBypass)
    {
        if(Status!=TamagochiRouteStatus.Moving || next+1>=points.Count ||
            !canBypass(points[next],points[next+1]))return false;
        next++;
        return true;
    }

    internal bool Complete(T position,float radius)
    {
        if(Goal is not T goal || !Near(position,goal,radius))return false;
        if(Status!=TamagochiRouteStatus.Arrived)ClearPath();
        Status=TamagochiRouteStatus.Arrived;
        return true;
    }

    internal NavigationProgressState Track(T position,float yaw,T aim,bool intent,float dt,float pace)
    {
        clock+=dt;
        return Progress.Update(Map(position),yaw,Map(aim),intent,dt,pace);
    }

    internal bool Reopen(string reason)
    {
        if(!Goal.HasValue)return false;
        ClearPath();
        Retries=0;
        ReplanReason=reason;
        Status=TamagochiRouteStatus.Planning;
        return true;
    }

    internal bool Retry(string reason)
    {
        if(Retries>=RetryLimit){Fail(reason);return false;}
        Retries++;
        ReplanReason=reason;
        ClearPath();
        Status=TamagochiRouteStatus.Planning;
        return true;
    }

    internal void Tick(float dt)=>clock+=dt;

    internal bool IsProblem(T at) => Problems.IsProblem(Map(at),clock);

    // (U.4.5) A waypoint the walker could not make progress toward is avoided for the same
    // cooldown as a failed goal, so a retry does not choose the same blocked spot again.
    internal void MarkBlocked(T at)
    {
        if(Goal is T goal && Near(at,goal,ProblemGoalMemory.Radius))return;
        Problems.Add(Map(at),clock);
    }

    internal void Fail(string reason)
    {
        if(Goal is T goal)Problems.Add(Map(goal),clock);
        ClearPath();
        Failure=reason;
        Status=TamagochiRouteStatus.Unreachable;
    }

    internal void Cancel(string reason)
    {
        if(Goal.HasValue)CancelReason=reason;
        Goal=null;
        Retries=0;
        ClearPath();
        Status=TamagochiRouteStatus.Cancelled;
    }

    private void ClearPath()
    {
        points.Clear();
        next=0;
        Progress.Reset();
        Sides.Reset();
    }

    private bool Near(T a,T b,float radius) =>
        Math.Abs(coordinates(a).Y-coordinates(b).Y)<.60f && Vector2.Distance(Map(a),Map(b))<=radius;
    private Vector2 Map(T point)
    {
        var v=coordinates(point);
        return new(v.X,v.Z);
    }
}

// Picks among already verified candidates with a soft preference for varied distances:
// a random distance band first (near / middle / far), then a random point inside it.
internal static class TamagochiWanderChoice
{
    internal static int Choose(IReadOnlyList<float> distances,float radius,Func<float> random)
    {
        if (distances.Count==0) return -1;
        Span<int> counts=stackalloc int[3];
        foreach (float d in distances) counts[Band(d,radius)]++;
        int bands=0; foreach (int c in counts) if (c>0) bands++;
        int pick=Math.Min((int)(random()*bands),bands-1), band=0;
        for (int b=0;b<3;b++) if (counts[b]>0 && pick--==0) { band=b; break; }
        int inside=Math.Min((int)(random()*counts[band]),counts[band]-1);
        for (int i=0;i<distances.Count;i++) if (Band(distances[i],radius)==band && inside--==0) return i;
        return distances.Count-1;
    }
    internal static int Band(float distance,float radius) => distance<radius*.55f ? 0 : distance<radius*.8f ? 1 : 2;
}

// Remembers the detour side so a walker does not flip left/right/left/right. Repeated
// flips within a short window mean the local route has failed.
internal sealed class DetourSideMemory
{
    internal const float HoldTime=1.4f, FlipWindow=4f;
    internal const int FlipLimit=3;
    private float side, sinceChoice=float.MaxValue, flipAge=float.MaxValue;
    private int flips;
    internal float Side => side;
    internal int Flips => flips;
    internal bool Exhausted => flips>=FlipLimit;
    internal bool Holding => side!=0 && sinceChoice<HoldTime;
    internal void Tick(float dt)
    {
        if (sinceChoice<float.MaxValue) sinceChoice+=dt;
        if (flipAge<float.MaxValue) flipAge+=dt;
        if (flipAge>FlipWindow) { flips=0; flipAge=float.MaxValue; }
    }
    // Side to try first: the held side while it is recent, otherwise the caller's natural side.
    internal float Preferred(float natural) => side!=0 && sinceChoice<FlipWindow ? side : natural;
    internal void Choose(float chosen)
    {
        chosen=MathF.Sign(chosen);
        if (side!=0 && chosen!=side && sinceChoice<FlipWindow) { flips++; flipAge=0; }
        side=chosen; sinceChoice=0;
    }
    internal void Reset() { side=0; flips=0; sinceChoice=flipAge=float.MaxValue; }
}

// Goals that recently failed are avoided for a short while: no learning, no penalty.
internal sealed class ProblemGoalMemory
{
    internal const float Cooldown=20f, Radius=1.2f;
    internal const int Capacity=6;
    private readonly List<(Vector2 At,float Until)> goals=new();
    internal int Count => goals.Count;
    internal void Add(Vector2 goal,float now)
    {
        goals.RemoveAll(g=>g.Until<=now || Vector2.Distance(g.At,goal)<Radius*.5f);
        if (goals.Count>=Capacity) goals.RemoveAt(0);
        goals.Add((goal,now+Cooldown));
    }
    internal bool IsProblem(Vector2 goal,float now)
    {
        foreach (var g in goals) if (g.Until>now && Vector2.Distance(g.At,goal)<Radius) return true;
        return false;
    }
    internal void Clear() => goals.Clear();
}
