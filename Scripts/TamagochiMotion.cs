using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;

namespace Mori;

internal enum TamagochiAirPhase { None, Jump, Fall, Takeoff, GuidedFlight, Landing, Recovery }

internal sealed class TamagochiMotion
{
    private sealed class VisualBinding { internal TamagochiMotion? Motion; }
    private static readonly ConditionalWeakTable<CharacterBody3D,VisualBinding> visualBindings=new();
    internal static TamagochiMotion? VisualOwner(CharacterBody3D actor)=>
        visualBindings.TryGetValue(actor,out var binding) ? binding.Motion : null;
    private bool visualSwimming;
    private ulong drivenFrame=ulong.MaxValue;
    // The motion poses the body only while it keeps being stepped (or recovering) by its executor.
    internal bool Driving=>drivenFrame!=ulong.MaxValue && Engine.GetPhysicsFrames()-drivenFrame<=1;
    internal TamagochiPoseKind? PhysicalPose=>WallClimbing || Airborne ? TamagochiPoseKind.Air :
        Recovering ? TamagochiPoseKind.Rise : visualSwimming ? TamagochiPoseKind.Water : null;
    internal string PhysicalPoseSource=>WallClimbing ? "Wall climb" : GuidedFlight ? "Guided flight" :
        Airborne ? "Airborne" : Recovering ? "Landing recovery" : "Swimming";
    private float speed, vertical, peak, recovery;
    private Vector3 airDirection;
    private bool airborne, flying;
    private bool walking;
    private bool balconyTrip, nextBalcony=true, climbing, balconyJump;
    private int cliffLeg=-1;
    private bool pastStone;
    private float cliffTime, approachTime;
    private float climbGoalY;
    private bool clearLedgeBeforeMoving;
    private bool airborneJump, rebounded, landingTumble, rampApproach;
    private int balconyExitLeg=-1;
    private float lockedHeading, bankTime, waterTime, shoreRest, airStall;
    private Vector3 bankTangent, deepWaterTarget;
    private bool shoreExit, driftingToIsland;
    private static readonly Vector3 Outlet=(GardenArt.SwimExit-GardenArt.Pond).Normalized();
    private static readonly Vector3 OutletApproach=GardenArt.Pond+Outlet*(GardenArt.PondRadius-2.65f);
    private static readonly Vector3 Island=new(-13.2f,0,-10.8f);
    public bool Recovering => recovery>0;
    public bool OnCliffRoute => cliffLeg>=0;
    // Read-only route diagnostics and a test hook choosing the next trip type.
    internal int CliffLeg => cliffLeg;
    // First leg of a rock route: an ordinary walk across the lawn to the foot of the rocks.
    internal bool CliffApproach => cliffLeg==0 && !airborne && wall==WallMode.None;
    internal static bool TraceClimb;
    internal string ClimbDebug { get; private set; }="";
    internal bool BalconyTrip => balconyTrip;
    internal void ChooseNextTrip(bool balcony) => nextBalcony=balcony;
    public bool LeavingPond => shoreExit;
    internal bool GardenPond { get; set; }=true;
    public bool Sprinting { get; private set; }
    public bool Airborne => airborne;
    public bool Flying => airborne && flying;
    // (U.4.5) Presentation of air time. Flying is the physical glide (every Tamagochi spreads its wings
    // and tries from a perch); GuidedFlight is a glide by a Tamagochi that passes the existing flight
    // predicate (TamagochiTraversalProfile.CanConsiderCrossingFlight), the only case posed as flight.
    // Airborne alone is a jump or a fall, never flight.
    public bool GuidedFlight => airborne && flying && guidedFlight;
    internal TamagochiAirPhase AirPhase { get; private set; }
    internal const float TakeoffSeconds=.3f, LandingSeconds=.35f;
    private bool guidedFlight, landedFromFlight, wasAirborne;
    private float airTime, sinceLanding=LandingSeconds;
    public float GroundSpeed { get; private set; }
    public float BlockedTime { get; private set; }

    // ---- Climbing a wall (pillar sides, rock steps) --------------------------------------------
    // One executor for every climb: up the face at the Power climbing speed, a pull-up over the
    // edge onto the top, or the same in reverse to climb down. The body stays at its own radius
    // from the face, so paws and feet touch it, and never passes through the stone.
    private enum WallMode { None, Up, Mount, Dismount, Down }
    private WallMode wall;
    private Vector3 wallNormal, wallFrom, wallTo;
    private float wallTopY, wallGroundY, wallSpeed, wallTime, wallMountSeconds, wallContactLost;
    public bool WallClimbing => wall!=WallMode.None;
    // Climbed distance (drives the hand-over-hand cycle) and pull-up progress (-1 outside it).
    internal float WallPhase { get; private set; }
    internal float MountProgress => wall is WallMode.Mount or WallMode.Dismount ? Mathf.Clamp(wallTime/wallMountSeconds,0,1) : -1;
    internal bool WallDescending => wall is WallMode.Dismount or WallMode.Down;
    internal Vector3 WallNormal => wallNormal;
    // Height of the body origin above the floor it stands on (the collider's lowest point on the floor).
    internal static float StandOffset(CharacterBody3D body)
    {
        if (TamagochiBody.Collider(body) is not {} shape) return 0;
        return TamagochiBody.SoleBelowRoot(shape)+.006f;
    }
    internal static float BodyRadius(CharacterBody3D body) =>
        TamagochiBody.Collider(body)?.Shape switch { CapsuleShape3D c=>c.Radius, SphereShape3D s=>s.Radius, _=>.15f };
    // Where the body origin hangs when its paws reach the top edge (shoulders about .2 above it).
    private float HangY(CharacterBody3D body) => wallTopY+StandOffset(body)-TamagochiTraversalProfile.ClimbHangBelowTop;

    // `outward` points out of the face toward the Tamagochi; `stand` is the body position on the top.
    public bool BeginWallClimb(CharacterBody3D body,Vector3 outward,float topY,Vector3 stand,PetState pet)
    {
        float baseY=body.Position.Y-StandOffset(body);
        if(!TamagochiTraversalProfile.CanReachClimbTop(pet,baseY,topY) || !HasClimbTop(body,stand))
        {
            WallFailure="climb exceeds reach or top is blocked";
            return false;
        }
        outward.Y=0; wallNormal=outward.LengthSquared()>.0001f ? outward.Normalized() : Vector3.Back;
        wallTopY=topY; wallTo=stand; wallGroundY=body.Position.Y; wallSpeed=TamagochiTraversalProfile.ClimbSpeed(pet);
        wallMountSeconds=TamagochiTraversalProfile.MountSeconds(pet);
        wall=body.Position.Y>=HangY(body)-.01f ? WallMode.Mount : WallMode.Up;
        wallFrom=body.Position; wallTime=0; WallPhase=0; wallStall=wallContactLost=0; WallFailure="";
        airborne=flying=climbing=false; speed=vertical=0; GroundSpeed=0; BlockedTime=0;
        body.Rotation=new(0,Mathf.Atan2(-wallNormal.X,-wallNormal.Z),0);
        return true;
    }

    // Climbing down: from standing on the top, back over the edge to `hang` (against the face)
    // and down to the floor at `groundY`, facing the face the whole way.
    public void BeginWallDescent(CharacterBody3D body,Vector3 outward,float topY,Vector3 hang,float groundY,PetState pet)
    {
        outward.Y=0; wallNormal=outward.LengthSquared()>.0001f ? outward.Normalized() : Vector3.Back;
        wallTopY=topY; wallGroundY=groundY+StandOffset(body); wallSpeed=TamagochiTraversalProfile.DescentSpeed(pet);
        wallMountSeconds=TamagochiTraversalProfile.MountSeconds(pet);
        wallFrom=body.Position; wallTo=new(hang.X,HangY(body),hang.Z);
        wall=WallMode.Dismount; wallTime=0; WallPhase=0; wallStall=wallContactLost=0; WallFailure="";
        airborne=flying=climbing=false; speed=vertical=0; GroundSpeed=0;
        body.Rotation=new(0,Mathf.Atan2(-wallNormal.X,-wallNormal.Z),0);
    }

