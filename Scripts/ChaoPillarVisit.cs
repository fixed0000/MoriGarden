using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

internal enum PerchKind { Pillar, Rocks, Balcony }
internal readonly record struct PerchPlan(PerchKind Kind,int Pillar,string Reason);

// Autonomous choice of a raised place to climb (a southern pillar or the rock steps by the
// waterfall) and whether to fly from it. Character, needs and abilities decide how often a
// Chao goes and where; one Chao per place at a time, so residents spread over different perches.
internal static class ChaoPerchChoice
{
    internal const float PillarRadius=.65f;
    internal static readonly Vector3 RockStart=new(1.6f,0,-9.4f);
    private const float Range=34;
    private static readonly Dictionary<string,ulong> claims=new();

    // A pillar standing in the terrace's slab band has no open foot to climb from.
    internal static bool Suitable(int pillar)
    {
        var p=GardenLandscape.SouthPillars[pillar]; p.Y=0;
        return ChaoPillarVisit.TerraceDistance(p)>=1.8f;
    }
    internal static string Key(PerchKind kind,int pillar) => kind==PerchKind.Pillar ? "pillar"+pillar : "rocks";
    internal static bool Claimed(string key,Node actor)
    {
        if (!claims.TryGetValue(key,out var id) || id==actor.GetInstanceId()) return false;
        if (GodotObject.InstanceFromId(id) is not Node owner || !GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree()) { claims.Remove(key); return false; }
        return true;
    }
    internal static void Claim(string key,Node actor) => claims[key]=actor.GetInstanceId();
    internal static void ReleaseAll() => claims.Clear(); // test fixtures
    internal static void Release(Node actor)
    {
        foreach (var key in claims.Where(c=>c.Value==actor.GetInstanceId()).Select(c=>c.Key).ToArray()) claims.Remove(key);
    }

    // Chance, when the Chao picks what to do next in its free time, that it heads for a perch.
    internal static float Chance(PetState s)
    {
        if (!s.CanAct || s.Energy<45 || s.Fullness<25) return 0;
        float power=Mathf.Clamp(s.PowerAbility/400f,0,1), fly=ChaoTraversalProfile.FlightSkill(s);
        float chance=.24f+.12f*power+.10f*fly;
        if (s.Personality is {} p)
            chance*=Mathf.Clamp(1+p.Energetic*.004f+p.Curious*.003f+p.Carefree*.002f+p.Skillful*.002f-p.Solitude*.001f,.4f,1.9f);
        chance*=Mathf.Lerp(.6f,1.15f,Mathf.Clamp(s.Joy/100f,0,1));
        chance*=Mathf.Lerp(.55f,1.1f,Mathf.Clamp((s.Energy-45)/55f,0,1));
        chance*=Mathf.Clamp(1+s.ActivityHabits.EffectiveBias(ChaoActivity.Leisure,s.History.Seconds)*2,.5f,1.6f);
        return Mathf.Clamp(chance,0,.55f);
    }

    // A weighted pick among free, reachable perches within range: nearer ones, and heights that
    // suit the Chao (fliers like high takeoffs, weak climbers low pillars).
    internal static PerchPlan? Pick(PetState s,Vector3 at,Func<float> random,Node actor,Func<string,bool>? avoid=null,Func<PerchPlan,float>? routeCost=null)
    {
        float reach=ChaoTraversalProfile.ClimbReach(s), fly=ChaoTraversalProfile.FlightSkill(s), power=Mathf.Clamp(s.PowerAbility/400f,0,1);
        // Crawling babies head for perches nearer by.
        float range=ChaoWalkingPace.Crawls(s.Run) ? 22 : Range;
        var options=new List<(PerchPlan Plan,float Weight)>();
        float Near(Vector3 p) { var d=p-at; d.Y=0; return d.Length()>range ? 0 : 1/(1+d.Length()/9); }
        bool Free(string key) => !Claimed(key,actor) && avoid?.Invoke(key)!=true;
        for (int i=0;i<GardenLandscape.SouthPillars.Length;i++)
        {
            var top=GardenLandscape.SouthPillars[i];
            // South pillar cylinders are built from the lawn plane. The approach
            // query then checks the floor at the particular side of the cylinder.
            if (!Suitable(i) || !ChaoTraversalProfile.CanReachClimbTop(s,0,top.Y) || !Free(Key(PerchKind.Pillar,i))) continue;
            float high=(top.Y-1.7f)/1.8f;
            float w=Near(top)*Mathf.Max(.2f,1+fly*1.2f*high-(1-power)*.7f*high);
            if (w>0) options.Add((new(PerchKind.Pillar,i,$"pillar {i} ({top.Y:0.0} m)"),w));
        }
        if (Free("rocks") && reach>=1.5f)
        {
            float w=Near(RockStart);
            if (w>0) options.Add((new(PerchKind.Rocks,-1,"rock steps"),w*1.1f));
            if (w>0) options.Add((new(PerchKind.Balcony,-1,"rock steps to the summit"),w*(.25f+.6f*fly+.4f*power)));
        }
        if(routeCost!=null)
            options=options.Select(o=>(o.Plan,Weight:o.Weight*routeCost(o.Plan))).Where(o=>o.Weight>0).ToList();
        float total=options.Sum(o=>o.Weight);
        if (total<=0) return null;
        float roll=random()*total;
        foreach (var o in options) { roll-=o.Weight; if (roll<=0) return o.Plan; }
        return options[^1].Plan;
    }

