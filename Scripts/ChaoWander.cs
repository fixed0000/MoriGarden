using System;
using System.Collections.Generic;
using Godot;
using N=System.Numerics;

namespace Mori;

internal enum WanderStatus { Idle, Moving, Arrived, Failed }
internal readonly record struct WanderPick(Vector3 Goal,bool Found,string Note);

// Ordinary ground walking shared by Mori and the garden residents, plus the local
// obstacle steering reused by other executors. Route state is runtime-only.
internal sealed class ChaoWander
{
    internal const int ReplanLimit=2, LegacyFallbackAfter=3;
    internal const float ArrivalRadius=.5f, DetourArrival=.45f;
    private Vector3 detour;
    private float detourTime;
    private float bedSide;
    internal bool GardenLandmarks { get; set; }=true;
    // Set by executors that walk under another area's rules (Coastal Cove Leisure).
    internal NavigationContext? ContextOverride { get; set; }
    internal NavigationContext Context => ContextOverride ?? (GardenLandmarks ? NavigationContext.Garden : NavigationContext.Open);

    private readonly DetourSideMemory sides=new();
    private readonly ChaoNavigationProgress progress=new();
    private readonly ProblemGoalMemory problems=new();
    private readonly List<Vector3> route=new(3);
    private Vector3 routedGoal=new(float.NaN,0,0);
    private bool arrived;
    private int replans, emptyPicks;
    private float clock;

