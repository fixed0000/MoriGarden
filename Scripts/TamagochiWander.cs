using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

internal enum WanderStatus { Idle, Moving, Arrived, Failed }
// U.9.2: an area's route graph (the expedition's ExpeditionNavigation). Building the waypoints is the
// area's service; following them, the progress, the temporary edge exclusion and the recovery belong
// to the one route executor of the Tamagochi (TamagochiWander).
internal interface ITamagochiRoutePlanner
{
    Vector3[] Plan(CharacterBody3D actor,Vector3 goal,Func<long,long,bool>? blocked,out string reason);
    (long From,long To)? EdgeAt(Vector3 from,Vector3 to);
    NavigationContext Ground { get; }
}
internal readonly record struct WanderPick(Vector3 Goal,bool Found,string Note);

// Ordinary ground walking shared by Mori and the garden residents, plus the local
// obstacle steering reused by other executors. Route state is runtime-only.
internal sealed class TamagochiWander
{
    internal const int LegacyFallbackAfter=3;
    internal const float ArrivalRadius=.5f, DetourArrival=.45f;
    private Vector3 detour;
    private float detourTime;
    private float bedSide;
    private float probeTime;
    private Vector3 probeAt, probeTravel;
    private bool probeBlocked;

    internal bool GardenLandmarks { get; set; }=true;
    // Set by executors that walk under another area's rules (Coastal Cove Leisure).
    internal NavigationContext? ContextOverride { get; set; }
    internal NavigationContext Context => ContextOverride ?? (GardenLandmarks ? NavigationContext.Garden : NavigationContext.Open);

    private readonly TamagochiRoute<Vector3> route=new(v=>new(v.X,v.Y,v.Z));
    internal TamagochiRoute<Vector3> GroundRoute=>route;
    private DetourSideMemory sides=>route.Sides;
    private int emptyPicks;

    // Read-only diagnostics.
    internal int ReachedCount { get; private set; }
    internal int SafeCancelCount { get; private set; }
    internal int ReplanTotal { get; private set; }
    internal int RepeatsAvoided { get; private set; }
    internal int DetoursChosen { get; private set; }
    internal string LastFailure { get; private set; }="";
    internal string LastPick { get; private set; }="";
    internal Vector3? CurrentGoal => route.Goal;
    internal Vector3? CurrentWaypoint => route.Waypoint;
    internal int RemainingWaypoints => route.Remaining;
    internal int Replans => route.Retries;
    internal float StallTime => route.Progress.StallTime;
    internal float DetourSide => sides.Side;
    internal bool DetourExhausted => sides.Exhausted;
    internal bool DetourActive => detourTime>0;
    internal object Diagnostic(string owner,float blockedTime) => new
    {
        owner, target=CurrentGoal is Vector3 g ? Fmt(g) : "none", waypoint=CurrentWaypoint is Vector3 w ? Fmt(w) : "none",
        remainingWaypoints=RemainingWaypoints, replans=Replans, detour=DetourActive, detourSide=sides.Side<0 ? "left" : sides.Side>0 ? "right" : "none",
        blockedTime=MathF.Round(blockedTime,2), stallTime=MathF.Round(StallTime,2), lastFailure=LastFailure.Length>0 ? LastFailure : "none",
        status=route.Status.ToString(), replanReason=route.ReplanReason, cancelReason=route.CancelReason,
        noProgressTime=MathF.Round(route.Progress.NoProgressTime,2), lastPick=LastPick, reached=ReachedCount, safeCancels=SafeCancelCount, totalReplans=ReplanTotal,
    };
    private static string Fmt(Vector3 v) => $"{v.X:F1}, {v.Z:F1}";
    private static float Flat(Vector3 v) { v.Y=0; return v.Length(); }

    // Legacy picker, retained only as the last resort so a walker is never trapped
    // (for example on a raised surface where no checked goal exists).
    public static Vector3 PickGoal(CharacterBody3D actor,Vector3 center,float radius,bool gardenLandmarks=true)
    {
        var best=actor.Position;
        float reach=0;
        for (int i=0;i<12;i++)
        {
            var heading=Vector3.Back.Rotated(Vector3.Up,GD.Randf()*Mathf.Tau);
            var candidate=center+heading*Mathf.Lerp(radius*.38f,radius,GD.Randf());
            candidate.Y=actor.Position.Y;
            var fromBed=candidate-TamagochiRest.Bed; fromBed.Y=0;
            if (gardenLandmarks && actor.Position.Y<.22f && fromBed.Length()<2.05f) continue;
            if (gardenLandmarks && GardenArt.IsPondWater(candidate) && !GardenArt.IsPondWater(actor.Position)) continue;
            var direction=candidate-actor.Position;
            float distance=direction.Length();
            if (distance<=reach || Blocked(actor,direction.LimitLength(Mathf.Min(1.15f,distance)))) continue;
            var ray=PhysicsRayQueryParameters3D.Create(actor.GlobalPosition+Vector3.Up*.20f,candidate+Vector3.Up*.20f,1);
            if (actor.GetWorld3D().DirectSpaceState.IntersectRay(ray).Count>0) continue;
            best=candidate;
            reach=distance;
        }
        return best;
    }