    // At the top: most Chao try to fly, more often the better they fly and the bolder they are;
    // the others stay a while and climb back down.
    internal static bool WantsToFly(PetState s,Func<float> random)
    {
        if(s.Energy<40 || s.Fullness<20) return false;
        float chance=.40f+.30f*ChaoTraversalProfile.FlightSkill(s);
        if (s.Personality is {} p) chance+=p.Energetic*.0015f+p.Carefree*.0015f-p.Naive*.001f;
        chance*=Mathf.Lerp(.65f,1.05f,s.Energy/100f)*Mathf.Lerp(.8f,1.05f,s.Joy/100f);
        return random()<Mathf.Clamp(chance,.15f,.85f);
    }
}

// One Chao's visit to a southern pillar: approach along a planned route to a free side, climb
// the face, pull up, look around, then turn to open space, step to the edge and fly off (or
// climb back down). Rock-step routes are walked by ChaoMotion's cliff route; this class also
// keeps the perch bookkeeping (claims, rest, unreachable perches) for both.
internal sealed class ChaoPillarVisit
{
    private enum Stage { Idle, Approach, Align, Climb, Look, Turn, Edge, Crouch, Flight, Descend }
    private Stage stage;
    private int pillar=-1;
    private Vector3 top, face, heading, stepFrom;
    private float elapsed, gait, look, clock, footingY, rest=8+GD.Randf()*12;
    private bool fly, routeActive, turningBack, hasHop;
    private Vector3 hop;
    private readonly List<Vector3> legs=new(3);
    private readonly ChaoWander wander=new();
    // The south terrace's band of stone slabs (low, but not walkable for a Chao) lies between the
    // garden and the pillars: a route crossing it goes round the nearer end of the band.
    private static readonly Vector3 TerraceA=new(1,0,18), TerraceB=new(9.8f,0,24.6f);
    private const float TerraceClearance=2.0f;
    private static readonly Vector3[] TerraceEnds={new(-1.2f,0,16.5f),new(12.0f,0,26.2f)};
    private int hopFails;
    private const float HopLength=5.5f;
    private float requestUntil, decideIn=4+GD.Randf()*4, lastAsked=-1;
    // A rock route chosen and waiting for the owner to start it through ChaoMotion.CliffTarget.
    internal bool RouteRequested { get; private set; }
    internal void RouteStarted() { RouteRequested=false; routeActive=true; }
    private Node? owner;
    private Func<float> random=GD.Randf;
    private readonly Dictionary<string,float> unreachable=new();
    public bool Active => stage!=Stage.Idle;
    internal int Pillar => pillar;
    internal string StageName => stage.ToString();
    internal bool Flew { get; private set; }
    internal bool ClimbedDown { get; private set; }
    internal string LastEnd { get; private set; }="";
    internal bool Resting => rest>0;
    internal void AllowNow() => rest=0; // test hook

    public void Cancel()
    {
        if (stage!=Stage.Idle || RouteRequested || routeActive) End("cancelled",8);
    }

    private void End(string why,float pause)
    {
        stage=Stage.Idle; RouteRequested=routeActive=false; LastEnd=why; wander.ClearRoute(why); rest=Mathf.Max(rest,pause);
        if (owner!=null) ChaoPerchChoice.Release(owner);
    }

