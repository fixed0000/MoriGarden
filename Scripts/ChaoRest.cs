using Godot;
using System.Linq;

namespace Mori;

internal sealed class ChaoRest
{
    public static readonly Vector3 Bed = new(5,0,4);
    public const float MinimumSleep = 35;
    private static readonly Vector3[] Slots={
        new(-.39f,0,.33f),new(.39f,0,.33f),new(-.39f,0,-.36f),new(.39f,0,-.36f)
    };
    internal ChaoReservations Spaces { get; set; }=new();
    internal string? ChaoId { get; set; }
    internal CharacterBody3D? Actor { get; set; }
    private ResourceReservation? spotReservation;
    private ChaoReservations? groundRegistry;
    internal bool HasBedReservation=>spotReservation!=null && groundRegistry==null && Spaces.Owns(spotReservation);
    private ResourceKey BedKey(int index)=>Spaces.Key(LeisureDestinationCatalog.Area,"Bed slot",index.ToString());
    internal void AdoptGroundReservation(ChaoReservations registry,ResourceReservation lease)
    {groundRegistry=registry;spotReservation=lease;}
    private int slot=-1;
    private Vector3 approach;
    private Vector3 destination;
    private Vector3 hopStart;
    private float hop;
    private float timeout, facing;
    private readonly ChaoSettling settling=new();
    private bool landed, fallingFromRest;
    internal bool GroundRest { get; private set; }
    internal string LastFailureReason { get; private set; }="";
    internal int FreeSlots=>Enumerable.Range(0,Slots.Length).Count(i=>Spaces.Find(BedKey(i))==null);
    private readonly ChaoWander detour=new();
    public bool HandlesPose => GroundRest || hop>0;
    private readonly ChaoMotion walk=new();
    public bool Requested { get; private set; }

    public void Request(Vector3 actor)
    {
        if (Requested || spotReservation!=null) return;
        GroundRest=false;LastFailureReason="";
        float nearest=float.MaxValue;
        for (int i=0;i<Slots.Length;i++)
        {
            float distance=actor.DistanceSquaredTo(Bed+Slots[i]);
            if (Spaces.Find(BedKey(i))!=null || distance>=nearest) continue;
            slot=i; nearest=distance;
        }
        if (slot<0) return;
        var actorNode=Actor;
        spotReservation=Spaces.Acquire(new(BedKey(slot),Valid:actorNode==null ? null :
            ()=>GodotObject.IsInstanceValid(actorNode) && actorNode.IsInsideTree() && !actorNode.IsQueuedForDeletion()),
            Spaces.Begin(ChaoId ?? "rest fixture",nameof(ChaoRest)));
        if(spotReservation==null){slot=-1;return;}
        Vector3 direction=actor-Bed;
        direction.Y=0;
        direction=direction.LengthSquared()<.02f ? Vector3.Back : direction.Normalized();
        approach=Bed+direction*2.05f;
        destination=Bed+Slots[slot]+Vector3.Up*.43f;
        hop=0; landed=false; settling.Cancel();
        walk.Reset();
        timeout=35;
        Requested=true;
    }
    internal bool RequestGround(CharacterBody3D actor,GardenActivityClaims? claims=null)
    {
        if(Requested || spotReservation!=null || !GardenActivityAdapter.SafeRestFloor(actor))return false;
        claims??=(actor.GetTree().CurrentScene as GardenGame)?.GroundRestClaims ??
            new GardenActivityClaims(Spaces,()=>LeisureDestinationCatalog.Area);
        var lease=claims.ReserveRest(actor);
        if(lease==null)return false;
        claims.AssignGroundRest(this,lease);
        GroundRest=true;LastFailureReason="";approach=destination=actor.Position;hop=0;landed=true;settling.Cancel();timeout=35;Requested=true;return true;
    }