    internal static bool HasClimbTop(CharacterBody3D body,Vector3 stand)
    {
        var pose=body.GlobalTransform;
        pose.Origin=body.GetParent() is Node3D parent ? parent.ToGlobal(stand) : stand;
        pose.Origin+=Vector3.Up*.06f;
        using var hit=new KinematicCollision3D();
        return !body.TestMove(pose,Vector3.Zero,hit,.001f,true) &&
            body.TestMove(pose,Vector3.Down*.12f,hit) &&
            hit.GetNormal().Y>=TamagochiTraversalProfile.ClimbTopMinUpNormal;
    }

    // Floor within a few centimetres of the feet. One single sweep is not enough: at certain lengths the engine misses
    // a floor 6 mm away and finds it with a shorter one. It may also touch the face first, so every contact counts.
    private static bool FloorBelow(CharacterBody3D body)
    {
        foreach(float reach in new[]{.03f,.07f})
            if(body.MoveAndCollide(Vector3.Down*reach,testOnly:true,maxCollisions:4) is {} floor &&
                Enumerable.Range(0,floor.GetCollisionCount()).Any(i=>floor.GetNormal(i).Y>.52f))return true;
        return false;
    }
    private bool FollowWall(CharacterBody3D body,float dt,ref Vector3 target)
    {
        var space=body.GetWorld3D().DirectSpaceState;
        bool Holds(Vector3 normal,GodotObject? collider) =>
            Math.Abs(normal.Y)<TamagochiTraversalProfile.ClimbFaceMaxVerticalNormal &&
            normal.Dot(wallNormal)>.25f && collider?.HasMeta("unclimbable")!=true;

        var from=body.GlobalPosition+Vector3.Up*.2f;
        var probe=PhysicsRayQueryParameters3D.Create(from,from-wallNormal*.8f,1);
        var hit=space.IntersectRay(probe);
        bool usable=hit.Count>0 && Holds((Vector3)hit["normal"],hit["collider"].AsGodotObject());
        if(!usable)
        {
            // The radius can touch a rounded edge off the centre line. Sweep the
            // actual body slightly above its feet so the floor cannot mask the grip.
            var pose=body.GlobalTransform;
            pose.Origin+=Vector3.Up*.05f;
            using var contactHit=new KinematicCollision3D();
            if(body.TestMove(pose,-wallNormal*.22f,contactHit) &&
                Holds(contactHit.GetNormal(),contactHit.GetCollider()))
            {
                wallContactLost=0;
                return true;
            }

            wallContactLost+=dt;
            wallStall+=dt;
            if(wallContactLost>.25f || wallStall>1.5f) AbortWall(body,"lost contact with climbing surface");
            return false;
        }

        wallContactLost=0;
        var contact=(Vector3)hit["position"]+wallNormal*(BodyRadius(body)+.025f);
        var correction=contact-body.GlobalPosition;
        correction.Y=0;
        target+=correction.LimitLength(wallSpeed*dt);
        return true;
    }

    private void AbortWall(CharacterBody3D body,string reason)
    {
        WallFailure=RouteFailure=reason;
        StopCliffRoute();
        airborne=true;
        flying=climbing=airborneJump=rebounded=landingTumble=false;
        peak=body.Position.Y;
        vertical=0;
        airDirection=Vector3.Zero;
        lockedHeading=0;
    }

    internal string WallFailure { get; private set; }="";
    private float wallStall;
    // Sweep the actual collider in short steps; never bypass walls or the top edge.
    internal static bool MoveClimbingBody(CharacterBody3D body,Vector3 target)
    {
        var delta=target-body.Position;
        int steps=Mathf.Max(1,Mathf.CeilToInt(delta.Length()/.05f));
        for(int i=0;i<steps;i++)
            if(body.MoveAndCollide((target-body.Position)/(steps-i),safeMargin:.001f) is {} hit && hit.GetRemainder().Length()>.002f)
                return false;
        return body.Position.DistanceTo(target)<.004f;
    }
    private void StepWall(CharacterBody3D body,float dt)
    {
        var p=body.Position;
        bool Move(Vector3 target)
        {
            bool reached=MoveClimbingBody(body,target);
            if(!reached && wall==WallMode.Up)
            {
                // Rounded faces can widen above the current grip. Step out by a bounded
                // amount before continuing upward, rather than pushing through the bulge.
                MoveClimbingBody(body,body.Position+wallNormal*Mathf.Min(.025f,wallSpeed*dt));
                reached=MoveClimbingBody(body,new(body.Position.X,target.Y,body.Position.Z));
            }
            if(reached) wallStall=0;
            else wallStall+=dt;
            if(wallStall>1.5f) AbortWall(body,"climbing surface obstructed");
            return reached;
        }
        switch (wall)
        {
            case WallMode.Up:
            {
                float hang=HangY(body);
                float y=Mathf.MoveToward(p.Y,hang,wallSpeed*dt);
                var target=new Vector3(p.X,y,p.Z);
                if(!FollowWall(body,dt,ref target)) break;
                Move(target); WallPhase+=Mathf.Abs(body.Position.Y-p.Y);
                if (wall!=WallMode.None && body.Position.Y>=hang-.004f) { wall=WallMode.Mount; wallFrom=body.Position; wallTime=0; }
                break;
            }
            case WallMode.Mount:
            {
                // Pull up first (the body rises beside the face, clear of the edge), then over it.
                if(!HasClimbTop(body,wallTo))
                {
                    AbortWall(body,"climb top lost support");
                    break;
                }
                float nextTime=wallTime+dt, k=Mathf.Clamp(nextTime/wallMountSeconds,0,1);
                float rise=Mathf.SmoothStep(0,1,Mathf.Clamp(k/.55f,0,1)), over=Mathf.SmoothStep(0,1,Mathf.Clamp((k-.45f)/.55f,0,1));
                float top=wallTo.Y+.02f;
                var target=new Vector3(Mathf.Lerp(wallFrom.X,wallTo.X,over),
                    Mathf.Lerp(wallFrom.Y,top,rise)-(top-wallTo.Y)*over,
                    Mathf.Lerp(wallFrom.Z,wallTo.Z,over));
                if(Move(target)) wallTime=nextTime;
                WallPhase+=body.Position.DistanceTo(p);
                if (wall!=WallMode.None && k>=1 && body.Position.DistanceTo(wallTo)<.004f) wall=WallMode.None;
                break;
            }
            case WallMode.Dismount:
            {
                // Back over the edge first, then down beside the face.
                float nextTime=wallTime+dt, k=Mathf.Clamp(nextTime/wallMountSeconds,0,1);
                float back=Mathf.SmoothStep(0,1,Mathf.Clamp(k/.55f,0,1)), lower=Mathf.SmoothStep(0,1,Mathf.Clamp((k-.45f)/.55f,0,1));
                float lift=wallFrom.Y+.02f;
                var target=new Vector3(Mathf.Lerp(wallFrom.X,wallTo.X,back),
                    Mathf.Lerp(wallFrom.Y,lift,back)+(wallTo.Y-lift)*lower,
                    Mathf.Lerp(wallFrom.Z,wallTo.Z,back));
                if(Move(target)) wallTime=nextTime;
                WallPhase+=body.Position.DistanceTo(p);
                if (wall!=WallMode.None && k>=1 && body.Position.DistanceTo(wallTo)<.004f) wall=WallMode.Down;
                break;
            }
            case WallMode.Down:
            {
                float y=Mathf.MoveToward(p.Y,wallGroundY,wallSpeed*dt);
                var target=new Vector3(p.X,y,p.Z);
                if(!FollowWall(body,dt,ref target)) break;
                Move(target); WallPhase+=Mathf.Abs(body.Position.Y-p.Y);
                if (wall!=WallMode.None && body.Position.Y<=wallGroundY+.004f)
                {
                    if(FloorBelow(body))
                        wall=WallMode.None;
                    else AbortWall(body,"climb foot lost support");
                }
                break;
            }
        }
    }