    // Every frame from the owner: perch rest, and the end of a rock route it started.
    internal void Tick(Node actor,ChaoMotion motion,float dt)
    {
        clock+=dt; rest=Mathf.Max(0,rest-dt); decideIn=Mathf.Max(0,decideIn-dt); owner=actor;
        if (RouteRequested && clock>requestUntil) { RouteRequested=false; LastEnd="rock route request expired"; rest=Mathf.Max(rest,15); ChaoPerchChoice.Release(actor); }
        if (routeActive && !motion.OnCliffRoute)
        {
            routeActive=false; rest=Mathf.Max(rest,45+GD.Randf()*45);
            LastEnd=motion.RouteFailure.Length>0 ? "rock route: "+motion.RouteFailure : "rock route done";
            if (motion.RouteFailure.Length>0) unreachable["rocks"]=clock+150;
            if (stage==Stage.Idle) ChaoPerchChoice.Release(actor);
        }
    }

    private bool Avoid(string key) => unreachable.TryGetValue(key,out var until) && until>clock;

    // Called when the Chao picks its next stroll. Returns a plan the owner acted on (a rock route
    // is started by the owner through ChaoMotion.CliffTarget).
    // Diagnostics: frames the Chao was free to choose, decisions taken, perches chosen.
    internal int FreeFrames { get; private set; }
    internal int Decisions { get; private set; }
    internal int Chosen { get; private set; }
    internal PerchPlan? TryChoose(CharacterBody3D actor,PetState pet,ChaoMotion motion,Func<float> random,bool force=false)
    {
        FreeFrames++;
        // A new free moment (the Chao just finished something and picks what to do next) is a
        // decision point, as is every few seconds of staying free (a stroll's cadence).
        bool freshChoice=clock-lastAsked>.5f; lastAsked=clock;
        if (Active || rest>0 || RouteRequested || routeActive || motion.OnCliffRoute || motion.Airborne || !pet.CanAct) return null;
        if (!force && !freshChoice && decideIn>0) return null;
        decideIn=5+random()*3; Decisions++;
        if (!force && random()>=ChaoPerchChoice.Chance(pet)) return null;
        if (ChaoPerchChoice.Pick(pet,actor.Position,random,actor,Avoid,plan=>ApproachWeight(actor,plan,pet)) is not PerchPlan plan) return null;
        Chosen++;
        Begin(actor,pet,motion,plan,random);
        return plan;
    }

    internal void Begin(CharacterBody3D actor,PetState pet,ChaoMotion motion,PerchPlan plan,Func<float> random)
    {
        owner=actor; this.random=random; ChaoPerchChoice.Claim(ChaoPerchChoice.Key(plan.Kind,plan.Pillar),actor);
        fly=ChaoPerchChoice.WantsToFly(pet,random); Flew=ClimbedDown=false; LastEnd="";
        if (plan.Kind!=PerchKind.Pillar)
        {
            motion.ChooseNextTrip(plan.Kind==PerchKind.Balcony); motion.PlanSummitFlight(random);
            RouteRequested=true; requestUntil=clock+10; LastEnd=""; return;
        }
        pillar=plan.Pillar; top=GardenLandscape.SouthPillars[pillar];
        face=ApproachSide(actor,top,pet);
        if(face.IsZeroApprox()){unreachable[ChaoPerchChoice.Key(plan.Kind,plan.Pillar)]=clock+60;End("no safe approach",15);return;}
        stage=Stage.Approach; elapsed=0; turningBack=false; hasHop=false; hopFails=0;
        PlanApproach(actor.Position,new Vector3(top.X,0,top.Z)+face*(ChaoPerchChoice.PillarRadius+.42f));
    }

    // Waypoints of the approach: round the terrace band when the straight way crosses it, then the
    // foot of the chosen side.
    private void PlanApproach(Vector3 from,Vector3 foot)
    {
        legs.Clear(); from.Y=0;
        if (SegmentDistance(from,foot,TerraceA,TerraceB)<TerraceClearance)
        {
            var end=TerraceEnds.OrderBy(e=>from.DistanceTo(e)+e.DistanceTo(foot)).First();
            if (from.DistanceTo(end)>1) legs.Add(end);
        }
        legs.Add(foot);
    }