    public void Cancel()
    {
        Requested=false; hop=0; settling.Cancel(); fallingFromRest=false; detour.ClearRoute("rest released");
        if(spotReservation!=null)(groundRegistry ?? Spaces).Release(spotReservation);
        spotReservation=null;groundRegistry=null;
        slot=-1;
    }

    internal bool KeepSupport(CharacterBody3D actor, ChaoMotion motion, PetState state, Node3D art,
        float dt, bool sleeping)
    {
        bool water = motion.IsSwimmingAt(actor.Position);
        motion.Step(actor, Vector3.Zero, state, false, water, dt, false, out _);
        water = motion.IsSwimmingAt(actor.Position);
        if (!motion.Airborne && !water) return true;

        Cancel();
        fallingFromRest = motion.Airborne;
        ImportedChao.CloseEyes(art, false);
        ShowDisplacedPose(art, motion, state, water);
        if (sleeping) state.ObserveEvent(ChaoStateEvent.WakeDisturbed, "rest-support-lost");
        return false;
    }

    internal bool StepDisplaced(CharacterBody3D actor, ChaoMotion motion, PetState state, Node3D art, float dt)
    {
        if (!fallingFromRest) return false;

        bool water = motion.IsSwimmingAt(actor.Position);
        motion.Step(actor, Vector3.Zero, state, false, water, dt, false, out _);
        fallingFromRest = motion.Airborne;
        ShowDisplacedPose(art, motion, state, motion.IsSwimmingAt(actor.Position));
        return true;
    }

    private static void ShowDisplacedPose(Node3D art, ChaoMotion motion, PetState state, bool water)
    {
        ImportedChao.MovePose(art, 0, false, water, ChaoTraversalProfile.CanSwim(state), false, motion.Airborne, false);
    }

    public bool Step(CharacterBody3D actor,PetState chao,float dt,out bool reached,Node3D? art=null)
    {
        reached=false;
        if (!Requested) return false;
        timeout-=dt;
        if (timeout<=0) { LastFailureReason="Rest approach timed out";Cancel(); return false; }
        if(GroundRest)
        {
            if(settling.Step(actor,art,chao.Manners,dt)){Requested=false;reached=true;}
            return true;
        }
        Vector3 delta=approach-actor.Position; delta.Y=0;
        if (hop<=0 && delta.Length()>.19f)
        {
            bool water=walk.IsSwimmingAt(actor.Position);
            var target=walk.RouteOffUpperPlatform(actor.Position,approach);
            bool ground=!water && !walk.Airborne && target==approach;
            if(ground)target=detour.Next(actor,approach,arrivalRadius:.19f);
            else if(detour.CurrentGoal.HasValue)detour.ClearRoute("special rest approach");
            var route=target-actor.Position;
            route.Y=0;
            if (ground) route=detour.Steer(actor,route,dt);
            walk.Step(actor,route,chao,false,water,dt,true,out _);
            if(ground && detour.Track(actor,target,true,dt,ChaoWalkingPace.Evaluate(chao.Run,chao.RunAbility,false),.19f)==WanderStatus.Failed)
            {LastFailureReason="Rest approach blocked";Cancel();return false;}
            if (route.LengthSquared()>.01f)
                actor.Rotation=new(0,Mathf.LerpAngle(actor.Rotation.Y,Mathf.Atan2(route.X,route.Z),1-Mathf.Exp(-9*dt)),0);
            return true;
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
            if (art!=null) ImportedChao.MovePose(art,hop*10,false,false,false,false,true,false);
            if (t<1) return true;
            var hit=actor.GetWorld3D().DirectSpaceState.IntersectRay(
                PhysicsRayQueryParameters3D.Create(destination+Vector3.Up,destination-Vector3.Up*.3f,1));
            if (hit.Count>0) actor.Position=(Vector3)hit["position"];
            landed=true;
        }
        if (settling.Step(actor,art,chao.Manners,dt)) { Requested=false; hop=0; reached=true; }
        return true;
    }
}
