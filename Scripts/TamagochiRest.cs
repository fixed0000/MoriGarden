using Godot;
using System.Linq;

namespace Mori;

internal sealed class TamagochiRest
{
    public static readonly Vector3 Bed = new(5,0,4);
    public const float MinimumSleep = 35;
    private static readonly Vector3[] Slots={
        new(-.39f,0,.33f),new(.39f,0,.33f),new(-.39f,0,-.36f),new(.39f,0,-.36f)
    };
    internal TamagochiReservations Spaces { get; set; }=new();
    internal string? TamagochiId { get; set; }
    internal CharacterBody3D? Actor { get; set; }
    private ResourceReservation? spotReservation;
    private TamagochiReservations? groundRegistry;
    private TamagochiIndividualAction? individual;
    private TamagochiAction? action;
    internal void BindLifecycle(TamagochiIndividualAction binding)=>individual=binding;
    private bool Plan(string target,TamagochiDecision? decision)
    {
        if(individual==null)return true;
        action=individual.Plan(nameof(TamagochiRest),"Sleep",target,TamagochiActivity.Sleep,ActivityInterruptibility.Atomic,
            "Requested a safe rest place",(outcome,reason)=>Cancel(outcome,reason),decision,replaceWander:true);
        return action!=null;
    }
    private void ConfirmApproach()
    {
        if(action==null)return;
        individual!.Confirm(action,TamagochiActionPhase.Approaching);
        individual.Progress(action,TamagochiActionPhase.Approaching,"Approach rest place");
    }
    private void FailStart()
    {
        individual?.End(action,TamagochiActionOutcome.StartFailed,"Rest place could not be reserved");action=null;
    }
    private void SleepStarted()=>individual?.Progress(action,TamagochiActionPhase.Executing,"Sleeping");
    // U.6: this executor reports its logical phase to the shared rest cycle of the Tamagochi it serves;
    // the cycle alone decides whether that Tamagochi is physiologically asleep.
    private PetState? sleeper;
    private void Report(PetState tamagochi,TamagochiRestPhase phase){sleeper=tamagochi;tamagochi.RestCycle.Enter(this,TamagochiRestKind.Sleep,phase,NestId!=null ? "nest "+NestId : GroundRest ? "ground" : "bed slot "+slot);}
    // Natural wake: the place is released at once, the action ends after the rising (FinishWake).
    internal void Wake(PetState? tamagochi=null)
    {
        (tamagochi ?? sleeper)?.RestCycle.Wake(this,TamagochiWakeCause.Natural);
        ReleasePlace();
        individual?.Progress(action,TamagochiActionPhase.Recovering,"Rising after natural sleep");
    }
    internal void FinishWake()
    {
        if(action is not {Phase:TamagochiActionPhase.Recovering})return;
        sleeper?.RestCycle.Finish(this);
        individual?.End(action,TamagochiActionOutcome.Success,"Natural sleep and rising completed");action=null;
    }
    internal bool HasBedReservation=>spotReservation!=null && groundRegistry==null && Spaces.Owns(spotReservation);
    private ResourceKey BedKey(int index)=>Spaces.Key(LeisureDestinationCatalog.Area,"Bed slot",index.ToString());
    internal void AdoptGroundReservation(TamagochiReservations registry,ResourceReservation lease)
    {groundRegistry=registry;spotReservation=lease;}
    private int slot=-1;
    private Vector3 approach;
    private Vector3 destination;
    private Vector3 hopStart;
    private float hop;
    private float timeout, facing;
    private readonly TamagochiSettling settling=new();
    private bool landed, fallingFromRest;
    internal bool GroundRest { get; private set; }
    internal string LastFailureReason { get; private set; }="";
    internal int FreeSlots=>Enumerable.Range(0,Slots.Length).Count(i=>Spaces.Find(BedKey(i))==null);
    private readonly TamagochiWander detour=new();
    public bool HandlesPose => GroundRest || hop>0;
    private readonly TamagochiMotion walk=new();
    public bool Requested { get; private set; }

