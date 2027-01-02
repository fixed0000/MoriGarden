using Godot;
using System.Linq;
using N=System.Numerics;

namespace Mori;

// Area rules for Leisure: which ground is walkable, where destinations sit on the real terrain,
// and where a Tamagochi looks when it watches the sea. Mori Garden keeps its original rules.
internal static class LeisureAreas
{
    internal static bool Coastal(string? area)=>area==LeisureDestinationCatalog.CoastalArea;
    // Mori Garden with its pond, trees and landmarks.
    internal static bool Landmarks(string? area)=>!Coastal(area) && area is not (WorldCatalog.Isle or WorldCatalog.Village);
    internal static NavigationContext Context(string? area)=>Coastal(area) ? NavigationContext.Coast : NavigationContext.Garden;
    internal static Vector3 Ground(string area,WorldPoint p)=>Coastal(area) ? new(p.X,CoastalCove.Height(p.X,p.Z),p.Z) : area==WorldCatalog.Village ? VillagePlan.On(p.X,p.Z) : new(p.X,p.Y,p.Z);
    // Leisure starts from ordinary ground: in the garden not from ledges or the mountain,
    // at the coast from the beach itself (not on a rock and not in the water).
    internal static bool OnGround(string? area,Vector3 at)=>Coastal(area)
        ? at.Y-CoastalCove.Height(at.X,at.Z)<.2f && CoastalCove.Water.Depth(new(at.X,at.Z))<.02f
        : area==WorldCatalog.Village ? Mathf.Abs(at.Y-VillagePlan.Floor(at.X,at.Z,at.Y))<.15f : at.Y<=.15f;
    // Straight out across the water from this point of the beach.
    internal static Vector3 SeaFocus(Vector3 from)=>MarbleIsle.Here ? MarbleIsle.SeaFocus(from) : VillagePlan.Here ? VillagePlan.Look(from) : new(CoastalCove.Shore(from.Z)-8,CoastalCove.SeaLevel+.15f,from.Z);
}