    // The climbing pose for the current wall step (after the owner's ordinary MovePose).
    internal void PoseClimb(Node3D art)
    {
        if (wall==WallMode.None || art is not ImportedTamagochi model) return;
        ImportedTamagochi.WallClimbPose(model,WallPhase*TamagochiTraversalProfile.ClimbPhasePerMetre,MountProgress,WallDescending);
    }

    // Carry the committed exit plan to the summit and verify needs there.
    private bool summitFlight, summitLaunched;
    private float summitPause;
    private float summitLaunchY;
    internal void PlanSummitFlight(bool fly) => summitFlight=fly;

    public void Reset()
    {
        speed=vertical=recovery=0;
        airborne=flying=Sprinting=walking=false;
        visualSwimming=false;drivenFrame=ulong.MaxValue;
        climbing=balconyJump=false;
        airborneJump=rebounded=landingTumble=rampApproach=rampContact=false;
        guidedFlight=landedFromFlight=wasAirborne=false; airTime=0; sinceLanding=LandingSeconds; AirPhase=TamagochiAirPhase.None;
        lockedHeading=bankTime=waterTime=shoreRest=0;
        shoreExit=false;
        GroundSpeed=BlockedTime=0;
        balconyExitLeg=-1;
        cliffLeg=-1; wall=WallMode.None;
    }

    public void StopCliffRoute() { cliffLeg=-1; balconyJump=rampApproach=summitLaunched=false; wall=WallMode.None; }
    // Climb route watchdog: the last reason a climb was abandoned (diagnostics only).
    internal const float RouteGiveUp=8;
    internal string RouteFailure { get; private set; }="";
    internal bool CliffRouteCompleted { get; private set; }
    private float routeStall;
    private Vector3 routeAnchor;
    // Pressed against the edge right next to the target (e.g. the ramp end meeting the balcony):
    // after a second without movement the point is reached, the Tamagochi does not wait for a timeout.
    private bool NearlyThere(float flatDistance) => routeStall>1 && flatDistance<.45f;

    public void ClearBlocked() => BlockedTime=0;

    public void Tumble() { recovery=5.40f; speed=0; }

    public void LeapFromBed(CharacterBody3D actor,PetState tamagochi)
    {
        var direction=actor.Position-TamagochiRest.Bed;
        direction.Y=0;
        Launch(actor,direction.LengthSquared()>.01f ? direction.Normalized() : Vector3.Back,
            TamagochiTraversalProfile.CanGlideFromGardenEdge(tamagochi) && GD.Randf()<.65f,TamagochiTraversalProfile.BedJump.Pace);
        vertical=TamagochiTraversalProfile.BedJump.Impulse;
    }

    // A deliberate takeoff from a perch: every Tamagochi spreads its wings and tries. Fly decides the
    // pace, sinking and distance. These world-unit coefficients are MoriGarden tuning.
    public void GlideFromPerch(CharacterBody3D actor,Vector3 heading,PetState tamagochi)
    {
        var flight=TamagochiTraversalProfile.Flight(tamagochi);
        heading.Y=0; heading=heading.LengthSquared()>.0001f ? heading.Normalized() : Vector3.Back;
        Launch(actor,heading,true,flight.LaunchPace);
        guidedFlight=TamagochiTraversalProfile.CanConsiderCrossingFlight(tamagochi);
        vertical=flight.Impulse;
        // Straight out in the chosen direction until it lands (no circling back over the perch).
        lockedHeading=60;
    }

    internal bool LaunchWaterJump(CharacterBody3D actor,Vector3 heading,PetState tamagochi,bool glide)
    {
        if(airborne || wall!=WallMode.None || actor.MoveAndCollide(Vector3.Down*.12f,testOnly:true) is not { } floor ||
            floor.GetNormal().Y<.55f) return false;
        if(glide) GlideFromPerch(actor,heading,tamagochi);
        else
        {
            var jump=TamagochiTraversalProfile.WaterJump(tamagochi);
            Launch(actor,heading,false,jump.Pace);
            vertical=jump.Impulse;
            lockedHeading=2;
        }
        return true;
    }

    // Off the flat ground on its own wings: a stronger beat than the step off a ledge.
    internal static TamagochiFlight TakeOff(PetState pet)=>TamagochiTraversalProfile.Flight(pet) with { Impulse=3.6f+2.0f*TamagochiTraversalProfile.FlightSkill(pet) };
    internal bool LaunchFlight(CharacterBody3D actor,Vector3 heading,PetState tamagochi)
    {
        if(!LaunchWaterJump(actor,heading,tamagochi,true))return false;
        vertical=TakeOff(tamagochi).Impulse;return true;
    }

    // A measured hop to one place, for a gap in a bridge or the next stone.
    internal bool LaunchHop(CharacterBody3D actor,Vector3 target,float impulse,float dt)
    {
        if(airborne || wall!=WallMode.None || actor.MoveAndCollide(Vector3.Down*.12f,testOnly:true) is not { } floor ||
            floor.GetNormal().Y<.55f) return false;
        var way=target-actor.Position;float seconds=new TamagochiJump(impulse,1).DescendingTime(way.Y,dt);way.Y=0;
        if(!float.IsFinite(seconds) || seconds<.1f)return false;
        Launch(actor,way.Normalized(),false,Mathf.Min(way.Length()/seconds,4.2f));
        vertical=impulse;lockedHeading=2;
        return true;
    }

    // Sweep the same body, in the same vertical-then-horizontal order as
    // Advance. A blocked candidate can be rejected without moving the actor.
    internal static bool TryJumpLanding(CharacterBody3D actor,TamagochiJump jump,Vector3 heading,
        float dt,out Vector3 landing,Func<Vector3,bool>? touchesWater=null) =>
        TryAirLanding(actor,jump,heading,dt,out landing,touchesWater,null);

    internal static bool TryFlightLanding(CharacterBody3D actor,TamagochiFlight flight,Vector3 heading,
        float dt,out Vector3 landing,Func<Vector3,bool>? touchesWater=null,Vector3? start=null) =>
        TryAirLanding(actor,flight.Launch,heading,dt,out landing,touchesWater,flight,start);

    private static bool TryAirLanding(CharacterBody3D actor,TamagochiJump launch,Vector3 heading,float dt,
        out Vector3 landing,Func<Vector3,bool>? touchesWater,TamagochiFlight? flight,Vector3? start=null)
    {
        var transform=actor.GlobalTransform;
        if(start is Vector3 origin)transform.Origin=origin;
        float velocity=launch.Impulse,pace=launch.Pace;
        using var collision=new KinematicCollision3D();
        for(float time=0;time<(flight.HasValue ? 60 : 3);time+=dt)
        {
            if(velocity<=0 && touchesWater?.Invoke(transform.Origin)==true)break;
            if(flight is TamagochiFlight glide) glide.Advance(ref velocity,ref pace,dt);
            else velocity=TamagochiTraversalProfile.JumpVelocity(velocity,dt);
            var horizontal=heading*(pace*dt);
            var verticalTravel=Vector3.Up*(velocity*dt);
            if(actor.TestMove(transform,verticalTravel,collision))
            {
                landing=transform.Origin+collision.GetTravel();
                return velocity<0 && collision.GetNormal().Y>.52f && touchesWater?.Invoke(landing)!=true;
            }
            transform.Origin+=verticalTravel;
            if(actor.TestMove(transform,horizontal,collision))break;
            transform.Origin+=horizontal;
        }
        landing=transform.Origin;
        return false;
    }

