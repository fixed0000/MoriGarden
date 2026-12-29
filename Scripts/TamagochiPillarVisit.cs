using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

internal enum PerchKind { Pillar, Rocks, Balcony }
internal readonly record struct PerchPlan(PerchKind Kind,int Pillar,string Reason);

// Autonomous choice of a raised place to climb (a southern pillar or the rock steps by the
// waterfall) and whether to fly from it. Character, needs and abilities decide how often a
// Tamagochi goes and where; one Tamagochi per place at a time, so residents spread over different perches.
internal static class TamagochiPerchChoice
{
    internal const float PillarRadius=.65f;
    internal static readonly Vector3 RockStart=new(1.6f,0,-9.4f);
    private const float Range=34;

    // A pillar standing in the terrace's slab band has no open foot to climb from.
    internal static bool Suitable(int pillar)
    {
        var p=GardenLandscape.SouthPillars[pillar]; p.Y=0;
        return TamagochiPillarVisit.TerraceDistance(p)>=1.8f;
    }
    internal static string Key(PerchKind kind,int pillar) => kind==PerchKind.Pillar ? "pillar"+pillar : "rocks";
    private static GardenGame? Game(Node actor)=>actor.IsInsideTree() ? actor.GetTree().CurrentScene as GardenGame : null;
    private static ResourceRequest Request(TamagochiReservations registry,string key,Node actor)=>new(
        registry.Key(LeisureDestinationCatalog.Area,"Perch",key),Valid:()=>GodotObject.IsInstanceValid(actor) &&
            actor.IsInsideTree() && !actor.IsQueuedForDeletion());
    internal static bool Claimed(string key,Node actor)
    {
        var game=Game(actor);
        if(game==null)return false;
        var reservation=game.Reservations.Find(Request(game.Reservations,key,actor).Key);
        return reservation!=null && reservation.Owner.TamagochiId!=GardenActivityClaims.ActorId((CharacterBody3D)actor);
    }
    internal static ResourceReservation? Claim(string key,CharacterBody3D actor,TamagochiReservations registry,
        TamagochiActionLifecycle? lifecycle=null,TamagochiAction? action=null)=>action==null ?
        registry.Acquire(Request(registry,key,actor),registry.Begin(GardenActivityClaims.ActorId(actor),nameof(TamagochiPillarVisit))) :
        registry.AcquireForAction(Request(registry,key,actor),lifecycle!,action);
    internal static TamagochiReservations Registry(Node actor)=>Game(actor)?.Reservations ?? new();

    // Chance, when the Tamagochi picks what to do next in its free time, that it heads for a perch.
    internal static float Chance(PetState state) => Chance(state,out _);

    internal static float Chance(PetState state,out TamagochiOptionScore score)
    {
        var option=PerchOption(state);
        score=TamagochiDecisionEngine.Evaluate(option,PerchFactors(state));
        return TamagochiDecisionEngine.Probability(option,score.FinalScore,0,.55f);
    }

    private static TamagochiOption PerchOption(PetState state)
    {
        bool ready=state.CanAct && state.Energy>=45 && state.Fullness>=25;
        float effort=TamagochiTraversalProfile.ClimbSeconds(state,1.7f);
        return new("Perch visit",null,ready ? TamagochiFeasibility.Routine : TamagochiFeasibility.Unavailable,
            ready ? "Needs allow a perch visit" : "Busy or urgent needs",effort,Effort:effort);
    }

    private static TamagochiDecisionFactors PerchFactors(PetState state)
    {
        var traits=TamagochiPersonalityActivityWeights.Normalize(state.Personality);
        float climb=TamagochiTraversalProfile.ClimbSeconds(state,1.7f);
        float saved=Mathf.Clamp(1-climb/8.6f,0,1);
        float baseline=.24f+.12f*saved;
        float character=baseline*Mathf.Clamp(1+.4f*traits.Energetic+.3f*traits.Curious+
            .2f*traits.Carefree+.2f*traits.Skillful-.1f*traits.Solitude,.4f,1.9f);
        float current=character*Mathf.Lerp(.6f,1.15f,Mathf.Clamp(state.Joy/100f,0,1))*
            Mathf.Lerp(.55f,1.1f,Mathf.Clamp((state.Energy-45)/55f,0,1));
        float final=current*Mathf.Clamp(1+state.ActivityHabits.EffectiveBias(TamagochiActivity.Leisure,state.History.Seconds)*2,.5f,1.6f);
        return new(baseline,current-character,character-baseline,Habit:final-current);
    }