// These are behavioral destinations only; no signs or markers are spawned.
internal sealed class TamagochiLeisure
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
    internal TamagochiLeisure(System.Random? random=null,float? initialDelay=null)
    {delay=initialDelay ?? (4+GD.Randf()*5);destinationRandom=random ?? new System.Random();injectedRandom=random!=null;}
    internal TamagochiGardenObservation Observation {get;}=new();
    // G.4: singing, the other short branch of leisure (only for a Tamagochi that learned it).
    internal TamagochiSinging Singing {get;}=new();
    // G.5: drawing, the third short branch (only for a Tamagochi that learned it).
    internal TamagochiDrawing Drawing {get;}=new();
    // G.6: dancing, the fourth short branch (only for a Pet that learned it).
    internal TamagochiDancing Dancing {get;}=new();
    // What the Pet thinks of the weather, the fifth short branch.
    internal TamagochiWeatherPlay Weather {get;}=new();
    internal TamagochiPastime Pastime {get;}=new();
    internal Vector3? PlayerAt {get;set;}
    // A shared activity takes this Pet: its own autonomy frame rests meanwhile, so whatever it was watching
    // from a reserved place ends here at once.
    internal TamagochiDanceWatcher? DanceWatcher;
    internal void YieldToShared(Node3D art)=>DanceWatcher?.Cancel(art);
    // An unbound executor (no area yet) behaves as in Mori Garden, as before.
    private string Zone=>area.Length==0 ? LeisureDestinationCatalog.Area : area;
    internal string AreaId=>Zone;
    internal string? CurrentDestinationId=>Pastime.Active ? Zone+"/pastime" : Weather.Active ? Zone+"/weather" : Dancing.Active ? Zone+"/dance" : Drawing.Active ? Zone+"/draw" : Singing.Active ? Zone+"/sing" : Observation.Active ? Zone+"/observe/"+Observation.Kind : currentId;
    internal void BindContext(PetState state,string areaId,string stableId,Node3D? world=null,double activeSeconds=double.NaN)
    {
        // Another area: forget its candidates; preferences themselves live in memory per area.
        if(area!=areaId){scores=System.Array.Empty<LeisurePlaceScore>();allowed=null;}
        owner=state;area=areaId;Observation.Bind(world,areaId,stableId,double.IsFinite(activeSeconds) ? activeSeconds : state.History.Seconds);
        Weather.Bind(world,areaId,stableId,double.IsFinite(activeSeconds) ? activeSeconds : state.History.Seconds);Pastime.Bind(world,areaId,stableId,double.IsFinite(activeSeconds) ? activeSeconds : state.History.Seconds);
        Singing.Bind(stableId,state.History.Seconds);
        Drawing.Bind(stableId,areaId,state.History.Seconds);
        Dancing.Bind(stableId,areaId,state.History.Seconds);
        steer.GardenLandmarks=LeisureAreas.Landmarks(areaId);steer.ContextOverride=LeisureAreas.Context(areaId);
        if(actorIdentity==null){actorIdentity=stableId;if(!injectedRandom){int seed=1951;foreach(char c in stableId)seed=unchecked(seed*31+c);destinationRandom=new System.Random(seed);}}
        Publish();
    }
    private void Publish()
    {if(owner!=null)owner.LeisureSelection=new(area,CurrentDestinationId,recentRoute,recentSky,outcome,scores);}
    internal void RebindState(PetState state){owner=state;Publish();}
    private float delay, pause, elapsed, gait, restTime;
    private int waypoint;
    internal int ReplanTotal => steer.ReplanTotal;
    internal Vector3? CurrentWaypoint=>Observation.Goal ?? Weather.Goal ?? (Active ? goal : null);
    internal Vector3? CurrentDetour=>steer.RemainingWaypoints>1 ? steer.CurrentWaypoint : null;
    internal int RemainingWaypoints=>Observation.Active || Pastime.Active || Weather.Active || Singing.Active || Drawing.Active || Dancing.Active ? 1 : kind==LeisureDestinationType.Route ? points.Length-waypoint : kind!=null ? 1 : 0;
    internal float StallTime=>steer.StallTime;
    internal int Replans=>steer.Replans;
    private LeisureDestinationType? kind;
    private Vector3[] points=System.Array.Empty<Vector3>();
    private bool sky=>kind==LeisureDestinationType.Sky;
    private bool view=>kind==LeisureDestinationType.View;
    private Vector3 goal, look;
    private string[]? allowed;
    private readonly TamagochiWander steer=new();
    private readonly TamagochiRising rising=new();
    public bool Active => kind!=null || rising.Active || Observation.Active || Singing.Active || Drawing.Active || Dancing.Active || Weather.Active || Pastime.Active;
    internal bool CanPauseForSocial => !sky && !view && !rising.Active && !Observation.Active && !Singing.Active && !Drawing.Active && !Dancing.Active && !Weather.Active && !Pastime.Active;
    internal bool WatchingSky => sky && pause>0;
    internal bool WatchingSea => view && pause>0;
    internal ActivityInterruptibility Interruptibility=>Pastime.Active ? Pastime.Interruptibility : Weather.Active ? Weather.Interruptibility : Dancing.Active ? Dancing.Interruptibility : Drawing.Active ? Drawing.Interruptibility : Singing.Active ? Singing.Interruptibility : Observation.Active ? Observation.Watching ? ActivityInterruptibility.ShortSafe : ActivityInterruptibility.LongOptional : rising.Active || sky && pause>0 ? ActivityInterruptibility.Atomic : pause>0 ? ActivityInterruptibility.ShortSafe : ActivityInterruptibility.LongOptional;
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
        if(owner!=null){scores=TamagochiLeisurePreferenceScorer.Candidates(owner.History,area,allowed,recentRoute,recentSky);Publish();}
        return allowed.Length+(owner!=null && TamagochiObservationPolicy.Probability(owner)>0 ? Observation.Targets(actor).Count : 0)+(owner!=null ? Singing.Targets(owner)+Drawing.Targets(owner)+Dancing.Targets(owner) : 0);
    }
    private int lead;
    // On the way for a building site of the village (VillageWorks).
    private bool errand;
    private static bool Supported(CharacterBody3D actor,Vector3 at)
    {
        var hit=actor.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.6f,at-Vector3.Up*.3f,1));
        return hit.Count>0 && ((Vector3)hit["normal"]).Y>.7f && Mathf.Abs(((Vector3)hit["position"]).Y-at.Y)<.13f;
    }
    // A destination is offered only when every waypoint has footing AND the walk from here to the
    // first waypoint and between consecutive waypoints is passable (directly or with one
    // safe detour point) under the area's own ground rules. Results are cached briefly per walker.
    // U.9.2: the cache lasts 8 s of the walker's own simulated time (PetState.History.Seconds), not of
    // the wall clock: with Time.GetTicksMsec the moment a cached answer expired depended on how fast the
    // machine ran the frames, so the same seed could see different Leisure availability (seed 31).
    internal const double ReachabilityCacheSeconds=8;
    private static readonly System.Collections.Generic.Dictionary<ulong,(double Seconds,Vector3 At,string Area,string[] Ids)> reachability=new();
    internal static void ForgetReachability()=>reachability.Clear();
    private string[] Reachability(CharacterBody3D actor,string zone)
    {
        double now=owner?.History.Seconds ?? double.NaN;ulong id=actor.GetInstanceId();
        if(double.IsFinite(now) && reachability.TryGetValue(id,out var cached) && cached.Area==zone && now>=cached.Seconds &&
            now-cached.Seconds<ReachabilityCacheSeconds && cached.At.DistanceTo(actor.Position)<2.5f)return cached.Ids;
        var context=LeisureAreas.Context(zone);
        // Where there are houses the way to the first stop leads from node to node through the doors.
        var ways=GroundMap.For(zone)?.From(actor,context);
        var ids=LeisureDestinationCatalog.For(zone).Where(d=>
        {
            var at=d.Points.Select(p=>LeisureAreas.Ground(zone,p)).ToArray();
            return at.All(p=>Supported(actor,p)) && (ways!=null ? ways(at[0])!=null : Passable(actor,at,context));
        }).Select(d=>d.Id).ToArray();
        reachability[id]=(now,actor.Position,zone,ids);
        return ids;
    }
    private static bool Passable(CharacterBody3D actor,Vector3[] points,NavigationContext context)
    {
        var from=actor.Position;
        foreach(var to in points)
        {
            if(TamagochiGroundNavigation.CheckSegment(actor,from,to,context)!=GroundRejection.None &&
                TamagochiGroundNavigation.FindDetour(actor,from,to,context)==null)return false;
            from=to;
        }
        return true;
    }
    private TamagochiActionLifecycle? lifecycle;
    private TamagochiIndividualAction? individual;
    private System.Func<Node3D>? currentArt;
    private TamagochiAction? routeAction;
    internal void BindLifecycle(TamagochiIndividualAction binding,System.Func<Node3D> art)
    {individual=binding;lifecycle=binding.Lifecycle;currentArt=art;Observation.BindLifecycle(binding);Singing.BindLifecycle(binding);Drawing.BindLifecycle(binding);Dancing.BindLifecycle(binding);Weather.BindLifecycle(binding);Pastime.BindLifecycle(binding);}
    private bool FinishRoute(Node3D art,TamagochiActionOutcome result,string reason)
    {
        if(routeAction is not {} action){Cleanup(art);return true;}
        return lifecycle!.End(action,result,reason);
    }
    public void Cancel(Node3D art,string reason="Interrupted",bool physiological=false)
    {
        bool active=Active;
        if(!FinishRoute(art,LastFailureReason.Length>0 ? TamagochiActionOutcome.ExecutionFailed : physiological ? TamagochiActionOutcome.Interrupted : TamagochiActionOutcome.Cancelled,
            LastFailureReason.Length>0 ? LastFailureReason : reason))return;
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
        bool valid=destination!=null && startArea==area && destination.Area==area,helped=errand && startArea==area;
        var completedId=currentId;
        var session=habitSession;
        if(!FinishRoute(art,valid || helped ? TamagochiActionOutcome.Success : TamagochiActionOutcome.Cancelled,
            helped ? "Helped at the building site" : valid ? "Reached final waypoint and completed the stop" : "No garden context"))return;
        if(valid)
        {
            TamagochiLeisurePreferenceScorer.RecordSuccess(state.History,area,completedId!);
            state.ActivityHabits.Credit(TamagochiActivity.Leisure,state.History.Seconds,session);
            if(destination!.Type==LeisureDestinationType.Route)recentRoute=completedId;else recentSky=completedId;
            Completions++;
        }
        if(helped)delay=.4f;outcome=helped ? "Helped at the building site" : valid ? "Succeeded" : "Interrupted: no garden context";Publish();
    }
    private void Cleanup(Node3D art)
    {
        if (Active) { ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false); ImportedTamagochi.CloseEyes(art,false); }
        watcher?.RestCycle.Release(this);
        Observation.Cancel(art);Singing.Cancel("Leisure changed");Drawing.Cancel("Leisure changed");Dancing.Cancel("Leisure changed");Weather.Cancel(art);Pastime.Cancel(art);rising.Cancel(); kind=null; points=System.Array.Empty<Vector3>(); destinationArea=""; currentId=null;pause=elapsed=restTime=0; delay=7;
        steer.ClearRoute("leisure action changed");if(art.GetParent() is Node3D body){VillagePapers.Here?.End(body);if(errand)VillageWorks.Here?.End(body,actorIdentity ?? "");}errand=false;
        habitSession="";routeAction=null;
    }
    private bool Begin(LeisureDestinationType type,string destinationZone,Vector3[] at,string? id,TamagochiDecision? decision=null)
    {
        if(routeAction!=null)return false;
        if(individual is {} binding)
        {
            string activity=type==LeisureDestinationType.Route ? "Leisure route" :
                type==LeisureDestinationType.Sky ? "Sky watching" : "Sea view rest";
            var action=binding.Plan(nameof(TamagochiLeisure),activity,id ?? activity,TamagochiActivity.Leisure,
                ActivityInterruptibility.LongOptional,"Selected an accessible leisure destination",
                (result,reason)=>Cancel(currentArt!(),reason,result==TamagochiActionOutcome.Interrupted),decision);
            if(action==null)return false;
            routeAction=action;
            lifecycle!.AddCleanup(action,()=>Cleanup(currentArt!()));
            binding.Confirm(action,TamagochiActionPhase.Approaching);
        }
        kind=type;destinationArea=destinationZone;points=at;waypoint=lead=0;goal=points[0];pause=elapsed=restTime=0;steer.ClearRoute("leisure action changed");
        habitSession=System.Guid.NewGuid().ToString("N");currentId=id;startArea=area;LastFailureReason="";Publish();
        return true;
    }
    internal bool Begin(LeisureDestination destination,TamagochiDecision? decision=null)=>Begin(destination.Type,destination.Area,
        destination.Points.Select(p=>LeisureAreas.Ground(destination.Area,p)).ToArray(),destination.Id,decision);
    // Mori Garden entry points kept for the existing callers and checks.
    internal void BeginSky(Vector3 target)
    {
        var known=LeisureDestinationCatalog.All.FirstOrDefault(d=>d.Type==LeisureDestinationType.Sky && new Vector3(d.End.X,d.End.Y,d.End.Z)==target);
        Begin(LeisureDestinationType.Sky,LeisureDestinationCatalog.Area,new[]{target},known?.Id);
    }
    internal void BeginRoute(int index)=>Begin(LeisureDestinationCatalog.All.First(d=>d.Type==LeisureDestinationType.Route && d.Index==index%Routes.Length));

    private const string OfficeWalk="tamagochi-village/leisure/research-centre";
    private void Lead(CharacterBody3D actor)
    {if(GroundMap.For(Zone)?.Way(actor,points[0],LeisureAreas.Context(Zone)) is {Length:>1} way){lead=way.Length-1;points=way[..^1].Concat(points).ToArray();goal=points[0];}}
    private static float Flat(Vector3 v){v.Y=0;return v.Length();}
    internal object Diagnostic()=>new{active=Active,destination=CurrentDestinationId ?? "none",waypoint=CurrentWaypoint is Vector3 w ? $"{w.X:F1}, {w.Z:F1}" : "none",
        remainingWaypoints=RemainingWaypoints,detour=CurrentDetour is Vector3 d ? $"{d.X:F1}, {d.Z:F1}" : "none",stallTime=System.MathF.Round(StallTime,2),replans=Replans,
        observation=new{Observation.Active,Observation.Kind,Observation.Phase,Observation.Completed,Observation.Cancelled,Observation.CooldownRemaining,Observation.LastReason},
        totalReplans=ReplanTotal,completed=Completions,safeCancels=Failures,lastFailure=LastFailureReason.Length>0 ? LastFailureReason : "none",outcome};
    // A calm sit looking out to sea: personality sets how long (carefree Tamagochi linger, energetic ones get up sooner).
    private static float ViewDuration(PetState state)=>Mathf.Clamp(10+3*(state.Personality?.Carefree ?? 0)/100f-3*(state.Personality?.Energetic ?? 0)/100f+GD.Randf()*2-1,6,14);
    private void ViewPose(CharacterBody3D actor,Node3D art,float dt)
    {
        restTime+=dt;
        var toward=look-actor.Position;toward.Y=0;
        if(toward.LengthSquared()>.01f)actor.Rotation=new(0,Mathf.LerpAngle(actor.Rotation.Y,Mathf.Atan2(toward.X,toward.Z),1-Mathf.Exp(-4*dt)),0);
        // Turn to the water first, then sit down (existing sitting pose, eyes open).
        if(restTime<.9f || art is not ImportedTamagochi model)ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
        else ImportedTamagochi.MeditationPose(model,restTime,false);
        ImportedTamagochi.Attend(art,this,look+actor.Basis.X*(Mathf.Sin(restTime*.45f)*1.6f),55);
    }
    // U.6: watching the sky is reported to the shared rest cycle as SkyWatch (lying, but awake:
    // no sleep and no calm-rest recovery, as before).
    private PetState? watcher;
    public bool Step(CharacterBody3D actor,Node3D art,PetState state,TamagochiMotion motion,float dt,bool canStart)
    {
        watcher=state;
        // A destination belongs to one area: never continue it in another one.
        bool foreign=owner!=null && (!LeisureDestinationCatalog.HasArea(area) || kind!=null && destinationArea!=area);
        if ((!canStart || motion.IsSwimmingAt(actor) || motion.Airborne || motion.Recovering || foreign) && Active)
        { Cancel(art);return false; }
        if(Pastime.Active)
        {
            int spent=Pastime.Completed+Pastime.Answers;
            Pastime.Step(actor,art,state,motion,dt,PlayerAt);
            if(!Pastime.Active){outcome=Pastime.Completed+Pastime.Answers>spent ? "Passed the time" : "Pastime cancelled: "+Pastime.LastReason;delay=3;Publish();}
            return true;
        }
        if(Weather.Active)
        {
            int felt=Weather.Completed;
            Weather.Step(actor,art,state,motion,dt);
            if(!Weather.Active){outcome=Weather.Completed>felt ? "Answered the weather" : "Weather cancelled: "+Weather.LastReason;if(Weather.Completed>felt)Completions++;delay=3;Publish();}
            return true;
        }
        // A stroll or something it was only looking at can wait when the weather turns; whoever lies watching the sky gets up first.
        if(Weather.Calls && !rising.Active)
        {
            if(sky && pause>0)pause=Mathf.Min(pause,.01f);
            else if(Observation.Active || kind!=null && !sky){Cancel(art,"The weather turned");return true;}
        }
        if(Dancing.Active)
        {
            int danced=Dancing.Completed;
            Dancing.Step(actor,art,state,motion,dt);
            if(!Dancing.Active){outcome=Dancing.Completed>danced ? "Dancing succeeded" : "Dancing cancelled: "+Dancing.LastReason;if(Dancing.Completed>danced)Completions++;delay=7;Publish();}
            return true;
        }
        if(Drawing.Active)
        {
            int drawn=Drawing.Completed;
            Drawing.Step(actor,art,state,motion,dt);
            if(!Drawing.Active){outcome=Drawing.Completed>drawn ? "Drawing succeeded" : "Drawing cancelled: "+Drawing.LastReason;if(Drawing.Completed>drawn)Completions++;delay=7;Publish();}
            return true;
        }
        if(Singing.Active)
        {
            int sung=Singing.Completed;
            Singing.Step(actor,art,state,motion,dt);
            if(!Singing.Active){outcome=Singing.Completed>sung ? "Singing succeeded" : "Singing cancelled: "+Singing.LastReason;if(Singing.Completed>sung)Completions++;delay=7;Publish();}
            return true;
        }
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
            if (!rising.Active) { state.RestCycle.Finish(this); Complete(actor,art,state); ImportedTamagochi.PauseAfterAction(art); }
            return true;
        }
        if (!canStart || motion.IsSwimmingAt(actor))
        {
            if (Active) Cancel(art);
            return false;
        }
        if (!Active)
        {
            if(Pastime.Calls && LeisureAreas.OnGround(Zone,actor.Position) && !motion.IsSwimmingAt(actor) && Pastime.TryAnswer(actor,art,state)){outcome="Answering the call";Publish();return true;}
            if(Pastime.Asked!=null && Pastime.MaybeBegin(actor,art,state)){outcome="Asked to pass the time";Publish();return true;}
            if(Weather.Calls && LeisureAreas.OnGround(Zone,actor.Position) && !motion.IsSwimmingAt(actor) && Weather.TryBegin(actor,art,state)){outcome="Answering the weather";Publish();return true;}
            delay-=dt;if(delay>.4f && Zone==WorldCatalog.Village && VillageWorks.Here?.Loaded(actorIdentity ?? "")==true)delay=.4f;
            if (delay>0 || !LeisureAreas.OnGround(Zone,actor.Position) || motion.IsSwimmingAt(actor)) return false;
            if(Zone==WorldCatalog.Village && VillageWorks.Here is {} yard && yard.Busy && (yard.Loaded(actorIdentity ?? "") || destinationRandom.NextDouble()<.45) && yard.Call(state,actorIdentity ?? "") is {} there)
            {if(Begin(LeisureDestinationType.Route,Zone,new[]{there},null)){errand=true;Lead(actor);return true;}yard.End(null,actorIdentity ?? "");}
            if(Observation.MaybeBegin(actor,art,state)){outcome="Observing "+Observation.Kind;Publish();return true;}
            if(Singing.MaybeBegin(actor,art,state,motion,Zone)){outcome="Singing";Publish();return true;}
            if(Drawing.MaybeBegin(actor,art,state,motion)){outcome="Drawing";Publish();return true;}
            if(Dancing.MaybeBegin(actor,art,state,motion)){outcome="Dancing";Publish();return true;}
            if(Pastime.MaybeBegin(actor,art,state)){outcome="Passing the time";Publish();return true;}
            var available=allowed ?? Reachability(actor,Zone);
            scores=TamagochiLeisurePreferenceScorer.Candidates(state.History,area,available,recentRoute,recentSky);
            // So much paper in the office: who has the character for it goes there on purpose now and then.
            if(Zone==WorldCatalog.Village && VillagePapers.Here is {} office && office.Wish(state,actorIdentity ?? "")!=VillagePapers.Deed.None && available.Contains(OfficeWalk) && destinationRandom.NextDouble()<.4 && Begin(LeisureDestinationCatalog.Find(OfficeWalk)!)){Lead(actor);return true;}
            var choice=TamagochiLeisurePreferenceScorer.Choose(scores,destinationRandom,out var decision);
            if(choice!=null)state.RecordGardenDecision(GardenDecisionStage.Leisure,decision);
            Publish();
            if(choice==null)return false;
            if(!Begin(LeisureDestinationCatalog.Find(choice.Id)!,decision.Decision))return false;
            Lead(actor);
        }
        elapsed+=dt;
        if (elapsed>300) { LastFailureReason="Leisure route timed out";Cancel(art); return false; }
        if (pause>0)
        {
            pause-=dt;
            if (sky)
            {
                float lying=24-pause;
                state.RestCycle.Enter(this,TamagochiRestKind.SkyWatch,TamagochiRestPhase.Resting,"sky");
                ImportedTamagochi.CloudPose(art,lying,Mathf.Min(lying/1.3f,1));
            }
            else if (view) ViewPose(actor,art,dt);
            else {ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);if(errand)VillageWorks.Here?.Act(actor,art,state,actorIdentity ?? "",VillageWorks.Stop-pause);else VillagePapers.Here?.Act(actor,art,VillagePapers.Seconds-pause);if(pause<=0)VillagePapers.Here?.End(actor);}
            if (pause<=0)
            {
                if (sky) { state.RestCycle.Wake(this,TamagochiWakeCause.Natural); rising.Begin(art);individual?.Progress(routeAction,TamagochiActionPhase.Recovering,"Rising after sky watching",ActivityInterruptibility.Atomic);return true; }
                if (view || ++waypoint>=points.Length) { Complete(actor,art,state); ImportedTamagochi.PauseAfterAction(art); return true; }
                goal=points[waypoint]; steer.ClearRoute("leisure waypoint changed");
                individual?.Progress(routeAction,TamagochiActionPhase.Approaching,"Next itinerary stop",Interruptibility);
            }
            return true;
        }
        // The authored itinerary owns its stops and pauses. The shared
        // walker handles each leg and any intermediate obstacle detour.
        if(Flat(goal-actor.Position)<(waypoint<lead ? .32f : .24f) && Mathf.Abs(goal.Y-actor.Position.Y)<.6f)
        {
            // A corner on the way to the first stop: no pause there.
            if(waypoint<lead){goal=points[++waypoint];steer.ClearRoute("leisure waypoint reached");return true;}
            pause=sky ? 24 : view ? ViewDuration(state) : 1.3f+GD.Randf()*1.4f;
            individual?.Progress(routeAction,TamagochiActionPhase.Executing,sky ? "Watching the sky" : view ? area==WorldCatalog.Village ? "Sitting and looking around" : "Resting by the sea" : "Itinerary stop",Interruptibility);
            if(errand){if(VillageWorks.Here?.Begin(actor,actorIdentity ?? "")==true)pause=VillageWorks.Stop;}
            else if(!sky && !view && area==WorldCatalog.Village && VillagePapers.Here?.Begin(actor,state,actorIdentity ?? "")==true)pause=VillagePapers.Seconds;
            if(view){look=LeisureAreas.SeaFocus(actor.Position);restTime=0;}
            steer.ClearRoute("leisure waypoint reached");
            return true;
        }
        // Only legs between authored waypoints are authored geometry. The approach from wherever the
        // Tamagochi happens to be to the first waypoint is planned (direct or one safe detour), exactly as
        // Reachability accepted it, instead of walking straight into the bed or a tree first.
        var aim=steer.Next(actor,goal,arrivalRadius:.24f,authoredLeg:waypoint>0);
        var delta=aim-actor.Position; delta.Y=0;
        var heading=steer.Steer(actor,delta,dt);
        heading=TamagochiMotion.AvoidNeighbors(actor,heading);
        bool moved=motion.Step(actor,heading,state,false,false,dt,false,out _);
        if(steer.Track(actor,aim,true,dt,TamagochiWalkingPace.Evaluate(state.Run,state.RunAbility,false),.24f)==WanderStatus.Failed)
        {LastFailureReason="Leisure route blocked";Cancel(art);delay=1.5f;return false;}
        gait+=dt*Mathf.Clamp(motion.GroundSpeed*9,4,19);
        ImportedTamagochi.MovePose(art,gait,moved,false,false,false,motion.Airborne,motion.GuidedFlight);
        return true;
    }
}