    // Ordinary Wander goal: random candidates around `center`, each checked for footing,
    // body clearance, water and a walkable straight path (or one safe detour point).
    internal WanderPick Pick(CharacterBody3D actor,Vector3 center,float radius,Func<Vector3,Vector3>? adjust=null,Func<float>? random=null)
    {
        random??=GD.Randf;
        var context=Context;
        bool inWater=GardenLandmarks && GardenArt.IsPondWater(actor.Position);
        var points=new List<Vector3>(12);var distances=new List<float>(12);var vias=new List<Vector3?>(12);
        int rejected=0;
        for (int i=0;i<12;i++)
        {
            var heading=Vector3.Back.Rotated(Vector3.Up,random()*Mathf.Tau);
            var candidate=center+heading*Mathf.Lerp(radius*.38f,radius,random());
            if (adjust!=null) candidate=adjust(candidate);
            candidate.Y=actor.Position.Y;
            var fromBed=candidate-TamagochiRest.Bed; fromBed.Y=0;
            float distance=Flat(candidate-actor.Position);
            if ((GardenLandmarks && actor.Position.Y<.22f && fromBed.Length()<2.05f) ||
                (GardenLandmarks && GardenArt.IsPondWater(candidate) && !inWater) ||
                distance<.6f || route.IsProblem(candidate)) { rejected++; continue; }
            var probe=TamagochiGroundNavigation.CheckPoint(actor,candidate,context,actor.Position.Y,.6f,drop:1.1f);
            if (!probe.Ok) { rejected++; continue; }
            Vector3? via=null;
            if (TamagochiGroundNavigation.CheckSegment(actor,actor.Position,probe.Floor,context,inWater)!=GroundRejection.None)
            {
                via=TamagochiGroundNavigation.FindDetour(actor,actor.Position,probe.Floor,context);
                if (via==null) { rejected++; continue; }
            }
            points.Add(probe.Floor);distances.Add(distance);vias.Add(via);
        }
        // Standing on a raised rock or ledge (e.g. after gliding down from the summit): when no
        // goal exists at this height, choose ground below and step off; TamagochiMotion jumps down.
        if (points.Count==0 && actor.Position.Y>.5f)
            for (int i=0;i<12;i++)
            {
                var heading=Vector3.Back.Rotated(Vector3.Up,random()*Mathf.Tau);
                var candidate=center+heading*Mathf.Lerp(radius*.38f,radius,random());
                if (adjust!=null) candidate=adjust(candidate);
                candidate.Y=actor.Position.Y;
                // Rocks in the pond may only have water below: dropping into the pond is safe, every
                // Tamagochi then swims or paddles to the outlet.
                var probe=TamagochiGroundNavigation.CheckPoint(actor,candidate,NavigationContext.Open,actor.Position.Y,.3f,drop:actor.Position.Y+.6f);
                if (!probe.Ok || probe.Floor.Y>actor.Position.Y-.4f) continue;
                points.Add(probe.Floor);distances.Add(Flat(candidate-actor.Position));vias.Add(null);
            }
        int index=TamagochiWanderChoice.Choose(distances,radius,random);
        ClearRoute();
        if (index<0)
        {
            if (++emptyPicks>=LegacyFallbackAfter)
            {
                emptyPicks=0;
                var legacy=PickGoal(actor,center,radius,GardenLandmarks);
                if (adjust!=null) legacy=adjust(legacy);
                LastPick="legacy fallback after repeated empty picks";
                return new(legacy,Flat(legacy-actor.Position)>.3f,LastPick);
            }
            LastPick=$"no safe goal ({rejected} rejected)";
            return new(actor.Position,false,LastPick);
        }
        emptyPicks=0;
        route.SetGoal(points[index]);
        SetPath(points[index],vias[index]);
        LastPick=$"{points.Count}/12 safe, {(vias[index]!=null ? "detour" : "direct")}";
        return new(points[index],true,LastPick);
    }