    private void Launch(CharacterBody3D actor,Vector3 heading,bool glide,float pace)
    {
        airborne=true; climbing=false; peak=actor.Position.Y;
        flying=glide; guidedFlight=glide; landedFromFlight=false;
        airborneJump=true; rebounded=landingTumble=false;
        vertical=(glide ? TamagochiTraversalProfile.EdgeFlight(pace) : TamagochiTraversalProfile.EdgeHop(pace)).Impulse;
        airDirection=heading*pace;
    }

    public Vector3? CliffTarget(Vector3 at,float dt,bool begin)
    {
        if (begin && cliffLeg<0)
        {
            balconyExitLeg=-1;
            cliffLeg=0; pastStone=false; balconyTrip=nextBalcony; nextBalcony=!nextBalcony;
            cliffTime=balconyTrip ? 80 : 34; approachTime=0; summitLaunched=false; summitPause=0;
            routeStall=0; routeAnchor=at; RouteFailure="";CliffRouteCompleted=false;
        }
        if (cliffLeg<0) return null;
        // After the leap from the summit the trip is over once the Tamagochi is down (on land or in water).
        if (summitLaunched && !airborne && at.Y<summitLaunchY-.4f) { summitLaunched=false; StopCliffRoute();CliffRouteCompleted=true; return null; }
        // The trip's time runs on the rocks themselves (not while climbing a face); the walk to
        // the shore has its own, longer limit, so slow walkers do not run out on the first rock.
        if (cliffLeg==0) { approachTime+=dt; if (approachTime>120) { RouteFailure="too far from the rocks"; StopCliffRoute(); return null; } }
        else if (wall==WallMode.None) cliffTime-=dt;
        // Route progress: standing still (not a jump in flight) for long means the way is blocked.
        if (airborne || at.DistanceTo(routeAnchor)>.25f) { routeAnchor=at; routeStall=0; } else routeStall+=dt;
        if (routeStall>RouteGiveUp) { RouteFailure="no progress on the climb"; StopCliffRoute(); return null; }
        if (cliffLeg==1 && SteppingStone(at) is {} stone) { climbGoalY=stone.Y; rampApproach=false; return stone; }
        if (balconyTrip) return BalconyTarget(at);
        rampApproach=false;
        Vector3 target=cliffLeg switch
        {
            0=>new(1.6f,0,-9.4f),
            1=>GardenArt.FirstRockStep,
            5=>new(-6.2f,0,-13.1f),
            _=>GardenArt.Ledges[cliffLeg-1].Center+Vector3.Up*GardenArt.Ledges[cliffLeg-1].Size.Y*.5f
        };
        climbGoalY=target.Y;
        var delta=target-at; delta.Y=0;
        // A ledge counts only when the Tamagochi is up on it, never while standing at its foot.
        bool high=cliffLeg is 0 or 5 || at.Y>=target.Y-.16f;
        if (!airborne && high && (delta.Length()<.46f || NearlyThere(delta.Length()))) { cliffLeg++; routeStall=0; }
        // Out of time ends the trip, but never in mid-air: the summit flight lands first.
        if (cliffTime<=0 && !airborne || cliffLeg>5) { CliffRouteCompleted=cliffLeg>5;cliffLeg=-1; return null; }
        return target;
    }

    // From the shore to the first rock over the flat stone; who swims there climbs out at the rock itself.
    private Vector3? SteppingStone(Vector3 at)
    {
        var way=GardenArt.SteppingStone-at;way.Y=0;
        if (!airborne && (at.Y>.55f || at.Y>.16f && way.Length()<.33f)) pastStone=true;
        return pastStone || GardenPond && !airborne && GardenArt.IsPondWater(at) ? null : GardenArt.SteppingStone;
    }

    // Down from a high place: over open water, never onto the island or the rocks below, or else on wings to free ground.
    // Turns the wanted direction (and quickens a plain jump) only as far as needed.
    private static Vector3 OpenDescent(CharacterBody3D body,Vector3 wanted,PetState pet,bool glide,ref float pace)
    {
        if (body.Position.Y<2.2f || MarbleIsle.Here) return wanted;
        wanted.Y=0;wanted=wanted.Normalized();
        bool Water(Vector3 at)=>GardenArt.IsPondWater(at-Vector3.Up*.03f);
        bool ClearOfIsland(Vector3 at)=>new Vector2(at.X-Island.X,at.Z-Island.Z).Length()>3.35f;
        Vector3? ground=null;float groundPace=pace;
        foreach(float speed in glide ? new[]{pace} : new[]{pace,pace+.7f,pace+1.4f})
            foreach(float turned in new[]{0f,.3f,-.3f,.6f,-.6f,.9f,-.9f,1.2f,-1.2f})
            {
                var heading=wanted.Rotated(Vector3.Up,turned);
                bool dry=glide ? TryFlightLanding(body,TamagochiTraversalProfile.Flight(pet),heading,1f/30,out var landing,Water) :
                    TryJumpLanding(body,new(TamagochiTraversalProfile.EdgeHop(speed).Impulse,speed),heading,1f/30,out landing,Water);
                if (!dry && Water(landing) && ClearOfIsland(landing)) { pace=speed; return heading; }
                if (dry && glide && landing.Y<.6f && ClearOfIsland(landing) && ground==null) { ground=heading; groundPace=speed; }
            }
        pace=groundPace;
        return ground ?? wanted;
    }

    private Vector3? BalconyTarget(Vector3 at)
    {
        var ledges=GardenArt.Ledges;
        int rail=ledges.Length+4;
        rampApproach=cliffLeg>=rail-3 && cliffLeg<=rail-2;
        Vector3 target=cliffLeg switch
        {
            0=>new(1.6f,0,-9.4f),
            1=>GardenArt.FirstRockStep,
            _ when cliffLeg<=ledges.Length=>ledges[cliffLeg-1].Center+
                Vector3.Up*ledges[cliffLeg-1].Size.Y*.5f,
            _ when cliffLeg==rail-3=>GardenArt.BalconyRampStart,
            _ when cliffLeg==rail-2=>GardenArt.BalconyLandingTurn,
            _ when cliffLeg==rail-1=>GardenArt.BalconyEntry,
            _ when cliffLeg==rail=>GardenArt.BalconyRail,
            _=>GardenArt.BalconyRail+Vector3.Back*3.8f
        };
        var offset=target-at; offset.Y=0;
        climbGoalY=target.Y;
        float arrivalDistance=cliffLeg==rail-2 ? .13f : .39f;
        float arrivalHeight=cliffLeg==rail-2 ? .055f : .16f;
        bool heightReached=cliffLeg==0 || at.Y>=target.Y-arrivalHeight;
        if (!airborne && heightReached && (offset.Length()<arrivalDistance || NearlyThere(offset.Length())))
        {
            cliffLeg++; routeStall=0;
            if (cliffLeg==rail+1) balconyJump=true;
        }
        if (cliffTime>0 && cliffLeg<=rail+1 && (cliffLeg<=rail || offset.Length()>.39f)) return target;
        // Keep the takeoff target until the Tamagochi leaves the railing.
        if (balconyJump) return GardenArt.BalconyRail+Vector3.Back*3.8f;
        CliffRouteCompleted=cliffTime>0 && cliffLeg>=rail+1;
        cliffLeg=-1; rampApproach=false;
        return null;
    }