    internal static float TerraceDistance(Vector3 p) => SegmentDistance(p,p,TerraceA,TerraceB);
    private static float SegmentDistance(Vector3 p,Vector3 q,Vector3 a,Vector3 b)
    {
        float best=float.MaxValue;
        for (int i=0;i<=24;i++)
        {
            var x=p.Lerp(q,i/24f); var ab=b-a;
            float t=Mathf.Clamp((x-a).Dot(ab)/ab.LengthSquared(),0,1);
            best=Mathf.Min(best,x.DistanceTo(a+ab*t));
        }
        return best;
    }

    // The next stretch of a long approach: up to HopLength toward the foot over open ground (no
    // pond), turning aside after failed stretches. The ordinary route planner walks each stretch.
    private bool NextHop(CharacterBody3D actor,Vector3 foot)
    {
        var toward=foot-actor.Position; toward.Y=0;
        if (toward.Length()<=HopLength+.5f) { hop=foot; return true; }
        var dir=toward.Normalized();
        float[] turns=hopFails==0 ? new[]{0f,.45f,-.45f,.9f,-.9f} : hopFails%2==1 ? new[]{.6f,1.1f,-.6f,-1.1f,0f} : new[]{-.6f,-1.1f,.6f,1.1f,0f};
        foreach (float turn in turns)
        {
            var point=actor.Position+dir.Rotated(Vector3.Up,turn)*HopLength; point.Y=0;
            if (GardenArt.IsPondWater(point)) continue;
            var probe=ChaoGroundNavigation.CheckPoint(actor,point,NavigationContext.Garden,actor.Position.Y,.6f);
            if (!probe.Ok) continue;
            hop=probe.Floor; return true;
        }
        return false;
    }

    // The pillar side facing the Chao whose foot is open ground (no pond, no other pillar, slab or
    // tree in the way); turns around the pillar until one is found.
    private static Vector3 ApproachSide(CharacterBody3D actor,Vector3 top,PetState pet)
    {
        var toward=actor.Position-new Vector3(top.X,0,top.Z); toward.Y=0;
        toward=toward.LengthSquared()<.01f ? Vector3.Forward : toward.Normalized();
        Vector3 best=Vector3.Zero;float cost=float.MaxValue;
        foreach(float turn in new[]{0f,.5f,-.5f,1f,-1f,1.6f,-1.6f,2.3f,-2.3f,Mathf.Pi})
        {
            var side=toward.Rotated(Vector3.Up,turn);
            var foot=new Vector3(top.X,0,top.Z)+side*(ChaoPerchChoice.PillarRadius+.45f);
            var probe=ChaoGroundNavigation.CheckPoint(actor,foot,NavigationContext.Garden,0,.25f);
            if(!probe.Ok || TerraceDistance(foot)<TerraceClearance ||
                !ChaoTraversalProfile.CanReachClimbTop(pet,probe.Floor.Y,top.Y) || !FaceClear(actor,top,side)) continue;
            var stand=new Vector3(top.X,top.Y+ChaoMotion.StandOffset(actor),top.Z)+side*.18f;
            if(!ChaoMotion.HasClimbTop(actor,stand))continue;
            float length=ApproachLength(actor,foot);
            if(length<cost){cost=length;best=side;}
            if(float.IsFinite(cost) && cost<actor.Position.DistanceTo(foot)+.1f) break;
        }
        return best;
    }

    // Reuse ground navigation queries, including a detour round a tree and the existing
    // terrace-end approach. A short straight-line distance alone is not accessibility.
    private static float ApproachLength(CharacterBody3D actor,Vector3 foot)
    {
        var from=actor.Position;from.Y=0;
        float Segment(Vector3 a,Vector3 b)
        {
            if(ChaoGroundNavigation.CheckSegment(actor,a,b,NavigationContext.Garden)==GroundRejection.None) return a.DistanceTo(b);
            var detour=ChaoGroundNavigation.FindDetour(actor,a,b,NavigationContext.Garden);
            return detour is {} via ? a.DistanceTo(via)+via.DistanceTo(b) : float.PositiveInfinity;
        }
        float length=Segment(from,foot);
        if(float.IsFinite(length)) return length;
        foreach(var end in TerraceEnds) length=Mathf.Min(length,Segment(from,end)+Segment(end,foot));
        return length;
    }
    private static float ApproachWeight(CharacterBody3D actor,PerchPlan plan,PetState pet)
    {
        Vector3 foot;
        if(plan.Kind==PerchKind.Pillar)
        {
            var top=GardenLandscape.SouthPillars[plan.Pillar];var side=ApproachSide(actor,top,pet);
            if(side.IsZeroApprox()) return 0;
            foot=new Vector3(top.X,0,top.Z)+side*(ChaoPerchChoice.PillarRadius+.45f);
        }
        else foot=ChaoPerchChoice.RockStart;
        float length=ApproachLength(actor,foot);
        return float.IsFinite(length) ? 1/(1+length/20) : 0;
    }