    public void Request(Vector3 actor,TamagochiDecision? decision=null)
    {
        if (Requested || spotReservation!=null) return;
        GroundRest=false;LastFailureReason="";detour.GardenLandmarks=true;detour.ContextOverride=null;
        float nearest=float.MaxValue;
        for (int i=0;i<Slots.Length;i++)
        {
            float distance=actor.DistanceSquaredTo(Bed+Slots[i]);
            if (Spaces.Find(BedKey(i))!=null || distance>=nearest) continue;
            slot=i; nearest=distance;
        }
        if (slot<0) return;
        if(!Plan("Bed slot "+slot,decision)){slot=-1;return;}
        var actorNode=Actor;
        var request=new ResourceRequest(BedKey(slot),Valid:actorNode==null ? null :
            ()=>GodotObject.IsInstanceValid(actorNode) && actorNode.IsInsideTree() && !actorNode.IsQueuedForDeletion());
        spotReservation=action==null ? Spaces.Acquire(request,Spaces.Begin(TamagochiId ?? "rest fixture",nameof(TamagochiRest))) :
            Spaces.AcquireForAction(request,individual!.Lifecycle,action);
        if(spotReservation==null){slot=-1;FailStart();return;}
        Vector3 direction=actor-Bed;
        direction.Y=0;
        direction=direction.LengthSquared()<.02f ? Vector3.Back : direction.Normalized();
        approach=Bed+direction*2.05f;
        destination=Bed+Slots[slot]+Vector3.Up*.43f;
        hop=0; landed=false; settling.Cancel();
        walk.Reset();
        timeout=35;
        Requested=true;
        ConfirmApproach();
    }
    internal bool RequestGround(CharacterBody3D actor,GardenActivityClaims? claims=null,TamagochiDecision? decision=null)
    {
        if(Requested || spotReservation!=null || !GardenActivityAdapter.SafeRestFloor(actor))return false;
        claims??=(actor.GetTree().CurrentScene as GardenGame)?.GroundRestClaims ??
            new GardenActivityClaims(Spaces,()=>LeisureDestinationCatalog.Area);
        if(!Plan("Ground rest",decision))return false;
        var lease=action==null ? claims.ReserveRest(actor) : claims.ReserveRest(actor,individual!.Lifecycle,action);
        if(lease==null){FailStart();return false;}
        claims.AssignGroundRest(this,lease);
        GroundRest=true;LastFailureReason="";approach=destination=actor.Position;hop=0;landed=true;settling.Cancel();timeout=35;Requested=true;ConfirmApproach();return true;
    }

    // A place to sleep in an area with houses: a nest or a low bed it can walk to, mostly the nearest, a little
    // the one it likes best. Nobody has to sleep alone and no place belongs to anybody.
    private System.Collections.Generic.Queue<Vector3>? way;
    private string spoiled="";
    internal string? NestId { get; private set; }
    internal bool RequestNest(CharacterBody3D actor,string area,TamagochiDecision? decision=null)
    {
        if(Requested || spotReservation!=null || GroundMap.For(area) is not {} map)return false;
        ResourceKey Key(string id)=>Spaces.Key(area,"Nest",id);
        string me=TamagochiId ?? "rest fixture";
        var choice=map.Reach(actor,LeisureAreas.Context(area),p=>p.Bed && p.Id!=spoiled && Spaces.Find(Key(p.Id))==null,34)
            .OrderBy(p=>p.Far-7*TamagochiCreativeSkills.Individual(me,"nest/"+p.Place.Id)).FirstOrDefault(p=>GroundMap.Free(actor,p.Place.Spot));
        if(choice.Place==null || !Plan("Nest "+choice.Place.Id,decision))return false;
        var request=new ResourceRequest(Key(choice.Place.Id),Valid:()=>GodotObject.IsInstanceValid(actor) && actor.IsInsideTree() && !actor.IsQueuedForDeletion());
        spotReservation=action==null ? Spaces.Acquire(request,Spaces.Begin(me,nameof(TamagochiRest))) : Spaces.AcquireForAction(request,individual!.Lifecycle,action);
        if(spotReservation==null){FailStart();return false;}
        groundRegistry=Spaces;NestId=choice.Place.Id;way=new(choice.Way);
        detour.GardenLandmarks=false;detour.ContextOverride=LeisureAreas.Context(area);GroundRest=false;LastFailureReason="";approach=way.Dequeue();destination=choice.Place.Spot;hop=0;landed=true;settling.Cancel();walk.Reset();timeout=30+choice.Far*2.2f;Requested=true;ConfirmApproach();return true;
    }

    public void Cancel(TamagochiActionOutcome outcome=TamagochiActionOutcome.Cancelled,string reason="Rest interrupted")
    {
        Requested=false; hop=0; settling.Cancel(); fallingFromRest=false; detour.ClearRoute("rest released");
        sleeper?.RestCycle.Release(this);
        ReleasePlace();
        individual?.End(action,outcome,reason);action=null;
    }
    private void ReleasePlace()
    {
        if(spotReservation!=null)(groundRegistry ?? Spaces).Release(spotReservation);
        spotReservation=null;groundRegistry=null;way=null;NestId=null;
        slot=-1;
    }

    internal bool KeepSupport(CharacterBody3D actor, TamagochiMotion motion, PetState state, Node3D art,
        float dt, bool sleeping)
    {
        if(sleeping && action is {Phase:TamagochiActionPhase.Approaching})SleepStarted();
        if(sleeping && !state.RestCycle.Owns(this))Report(state,TamagochiRestPhase.Sleeping);
        bool water = motion.IsSwimmingAt(actor);
        motion.Step(actor, Vector3.Zero, state, false, water, dt, false, out _);
        water = motion.IsSwimmingAt(actor);
        bool leftBed=slot>=0 && new Vector2(actor.Position.X-destination.X,actor.Position.Z-destination.Z).Length()>.85f;
        if (!motion.Airborne && !water && !leftBed) return true;

        // Loss of support wakes through the shared contract (WakeDisturbed once), then physical
        // recovery owns the body; the protected sleep never blocks it.
        if (sleeping) state.RestCycle.Wake(this,leftBed && !motion.Airborne && !water
            ? TamagochiWakeCause.Interrupted : TamagochiWakeCause.LostSupport,rising:false);
        Cancel(TamagochiActionOutcome.Interrupted,leftBed ? "Left the reserved bed slot" : "Lost support while resting; physical recovery took over");
        fallingFromRest = motion.Airborne;
        ImportedTamagochi.CloseEyes(art, false);
        ShowDisplacedPose(art, motion, state, water);
        return false;
    }