    public Vector3 RouteOffUpperPlatform(Vector3 at,Vector3 target)
    {
        // A normal ground-level goal from the balcony returns through the broad landing.
        // Deliberate summit flights retain ownership of their original cliff route.
        if(cliffLeg<0 && !airborne)
        {
            if(balconyExitLeg>=0 && target.Y>=6.9f){balconyExitLeg=-1;rampApproach=false;}
            if(balconyExitLeg<0 && at.Y is >7.2f and <8.15f && at.X is >-14.05f and <-9.3f &&
                at.Z is >-21.25f and <-16.1f && target.Y<6.9f) balconyExitLeg=0;
            if(balconyExitLeg>=0)
            {
                Vector3 goal=balconyExitLeg switch {
                    0=>GardenArt.BalconyEntry,1=>GardenArt.BalconyLandingTurn,
                    2=>GardenArt.BalconyRampEnd+Vector3.Left*.05f,_=>GardenArt.BalconyRampExit };
                rampApproach=balconyExitLeg>=2;
                if(new Vector2(at.X-goal.X,at.Z-goal.Z).Length()>.23f)return goal;
                balconyExitLeg++;
                if(balconyExitLeg<4)return RouteOffUpperPlatform(at,target);
                balconyExitLeg=-1;rampApproach=false;
            }
        }
        if (cliffLeg>=0 || !OnUpperPlatform(at)) return target;
        var exit=GardenArt.WaterfallExit;
        if (at.DistanceSquaredTo(exit)>.16f) return exit;
        return exit+WaterfallHeading(at)*2;
    }

    private static bool OnUpperPlatform(Vector3 at) => at.Y is >5.15f and <5.78f &&
        at.X is >-10.10f and <-6.95f && at.Z is >-21.72f and <-18.26f;

    private static Vector3 WaterfallHeading(Vector3 at)
    {
        var direction=new Vector3(-11,at.Y,-16.64f)-at;
        return direction.Normalized();
    }

    public bool Recover(Node3D art,float dt)
    {
        if (recovery<=0) return false;
        if(art.GetParent() is CharacterBody3D actor)visualBindings.GetValue(actor,_=>new()).Motion=this;
        drivenFrame=Engine.GetPhysicsFrames();
        float flat=Mathf.SmoothStep(0,1,Mathf.Clamp((recovery-2)/.40f,0,1));
        recovery=Mathf.Max(0,recovery-dt);
        ImportedTamagochi.StandUpPose(art,Quaternion.FromEuler(new(Mathf.Pi/2,0,0)),Vector3.Up*.16f,1-flat);
        return true;
    }

    public bool IsSwimmingAt(Vector3 at) => GardenPond && !airborne && GardenArt.IsPondWater(at);
    public bool IsSwimmingAt(CharacterBody3D body) => GardenPond && !airborne && TamagochiBody.InPond(body,body.Position);

    // Read-only runtime telemetry for navigation diagnostics; never saved.
    internal Vector3 LastRequest { get; private set; }
    internal int StepCount { get; private set; }

    public bool Step(CharacterBody3D body,Vector3 direction,PetState pet,bool running,bool water,float dt,
        bool ledges,out bool hardLanding,bool directIsland=false,bool leavingIsland=false,bool allowIslandDrift=false,float? expeditionSurface=null,float? paceLimit=null)
    {
        LastRequest=direction; StepCount++;
        visualBindings.GetValue(body,_=>new()).Motion=this;
        visualSwimming=water;drivenFrame=Engine.GetPhysicsFrames();
        if (wall!=WallMode.None)
        {
            StepWall(body,dt); hardLanding=false;
            GroundSpeed=0; walking=false; BlockedTime=0; Sprinting=false;
            UpdateAirPhase(dt);
            return false;
        }
        if (!airborne && !water && !rampContact && FlatLawn(body)) SnapLawn(body);
        if (!airborne && !water && cliffLeg<0 && direction.LengthSquared()>.04f)
        {
            float target=Mathf.Atan2(direction.X,direction.Z);
            float angle=Mathf.Abs(Mathf.AngleDifference(body.Rotation.Y,target));
            body.Rotation=new(0,Mathf.RotateToward(body.Rotation.Y,target,dt*1.65f),0);
            if (angle>1.05f) direction=Vector3.Zero;
        }
        var start=body.Position;
        Advance(body,direction,pet,running,water,dt,ledges,out hardLanding,directIsland,leavingIsland,allowIslandDrift,expeditionSurface==null,paceLimit);
        if (water && !airborne && body.Position.Y<0 && TamagochiBody.InPond(body,body.Position))
            body.MoveAndCollide(Vector3.Up*Mathf.Min(-body.Position.Y,dt*3.2f));
        if(water && expeditionSurface is float surface)
        {
            if(airborne && vertical<=0 && body.Position.Y<=surface)
            {
                airborne=flying=airborneJump=false;
                vertical=lockedHeading=0;
            }
            if(!airborne)
                body.MoveAndCollide(Vector3.Up*Mathf.Clamp(surface-.10f-body.Position.Y,-dt*3.2f,dt*3.2f));
        }
        var travel=body.Position-start; travel.Y=0;
        float actualSpeed=travel.Length()/Mathf.Max(dt,.001f);
        GroundSpeed=Mathf.Lerp(GroundSpeed,actualSpeed,1-Mathf.Exp(-15*dt));
        walking=direction.LengthSquared()>.0256f && GroundSpeed>(walking ? .085f : .19f);
        BlockedTime=direction.LengthSquared()>.16f && GroundSpeed<.13f && !airborne ? BlockedTime+dt : 0;
        Sprinting=Sprinting && GroundSpeed>=3.15f;
        var facing=airborne ? airDirection : travel;
        if ((water && walking && actualSpeed>.12f) || (flying && facing.LengthSquared()>.00001f) || cliffLeg>=0 && !airborne && walking)
            body.Rotation=new(0,Mathf.RotateToward(body.Rotation.Y,Mathf.Atan2(facing.X,facing.Z),dt*1.65f),0);
        UpdateAirPhase(dt);
        return walking;
    }

    // Jump (rising), fall, takeoff and guided flight in the air; landing just after a guided
    // flight; recovery after a hard landing. Read by poses and diagnostics only.
    private void UpdateAirPhase(float dt)
    {
        if(airborne){airTime=wasAirborne ? airTime+dt : 0;if(GuidedFlight)landedFromFlight=true;sinceLanding=0;}
        else{airTime=0;sinceLanding=wasAirborne ? 0 : sinceLanding+dt;if(sinceLanding>=LandingSeconds)landedFromFlight=false;}
        wasAirborne=airborne;
        AirPhase=recovery>0 ? TamagochiAirPhase.Recovery :
            airborne ? (GuidedFlight ? (airTime<TakeoffSeconds ? TamagochiAirPhase.Takeoff : TamagochiAirPhase.GuidedFlight) : vertical>0 ? TamagochiAirPhase.Jump : TamagochiAirPhase.Fall) :
            landedFromFlight ? TamagochiAirPhase.Landing : TamagochiAirPhase.None;
    }

    public static Vector3 AvoidNeighbors(CharacterBody3D actor,Vector3 intent)
        =>AvoidNeighbors(actor,intent,null,null);

    internal static Vector3 AvoidNeighbors(CharacterBody3D actor,Vector3 intent,Vector3? player,DetourSideMemory? sides)
    {
        float length=intent.Length();
        if (length<.30f) return intent;
        Vector3 heading=intent/length;
        Vector3 side=heading.Cross(Vector3.Up);
        float nearest=float.MaxValue,preferred=0,strength=0;
        void Consider(Vector3 delta,float reach,float width,float deadband,float turn)
        {
            delta.Y=0;
            float ahead=heading.Dot(delta),across=side.Dot(delta);
            if(ahead<=.03f || ahead>reach || Mathf.Abs(across)>width || delta.LengthSquared()>=nearest)return;
            nearest=delta.LengthSquared();
            preferred=across>deadband ? -1 : 1;
            strength=turn;
        }
        foreach (var node in actor.GetTree().GetNodesInGroup("GardenTamagochi"))
        {
            if (node is not CharacterBody3D other || other==actor || !other.IsVisibleInTree() ||
                Mathf.Abs(other.Position.Y-actor.Position.Y)>.35f) continue;
            Consider(other.Position-actor.Position,.60f,.31f,.025f,.9f);
            if(preferred!=0 && sides==null)break;
        }
        if(player is {} at)
        {
            var delta=at-actor.Position;delta.Y=0;
            if(Mathf.Abs(at.Y-actor.Position.Y)<.6f && delta.LengthSquared()<1.15f*1.15f)
                Consider(delta,1.15f,.65f,.03f,1.5f);
        }
        if(preferred==0)return intent;
        float chosen=sides?.Preferred(preferred) ?? preferred;
        if(sides?.Side!=chosen)sides?.Choose(chosen);
        return (heading+side*(chosen*strength)).Normalized()*length;
    }