    // Read-only diagnostics.
    internal int ReachedCount { get; private set; }
    internal int SafeCancelCount { get; private set; }
    internal int ReplanTotal { get; private set; }
    internal int DetoursChosen { get; private set; }
    internal string LastFailure { get; private set; }="";
    internal string LastPick { get; private set; }="";
    internal Vector3? CurrentGoal => float.IsNaN(routedGoal.X) ? null : routedGoal;
    internal Vector3? CurrentWaypoint => route.Count>0 ? route[0] : null;
    internal int RemainingWaypoints => route.Count;
    internal int Replans => replans;
    internal float StallTime => progress.StallTime;
    internal float DetourSide => sides.Side;
    internal bool DetourActive => detourTime>0;
    internal object Diagnostic(string owner,float blockedTime) => new
    {
        owner, target=CurrentGoal is Vector3 g ? Fmt(g) : "none", waypoint=CurrentWaypoint is Vector3 w ? Fmt(w) : "none",
        remainingWaypoints=RemainingWaypoints, replans=Replans, detour=DetourActive, detourSide=sides.Side<0 ? "left" : sides.Side>0 ? "right" : "none",
        blockedTime=MathF.Round(blockedTime,2), stallTime=MathF.Round(StallTime,2), lastFailure=LastFailure.Length>0 ? LastFailure : "none",
        lastPick=LastPick, reached=ReachedCount, safeCancels=SafeCancelCount, totalReplans=ReplanTotal,
    };
    private static string Fmt(Vector3 v) => $"{v.X:F1}, {v.Z:F1}";
    private static float Flat(Vector3 v) { v.Y=0; return v.Length(); }
    private static N.Vector2 Map(Vector3 v) => new(v.X,v.Z);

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
            var fromBed=candidate-ChaoRest.Bed; fromBed.Y=0;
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
            var fromBed=candidate-ChaoRest.Bed; fromBed.Y=0;
            float distance=Flat(candidate-actor.Position);
            if ((GardenLandmarks && actor.Position.Y<.22f && fromBed.Length()<2.05f) ||
                (GardenLandmarks && GardenArt.IsPondWater(candidate) && !inWater) ||
                distance<.6f || problems.IsProblem(Map(candidate),clock)) { rejected++; continue; }
            var probe=ChaoGroundNavigation.CheckPoint(actor,candidate,context,actor.Position.Y,.6f,drop:1.1f);
            if (!probe.Ok) { rejected++; continue; }
            Vector3? via=null;
            if (ChaoGroundNavigation.CheckSegment(actor,actor.Position,probe.Floor,context,inWater)!=GroundRejection.None)
            {
                via=ChaoGroundNavigation.FindDetour(actor,actor.Position,probe.Floor,context);
                if (via==null) { rejected++; continue; }
            }
            points.Add(probe.Floor);distances.Add(distance);vias.Add(via);
        }
        // Standing on a raised rock or ledge (e.g. after gliding down from the summit): when no
        // goal exists at this height, choose ground below and step off; ChaoMotion jumps down.
        if (points.Count==0 && actor.Position.Y>.5f)
            for (int i=0;i<12;i++)
            {
                var heading=Vector3.Back.Rotated(Vector3.Up,random()*Mathf.Tau);
                var candidate=center+heading*Mathf.Lerp(radius*.38f,radius,random());
                if (adjust!=null) candidate=adjust(candidate);
                candidate.Y=actor.Position.Y;
                // Rocks in the pond may only have water below: dropping into the pond is safe, every
                // Chao then swims or paddles to the outlet.
                var probe=ChaoGroundNavigation.CheckPoint(actor,candidate,NavigationContext.Open,actor.Position.Y,.3f,drop:actor.Position.Y+.6f);
                if (!probe.Ok || probe.Floor.Y>actor.Position.Y-.4f) continue;
                points.Add(probe.Floor);distances.Add(Flat(candidate-actor.Position));vias.Add(null);
            }
        int index=ChaoWanderChoice.Choose(distances,radius,random);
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
        routedGoal=points[index];arrived=false;
        if (vias[index] is Vector3 v) { route.Add(v); DetoursChosen++; }
        route.Add(points[index]);
        LastPick=$"{points.Count}/12 safe, {(vias[index]!=null ? "detour" : "direct")}";
        return new(points[index],true,LastPick);
    }

    // Point to steer toward for `goal`: a pending detour point, then the goal itself.
    // A goal that did not come from Pick gets the same path check once; an impassable
    // one is reported as Failed by the next Track so the owner chooses again.
    internal Vector3 Next(CharacterBody3D actor,Vector3 goal)
    {
        var at=actor.Position;
        if (float.IsNaN(routedGoal.X) || Flat(goal-routedGoal)>.05f)
        {
            ClearRoute();routedGoal=goal;
            if (Flat(goal-at)>ArrivalRadius)
            {
                bool inWater=GardenLandmarks && GardenArt.IsPondWater(at);
                if (ChaoGroundNavigation.CheckSegment(actor,at,goal,Context,inWater)!=GroundRejection.None)
                {
                    var via=ChaoGroundNavigation.FindDetour(actor,at,goal,Context);
                    if (via is Vector3 v) { route.Add(v); DetoursChosen++; }
                    else planFailed=true;
                }
            }
            else arrived=true; // "stay here" goal: nothing to walk, nothing to count
            route.Add(goal);
        }
        while (route.Count>1 && Flat(route[0]-at)<DetourArrival) route.RemoveAt(0);
        return route.Count>0 ? route[0] : goal;
    }
    private bool planFailed;

    // Progress of the current ordinary walk. Failed: the goal was remembered as a short-lived
    // problem and the route released, so the owner should choose a new goal.
    internal WanderStatus Track(CharacterBody3D actor,Vector3 steeringToward,bool intent,float dt)
    {
        clock+=dt;
        if (float.IsNaN(routedGoal.X)) return WanderStatus.Idle;
        if (arrived) return WanderStatus.Arrived;
        if (planFailed) { Fail("no passable path to goal"); return WanderStatus.Failed; }
        if (Flat(routedGoal-actor.Position)<ArrivalRadius)
        { arrived=true;ReachedCount++;route.Clear();progress.Reset();sides.Reset();return WanderStatus.Arrived; }
        var state=progress.Update(Map(actor.Position),actor.Rotation.Y,Map(steeringToward),intent,dt);
        bool oscillating=sides.Exhausted;
        if (state==NavigationProgressState.Moving && !oscillating) return WanderStatus.Moving;
        if (state==NavigationProgressState.Idle) return WanderStatus.Idle;
        if (replans<ReplanLimit)
        {
            replans++;ReplanTotal++;
            var via=Replan(actor,actor.Position,routedGoal,Context,sides.Side);
            route.Clear();if (via is Vector3 v) { route.Add(v); DetoursChosen++; } route.Add(routedGoal);
            progress.Reset();sides.Reset();detourTime=0;
            return WanderStatus.Moving;
        }
        Fail(oscillating ? "detour oscillation" : state==NavigationProgressState.Stalled ? "no movement" : "no route progress");
        return WanderStatus.Failed;
    }

    // New local aim after a lack of progress: around static geometry when it blocks the
    // way, otherwise a short side step past whoever (another Chao) is standing in it.
    internal static Vector3? Replan(CharacterBody3D actor,Vector3 from,Vector3 goal,NavigationContext context,float side)
    {
        bool staticClear=ChaoGroundNavigation.CheckSegment(actor,from,goal,context)==GroundRejection.None;
        return staticClear ? ChaoGroundNavigation.SideStep(actor,goal,context,side)
            : ChaoGroundNavigation.FindDetour(actor,from,goal,context,side);
    }

    // The physical executor reported a blocked body (ChaoMotion.BlockedTime).
    internal void ReportBlocked() { if (!float.IsNaN(routedGoal.X) && !arrived) Fail("blocked"); }

    internal void Fail(string reason)
    {
        if (!float.IsNaN(routedGoal.X)) problems.Add(Map(routedGoal),clock);
        LastFailure=reason;SafeCancelCount++;ClearRoute();
    }

    // Releases runtime route state (pickup, zone change, rebind or a new goal).
    internal void ClearRoute()
    {
        route.Clear();routedGoal=new(float.NaN,0,0);arrived=false;replans=0;planFailed=false;
        progress.Reset();sides.Reset();detourTime=0;bedSide=0;
    }

    internal void ForgetProblems() => problems.Clear();

    public Vector3 Steer(CharacterBody3D actor,Vector3 toward,float dt)
    {
        sides.Tick(dt);
        if (toward.LengthSquared()<.05f) return toward;
        detourTime=Mathf.Max(0,detourTime-dt);
        if (detourTime>0 && !Blocked(actor,detour*.62f)) return detour;
        var bed=actor.Position-ChaoRest.Bed; bed.Y=0;
        var goal=actor.Position+toward-ChaoRest.Bed; goal.Y=0;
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
        if (!Blocked(actor,heading*Mathf.Min(.75f,toward.Length())))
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
        return !(GardenLandmarks && dryGoal && GardenArt.IsPondWater((Vector3)hit["position"]));
    }

    private static bool Blocked(CharacterBody3D actor,Vector3 travel)
    {
        var at=actor.GlobalTransform;
        at.Origin+=Vector3.Up*.065f;
        var hit=new KinematicCollision3D();
        return actor.TestMove(at,travel,hit) && hit.GetNormal().Y<.58f;
    }
}