    // Point to steer toward for `goal`: a pending detour point, then the goal itself.
    // A goal that did not come from Pick gets the same path check once; an impassable
    // one is reported as Failed by the next Track so the owner chooses again.
    internal Vector3 Next(CharacterBody3D actor,Vector3 goal,float goalTolerance=.05f,float arrivalRadius=ArrivalRadius,
        bool authoredLeg=false,bool retryAfterCooldown=false)
    {
        var at=actor.Position;
        if(route.SetGoal(goal,goalTolerance))
        {
            detourTime=0;
            bedSide=0;
        }
        var original=route.Goal!.Value;
        if(route.Status==TamagochiRouteStatus.Unreachable && retryAfterCooldown && !route.IsProblem(original))
            route.Reopen("temporary block expired");
        if(route.Status==TamagochiRouteStatus.Planning)
        {
            if(route.Complete(at,arrivalRadius))return at;
            bool inWater=GardenLandmarks && GardenArt.IsPondWater(at);
            Vector3? via=null;
            if(!authoredLeg && TamagochiGroundNavigation.CheckSegment(actor,at,original,Context,inWater)!=GroundRejection.None)
            {
                via=TamagochiGroundNavigation.FindDetour(actor,at,original,Context);
                if(via==null)Fail("no passable path to goal");
            }
            if(route.Status!=TamagochiRouteStatus.Unreachable)SetPath(original,via);
        }
        return route.Status==TamagochiRouteStatus.Unreachable ? at : route.Aim(at,DetourArrival) ?? original;
    }

    // ---- U.9.2: the route through an area's graph (expedition), same route, steering and progress. ----
    // Edges that gave no progress are excluded for EdgeBlockSeconds; a failed plan waits before the
    // next one. The clock is the owner's action clock (it runs in the frame's clock phase).
    internal const float WaypointRadius=.42f, EdgeBlockSeconds=6, PlanRetryDelay=.65f, ProgressRetryDelay=.25f;
    private readonly Dictionary<(long,long),float> blockedEdges=new();
    private float nextPlan;
    internal int BlockedEdgeCount=>blockedEdges.Count;
    internal void ForgetBlockedEdges()=>blockedEdges.Clear();
    private bool shifted;
    private float plainUntil;
    internal void PlanNow()=>nextPlan=0;
    // A followed goal: false when there is no walk to keep up.
    internal bool Shift(Vector3 goal,float until)
    {
        if(!route.Shift(goal))return false;
        if(!shifted){shifted=true;nextPlan=until;}
        return true;
    }
    // A moved goal of the same action is planned again after a short pause (no restart, no thought).
    internal void DelayPlan(float until)=>nextPlan=Math.Max(nextPlan,until);
    internal Vector3 NextPlanned(CharacterBody3D actor,Vector3 goal,ITamagochiRoutePlanner planner,float clock,bool reopenAfterBlock,Vector3 player)
    {
        if(route.Status==TamagochiRouteStatus.Arrived && route.Reopen("displaced from destination"))nextPlan=clock;
        if(route.Status==TamagochiRouteStatus.Unreachable && reopenAfterBlock && !route.IsProblem(goal))
        {
            ClearRoute("temporary block expired");
            route.SetGoal(goal);
        }
        if(route.Status!=TamagochiRouteStatus.Moving)shifted=false;
        if((route.Status==TamagochiRouteStatus.Planning || shifted) && clock>=nextPlan)
        {
            shifted=false;
            foreach(var expired in new List<(long,long)>(blockedEdges.Keys))
                if(blockedEdges[expired]<=clock)blockedEdges.Remove(expired);
            bool Excluded(long a,long b) => blockedEdges.TryGetValue((Math.Min(a,b),Math.Max(a,b)),out float until) && until>clock;
            var points=planner.Plan(actor,goal,blockedEdges.Count>0 || clock<plainUntil ? Excluded : null,out string reason);
            if(points.Length>0)route.SetPath(points);
            else
            {
                if(reason.StartsWith("unsafe goal",StringComparison.Ordinal) || reason.StartsWith("goal has no",StringComparison.Ordinal))route.Fail(reason);
                else route.Retry(reason);
                nextPlan=clock+PlanRetryDelay;
            }
        }
        var aim=route.Aim(actor.Position,WaypointRadius) ?? (route.Status==TamagochiRouteStatus.Moving ? goal : actor.Position);
        // U.9.1: a waypoint the player stands on is passed when the next leg is clear.
        if(Flat(actor.Position-player)<1.15f && route.TryBypassWaypoint((current,next)=>
            Mathf.Abs(current.Y-player.Y)<.6f && Flat(current-player)<WaypointRadius &&
            TamagochiGroundNavigation.CheckSegment(actor,actor.Position,next,planner.Ground)==GroundRejection.None))
            aim=route.Aim(actor.Position,WaypointRadius) ?? goal;
        return aim;
    }
    // Progress of a graph route; no progress excludes the edge under the Tamagochi and plans again.
    internal void TrackPlanned(CharacterBody3D actor,Vector3 aim,ITamagochiRoutePlanner planner,float clock,float dt,float pace)
    {
        bool intent=route.Status==TamagochiRouteStatus.Moving;
        var progress=TrackProgress(actor,aim,intent,dt,pace,out string? failure);
        if(!intent || failure==null && progress==NavigationProgressState.Moving)return;
        if(planner.EdgeAt(actor.Position,aim) is {} edge)blockedEdges[(edge.From,edge.To)]=clock+EdgeBlockSeconds;
        plainUntil=clock+EdgeBlockSeconds;
        route.Retry(failure ?? "no route progress");
        ResetSteering();
        nextPlan=clock+ProgressRetryDelay;
    }