    private void Advance(CharacterBody3D body,Vector3 direction,PetState pet,bool running,bool water,float dt,
        bool ledges,out bool hardLanding,bool directIsland,bool leavingIsland,bool allowIslandDrift,bool gardenWater,float? paceLimit)
    {
        hardLanding=false;
        bool struggling=water && !TamagochiTraversalProfile.CanSwim(pet);
        shoreRest=Mathf.Max(0,shoreRest-dt);
        var positionOnMap=new Vector3(body.Position.X,0,body.Position.Z);
        if (gardenWater && water && !airborne)
        {
            if (waterTime<=0)
            {
                var fromCenter=positionOnMap-GardenArt.Pond;
                deepWaterTarget=GardenArt.Pond+(fromCenter.X>1 ? new Vector3(-2,0,6.2f) : new Vector3(5.5f,0,3.8f));
                driftingToIsland=allowIslandDrift && positionOnMap.DistanceTo(Island)<7.8f && GD.Randf()<.22f;
                // A non-swimmer paddles for the nearest land: the island only when it is clearly closer.
                if (struggling && driftingToIsland && positionOnMap.DistanceTo(Island)>positionOnMap.DistanceTo(OutletApproach)*.6f) driftingToIsland=false;
                if (driftingToIsland) deepWaterTarget=Island+Vector3.Back*.65f;
                bankTime=0;
            }
            waterTime+=dt;
            // Non-swimmers flail for a moment, then make for the shore (no more drifting to deep
            // water for 24 s); anyone critically tired heads out at once.
            if (leavingIsland || (!directIsland && (struggling ? !driftingToIsland && waterTime>=1.5f
                : cliffLeg<0 && !GardenArt.IsPondWater(positionOnMap+direction))) || (!directIsland && pet.Energy<15))
                shoreExit=true;
            if (shoreExit)
            {
                var radial=positionOnMap-GardenArt.Pond;
                bool atOutlet=radial.Normalized().Dot(Outlet)>.997f && radial.Dot(Outlet)>GardenArt.PondRadius-3.5f;
                var target=atOutlet ? GardenArt.SwimExit : OutletApproach;
                direction=PondDirection(positionOnMap,target);
                if (struggling && !atOutlet) direction=direction.Rotated(Vector3.Up,Mathf.Sin(waterTime*1.23f)*.35f); // unsteady paddling
            }
            else if (struggling && !directIsland)
            {
                var course=driftingToIsland ? deepWaterTarget-positionOnMap : PondDirection(positionOnMap,deepWaterTarget);
                direction=course.Rotated(Vector3.Up,Mathf.Sin(waterTime*1.23f)*(driftingToIsland ? .20f : .48f));
            }
        }
        else if (gardenWater && !water)
        {
            waterTime=bankTime=0;
            driftingToIsland=false;
            if (shoreExit)
            {
                direction=GardenArt.SwimExit-positionOnMap;
                if (direction.Length()<.29f)
                {
                    shoreExit=false;
                    shoreRest=6;
                }

            }
            else if (shoreRest>0 && (positionOnMap-GardenArt.SwimExit).Length()<2.3f &&
                !direction.IsZeroApprox() && direction.Dot(Outlet)<0)
                direction=Outlet*1.7f;
        }
        float distance=direction.Length();
        float stopDistance=rampApproach ? .065f : .16f;
        Vector3 forward=direction.Normalized();
        // Water pace blends from paddling to swimming across Swim 50–250: no jump at Swim 100.
        float pace=water ? TamagochiTraversalProfile.FreeSwimPace(pet)
            : TamagochiWalkingPace.Evaluate(pet.Run,pet.RunAbility,running);
        if(paceLimit.HasValue && !water && !struggling)pace=Mathf.Min(pace,paceLimit.Value);
        speed=Mathf.MoveToward(speed,distance>stopDistance ? pace : 0,dt*(2.6f+pet.RunAbility*.004f));
        if (struggling) speed=Mathf.Min(speed,pace);
        Sprinting=!water && TamagochiWalkingPace.Sprints(pet.Run,pet.RunAbility,speed) && distance>.32f;
        float jumpSpeed=TamagochiTraversalProfile.JumpImpulse(pet,allowPower:cliffLeg>=0);
        bool jumpFromWater=water && !shoreExit && !struggling && !airborne && ledges && cliffLeg>0 && !summitLaunched &&
            climbGoalY-body.Position.Y is >.42f and <1.5f && distance>.18f && distance<(cliffLeg==1 ? 1.25f : 2.1f);
        if (water && !airborne && !jumpFromWater)
        {
            bankTime=Mathf.Max(0,bankTime-dt);
            var travel=forward*Mathf.Min(distance,speed*dt);
            bool crossingOutlet=shoreExit && (positionOnMap-GardenArt.Pond).Normalized().Dot(Outlet)>.997f;
            if (!crossingOutlet && bankTime>0 && forward.Dot(bankTangent)<.65f)
                travel=travel.Lerp(bankTangent*travel.Length(),.68f);
            var bank=body.MoveAndCollide(travel);
            if (bank!=null)
            {
                var surface=bank.GetNormal();
                var remainder=bank.GetRemainder();
                if (surface.Y>.55f && surface.Y<.995f)
                    body.MoveAndCollide(remainder.Slide(surface));
                else
                {
                    var normal=new Vector3(surface.X,0,surface.Z).Normalized();
                    var slide=remainder.Slide(normal);
                    var tangent=normal.Cross(Vector3.Up);
                    if (bankTime>0 ? tangent.Dot(bankTangent)<0 : tangent.Dot(slide)<0) tangent=-tangent;
                    float remainingDistance=bank.GetRemainder().Length();
                    var offset=(tangent+normal*.28f).Normalized()*remainingDistance;
                    if (body.MoveAndCollide(offset,testOnly:true)!=null)
                    {
                        // In a hollow between two rounded stones (the boulders at a rock's foot) the way along
                        // the bank runs into the next stone: stand off the bank and go round it the same way.
                        // Only a real dead end turns the swimmer back (turning back at every hollow trapped it).
                        var around=(tangent*.55f+normal*.85f).Normalized()*remainingDistance;
                        offset=body.MoveAndCollide(around,testOnly:true)==null ? around : (-tangent+normal*.28f).Normalized()*remainingDistance;
                    }
                    body.MoveAndCollide(offset);
                    bankTangent=offset.Normalized();
                    bankTime=.48f;
                }
            }
            return;
        }

        if (shoreExit && !water && !airborne && (positionOnMap-GardenArt.Pond).Length()<GardenArt.PondRadius+.95f &&
            (positionOnMap-GardenArt.Pond).Normalized().Dot(Outlet)>.990f)
        {
            if (body.Position.Y<0) body.MoveAndCollide(Vector3.Up*Mathf.Min(-body.Position.Y,dt*4));
            body.MoveAndCollide(forward*Mathf.Min(distance,speed*dt));
            return;
        }

        bool supported=jumpFromWater || FlatLawn(body) || (body.MoveAndCollide(Vector3.Down*.07f,testOnly:true) is { } floor &&
            floor.GetNormal().Y>.52f);
        var bedOffset=body.Position-TamagochiRest.Bed; bedOffset.Y=0;
        if (!airborne && supported && ledges && body.Position.Y is >.24f and <.53f &&
            bedOffset.LengthSquared()<1.45f*1.45f && (bedOffset+direction).LengthSquared()>1.7f*1.7f)
            LeapFromBed(body,pet);
        bool summitEdge=balconyJump || cliffLeg>=5 && !balconyTrip && supported && !airborne && HasDropAhead(body,forward,.53f);
        if(summitEdge && summitPause<2.5f)
        {
            summitPause+=dt; speed=0;
            var lookDirection=balconyTrip ? Vector3.Back : WaterfallHeading(body.Position);
            body.Rotation=new(0,Mathf.RotateToward(body.Rotation.Y,Mathf.Atan2(lookDirection.X,lookDirection.Z),dt*1.5f),0);
            if(summitPause>=2.5f)
                summitFlight=summitFlight && pet.Energy>=40 && pet.Fullness>=20;
            return;
        }
        if (!airborne && supported && balconyJump)
        {
            balconyJump=false; summitLaunched=true; summitLaunchY=body.Position.Y;
            float leap=2.2f;
            var open=OpenDescent(body,Vector3.Back,pet,summitFlight,ref leap);
            if (summitFlight) GlideFromPerch(body,open,pet);
            else { Launch(body,open,false,leap); lockedHeading=2; }
        }
        if (TraceClimb && cliffLeg>=0) ClimbDebug=$"sup {supported} trip {(balconyTrip ? 'B' : 'L')} leg {cliffLeg} goalY {climbGoalY:0.00} y {body.Position.Y:0.00} dist {distance:0.00} jump {jumpSpeed:0.0} ramp {rampApproach} air {airborne}";
        // Low steps on the route (the balcony railing) are hopped onto; taller faces are climbed
        // (see the stone contact below), not jumped.
        // Over the flat stone: two short hops, no more than any Tamagochi can do.
        if (!airborne && supported && !water && cliffLeg==1 && !rampApproach && distance>.18f && distance<(pastStone ? 1.55f : 1.25f) && climbGoalY-body.Position.Y>.12f)
            LaunchHop(body,new(body.Position.X+direction.X,climbGoalY+StandOffset(body),body.Position.Z+direction.Z),pastStone ? 5.3f : 4.3f,dt);
        bool leapToFirstRock=cliffLeg>1 && !water && climbGoalY-body.Position.Y<=TamagochiTraversalProfile.HopLedgeHeight+.05f;
        if (!airborne && supported && !rampApproach && (jumpFromWater || leapToFirstRock) &&
            climbGoalY-body.Position.Y>.40f && distance>.18f && distance<(jumpFromWater ? 2.85f : 1.2f))
        {
            float rise=climbGoalY+.08f-body.Position.Y;
            var jump=TamagochiTraversalProfile.LedgeJump(jumpSpeed,rise,jumpFromWater && cliffLeg==1,jumpFromWater);
            if(jump.Apex(dt)>=rise)
            {
                airborne=climbing=true; flying=false; peak=body.Position.Y;
                airborneJump=true; rebounded=landingTumble=false;
                vertical=jump.Impulse;
                airDirection=forward*jump.Pace;
                // Rise vertically until the body clears the lip, then move
                // across the top using the existing collision-limited motion.
                clearLedgeBeforeMoving=true;
            }
        }
        if (!airborne && supported && ledges && !rampApproach && distance>.23f &&
            body.Position.Y>(TamagochiTraversalProfile.CanGlideFromGardenEdge(pet) ? .31f : .62f) && (cliffLeg<0 || climbGoalY<body.Position.Y+.21f) &&
            HasDropAhead(body,forward,TamagochiTraversalProfile.CanGlideFromGardenEdge(pet) ? .29f : .53f))
        {
            bool upper=OnUpperPlatform(body.Position);
            var heading=upper ? WaterfallHeading(body.Position) : forward;
            // The end of a rock route: retain ownership until the chosen landing finishes.
            if (cliffLeg>=0) { summitLaunched=true; summitLaunchY=body.Position.Y; }
            bool wings=cliffLeg>=0 ? summitFlight : TamagochiTraversalProfile.CanGlideFromGardenEdge(pet) && GD.Randf()<.68f;
            float leap=Mathf.Clamp(speed,1.55f,3.75f);
            bool high=body.Position.Y>=2.2f;
            if (high) heading=OpenDescent(body,heading,pet,wings,ref leap);
            if (cliffLeg>=0 && summitFlight) GlideFromPerch(body,heading,pet);
            else
            {
                Launch(body,heading,cliffLeg<0 && wings,leap);
                lockedHeading=high ? wings ? 60 : 2 : 0;
            }
        }
        rampContact=false;
        if (!airborne && supported && distance>stopDistance)
        {
            var hit=body.MoveAndCollide(forward*Mathf.Min(distance,speed*dt));
            // (U.4.5) A walkable ramp (the South Terrace slab bevels) lifts the body by sliding.
            // The lawn snap below must not pull it straight back down while the body's centre
            // is still over the lawn, or the walker presses into the slab edge forever.
            rampContact=hit?.GetCollider() is GodotObject ramp && ramp.HasMeta(GardenLandscape.WalkableRampMeta) &&
                hit.GetNormal().Y>.52f;
            if (hit!=null)
            {
                float stepTop=0;
                if (ledges && !rampApproach && cliffLeg>0 && climbGoalY-body.Position.Y>.35f && hit.GetCollider() is GodotObject face &&
                    face.HasMeta("stone") && !face.HasMeta("unclimbable") && LedgeTop(body,forward,2.4f,out stepTop) &&
                    stepTop-(body.Position.Y-StandOffset(body))>TamagochiTraversalProfile.HopLedgeHeight)
                {
                    // A rock step on the route: grip the face and climb it (SA2-style), then pull up.
                    var outward=hit.GetNormal(); outward.Y=0;
                    if (outward.LengthSquared()<.01f) outward=-forward;
                    outward=outward.Normalized();
                    var stand=body.Position-outward*.5f; stand.Y=stepTop+StandOffset(body);
                    if(BeginWallClimb(body,outward,stepTop,stand,pet)) return;
                }
                var hop=TamagochiTraversalProfile.ContactHop(jumpSpeed,speed);
                if (ledges && !rampApproach && hit.GetCollider() is GodotObject stone && stone.HasMeta("stone") && !stone.HasMeta("unclimbable") &&
                    HasLedge(body,forward,Mathf.Min(hop.Apex(dt),jumpSpeed>7 ? 2.8f : 1.24f)))
                {
                    airborne=climbing=true; flying=false; peak=body.Position.Y;
                    airborneJump=true; rebounded=landingTumble=false;
                    clearLedgeBeforeMoving=false;
                    vertical=hop.Impulse; airDirection=forward*hop.Pace;
                }
                else body.MoveAndCollide(hit.GetRemainder().Slide(hit.GetNormal()));
            }
        }
        if (!airborne)
        {
            if (!rampContact && FlatLawn(body)) { SnapLawn(body); return; }
            var support=body.MoveAndCollide(Vector3.Down*.07f,testOnly:true);
            if (support==null || support.GetNormal().Y<=.52f)
            {
                var drop=TamagochiTraversalProfile.Drop(speed);
                airborne=true; peak=body.Position.Y; flying=false; vertical=drop.Impulse;
                airborneJump=rebounded=landingTumble=false;
                airDirection=forward*drop.Pace;
            }
            else
            {
                if (support.GetTravel().Y<-.003f) body.MoveAndCollide(Vector3.Down*.07f);
                // The grass mesh is flat. Keep collider soles on the same plane across triangle seams.
                if (support.GetNormal().Y>.999f && Mathf.Abs(support.GetPosition().Y)<.001f &&
                    TamagochiBody.Collider(body) is {} shape)
                {
                    float half=TamagochiBody.Half(shape.Shape);
                    if (half>0) body.Position=new(body.Position.X,half-shape.Position.Y+.004f,body.Position.Z);
                }
            }
        }
        if (!airborne) return;
        peak=Mathf.Max(peak,body.Position.Y);
        if(flying)
        {
            float airPace=airDirection.Length();
            TamagochiTraversalProfile.Flight(pet).Advance(ref vertical,ref airPace,dt);
            airDirection=airDirection.Normalized()*airPace;
        }
        else vertical=TamagochiTraversalProfile.JumpVelocity(vertical,dt);
        var position=body.Position;
        float pondEntry=TamagochiBody.PondEntryRootY(body);
        if (ledges && vertical<=0 && !climbing && position.Y+vertical*dt<=pondEntry &&
            TamagochiBody.InPond(body,new(position.X,pondEntry,position.Z)))
        {
            var entry=Vector3.Up*Mathf.Min(0,pondEntry-position.Y);
            if(body.MoveAndCollide(entry,testOnly:true)==null)
            {
                body.MoveAndCollide(entry);
                airborne=flying=false;
                vertical=lockedHeading=0;
                return;
            }
        }
        float yBefore=body.Position.Y;
        var impact=body.MoveAndCollide(Vector3.Up*vertical*dt);
        // Resting on an edge while falling (the body neither drops nor lands): slip off it outward
        // instead of hanging in the air.
        airStall=vertical<0 && Mathf.Abs(body.Position.Y-yBefore)<.0015f ? airStall+dt : 0;
        if (airStall>.2f && impact!=null)
        {
            var off=impact.GetNormal(); off.Y=0;
            if (off.LengthSquared()<.0001f) off=-airDirection;
            off.Y=0;
            if (off.LengthSquared()>.0001f) body.MoveAndCollide(off.Normalized()*Mathf.Min(.04f,dt*2));
        }
        if (impact!=null)
        {
            // A wing-borne body that only brushes a rim (nothing under its own axis) glides on
            // past it; a landing needs support beneath the body, whatever its shape.
            if (vertical<0 && impact.GetNormal().Y>.52f && !(flying && !SupportedBelow(body)))
            {
                // A deliberate jump up onto a ledge overshoots by design; only real falls are hard landings.
                bool hard=!flying && !climbing && peak-body.Position.Y>1.12f;
                if (airborneJump && !rebounded && !flying)
                {
                    rebounded=true; landingTumble=hard;
                    flying=false; vertical=1.55f;
                    airDirection*=.25f;
                }
                else
                {
                    hardLanding=landingTumble || (!rebounded && hard);
                    airborne=flying=climbing=false; vertical=0; lockedHeading=0;
                    airborneJump=rebounded=landingTumble=false;
                    if (hardLanding) Tumble();
                }
            }
            else if (vertical>0) vertical=0;
            else body.MoveAndCollide(impact.GetRemainder().Slide(impact.GetNormal()));
        }
        if (airborne)
        {
            lockedHeading=Mathf.Max(0,lockedHeading-dt);
            if (flying && !climbing && !rebounded && lockedHeading<=0 && distance>.23f)
                airDirection=airDirection.Lerp(forward*Mathf.Max(1.5f,airDirection.Length()),1-Mathf.Exp(-5*dt));
            if (climbing && clearLedgeBeforeMoving && vertical>0 && body.Position.Y<climbGoalY+.08f) return;
            Vector3 travel=airDirection*dt;
            if (climbing)
                travel=travel.LimitLength(Mathf.Max(0,direction.Dot(airDirection.Normalized())));
            var obstruction=body.MoveAndCollide(travel);
            if (flying && obstruction!=null && obstruction.GetRemainder().LengthSquared()>.000001f)
            {
                flying=airborneJump=false;
                airDirection=Vector3.Zero;
                lockedHeading=0;
            }
        }
    }