    // Nothing sticks out along the climbing line up the face.
    private static bool FaceClear(CharacterBody3D actor,Vector3 top,Vector3 side)
    {
        var line=new Vector3(top.X,0,top.Z)+side*(ChaoPerchChoice.PillarRadius+.2f);
        var query=PhysicsRayQueryParameters3D.Create(line+Vector3.Up*.15f,line+Vector3.Up*(top.Y+.4f),1,new Godot.Collections.Array<Rid>{actor.GetRid()});
        return actor.GetWorld3D().DirectSpaceState.IntersectRay(query).Count==0;
    }

    // The open direction to fly toward: a clear line out from the top and down to the ground,
    // and a landing place (estimated from the Chao's own glide) on open lawn, not on the terrace
    // slabs, in the pond or by another pillar; the garden's middle is preferred.
    private static Vector3 FreeHeading(CharacterBody3D actor,Vector3 top,PetState pet,float dt,Func<float> random)
    {
        var flight=ChaoTraversalProfile.Flight(pet);
        var space=actor.GetWorld3D().DirectSpaceState;var exclude=new Godot.Collections.Array<Rid>{actor.GetRid()};
        Vector3 best=Vector3.Forward;float bestScore=float.MinValue;
        for (int i=0;i<16;i++)
        {
            var dir=Vector3.Forward.Rotated(Vector3.Up,i*Mathf.Tau/16);
            var from=top+dir*(ChaoPerchChoice.PillarRadius+.25f)+Vector3.Up*.3f;
            float clear=6;
            foreach (float drop in new[]{0f,.5f,1f})
            {
                var to=from+dir*6+Vector3.Down*drop*top.Y;
                var hit=space.IntersectRay(PhysicsRayQueryParameters3D.Create(from,to,1,exclude));
                if (hit.Count>0) clear=Mathf.Min(clear,from.DistanceTo((Vector3)hit["position"]));
            }
            var middle=new Vector3(0,0,8)-new Vector3(top.X,0,top.Z);
            float score=clear+1.5f*dir.Dot(middle.Normalized())+random()*.8f;
            var launch=new Vector3(top.X,actor.Position.Y,top.Z)+dir*.42f;
            if (!ChaoMotion.TryFlightLanding(actor,flight,dir,dt,out var land,GardenArt.IsPondWater,launch)) score-=8;
            else if (SegmentDistance(land,land,TerraceA,TerraceB)<TerraceClearance ||
                GardenLandscape.SouthPillars.Any(p=>p!=top && new Vector3(p.X,0,p.Z).DistanceTo(new(land.X,0,land.Z))<1.4f)) score-=4;
            if (score>bestScore) { bestScore=score; best=dir; }
        }
        return best;
    }