    private void SetPath(Vector3 goal,Vector3? via)
    {
        if(via is Vector3 point)
        {
            route.SetPath(new[]{point,goal});
            DetoursChosen++;
        }
        else route.SetPath(new[]{goal});
    }

    internal WanderStatus Track(CharacterBody3D actor,Vector3 steeringToward,bool intent,float dt,float pace=.4f,float arrivalRadius=ArrivalRadius)
    {
        if(route.Goal is not Vector3 goal)return WanderStatus.Idle;
        if(route.Status==TamagochiRouteStatus.Unreachable){route.Tick(dt);return WanderStatus.Failed;}
        if(route.Status==TamagochiRouteStatus.Arrived)return WanderStatus.Arrived;
        if(route.Complete(actor.Position,arrivalRadius)){ReachedCount++;return WanderStatus.Arrived;}
        var state=TrackProgress(actor,steeringToward,intent,dt,pace,out string? reason);
        if(reason==null)return state==NavigationProgressState.Idle ? WanderStatus.Idle : WanderStatus.Moving;
        float preferredSide=sides.Side;
        var blocked=route.Waypoint;
        if(!route.Retry(reason))
        {
            LastFailure=reason;SafeCancelCount++;
            return WanderStatus.Failed;
        }
        ReplanTotal++;
        detourTime=0;
        // Anti-repeat (U.4.5): the spot that gave no progress is remembered, and a replan that
        // lands there again tries the other side; failing that it heads for the goal directly
        // and the bounded retry gives the goal up rather than looping on the same spot.
        if(blocked is Vector3 spot && state!=NavigationProgressState.Stalled)route.MarkBlocked(spot);
        var via=Replan(actor,actor.Position,goal,Context,preferredSide);
        if(via is Vector3 repeat && route.IsProblem(repeat))
        {
            RepeatsAvoided++;
            via=Replan(actor,actor.Position,goal,Context,preferredSide==0 ? -1 : -preferredSide);
            if(via is Vector3 again && route.IsProblem(again))via=null;
        }
        SetPath(goal,via);
        return WanderStatus.Moving;
    }

    internal NavigationProgressState TrackProgress(CharacterBody3D actor,Vector3 aim,bool intent,float dt,float pace,out string? failure)
    {
        var state=route.Track(actor.Position,actor.Rotation.Y,aim,intent,dt,pace);
        failure=sides.Exhausted ? "detour oscillation" : state switch
        {
            NavigationProgressState.Moving or NavigationProgressState.Idle=>null,
            NavigationProgressState.Stalled=>"no movement",
            _=>"no route progress"
        };
        return state;
    }

    // New local aim after a lack of progress: around static geometry when it blocks the
    // way, otherwise a short side step past whoever (another Tamagochi) is standing in it.
    internal static Vector3? Replan(CharacterBody3D actor,Vector3 from,Vector3 goal,NavigationContext context,float side)
    {
        bool staticClear=TamagochiGroundNavigation.CheckSegment(actor,from,goal,context)==GroundRejection.None;
        return staticClear ? TamagochiGroundNavigation.SideStep(actor,goal,context,side)
            : TamagochiGroundNavigation.FindDetour(actor,from,goal,context,side);
    }

    internal void Fail(string reason)
    {
        LastFailure=reason;SafeCancelCount++;
        route.Fail(reason);
        detourTime=0;
    }

    internal void ClearRoute(string reason="released by action")
    {
        route.Cancel(reason);
        ResetSteering();
    }