    // Whether solid ground lies under the body's own vertical axis, just below the soles.
    private static bool SupportedBelow(CharacterBody3D body)
    {
        float sole=TamagochiBody.FeetY(body)-body.Position.Y;
        var from=body.GlobalPosition+Vector3.Up*(sole+.08f);
        var query=PhysicsRayQueryParameters3D.Create(from,from+Vector3.Down*.16f,body.CollisionMask,
            new Godot.Collections.Array<Rid>{body.GetRid()});
        return body.GetWorld3D().DirectSpaceState.IntersectRay(query).Count>0;
    }

    // Set while the last ground step slid up a walkable ramp; both lawn snaps wait until it clears.
    private bool rampContact;
    private bool FlatLawn(CharacterBody3D body)
    {
        if (Mathf.Abs(body.Position.Y)>.08f || GardenPond && GardenArt.IsPondWater(body.Position)) return false;
        var floor=body.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(
            body.Position+Vector3.Up*.12f,body.Position-Vector3.Up*.15f,1));
        return floor.Count>0 && ((Vector3)floor["normal"]).Y>.999f && Mathf.Abs(((Vector3)floor["position"]).Y)<.001f;
    }
    private static void SnapLawn(CharacterBody3D body)
    {
        if (TamagochiBody.Collider(body) is not {} shape) return;
        float half=TamagochiBody.Half(shape.Shape);
        if (half>0) body.Position=new(body.Position.X,half-shape.Position.Y+.006f,body.Position.Z);
    }

    private static Vector3 PondDirection(Vector3 at,Vector3 target)
    {
        var direct=target-at;
        if (direct.LengthSquared()<.02f) return direct;
        var fromIsland=at-Island;
        float along=Mathf.Clamp(-fromIsland.Dot(direct)/direct.LengthSquared(),0,1);
        const float clearance=3.60f;
        if ((fromIsland+direct*along).LengthSquared()>clearance*clearance) return direct;
        // The southern side of the island is open water, away from the waterfall rocks.
        Vector3 waypoint=Island+new Vector3(at.X<Island.X ? -2.6f : 2.8f,0,4.0f);
        if (at.Z>Island.Z+3.4f && Mathf.Abs(at.X-Island.X)<3.4f)
            waypoint=Island+Vector3.Back*5.2f;
        return waypoint-at;
    }

    private static bool HasLedge(CharacterBody3D body,Vector3 direction,float height)
    {
        Vector3 probe=body.Position+direction*.55f;
        var query=PhysicsRayQueryParameters3D.Create(probe+Vector3.Up*height,probe+Vector3.Up*.18f,1);
        var hit=body.GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count>0 && ((Vector3)hit["normal"]).Y>.52f &&
            hit["collider"].AsGodotObject() is GodotObject surface && !surface.HasMeta("unclimbable");
    }

    // Top of the face ahead: the floor found by a ray down just past it.
    private static bool LedgeTop(CharacterBody3D body,Vector3 direction,float height,out float top)
    {
        top=0;
        Vector3 probe=body.Position+direction*.55f;
        var hit=body.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(probe+Vector3.Up*height,probe+Vector3.Up*.1f,1));
        if (hit.Count==0 || ((Vector3)hit["normal"]).Y<TamagochiTraversalProfile.ClimbTopMinUpNormal || hit["collider"].AsGodotObject() is not GodotObject surface || surface.HasMeta("unclimbable")) return false;
        top=((Vector3)hit["position"]).Y;
        return true;
    }

    private static bool HasDropAhead(CharacterBody3D body,Vector3 direction,float drop)
    {
        Vector3 ahead=body.Position+direction*.31f;
        var ray=PhysicsRayQueryParameters3D.Create(ahead+Vector3.Up*.10f,ahead-Vector3.Up*drop,1);
        return body.GetWorld3D().DirectSpaceState.IntersectRay(ray).Count==0;
    }
}