    // A weighted pick among free, reachable perches within range: nearer ones, and heights that
    // suit the Tamagochi (fliers like high takeoffs, weak climbers low pillars).
    internal static PerchPlan? Pick(PetState s,Vector3 at,Func<float> random,Node actor,Func<string,bool>? avoid=null,Func<PerchPlan,float>? routeCost=null,float? startChance=null)
    {
        float reach=TamagochiTraversalProfile.ClimbReach(s);
        // Crawling babies head for perches nearer by.
        float range=TamagochiWalkingPace.Crawls(s.Run) ? 22 : Range;
        var options=new List<TamagochiOptionScore>();
        var plans=new List<PerchPlan>();
        void Add(PerchPlan plan,Vector3 point,float height,float appeal,bool possible,string blocked)
        {
            var delta=point-at;delta.Y=0;
            float distance=delta.Length();
            float route=possible && distance<=range ? routeCost?.Invoke(plan) ?? 1 : 0;
            bool available=route>0;
            if(possible && !available)blocked=distance>range ? "Out of stroll range" : "No safe approach";
            float effort=TamagochiTraversalProfile.ClimbSeconds(s,height);
            var option=new TamagochiOption(plan.Kind.ToString(),Key(plan.Kind,plan.Pillar),
                available ? TamagochiFeasibility.Routine : TamagochiFeasibility.Unavailable,
                available ? "Free reachable perch" : blocked,effort,Effort:effort);
            float weight=appeal/(1+distance/9)*route/(1+effort*.08f);
            // U.7: remembered excursions and falls at this perch (ObjectBias, U.3 Experience factor).
            // With no memory of the perch the bias is 0 and the weight is unchanged.
            float experience=weight*.5f*s.History.ObjectBias("perch-"+Key(plan.Kind,plan.Pillar),ExperienceArea(s));
            options.Add(TamagochiDecisionEngine.Evaluate(option,new(weight*.5f,0,0,Experience:experience)));
            plans.Add(plan);
        }
        bool Free(string key) => !Claimed(key,actor) && avoid?.Invoke(key)!=true;
        for(int i=0;i<GardenLandscape.SouthPillars.Length;i++)
        {
            var top=GardenLandscape.SouthPillars[i];
            bool free=Free(Key(PerchKind.Pillar,i));
            Add(new(PerchKind.Pillar,i,$"pillar {i} ({top.Y:0.0} m)"),top,top.Y,1,
                free && Suitable(i) && TamagochiTraversalProfile.CanReachClimbTop(s,0,top.Y),
                free ? "No suitable face within climb reach" : "Claimed or recently blocked");
        }
        bool rocks=Free("rocks") && reach>=1.5f;
        Add(new(PerchKind.Rocks,-1,"rock steps"),RockStart,1.5f,1.1f,rocks,"Rock approach claimed or outside climb reach");
        Add(new(PerchKind.Balcony,-1,"rock steps to the summit"),RockStart,2.3f,.65f,rocks,"Rock approach claimed or outside climb reach");
        var selected=TamagochiDecisionEngine.PickRelative(options,o=>o.FinalScore,()=>random());
        if(selected==null)return null;
        s.RecordGardenDecision(GardenDecisionStage.Perch,new("Perch destination",new(selected.Option,"Weighted reachable destination"),
            options.AsReadOnly(),Measure:"Relative weight",Probability:startChance));
        return plans[options.IndexOf(selected)];
    }

