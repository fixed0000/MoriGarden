using Godot;
using System.Linq;
using N=System.Numerics;

namespace Mori;

// Area rules for Leisure: which ground is walkable, where destinations sit on the real terrain,
// and where a Chao looks when it watches the sea. Mori Garden keeps its original rules.
internal static class LeisureAreas
{
    internal static bool Coastal(string? area)=>area==LeisureDestinationCatalog.CoastalArea;
    internal static NavigationContext Context(string? area)=>Coastal(area) ? NavigationContext.Coast : NavigationContext.Garden;
    internal static Vector3 Ground(string area,WorldPoint p)=>Coastal(area) ? new(p.X,CoastalCove.Height(p.X,p.Z),p.Z) : new(p.X,p.Y,p.Z);
    // Leisure starts from ordinary ground: in the garden not from ledges or the mountain,
    // at the coast from the beach itself (not on a rock and not in the water).
    internal static bool OnGround(string? area,Vector3 at)=>Coastal(area)
        ? at.Y-CoastalCove.Height(at.X,at.Z)<.2f && CoastalCove.Water.Depth(new(at.X,at.Z))<.02f
        : at.Y<=.15f;
    // Straight out across the water from this point of the beach.
    internal static Vector3 SeaFocus(Vector3 from)=>new(CoastalCove.Shore(from.Z)-8,CoastalCove.SeaLevel+.15f,from.Z);
}

