using Godot;
using System.Linq;
using N=System.Numerics;

namespace Mori;

// These are behavioral destinations only; no signs or markers are spawned.
internal sealed class ChaoLeisure
{
    internal static readonly Vector3[][] Routes=LeisureDestinationCatalog.All.Where(d=>d.Type==LeisureDestinationType.Route).Select(d=>d.Points.Select(p=>new Vector3(p.X,p.Y,p.Z)).ToArray()).ToArray();
    internal static readonly Vector3[] SkySpots=LeisureDestinationCatalog.All.Where(d=>d.Type==LeisureDestinationType.Sky).Select(d=>new Vector3(d.End.X,d.End.Y,d.End.Z)).ToArray();
    private System.Random destinationRandom;
    private readonly bool injectedRandom;
    private string? actorIdentity,currentId,recentRoute,recentSky;
    private string area="",startArea="",outcome="None";
    private string habitSession="";
    private PetState? owner;
    private System.Collections.Generic.IReadOnlyList<LeisurePlaceScore> scores=System.Array.Empty<LeisurePlaceScore>();
    internal ChaoLeisure(System.Random? random=null){destinationRandom=random ?? new System.Random();injectedRandom=random!=null;}
    internal ChaoGardenObservation Observation {get;}=new();
    internal string? CurrentDestinationId=>Observation.Active ? "garden/observe/"+Observation.Kind : currentId;
    internal void BindContext(PetState state,string areaId,string stableId,Node3D? world=null,double activeSeconds=double.NaN)
    {
        if(area!=areaId)scores=System.Array.Empty<LeisurePlaceScore>();
        owner=state;area=areaId;Observation.Bind(world,areaId,stableId,double.IsFinite(activeSeconds) ? activeSeconds : state.History.Seconds);
        if(actorIdentity==null){actorIdentity=stableId;if(!injectedRandom){int seed=1951;foreach(char c in stableId)seed=unchecked(seed*31+c);destinationRandom=new System.Random(seed);}}
        Publish();
    }
    private void Publish()
    {if(owner!=null)owner.LeisureSelection=new(area,CurrentDestinationId,recentRoute,recentSky,outcome,scores);}
    private float delay=4+GD.Randf()*5, pause, elapsed, gait;
    private int route=-1, waypoint, replans;
    private Vector3? detourPoint;
    private readonly ChaoNavigationProgress progress=new();
    internal int ReplanTotal { get; private set; }
    internal Vector3? CurrentWaypoint=>Observation.Goal ?? (Active ? goal : null);
    internal Vector3? CurrentDetour=>detourPoint;
    internal int RemainingWaypoints=>Observation.Active ? 1 : route>=0 ? Routes[route].Length-waypoint : sky ? 1 : 0;
    internal float StallTime=>progress.StallTime;
    internal int Replans=>replans;
    private bool sky;
    private Vector3 goal;
    private int[]? allowedRoutes;
    private Vector3[]? allowedSpots;
    private readonly ChaoWander steer=new();
    private readonly ChaoRising rising=new();
    public bool Active => route>=0 || sky || rising.Active || Observation.Active;
    internal bool CanPauseForSocial => !sky && !rising.Active && !Observation.Active;
    internal bool WatchingSky => sky && pause>0;
    internal ActivityInterruptibility Interruptibility=>Observation.Active ? Observation.Watching ? ActivityInterruptibility.ShortSafe : ActivityInterruptibility.LongOptional : rising.Active || sky && pause>0 ? ActivityInterruptibility.Atomic : pause>0 ? ActivityInterruptibility.ShortSafe : ActivityInterruptibility.LongOptional;
    internal string LastFailureReason { get; private set; }="";
    // Read-only runtime counters for navigation diagnostics; never saved.
    internal int Completions { get; private set; }
    internal int Failures { get; private set; }
    internal int WaypointIndex=>route>=0 ? waypoint : 0;
    internal Vector3? CurrentWaypointForReport=>Active ? goal : null;
    internal bool Reconsider(CharacterBody3D actor)
    {delay=0;LastFailureReason="";return InspectTargets(actor)>0;}
    internal int InspectTargets(CharacterBody3D actor)
    {
        (allowedRoutes,allowedSpots)=Reachability(actor);
        if(owner!=null){scores=ChaoLeisurePreferenceScorer.Candidates(owner.History,area,LeisureDestinationCatalog.All.Where(d=>d.Type==LeisureDestinationType.Route ? allowedRoutes.Contains(d.Index) : allowedSpots.Contains(new Vector3(d.End.X,d.End.Y,d.End.Z))).Select(d=>d.Id),recentRoute,recentSky);Publish();}
        return allowedRoutes.Length+allowedSpots.Length+(owner!=null && ChaoObservationPolicy.Probability(owner)>0 ? Observation.Targets(actor).Count : 0);
    }
    private static bool Supported(CharacterBody3D actor,Vector3 at)
    {
        var hit=actor.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.6f,at-Vector3.Up*.3f,1));
        return hit.Count>0 && ((Vector3)hit["normal"]).Y>.7f && Mathf.Abs(((Vector3)hit["position"]).Y-at.Y)<.13f;
    }
    // A route is offered only when every waypoint has footing AND the walk from here to the
    // first waypoint and between consecutive waypoints is passable (directly or with one
    // safe detour point). Results are cached briefly per walker; geometry rarely changes.
    private static readonly System.Collections.Generic.Dictionary<ulong,(ulong Tick,Vector3 At,int[] Routes,Vector3[] Spots)> reachability=new();
    internal static void ForgetReachability()=>reachability.Clear();
    private static (int[] Routes,Vector3[] Spots) Reachability(CharacterBody3D actor)
    {
        ulong now=Time.GetTicksMsec(),id=actor.GetInstanceId();
        if(reachability.TryGetValue(id,out var cached) && now-cached.Tick<8000 && cached.At.DistanceTo(actor.Position)<2.5f)return (cached.Routes,cached.Spots);
        var routes=Enumerable.Range(0,Routes.Length).Where(i=>Routes[i].All(p=>Supported(actor,p)) && Passable(actor,Routes[i])).ToArray();
        var spots=SkySpots.Where(p=>Supported(actor,p) && Passable(actor,new[]{p})).ToArray();
        reachability[id]=(now,actor.Position,routes,spots);
        return (routes,spots);
    }
    private static bool Passable(CharacterBody3D actor,Vector3[] points)
    {
        var from=actor.Position;
        foreach(var to in points)
        {
            if(ChaoGroundNavigation.CheckSegment(actor,from,to,NavigationContext.Garden)!=GroundRejection.None &&
                ChaoGroundNavigation.FindDetour(actor,from,to,NavigationContext.Garden)==null)return false;
            from=to;
        }
        return true;
    }
    private static int[] ReachableRoutes(CharacterBody3D actor)=>Reachability(actor).Routes;
    internal static int AvailableTargets(CharacterBody3D actor){var r=Reachability(actor);return r.Routes.Length+r.Spots.Length;}
    public void Cancel(Node3D art,string reason="Interrupted")
    {
        bool active=Active;Cleanup(art);
        if(active)outcome=LastFailureReason.Length>0 ? "Failed: "+LastFailureReason : reason;
        if(active && LastFailureReason.Length>0)Failures++;
        Publish();
    }
    private void Complete(CharacterBody3D actor,Node3D art,PetState state)
    {
        if(!Active)return;
        if(!Supported(actor,goal)){LastFailureReason="Leisure destination unavailable";Cancel(art);return;}
        bool valid=currentId!=null && startArea==area && area==LeisureDestinationCatalog.Area;
        if(valid)
        {
            ChaoLeisurePreferenceScorer.RecordSuccess(state.History,area,currentId!);
            state.ActivityHabits.Credit(ChaoActivity.Leisure,state.History.Seconds,habitSession);
            if(sky)recentSky=currentId;else recentRoute=currentId;
            Completions++;
        }
        Cleanup(art);outcome=valid ? "Succeeded" : "Interrupted: no garden context";Publish();
    }
    private void Cleanup(Node3D art)
    {
        if (Active) { ImportedChao.MovePose(art,0,false,false,false,false,false,false); ImportedChao.CloseEyes(art,false); }
        Observation.Cancel(art);rising.Cancel(); route=-1; sky=false; currentId=null;pause=elapsed=0; delay=7;
        detourPoint=null;replans=0;progress.Reset();steer.ClearRoute();
        habitSession="";
    }
    internal void BeginSky(Vector3 target) { sky=true; route=-1; goal=target; pause=elapsed=0;detourPoint=null;replans=0;progress.Reset();habitSession=System.Guid.NewGuid().ToString("N");
        currentId=LeisureDestinationCatalog.All.FirstOrDefault(d=>d.Type==LeisureDestinationType.Sky && new Vector3(d.End.X,d.End.Y,d.End.Z)==target)?.Id;startArea=area;LastFailureReason="";Publish(); }
    internal void BeginRoute(int index) { route=index%Routes.Length; sky=false; waypoint=0; goal=Routes[route][0]; pause=elapsed=0;detourPoint=null;replans=0;progress.Reset();habitSession=System.Guid.NewGuid().ToString("N");
        currentId=LeisureDestinationCatalog.All.First(d=>d.Type==LeisureDestinationType.Route && d.Index==route).Id;startArea=area;LastFailureReason="";Publish(); }

    private static float Flat(Vector3 v){v.Y=0;return v.Length();}
    internal object Diagnostic()=>new{active=Active,destination=CurrentDestinationId ?? "none",waypoint=CurrentWaypoint is Vector3 w ? $"{w.X:F1}, {w.Z:F1}" : "none",
        remainingWaypoints=RemainingWaypoints,detour=detourPoint is Vector3 d ? $"{d.X:F1}, {d.Z:F1}" : "none",stallTime=System.MathF.Round(StallTime,2),replans,
        observation=new{Observation.Active,Observation.Kind,Observation.Phase,Observation.Completed,Observation.Cancelled,Observation.CooldownRemaining,Observation.LastReason},
        totalReplans=ReplanTotal,completed=Completions,safeCancels=Failures,lastFailure=LastFailureReason.Length>0 ? LastFailureReason : "none",outcome};
    public bool Step(CharacterBody3D actor,Node3D art,PetState state,ChaoMotion motion,float dt,bool canStart)
    {
        if ((!canStart || motion.IsSwimmingAt(actor.Position) || motion.Airborne || motion.Recovering || owner!=null && area!=LeisureDestinationCatalog.Area) && Active)
        { Cancel(art);return false; }
        if(Observation.Active)
        {
            int before=Observation.Completed;
            Observation.Step(actor,art,state,motion,dt);
            if(!Observation.Active){if(Observation.Completed>before){Completions++;outcome="Observation succeeded (no learning credit)";}else outcome="Observation cancelled: "+Observation.LastReason;delay=7;Publish();}
            return true;
        }
        if (rising.Active)
        {
            rising.Step(art,dt);
            if (!rising.Active) { Complete(actor,art,state); ImportedChao.PauseAfterAction(art); }
            return true;
        }
        if (!canStart || motion.IsSwimmingAt(actor.Position))
        {
            if (Active) Cancel(art);
            return false;
        }
        if (!Active)
        {
            delay-=dt;
            if (delay>0 || actor.Position.Y>.15f || motion.IsSwimmingAt(actor.Position)) return false;
            if(Observation.MaybeBegin(actor,art,state)){outcome="Observing "+Observation.Kind;Publish();return true;}
            var routes=allowedRoutes ?? ReachableRoutes(actor);
            var spots=allowedSpots ?? Reachability(actor).Spots;
            var available=LeisureDestinationCatalog.All.Where(d=>d.Type==LeisureDestinationType.Route ? routes.Contains(d.Index) : spots.Contains(new Vector3(d.End.X,d.End.Y,d.End.Z))).Select(d=>d.Id);
            scores=ChaoLeisurePreferenceScorer.Candidates(state.History,area,available,recentRoute,recentSky);
            var choice=ChaoLeisurePreferenceScorer.Choose(scores,destinationRandom);Publish();
            if(choice==null)return false;
            var destination=LeisureDestinationCatalog.Find(choice.Id)!;
            if(destination.Type==LeisureDestinationType.Sky)BeginSky(SkySpots[destination.Index]);else BeginRoute(destination.Index);
        }
        elapsed+=dt;
        if (elapsed>300) { LastFailureReason="Leisure route timed out";Cancel(art); return false; }
        if (pause>0)
        {
            pause-=dt;
            if (sky)
            {
                float lying=24-pause;
                ImportedChao.CloudPose(art,lying,Mathf.Min(lying/1.3f,1));
            }
            else ImportedChao.MovePose(art,0,false,false,false,false,false,false);
            if (pause<=0)
            {
                if (sky) { rising.Begin(art); return true; }
                if (++waypoint>=Routes[route].Length) { Complete(actor,art,state); ImportedChao.PauseAfterAction(art); return true; }
                goal=Routes[route][waypoint]; detourPoint=null; replans=0; progress.Reset();
            }
            return true;
        }
        // Arrival is judged only at the real waypoint; a detour point is an intermediate aim.
        if (detourPoint is Vector3 via && Flat(via-actor.Position)<ChaoWander.DetourArrival) detourPoint=null;
        float distance=Flat(goal-actor.Position);
        if (distance<.24f)
        {
            pause=sky ? 24 : 1.3f+GD.Randf()*1.4f;
            detourPoint=null; replans=0; progress.Reset();
            return true;
        }
        var aim=detourPoint ?? goal;
        // Progress is measured toward the current aim, so a correct detour that briefly
        // increases the distance to the waypoint is not mistaken for being stuck.
        var navigation=progress.Update(new N.Vector2(actor.Position.X,actor.Position.Z),actor.Rotation.Y,new N.Vector2(aim.X,aim.Z),true,dt);
        if (navigation is NavigationProgressState.Stalled or NavigationProgressState.NoRouteProgress)
        {
            if (replans>=ChaoWander.ReplanLimit) { LastFailureReason="Leisure route blocked";Cancel(art); delay=1.5f; return false; }
            replans++; ReplanTotal++;
            detourPoint=ChaoWander.Replan(actor,actor.Position,goal,NavigationContext.Garden,steer.DetourSide);
            progress.Reset(); steer.ClearRoute();
            aim=detourPoint ?? goal;
        }
        var delta=aim-actor.Position; delta.Y=0;
        var heading=steer.Steer(actor,delta,dt);
        heading=ChaoMotion.AvoidNeighbors(actor,heading);
        bool moved=motion.Step(actor,heading,state,false,false,dt,false,out _);
        gait+=dt*Mathf.Clamp(motion.GroundSpeed*9,4,19);
        ImportedChao.MovePose(art,gait,moved,false,false,false,motion.Airborne,motion.Flying);
        return true;
    }
}