    // At the top: most Tamagochi try to fly, more often the better they fly and the bolder they are;
    // the others stay a while and climb back down.
    internal static string ExperienceArea(PetState s)=>DiscoveryMemory.ValidId(s.History.LastArea) ? s.History.LastArea : "garden";
    internal static bool WantsToFly(PetState s,Func<float> random)
    {
        var traits=TamagochiPersonalityActivityWeights.Normalize(s.Personality);
        bool ready=s.Energy>=40 && s.Fullness>=20;
        float success=TamagochiTraversalProfile.FlightSkill(s);
        var option=new TamagochiOption("Attempt flight",null,ready ? TamagochiFeasibility.Attemptable : TamagochiFeasibility.Unavailable,
            ready ? "Launch requires a clear edge and landing" : "Needs preclude flight",0,
            Difficulty:1-success,Risk:.35f,EstimatedSuccess:success);
        var assessment=TamagochiDecisionEngine.Assess(option,s.IntelligenceAbility,traits,s.History.Confidence,
            TamagochiToyAutonomy.For(s).AssessmentRandom);
        float personality=.15f*traits.Energetic;
        float stateScale=Mathf.Lerp(.65f,1.05f,s.Energy/100f)*Mathf.Lerp(.8f,1.05f,s.Joy/100f);
        var evaluated=TamagochiDecisionEngine.Evaluate(option,new(.62f,.62f*(stateScale-1),personality*stateScale),
            assessment:assessment,weights:new(.30f*stateScale,.20f*stateScale,0,.10f*stateScale));
        var probability=TamagochiDecisionEngine.Probability(option,evaluated.FinalScore,.15f,.85f);
        bool fly=ready && TamagochiDecisionEngine.PassesProbability(random(),probability);
        var descend=new TamagochiOption("Descend",null,TamagochiFeasibility.Routine,"Existing descent or short drop",0);
        s.RecordGardenDecision(GardenDecisionStage.Summit,new("Summit exit",new(fly ? option : descend,
            fly ? "Attempt flight if landing remains safe" : "Use the existing descent or short drop"),
            System.Array.AsReadOnly(new[]{evaluated,TamagochiDecisionEngine.Evaluate(descend,new(1-probability,0,0))}),
            Measure:"Absolute flight probability",Probability:probability));
        return fly;
    }
}