    internal void ResetSteering()
    {
        probeTime=0;
        detourTime=0;
        bedSide=0;
    }

    internal void ForgetProblems() => route.Problems.Clear();

    public Vector3 Steer(CharacterBody3D actor,Vector3 toward,float dt,Vector3? player=null)
    {
        sides.Tick(dt);
        if(player is {} obstacle)toward=TamagochiMotion.AvoidNeighbors(actor,toward,obstacle,sides);
        probeTime-=dt;
        if (toward.LengthSquared()<.05f) return toward;
        detourTime=Mathf.Max(0,detourTime-dt);
        if (detourTime>0 && !ProbeBlocked(actor,detour*.62f)) return detour;
        var bed=actor.Position-TamagochiRest.Bed; bed.Y=0;
        var goal=actor.Position+toward-TamagochiRest.Bed; goal.Y=0;
        // An unreachable target inside the bed should be replaced, not circled forever.
        if (GardenLandmarks && actor.Position.Y<.22f && goal.Length()<1.9f) return Vector3.Zero;
        if (GardenLandmarks && actor.Position.Y<.22f && bed.Length()<3.0f && goal.Length()>1.9f)
        {
            var nearest=bed+toward*Mathf.Clamp(-bed.Dot(toward)/toward.LengthSquared(),0,1);
            if (nearest.Length()<1.88f)
            {
                var outward=bed.LengthSquared()>.01f ? bed.Normalized() : Vector3.Back;
                if (bedSide==0) bedSide=outward.Cross(toward).Y>=0 ? 1 : -1;
                var tangent=outward.Rotated(Vector3.Up,bedSide*Mathf.Pi/2);
                return (tangent+outward*Mathf.Clamp((2.04f-bed.Length())*3,-.15f,1.5f)).Normalized();
            }
        }
        bedSide=0;
        var heading=toward.Normalized();
        if (!ProbeBlocked(actor,heading*Mathf.Min(.75f,toward.Length())))
        {
            detourTime=0;
            return toward;
        }
        // Repeated left/right flips without getting past: let the owner replan instead.
        if (sides.Exhausted) { detourTime=0; return Vector3.Zero; }
        float natural=heading.Dot(actor.Basis.X)<0 ? 1 : -1;
        float first=sides.Preferred(natural);
        bool dryGoal=!GardenLandmarks || GardenArt.IsPondWater(actor.Position) || !GardenArt.IsPondWater(actor.Position+toward);
        // While a side is held, exhaust it before trying the other one.
        var angles=sides.Holding
            ? new[]{first*.82f,first*1.45f,first*2.28f,-first*.82f,-first*1.45f,-first*2.28f}
            : new[]{first*.82f,-first*.82f,first*1.45f,-first*1.45f,first*2.28f,-first*2.28f};
        foreach (float angle in angles)
        {
            var candidate=heading.Rotated(Vector3.Up,angle);
            if (Blocked(actor,candidate*.78f) || !SafeFooting(actor,candidate*.8f,dryGoal)) continue;
            sides.Choose(angle);
            detour=candidate;
            detourTime=.88f;
            return detour;
        }
        return Vector3.Zero;
    }

    // A detour must keep the walker on real ground and out of the pond when the goal is dry.
    private bool SafeFooting(CharacterBody3D actor,Vector3 offset,bool dryGoal)
    {
        var at=actor.GlobalPosition+offset;
        var hit=actor.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.6f,at-Vector3.Up*1.2f,1,
            new Godot.Collections.Array<Rid>{actor.GetRid()}));
        if (hit.Count==0) return false;
        var floor=(Vector3)hit["position"];
        return !(GardenLandmarks && dryGoal && GardenArt.IsPondWater(floor)) && Context.Water?.Invoke(floor)!=true;
    }

    private bool ProbeBlocked(CharacterBody3D actor,Vector3 travel)
    {
        if(probeTime>0 && actor.Position.DistanceSquaredTo(probeAt)<.0144f &&
            travel.DistanceSquaredTo(probeTravel)<.0144f)return probeBlocked;
        probeTime=.11f;
        probeAt=actor.Position;
        probeTravel=travel;
        probeBlocked=Blocked(actor,travel);
        return probeBlocked;
    }

    private static bool Blocked(CharacterBody3D actor,Vector3 travel)
    {
        var at=actor.GlobalTransform;
        at.Origin+=Vector3.Up*.065f;
        using var hit=new KinematicCollision3D();
        return actor.TestMove(at,travel,hit) && hit.GetNormal().Y<.58f;
    }
}