    internal bool StepDisplaced(CharacterBody3D actor, TamagochiMotion motion, PetState state, Node3D art, float dt)
    {
        if (!fallingFromRest) return false;

        bool water = motion.IsSwimmingAt(actor);
        motion.Step(actor, Vector3.Zero, state, false, water, dt, false, out _);
        fallingFromRest = motion.Airborne;
        ShowDisplacedPose(art, motion, state, motion.IsSwimmingAt(actor));
        return true;
    }

    private static void ShowDisplacedPose(Node3D art, TamagochiMotion motion, PetState state, bool water)
    {
        ImportedTamagochi.MovePose(art, 0, false, water, TamagochiTraversalProfile.CanSwim(state), false, motion.Airborne, false);
    }

    public bool Step(CharacterBody3D actor,PetState tamagochi,float dt,out bool reached,Node3D? art=null)
    {
        reached=false;
        if (!Requested) return false;
        sleeper=tamagochi;
        timeout-=dt;
        if (timeout<=0) { LastFailureReason="Rest approach timed out";Cancel(TamagochiActionOutcome.ExecutionFailed,LastFailureReason); return false; }
        if(GroundRest)
        {
            if(settling.Step(actor,art,tamagochi.Manners,dt)){Requested=false;reached=true;SleepStarted();Report(tamagochi,TamagochiRestPhase.Sleeping);}
            else Report(tamagochi,TamagochiRestPhase.Preparing);
            return true;
        }
        Vector3 delta=approach-actor.Position; delta.Y=0;
        if (hop<=0 && delta.Length()>.19f)
        {
            bool water=walk.IsSwimmingAt(actor);
            var target=walk.RouteOffUpperPlatform(actor.Position,approach);
            bool ground=!water && !walk.Airborne && target==approach;
            if(ground)target=detour.Next(actor,approach,arrivalRadius:.19f);
            else if(detour.CurrentGoal.HasValue)detour.ClearRoute("special rest approach");
            var route=target-actor.Position;
            route.Y=0;
            if (ground) route=detour.Steer(actor,route,dt);
            walk.Step(actor,route,tamagochi,false,water,dt,true,out _);
            Report(tamagochi,TamagochiRestPhase.Approaching);
            if(ground && detour.Track(actor,target,true,dt,TamagochiWalkingPace.Evaluate(tamagochi.Run,tamagochi.RunAbility,false),.19f)==WanderStatus.Failed)
            {LastFailureReason="Rest approach blocked";if(NestId is {} id)spoiled=id;Cancel(TamagochiActionOutcome.ExecutionFailed,LastFailureReason);return false;}
            if (route.LengthSquared()>.01f)
                actor.Rotation=new(0,Mathf.LerpAngle(actor.Rotation.Y,Mathf.Atan2(route.X,route.Z),1-Mathf.Exp(-9*dt)),0);
            return true;
        }
        if(way!=null)
        {
            detour.ClearRoute("nest way");
            if(way.Count>0){approach=way.Dequeue();return true;}
            // In the nest it lies down where it stands.
            way=null;spoiled="";GroundRest=true;return true;
        }
        if (hop<=0)
        {
            if(detour.CurrentGoal.HasValue)detour.ClearRoute("bed hop");
            hopStart=actor.Position;
            var forward=destination-hopStart;
            facing=Mathf.Atan2(forward.X,forward.Z);
            actor.Rotation=new(0,facing,0);

        }
        if (!landed)
        {
            hop=Mathf.Min(.48f,hop+dt);
            float t=hop/.48f;
            actor.Rotation=new(0,facing,0);
            actor.Position=hopStart.Lerp(destination,t)+Vector3.Up*(Mathf.Sin(t*Mathf.Pi)*.38f);
            if (art!=null) ImportedTamagochi.MovePose(art,hop*10,false,false,false,false,true,false);
            if (t<1) return true;
            var hit=actor.GetWorld3D().DirectSpaceState.IntersectRay(
                PhysicsRayQueryParameters3D.Create(destination+Vector3.Up,destination-Vector3.Up*.3f,1));
            if (hit.Count>0) actor.Position=(Vector3)hit["position"];
            landed=true;
        }
        if (settling.Step(actor,art,tamagochi.Manners,dt)) { Requested=false; hop=0; reached=true;SleepStarted();Report(tamagochi,TamagochiRestPhase.Sleeping); }
        else Report(tamagochi,TamagochiRestPhase.Preparing);
        return true;
    }
}