// One Tamagochi's visit to a southern pillar: approach along a planned route to a free side, climb
// the face, pull up, look around, then turn to open space, step to the edge and fly off (or
// climb back down). Rock-step routes are walked by TamagochiMotion's cliff route; this class also
// keeps the perch bookkeeping (claims, rest, unreachable perches) for both.
internal sealed class TamagochiPillarVisit
{
    private enum Stage { Idle, Approach, Align, Climb, Look, Turn, Edge, Crouch, Flight, Descend }
    private Stage stage;
    private TamagochiReservations? registry;
    private ResourceReservation? reservation;
    private TamagochiIndividualAction? individual;
    private TamagochiAction? action;
    private void FinishAction(TamagochiActionOutcome outcome,string reason)
    {
        // U.7: a completed excursion (pillar top or rock route, with or without the flight down) is
        // experience bound to that perch; the next choice of perches reads it back through ObjectBias.
        if(outcome==TamagochiActionOutcome.Success && visitor!=null && visitKey!=null && visitor.CanAct)
            TamagochiExperience.Excursion(visitor,visitKey,Flew || visitFly,TamagochiExperience.SiteAt(visitor,visitAt.X,visitAt.Y,visitAt.Z));
        if(visitKey!=null)lastVisitKey=visitKey;
        lastVisitEnd=clock;visitor=null;visitKey=null;
        individual?.End(action,outcome,reason);action=null;
    }
    // The perch an ongoing (or just ended) visit is about: a hard landing or a bump there is bound to it.
    private PetState? visitor;private string? visitKey,lastVisitKey;private bool visitFly;private Vector3 visitAt;private float lastVisitEnd=-100;
    internal string? ExperienceSource=>visitKey!=null ? "perch-"+visitKey : lastVisitKey!=null && clock-lastVisitEnd<3 ? "perch-"+lastVisitKey : null;
    private void Release(){if(reservation!=null)registry?.Release(reservation);reservation=null;}
    private int pillar=-1;
    private Vector3 top, face, heading, stepFrom;
    private float elapsed, gait, look, clock, footingY, rest;
    private bool fly, routeActive, turningBack, hasHop;
    private Vector3 hop;
    private readonly List<Vector3> legs=new(3);
    private readonly TamagochiWander wander=new();
    // The south terrace's band of stone slabs (low, but not walkable for a Tamagochi) lies between the
    // garden and the pillars: a route crossing it goes round the nearer end of the band.
    private static readonly Vector3 TerraceA=new(1,0,18), TerraceB=new(9.8f,0,24.6f);
    private const float TerraceClearance=2.0f;
    private static readonly Vector3[] TerraceEnds={new(-1.2f,0,16.5f),new(12.0f,0,26.2f)};
    private int hopFails;
    private const float HopLength=5.5f;
    private float requestUntil, decideIn, lastAsked=-1;
    internal TamagochiPillarVisit(bool gardenPlaces=true)
    {
        rest=8+(gardenPlaces ? GD.Randf()*12 : 0);
        decideIn=4+(gardenPlaces ? GD.Randf()*4 : 0);
    }
    // A rock route chosen and waiting for the owner to start it through TamagochiMotion.CliffTarget.
    internal bool RouteRequested { get; private set; }
    internal void RouteStarted() { RouteRequested=false; routeActive=true; }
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
        if (stage!=Stage.Idle || RouteRequested || routeActive) End("cancelled",8,TamagochiActionOutcome.Cancelled);
    }

    private void End(string why,float pause,TamagochiActionOutcome outcome=TamagochiActionOutcome.ExecutionFailed)
    {
        stage=Stage.Idle; RouteRequested=routeActive=false; LastEnd=why; wander.ClearRoute(why); rest=Mathf.Max(rest,pause);
        Release();
        FinishAction(outcome,why);
    }

    // Every frame from the owner: perch rest, and the end of a rock route it started.
    internal void Tick(Node actor,TamagochiMotion motion,float dt)
    {
        clock+=dt; rest=Mathf.Max(0,rest-dt); decideIn=Mathf.Max(0,decideIn-dt);
        if (RouteRequested && clock>requestUntil)
        {RouteRequested=false; LastEnd="rock route request expired"; rest=Mathf.Max(rest,15); Release();FinishAction(TamagochiActionOutcome.ExecutionFailed,LastEnd);}
        if(routeActive && motion.OnCliffRoute)
            individual?.Progress(action,motion.CliffApproach ? TamagochiActionPhase.Approaching : TamagochiActionPhase.Executing,
                motion.Flying ? "Flying from summit" : motion.CliffApproach ? "Approaching rocks" : $"Rock route leg {motion.CliffLeg}");
        if (routeActive && !motion.OnCliffRoute)
        {
            routeActive=false; rest=Mathf.Max(rest,45+GD.Randf()*45);
            LastEnd=motion.RouteFailure.Length>0 ? "rock route: "+motion.RouteFailure : "rock route done";
            if (motion.RouteFailure.Length>0) unreachable["rocks"]=clock+150;
            if (stage==Stage.Idle)
            {
                Release();
                FinishAction(motion.CliffRouteCompleted ? TamagochiActionOutcome.Success : TamagochiActionOutcome.ExecutionFailed,
                    motion.CliffRouteCompleted ? "Cliff itinerary ended at its destination" : "Cliff route ended before its destination");
            }
        }
    }

    private bool Avoid(string key) => unreachable.TryGetValue(key,out var until) && until>clock;

    // Called when the Tamagochi picks its next stroll. Returns a plan the owner acted on (a rock route
    // is started by the owner through TamagochiMotion.CliffTarget).
    // Diagnostics: frames the Tamagochi was free to choose, decisions taken, perches chosen.
    internal int FreeFrames { get; private set; }
    internal int Decisions { get; private set; }
    internal int Chosen { get; private set; }
    internal PerchPlan? TryChoose(CharacterBody3D actor,PetState pet,TamagochiMotion motion,Func<float> random,bool force=false)
    {
        FreeFrames++;
        // A new free moment (the Tamagochi just finished something and picks what to do next) is a
        // decision point, as is every few seconds of staying free (a stroll's cadence).
        bool freshChoice=clock-lastAsked>.5f; lastAsked=clock;
        if (Active || rest>0 || RouteRequested || routeActive || motion.OnCliffRoute || motion.Airborne || !pet.CanAct) return null;
        if (!force && !freshChoice && decideIn>0) return null;
        decideIn=5+random()*3; Decisions++;
        TamagochiOptionScore? start=null;
        float? chance=force ? null : TamagochiPerchChoice.Chance(pet,out start);
        if(chance is float probability && !TamagochiDecisionEngine.PassesProbability(random(),probability))return null;
        if (TamagochiPerchChoice.Pick(pet,actor.Position,random,actor,Avoid,plan=>ApproachWeight(actor,plan,pet),chance) is not PerchPlan plan) return null;
        if(!Begin(actor,pet,motion,plan,random))return null;
        Chosen++;
        if(start!=null)
            pet.RecordGardenDecision(GardenDecisionStage.PerchStart,new("Perch start",
                new(start.Option,"Voluntary roll passed"),System.Array.AsReadOnly(new[]{start}),
                Measure:"Absolute probability",Probability:chance));
        return plan;
    }

    internal bool Begin(CharacterBody3D actor,PetState pet,TamagochiMotion motion,PerchPlan plan,Func<float> random)
    {
        if(reservation!=null)return false;
        registry=TamagochiPerchChoice.Registry(actor);
        individual=GardenGame.ActionSlotOf(actor);
        if(individual?.Lifecycle.SessionId==registry.SessionId)
        {
            action=individual.Plan(nameof(TamagochiPillarVisit),"Perch visit",plan.Reason,TamagochiActivity.Leisure,
                ActivityInterruptibility.Atomic,"Selected a reachable perch",
                (outcome,reason)=>{motion.StopCliffRoute();End(reason,8,outcome);},
                pet.GardenDecisionAt(GardenDecisionStage.Perch)?.Decision,replaceWander:true);
            if(action==null)return false;
        }
        reservation=TamagochiPerchChoice.Claim(TamagochiPerchChoice.Key(plan.Kind,plan.Pillar),actor,registry,individual?.Lifecycle,action);
        if(reservation==null){FinishAction(TamagochiActionOutcome.StartFailed,"Perch reservation rejected");return false;}
        this.random=random;
        fly=TamagochiPerchChoice.WantsToFly(pet,random); Flew=ClimbedDown=false; LastEnd="";
        visitor=pet;visitKey=TamagochiPerchChoice.Key(plan.Kind,plan.Pillar);visitFly=plan.Kind!=PerchKind.Pillar && fly;
        visitAt=plan.Kind==PerchKind.Pillar ? GardenLandscape.SouthPillars[plan.Pillar] : TamagochiPerchChoice.RockStart;
        if (plan.Kind!=PerchKind.Pillar)
        {
            motion.ChooseNextTrip(plan.Kind==PerchKind.Balcony); motion.PlanSummitFlight(fly);
            RouteRequested=true; requestUntil=clock+10; LastEnd="";
            if(action!=null)individual!.Confirm(action,TamagochiActionPhase.Approaching);
            return true;
        }
        pillar=plan.Pillar; top=GardenLandscape.SouthPillars[pillar];
        face=ApproachSide(actor,top,pet);
        if(face.IsZeroApprox()){unreachable[TamagochiPerchChoice.Key(plan.Kind,plan.Pillar)]=clock+60;End("no safe approach",15,TamagochiActionOutcome.StartFailed);return true;}
        stage=Stage.Approach; elapsed=0; turningBack=false; hasHop=false; hopFails=0;
        PlanApproach(actor.Position,new Vector3(top.X,0,top.Z)+face*(TamagochiPerchChoice.PillarRadius+.42f));
        if(action!=null)individual!.Confirm(action,TamagochiActionPhase.Approaching);
        return true;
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
            var probe=TamagochiGroundNavigation.CheckPoint(actor,point,NavigationContext.Garden,actor.Position.Y,.6f);
            if (!probe.Ok) continue;
            hop=probe.Floor; return true;
        }
        return false;
    }

    // The pillar side facing the Tamagochi whose foot is open ground (no pond, no other pillar, slab or
    // tree in the way); turns around the pillar until one is found.
    private static Vector3 ApproachSide(CharacterBody3D actor,Vector3 top,PetState pet)
    {
        var toward=actor.Position-new Vector3(top.X,0,top.Z); toward.Y=0;
        toward=toward.LengthSquared()<.01f ? Vector3.Forward : toward.Normalized();
        Vector3 best=Vector3.Zero;float cost=float.MaxValue;
        foreach(float turn in new[]{0f,.5f,-.5f,1f,-1f,1.6f,-1.6f,2.3f,-2.3f,Mathf.Pi})
        {
            var side=toward.Rotated(Vector3.Up,turn);
            var foot=new Vector3(top.X,0,top.Z)+side*(TamagochiPerchChoice.PillarRadius+.45f);
            var probe=TamagochiGroundNavigation.CheckPoint(actor,foot,NavigationContext.Garden,0,.25f);
            if(!probe.Ok || TerraceDistance(foot)<TerraceClearance ||
                !TamagochiTraversalProfile.CanReachClimbTop(pet,probe.Floor.Y,top.Y) || !FaceClear(actor,top,side)) continue;
            var stand=new Vector3(top.X,top.Y+TamagochiMotion.StandOffset(actor),top.Z)+side*.18f;
            if(!TamagochiMotion.HasClimbTop(actor,stand))continue;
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
            if(TamagochiGroundNavigation.CheckSegment(actor,a,b,NavigationContext.Garden)==GroundRejection.None) return a.DistanceTo(b);
            var detour=TamagochiGroundNavigation.FindDetour(actor,a,b,NavigationContext.Garden);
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
            foot=new Vector3(top.X,0,top.Z)+side*(TamagochiPerchChoice.PillarRadius+.45f);
        }
        else foot=TamagochiPerchChoice.RockStart;
        float length=ApproachLength(actor,foot);
        return float.IsFinite(length) ? 1/(1+length/20) : 0;
    }

    // Nothing sticks out along the climbing line up the face.
    private static bool FaceClear(CharacterBody3D actor,Vector3 top,Vector3 side)
    {
        var line=new Vector3(top.X,0,top.Z)+side*(TamagochiPerchChoice.PillarRadius+.2f);
        var query=PhysicsRayQueryParameters3D.Create(line+Vector3.Up*.15f,line+Vector3.Up*(top.Y+.4f),1,new Godot.Collections.Array<Rid>{actor.GetRid()});
        return actor.GetWorld3D().DirectSpaceState.IntersectRay(query).Count==0;
    }

    // The open direction to fly toward: a clear line out from the top and down to the ground,
    // and a landing place (estimated from the Tamagochi's own glide) on open lawn, not on the terrace
    // slabs, in the pond or by another pillar; the garden's middle is preferred.
    private static Vector3 FreeHeading(CharacterBody3D actor,Vector3 top,PetState pet,float dt,Func<float> random)
    {
        var flight=TamagochiTraversalProfile.Flight(pet);
        var space=actor.GetWorld3D().DirectSpaceState;var exclude=new Godot.Collections.Array<Rid>{actor.GetRid()};
        Vector3 best=Vector3.Forward;float bestScore=float.MinValue;
        for (int i=0;i<16;i++)
        {
            var dir=Vector3.Forward.Rotated(Vector3.Up,i*Mathf.Tau/16);
            var from=top+dir*(TamagochiPerchChoice.PillarRadius+.25f)+Vector3.Up*.3f;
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
            if (!TamagochiMotion.TryFlightLanding(actor,flight,dir,dt,out var land,GardenArt.IsPondWater,launch)) score-=8;
            else if (SegmentDistance(land,land,TerraceA,TerraceB)<TerraceClearance ||
                GardenLandscape.SouthPillars.Any(p=>p!=top && new Vector3(p.X,0,p.Z).DistanceTo(new(land.X,0,land.Z))<1.4f)) score-=4;
            if (score>bestScore) { bestScore=score; best=dir; }
        }
        return best;
    }

    public bool Step(CharacterBody3D actor,Node3D art,PetState pet,TamagochiMotion motion,float dt)
    {
        if (stage==Stage.Idle) return false;
        elapsed+=dt;
        individual?.Progress(action,stage==Stage.Approach ? TamagochiActionPhase.Approaching :
            stage is Stage.Flight or Stage.Descend ? TamagochiActionPhase.Recovering : TamagochiActionPhase.Executing,stage.ToString());
        if(stage==Stage.Approach && (pet.Energy<20 || pet.Fullness<15))
        {wander.ClearRoute();End("needs take priority",20,TamagochiActionOutcome.Interrupted);return false;}
        var axis=new Vector3(top.X,0,top.Z);
        switch (stage)
        {
            case Stage.Approach:
            {
                // In stretches along planned routes (detours around trees, the pond, other pillars)
                // to the foot of the open side.
                var foot=axis+face*(TamagochiPerchChoice.PillarRadius+.42f);
                var flat=foot-actor.Position; flat.Y=0;
                if (flat.Length()<.3f && !motion.Airborne && !motion.IsSwimmingAt(actor))
                {
                    wander.ClearRoute(); stage=Stage.Align; elapsed=0; stepFrom=actor.Position;
                    ImportedTamagochi.MovePose(art,gait,false,false,false,false,false,false);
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
                    unreachable[TamagochiPerchChoice.Key(PerchKind.Pillar,pillar)]=clock+150;
                    wander.ClearRoute(); End(why,25);
                    return false;
                }
                if (!hasHop) { if (!NextHop(actor,target)) return GiveUp("no way to the pillar"); hasHop=true; }
                var waypoint=wander.Next(actor,hop);
                var offset=waypoint-actor.Position; offset.Y=0;
                if (flat.Length()>.6f) offset=TamagochiMotion.AvoidNeighbors(actor,wander.Steer(actor,offset,dt));
                var status=wander.Track(actor,waypoint,!offset.IsZeroApprox(),dt,TamagochiWalkingPace.Evaluate(pet.Run,pet.RunAbility,false));
                var toHop=hop-actor.Position; toHop.Y=0;
                if (hop!=target && (status==WanderStatus.Arrived || toHop.Length()<.6f)) { wander.ClearRoute(); hasHop=false; hopFails=0; }
                if (status==WanderStatus.Failed || motion.BlockedTime>.8f)
                {
                    wander.ClearRoute(); motion.ClearBlocked(); hasHop=false;
                    if (++hopFails>4) return GiveUp("no way to the pillar");
                }
                if (elapsed>(TamagochiWalkingPace.Crawls(pet.Run) ? 200 : 100)) return GiveUp("the pillar is too far");
                Move(actor,art,pet,motion,offset,dt);
                return true;
            }
            case Stage.Align:
            {
                // Turn to the face and step in until the paws touch it.
                float yaw=Mathf.Atan2(-face.X,-face.Z);
                actor.Rotation=new(0,Mathf.RotateToward(actor.Rotation.Y,yaw,dt*4),0);
                var contact=axis+face*(TamagochiPerchChoice.PillarRadius+TamagochiMotion.BodyRadius(actor)+.03f);
                float k=Mathf.Clamp(elapsed/.45f,0,1);
                TamagochiMotion.MoveClimbingBody(actor,new(Mathf.Lerp(stepFrom.X,contact.X,k),actor.Position.Y,Mathf.Lerp(stepFrom.Z,contact.Z,k)));
                if(elapsed>2 && new Vector2(actor.Position.X-contact.X,actor.Position.Z-contact.Z).Length()>.02f){End("blocked at climbing face",25);return true;}
                gait+=dt*6;
                ImportedTamagochi.MovePose(art,gait,k<1,false,false,false,false,false);
                if (k>=1 && new Vector2(actor.Position.X-contact.X,actor.Position.Z-contact.Z).Length()<.02f && Mathf.Abs(Mathf.AngleDifference(actor.Rotation.Y,yaw))<.05f)
                {
                    var stand=axis+face*.18f; stand.Y=top.Y+TamagochiMotion.StandOffset(actor);
                    if(!motion.BeginWallClimb(actor,face,top.Y,stand,pet))
                    {End(motion.WallFailure,25);return true;}
                    footingY=actor.Position.Y-TamagochiMotion.StandOffset(actor);
                    stage=Stage.Climb; elapsed=0;
                }
                return true;
            }
            case Stage.Climb:
                motion.Step(actor,Vector3.Zero,pet,false,false,dt,false,out _);
                ImportedTamagochi.MovePose(art,gait,false,false,false,false,motion.Airborne,false);
                motion.PoseClimb(art);
                if (!motion.WallClimbing)
                {
                    if(motion.WallFailure.Length>0){End(motion.WallFailure,25);return true;}
                    stage=Stage.Look; elapsed=0;
                    look=2+random()*4+Mathf.Clamp(-(pet.Personality?.Energetic ?? 0)/100f,0,1)*3;
                    ImportedTamagochi.StandForAction(art);
                    ImportedTamagochi.Express(art,this,TamagochiExpression.Happy,1.2f,.6f);
                }
                return true;
            case Stage.Look:
                // A moment on top, looking out over the garden.
                actor.Rotation=new(0,actor.Rotation.Y+Mathf.Sin(elapsed*1.3f)*dt*.6f,0);
                ImportedTamagochi.MovePose(art,gait,false,false,false,false,false,false);
                if (elapsed>=look)
                {
                    fly=fly && pet.Energy>=40 && pet.Fullness>=20;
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
                ImportedTamagochi.MovePose(art,gait,turning,false,false,false,false,false);
                if (!turning)
                {
                    elapsed=0; stepFrom=actor.Position;
                    if (!turningBack) { stage=Stage.Edge; return true; }
                    // Facing the pillar at the rim: back over the edge and down the same side.
                    var hang=axis+face*(TamagochiPerchChoice.PillarRadius+TamagochiMotion.BodyRadius(actor)+.03f);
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
                TamagochiMotion.MoveClimbingBody(actor,next); gait+=dt*8;
                if(elapsed>4){End("blocked on the perch",25);return true;}
                ImportedTamagochi.MovePose(art,gait,distance>.01f,false,false,false,false,false);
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
                ImportedTamagochi.PerchTakeoffPose(art,Mathf.Sin(k*Mathf.Pi*.5f));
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
                    ImportedTamagochi.Express(art,this,TamagochiExpression.Happy,1.5f,FlightJoy(pet));
                    End("landed after flying",45+GD.Randf()*45,TamagochiActionOutcome.Success);
                }
                else if (elapsed>30) End("long flight",45);
                return true;
            case Stage.Descend:
                motion.Step(actor,Vector3.Zero,pet,false,false,dt,false,out _);
                ImportedTamagochi.MovePose(art,gait,false,false,false,false,motion.Airborne,false);
                motion.PoseClimb(art);
                if (!motion.WallClimbing)
                {
                    if(motion.WallFailure.Length>0){End(motion.WallFailure,25);return true;}
                    ImportedTamagochi.StandForAction(art);
                    ClimbedDown=true;
                    End("climbed back down",45+GD.Randf()*45,TamagochiActionOutcome.Success);
                }
                return true;
            default:
                return false;
        }
    }

    private static float FlightJoy(PetState pet) => Mathf.Lerp(.45f,.9f,TamagochiTraversalProfile.FlightSkill(pet));

    private void Move(CharacterBody3D actor,Node3D art,PetState pet,TamagochiMotion motion,Vector3 direction,float dt)
    {
        bool water=motion.IsSwimmingAt(actor);
        bool moving=motion.Step(actor,direction,pet,false,water,dt,true,out _);
        gait+=dt*Mathf.Clamp(motion.GroundSpeed*9,4,19);
        ImportedTamagochi.MovePose(art,gait,moving,water,TamagochiTraversalProfile.CanSwim(pet),motion.Sprinting,motion.Airborne,motion.GuidedFlight);
    }
}