// These are behavioral destinations only; no signs or markers are spawned.
internal sealed class ChaoLeisure
{
    // Mori Garden geometry, unchanged (also used by the existing checks).
    internal static readonly Vector3[][] Routes=LeisureDestinationCatalog.All.Where(d=>d.Type==LeisureDestinationType.Route).Select(d=>d.Points.Select(p=>new Vector3(p.X,p.Y,p.Z)).ToArray()).ToArray();
    internal static readonly Vector3[] SkySpots=LeisureDestinationCatalog.All.Where(d=>d.Type==LeisureDestinationType.Sky).Select(d=>new Vector3(d.End.X,d.End.Y,d.End.Z)).ToArray();
    private System.Random destinationRandom;
    private readonly bool injectedRandom;
    private string? actorIdentity,currentId,recentRoute,recentSky;
    private string area="",startArea="",outcome="None",destinationArea="";
    private string habitSession="";
    private PetState? owner;
    private System.Collections.Generic.IReadOnlyList<LeisurePlaceScore> scores=System.Array.Empty<LeisurePlaceScore>();
    internal ChaoLeisure(System.Random? random=null){destinationRandom=random ?? new System.Random();injectedRandom=random!=null;}
    internal ChaoGardenObservation Observation {get;}=new();
    // An unbound executor (no area yet) behaves as in Mori Garden, as before.
    private string Zone=>area.Length==0 ? LeisureDestinationCatalog.Area : area;
    internal string AreaId=>Zone;
    internal string? CurrentDestinationId=>Observation.Active ? Zone+"/observe/"+Observation.Kind : currentId;
    internal void BindContext(PetState state,string areaId,string stableId,Node3D? world=null,double activeSeconds=double.NaN)
    {
        // Another area: forget its candidates; preferences themselves live in memory per area.
        if(area!=areaId){scores=System.Array.Empty<LeisurePlaceScore>();allowed=null;}
        owner=state;area=areaId;Observation.Bind(world,areaId,stableId,double.IsFinite(activeSeconds) ? activeSeconds : state.History.Seconds);
        steer.GardenLandmarks=!LeisureAreas.Coastal(areaId);steer.ContextOverride=LeisureAreas.Context(areaId);
        if(actorIdentity==null){actorIdentity=stableId;if(!injectedRandom){int seed=1951;foreach(char c in stableId)seed=unchecked(seed*31+c);destinationRandom=new System.Random(seed);}}
        Publish();
    }
    private void Publish()
    {if(owner!=null)owner.LeisureSelection=new(area,CurrentDestinationId,recentRoute,recentSky,outcome,scores);}
    private float delay=4+GD.Randf()*5, pause, elapsed, gait, restTime;
    private int waypoint, replans;
    private Vector3? detourPoint;
    private readonly ChaoNavigationProgress progress=new();
    internal int ReplanTotal { get; private set; }
    internal Vector3? CurrentWaypoint=>Observation.Goal ?? (Active ? goal : null);
    internal Vector3? CurrentDetour=>detourPoint;
    internal int RemainingWaypoints=>Observation.Active ? 1 : kind==LeisureDestinationType.Route ? points.Length-waypoint : kind!=null ? 1 : 0;
    internal float StallTime=>progress.StallTime;
    internal int Replans=>replans;
    private LeisureDestinationType? kind;
    private Vector3[] points=System.Array.Empty<Vector3>();
    private bool sky=>kind==LeisureDestinationType.Sky;
    private bool view=>kind==LeisureDestinationType.View;
    private Vector3 goal, look;
    private string[]? allowed;
    private readonly ChaoWander steer=new();
    private readonly ChaoRising rising=new();
    public bool Active => kind!=null || rising.Active || Observation.Active;
    internal bool CanPauseForSocial => !sky && !view && !rising.Active && !Observation.Active;
    internal bool WatchingSky => sky && pause>0;
    internal bool WatchingSea => view && pause>0;
    internal ActivityInterruptibility Interruptibility=>Observation.Active ? Observation.Watching ? ActivityInterruptibility.ShortSafe : ActivityInterruptibility.LongOptional : rising.Active || sky && pause>0 ? ActivityInterruptibility.Atomic : pause>0 ? ActivityInterruptibility.ShortSafe : ActivityInterruptibility.LongOptional;
    internal string LastFailureReason { get; private set; }="";
    // Read-only runtime counters for navigation diagnostics; never saved.
    internal int Completions { get; private set; }
    internal int Failures { get; private set; }
    internal int WaypointIndex=>kind==LeisureDestinationType.Route ? waypoint : 0;
    internal Vector3? CurrentWaypointForReport=>Active ? goal : null;
    internal bool Reconsider(CharacterBody3D actor)
    {delay=0;LastFailureReason="";return InspectTargets(actor)>0;}
    internal int InspectTargets(CharacterBody3D actor)
    {
        allowed=Reachability(actor,Zone);
        if(owner!=null){scores=ChaoLeisurePreferenceScorer.Candidates(owner.History,area,allowed,recentRoute,recentSky);Publish();}
        return allowed.Length+(owner!=null && ChaoObservationPolicy.Probability(owner)>0 ? Observation.Targets(actor).Count : 0);
    }
    private static bool Supported(CharacterBody3D actor,Vector3 at)
    {
        var hit=actor.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.6f,at-Vector3.Up*.3f,1));
        return hit.Count>0 && ((Vector3)hit["normal"]).Y>.7f && Mathf.Abs(((Vector3)hit["position"]).Y-at.Y)<.13f;
    }
    // A destination is offered only when every waypoint has footing AND the walk from here to the
    // first waypoint and between consecutive waypoints is passable (directly or with one
    // safe detour point) under the area's own ground rules. Results are cached briefly per walker.
    private static readonly System.Collections.Generic.Dictionary<ulong,(ulong Tick,Vector3 At,string Area,string[] Ids)> reachability=new();
    internal static void ForgetReachability()=>reachability.Clear();
    private static string[] Reachability(CharacterBody3D actor,string zone)
    {
        ulong now=Time.GetTicksMsec(),id=actor.GetInstanceId();
        if(reachability.TryGetValue(id,out var cached) && cached.Area==zone && now-cached.Tick<8000 && cached.At.DistanceTo(actor.Position)<2.5f)return cached.Ids;
        var context=LeisureAreas.Context(zone);
        var ids=LeisureDestinationCatalog.For(zone).Where(d=>
        {
            var at=d.Points.Select(p=>LeisureAreas.Ground(zone,p)).ToArray();
            return at.All(p=>Supported(actor,p)) && Passable(actor,at,context);
        }).Select(d=>d.Id).ToArray();
        reachability[id]=(now,actor.Position,zone,ids);
        return ids;
    }
    private static bool Passable(CharacterBody3D actor,Vector3[] points,NavigationContext context)
    {
        var from=actor.Position;
        foreach(var to in points)
        {
            if(ChaoGroundNavigation.CheckSegment(actor,from,to,context)!=GroundRejection.None &&
                ChaoGroundNavigation.FindDetour(actor,from,to,context)==null)return false;
            from=to;
        }
        return true;
    }
    internal static int AvailableTargets(CharacterBody3D actor,string zone=LeisureDestinationCatalog.Area)=>Reachability(actor,zone).Length;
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
        // Only a finished outing in the area it began in counts as a pleasant experience of that place.
        var destination=LeisureDestinationCatalog.Find(currentId);
        bool valid=destination!=null && startArea==area && destination.Area==area;
        if(valid)
        {
            ChaoLeisurePreferenceScorer.RecordSuccess(state.History,area,currentId!);
            state.ActivityHabits.Credit(ChaoActivity.Leisure,state.History.Seconds,habitSession);
            if(destination!.Type==LeisureDestinationType.Route)recentRoute=currentId;else recentSky=currentId;
            Completions++;
        }
        Cleanup(art);outcome=valid ? "Succeeded" : "Interrupted: no garden context";Publish();
    }
    private void Cleanup(Node3D art)
    {
        if (Active) { ImportedChao.MovePose(art,0,false,false,false,false,false,false); ImportedChao.CloseEyes(art,false); }
        Observation.Cancel(art);rising.Cancel(); kind=null; points=System.Array.Empty<Vector3>(); destinationArea=""; currentId=null;pause=elapsed=restTime=0; delay=7;
        detourPoint=null;replans=0;progress.Reset();steer.ClearRoute();
        habitSession="";
    }
    private void Begin(LeisureDestinationType type,string destinationZone,Vector3[] at,string? id)
    {
        kind=type;destinationArea=destinationZone;points=at;waypoint=0;goal=points[0];pause=elapsed=restTime=0;detourPoint=null;replans=0;progress.Reset();steer.ClearRoute();
        habitSession=System.Guid.NewGuid().ToString("N");currentId=id;startArea=area;LastFailureReason="";Publish();
    }
    internal void Begin(LeisureDestination destination)=>Begin(destination.Type,destination.Area,destination.Points.Select(p=>LeisureAreas.Ground(destination.Area,p)).ToArray(),destination.Id);
    // Mori Garden entry points kept for the existing callers and checks.
    internal void BeginSky(Vector3 target)
    {
        var known=LeisureDestinationCatalog.All.FirstOrDefault(d=>d.Type==LeisureDestinationType.Sky && new Vector3(d.End.X,d.End.Y,d.End.Z)==target);
        Begin(LeisureDestinationType.Sky,LeisureDestinationCatalog.Area,new[]{target},known?.Id);
    }
    internal void BeginRoute(int index)=>Begin(LeisureDestinationCatalog.All.First(d=>d.Type==LeisureDestinationType.Route && d.Index==index%Routes.Length));

    private static float Flat(Vector3 v){v.Y=0;return v.Length();}
    internal object Diagnostic()=>new{active=Active,destination=CurrentDestinationId ?? "none",waypoint=CurrentWaypoint is Vector3 w ? $"{w.X:F1}, {w.Z:F1}" : "none",
        remainingWaypoints=RemainingWaypoints,detour=detourPoint is Vector3 d ? $"{d.X:F1}, {d.Z:F1}" : "none",stallTime=System.MathF.Round(StallTime,2),replans,
        observation=new{Observation.Active,Observation.Kind,Observation.Phase,Observation.Completed,Observation.Cancelled,Observation.CooldownRemaining,Observation.LastReason},
        totalReplans=ReplanTotal,completed=Completions,safeCancels=Failures,lastFailure=LastFailureReason.Length>0 ? LastFailureReason : "none",outcome};
    // A calm sit looking out to sea: personality sets how long (carefree Chao linger, energetic ones get up sooner).
    private static float ViewDuration(PetState state)=>Mathf.Clamp(10+3*(state.Personality?.Carefree ?? 0)/100f-3*(state.Personality?.Energetic ?? 0)/100f+GD.Randf()*2-1,6,14);
    private void ViewPose(CharacterBody3D actor,Node3D art,float dt)
    {
        restTime+=dt;
        var toward=look-actor.Position;toward.Y=0;
        if(toward.LengthSquared()>.01f)actor.Rotation=new(0,Mathf.LerpAngle(actor.Rotation.Y,Mathf.Atan2(toward.X,toward.Z),1-Mathf.Exp(-4*dt)),0);
        // Turn to the water first, then sit down (existing sitting pose, eyes open).
        if(restTime<.9f || art is not ImportedChao model)ImportedChao.MovePose(art,0,false,false,false,false,false,false);
        else ImportedChao.MeditationPose(model,restTime,false);
        ImportedChao.Attend(art,look+actor.Basis.X*(Mathf.Sin(restTime*.45f)*1.6f),55);
    }
    public bool Step(CharacterBody3D actor,Node3D art,PetState state,ChaoMotion motion,float dt,bool canStart)
    {
        // A destination belongs to one area: never continue it in another one.
        bool foreign=owner!=null && (!LeisureDestinationCatalog.HasArea(area) || kind!=null && destinationArea!=area);
        if ((!canStart || motion.IsSwimmingAt(actor.Position) || motion.Airborne || motion.Recovering || foreign) && Active)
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
            if (delay>0 || !LeisureAreas.OnGround(Zone,actor.Position) || motion.IsSwimmingAt(actor.Position)) return false;
            if(Observation.MaybeBegin(actor,art,state)){outcome="Observing "+Observation.Kind;Publish();return true;}
            var available=allowed ?? Reachability(actor,Zone);
            scores=ChaoLeisurePreferenceScorer.Candidates(state.History,area,available,recentRoute,recentSky);
            var choice=ChaoLeisurePreferenceScorer.Choose(scores,destinationRandom);Publish();
            if(choice==null)return false;
            Begin(LeisureDestinationCatalog.Find(choice.Id)!);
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
            else if (view) ViewPose(actor,art,dt);
            else ImportedChao.MovePose(art,0,false,false,false,false,false,false);
            if (pause<=0)
            {
                if (sky) { rising.Begin(art); return true; }
                if (view || ++waypoint>=points.Length) { Complete(actor,art,state); ImportedChao.PauseAfterAction(art); return true; }
                goal=points[waypoint]; detourPoint=null; replans=0; progress.Reset();
            }
            return true;
        }
        // Arrival is judged only at the real waypoint; a detour point is an intermediate aim.
        if (detourPoint is Vector3 via && Flat(via-actor.Position)<ChaoWander.DetourArrival) detourPoint=null;
        float distance=Flat(goal-actor.Position);
        if (distance<.24f)
        {
            pause=sky ? 24 : view ? ViewDuration(state) : 1.3f+GD.Randf()*1.4f;
            if (view) { look=LeisureAreas.SeaFocus(actor.Position); restTime=0; }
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
            detourPoint=ChaoWander.Replan(actor,actor.Position,goal,LeisureAreas.Context(Zone),steer.DetourSide);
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