    public bool Step(CharacterBody3D actor,Node3D art,PetState pet,ChaoMotion motion,float dt)
    {
        if (stage==Stage.Idle) return false;
        owner=actor; elapsed+=dt;
        if(stage==Stage.Approach && (pet.Energy<20 || pet.Fullness<15))
        {wander.ClearRoute();End("needs take priority",20);return false;}
        var axis=new Vector3(top.X,0,top.Z);
        switch (stage)
        {
            case Stage.Approach:
            {
                // In stretches along planned routes (detours around trees, the pond, other pillars)
                // to the foot of the open side.
                var foot=axis+face*(ChaoPerchChoice.PillarRadius+.42f);
                var flat=foot-actor.Position; flat.Y=0;
                if (flat.Length()<.3f && !motion.Airborne && !motion.IsSwimmingAt(actor.Position))
                {
                    wander.ClearRoute(); stage=Stage.Align; elapsed=0; stepFrom=actor.Position;
                    ImportedChao.MovePose(art,gait,false,false,false,false,false,false);
                    return true;
                }
                // Through the waypoints first (round the terrace band), then to the foot itself.
                if (legs.Count>1)
                {
                    var toLeg=legs[0]-actor.Position; toLeg.Y=0;
                    if (toLeg.Length()<.8f) { legs.RemoveAt(0); wander.ClearRoute(); hasHop=false; }
                }
                var target=legs.Count>0 ? legs[0] : foot;
                bool GiveUp(string why)
                {
                    unreachable[ChaoPerchChoice.Key(PerchKind.Pillar,pillar)]=clock+150;
                    wander.ClearRoute(); End(why,25);
                    return false;
                }
                if (!hasHop) { if (!NextHop(actor,target)) return GiveUp("no way to the pillar"); hasHop=true; }
                var waypoint=wander.Next(actor,hop);
                var offset=waypoint-actor.Position; offset.Y=0;
                if (flat.Length()>.6f) offset=ChaoMotion.AvoidNeighbors(actor,wander.Steer(actor,offset,dt));
                var status=wander.Track(actor,waypoint,!offset.IsZeroApprox(),dt,ChaoWalkingPace.Evaluate(pet.Run,pet.RunAbility,false));
                var toHop=hop-actor.Position; toHop.Y=0;
                if (hop!=target && (status==WanderStatus.Arrived || toHop.Length()<.6f)) { wander.ClearRoute(); hasHop=false; hopFails=0; }
                if (status==WanderStatus.Failed || motion.BlockedTime>.8f)
                {
                    wander.ClearRoute(); motion.ClearBlocked(); hasHop=false;
                    if (++hopFails>4) return GiveUp("no way to the pillar");
                }
                if (elapsed>(ChaoWalkingPace.Crawls(pet.Run) ? 200 : 100)) return GiveUp("the pillar is too far");
                Move(actor,art,pet,motion,offset,dt);
                return true;
            }
            case Stage.Align:
            {
                // Turn to the face and step in until the paws touch it.
                float yaw=Mathf.Atan2(-face.X,-face.Z);
                actor.Rotation=new(0,Mathf.RotateToward(actor.Rotation.Y,yaw,dt*4),0);
                var contact=axis+face*(ChaoPerchChoice.PillarRadius+ChaoMotion.BodyRadius(actor)+.03f);
                float k=Mathf.Clamp(elapsed/.45f,0,1);
                ChaoMotion.MoveClimbingBody(actor,new(Mathf.Lerp(stepFrom.X,contact.X,k),actor.Position.Y,Mathf.Lerp(stepFrom.Z,contact.Z,k)));
                if(elapsed>2 && new Vector2(actor.Position.X-contact.X,actor.Position.Z-contact.Z).Length()>.02f){End("blocked at climbing face",25);return true;}
                gait+=dt*6;
                ImportedChao.MovePose(art,gait,k<1,false,false,false,false,false);
                if (k>=1 && new Vector2(actor.Position.X-contact.X,actor.Position.Z-contact.Z).Length()<.02f && Mathf.Abs(Mathf.AngleDifference(actor.Rotation.Y,yaw))<.05f)
                {
                    var stand=axis+face*.18f; stand.Y=top.Y+ChaoMotion.StandOffset(actor);
                    if(!motion.BeginWallClimb(actor,face,top.Y,stand,pet))
                    {End(motion.WallFailure,25);return true;}
                    footingY=actor.Position.Y-ChaoMotion.StandOffset(actor);
                    stage=Stage.Climb; elapsed=0;
                }
                return true;
            }
            case Stage.Climb:
                motion.Step(actor,Vector3.Zero,pet,false,false,dt,false,out _);
                ImportedChao.MovePose(art,gait,false,false,false,false,motion.Airborne,false);
                motion.PoseClimb(art);
                if (!motion.WallClimbing)
                {
                    if(motion.WallFailure.Length>0){End(motion.WallFailure,25);return true;}
                    stage=Stage.Look; elapsed=0;
                    look=2+random()*4+Mathf.Clamp(-(pet.Personality?.Energetic ?? 0)/100f,0,1)*3;
                    ImportedChao.StandForAction(art);
                    ImportedChao.Express(art,ChaoExpression.Happy,1.2f,.6f);
                }
                return true;
            case Stage.Look:
                // A moment on top, looking out over the garden.
                actor.Rotation=new(0,actor.Rotation.Y+Mathf.Sin(elapsed*1.3f)*dt*.6f,0);
                ImportedChao.MovePose(art,gait,false,false,false,false,false,false);
                if (elapsed>=look)
                {
                    fly=ChaoPerchChoice.WantsToFly(pet,random);
                    heading=fly ? FreeHeading(actor,top,pet,dt,random) : face;
                    stage=Stage.Turn; elapsed=0;
                }
                return true;
            case Stage.Turn:
            {
                // Small steps round to face open space (or the side climbed, to go back down).
                float yaw=Mathf.Atan2(heading.X,heading.Z);
                actor.Rotation=new(0,Mathf.RotateToward(actor.Rotation.Y,yaw,dt*2.6f),0);
                gait+=dt*7;
                bool turning=Mathf.Abs(Mathf.AngleDifference(actor.Rotation.Y,yaw))>.03f;
                ImportedChao.MovePose(art,gait,turning,false,false,false,false,false);
                if (!turning)
                {
                    elapsed=0; stepFrom=actor.Position;
                    if (!turningBack) { stage=Stage.Edge; return true; }
                    // Facing the pillar at the rim: back over the edge and down the same side.
                    var hang=axis+face*(ChaoPerchChoice.PillarRadius+ChaoMotion.BodyRadius(actor)+.03f);
                    motion.BeginWallDescent(actor,face,top.Y,hang,footingY,pet);
                    stage=Stage.Descend;
                }
                return true;
            }
            case Stage.Edge:
            {
                // Walk to the rim in that direction.
                var rim=axis+heading*(fly ? .42f : .30f); rim.Y=actor.Position.Y;
                float distance=new Vector2(rim.X-actor.Position.X,rim.Z-actor.Position.Z).Length();
                var next=actor.Position.MoveToward(rim,dt*.55f);
                ChaoMotion.MoveClimbingBody(actor,next); gait+=dt*8;
                if(elapsed>4){End("blocked on the perch",25);return true;}
                ImportedChao.MovePose(art,gait,distance>.01f,false,false,false,false,false);
                if (distance<=.01f)
                {
                    elapsed=0;
                    if (fly) stage=Stage.Crouch;
                    else { heading=-face; turningBack=true; stage=Stage.Turn; } // turn round at the rim
                }
                return true;
            }
            case Stage.Crouch:
            {
                float k=Mathf.Clamp(elapsed/.4f,0,1);
                ImportedChao.PerchTakeoffPose(art,Mathf.Sin(k*Mathf.Pi*.5f));
                if (k>=1)
                {
                    motion.GlideFromPerch(actor,heading,pet);
                    stage=Stage.Flight; elapsed=0; Flew=true;
                }
                return true;
            }
            case Stage.Flight:
                Move(actor,art,pet,motion,heading*7,dt);
                if (!motion.Airborne && elapsed>.2f)
                {
                    ImportedChao.Express(art,ChaoExpression.Happy,1.5f,FlightJoy(pet));
                    End("landed after flying",45+GD.Randf()*45);
                }
                else if (elapsed>30) End("long flight",45);
                return true;
            case Stage.Descend:
                motion.Step(actor,Vector3.Zero,pet,false,false,dt,false,out _);
                ImportedChao.MovePose(art,gait,false,false,false,false,motion.Airborne,false);
                motion.PoseClimb(art);
                if (!motion.WallClimbing)
                {
                    if(motion.WallFailure.Length>0){End(motion.WallFailure,25);return true;}
                    ImportedChao.StandForAction(art);
                    ClimbedDown=true;
                    End("climbed back down",45+GD.Randf()*45);
                }
                return true;
            default:
                return false;
        }
    }

    private static float FlightJoy(PetState pet) => Mathf.Lerp(.45f,.9f,ChaoTraversalProfile.FlightSkill(pet));

    private void Move(CharacterBody3D actor,Node3D art,PetState pet,ChaoMotion motion,Vector3 direction,float dt)
    {
        bool water=motion.IsSwimmingAt(actor.Position);
        bool moving=motion.Step(actor,direction,pet,false,water,dt,true,out _);
        gait+=dt*Mathf.Clamp(motion.GroundSpeed*9,4,19);
        ImportedChao.MovePose(art,gait,moving,water,ChaoTraversalProfile.CanSwim(pet),motion.Sprinting,motion.Airborne,motion.Flying);
    }
}
