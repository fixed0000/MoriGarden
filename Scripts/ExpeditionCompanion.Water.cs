using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

internal sealed partial class ExpeditionCompanion
{
    private enum WaterChoice { Wade, Swim, Jump, Fly, Detour, Call, Wait, FollowPeer, Refuse, Bridge, Stones }
    private enum WaterStage { Approach, Think, Detour, Wait, Cross, Retreat, Walk }

    private sealed record WaterRoute(Vector3 Near,Vector3 Far,Vector3 Heading,float Width,float Depth,
        bool Swimmable,bool Landable,float Detour,string Source);
    private sealed class WaterTrip
    {
        internal readonly WaterRoute Route;
        internal readonly Vector3 Player;
        internal WaterStage Stage;
        internal WaterChoice Choice;
        internal float Time,Stall;
        internal bool Launched,Entered,Failed,Called,Guided,Together,RecordedObservation;
        internal bool RecoveryOnly,TriedAlternateExit;
        internal TamagochiDecisionSnapshot? Decision;
        internal IReadOnlyList<WaterStructure> Structures=System.Array.Empty<WaterStructure>();
        internal bool Known;
        internal int Doubts;
        internal Vector3 LastPlayer;
        internal Vector3 ReturnPoint;
        internal ExpeditionCompanion? Peer;
        internal WaterTrip(WaterRoute route,Vector3 player) {Route=route;Player=LastPlayer=player;}
    }

    // A bridge or a row of stones within reach: how far the way over it is and at which end this Pet stands.
    private readonly record struct WaterStructure(ExpeditionCrossing Way,bool Eastward,float Walk)
    {
        internal Vector3 Near=>Eastward ? Way.West : Way.East;
        internal bool Stones=>Way.HopImpulse<5;
    }

    private WaterTrip? waterTrip;
    private float waterCheck;
    private Vector3? blockedWaterPosition;
    private bool waterCall;
    internal void ResetWaterTravel()
    {
        StopBath();bathCheck=0;
        StopCrossing();
        if(waterTrip is {} previous)
        {
            TamagochiDecisionEngine.CancelThought(Pet.State,previous,"Crossing interrupted");
            FinishCrossingDecision(previous,"Cancelled","Crossing interrupted");
            TamagochiThought.Clear(Art,Pet.State,previous);
        }
        waterTrip=null;
        ResetGroundRoute("water and ground route reset");
        steering.ForgetBlockedEdges();
        blockedWaterPosition=null;
        waterCheck=0;
        waterCall=false;doubts=0;stayAway=0;lastCrossing=null;dryOnly=false;
        lastWaterResult=default;
        motion.Reset();
    }
    internal void NoteWaterCall()=>waterCall=true;
    private Vector3 lastWaterTarget;
    private (string Source,bool Success,double Time) lastWaterResult;
    internal string WaterDebug=>waterTrip is {} trip ? $"{trip.Stage}/{trip.Choice} near={trip.Route.Near} far={trip.Route.Far} clear={trip.Route.Swimmable} depth={trip.Route.Depth}" : "none";
    internal bool ControllingWaterGoal=>waterTrip!=null || bath!=null;
    internal void CancelWaterPlanning()
    {
        if(waterTrip is { Stage:WaterStage.Approach or WaterStage.Think or WaterStage.Wait or WaterStage.Detour or WaterStage.Walk } prior)
        {
            TamagochiDecisionEngine.CancelThought(Pet.State,prior,"Crossing plan cancelled");
            FinishCrossingDecision(prior,"Cancelled","Crossing plan cancelled");
            waterTrip=null;dryOnly=false;
            TamagochiThought.Clear(Art,Pet.State,prior);
        }
        waterCheck=0;waterCall=false;
    }

    internal void ConsiderWater(float dt,ExpeditionNavigation nav,Vector3 player,IReadOnlyList<ExpeditionCompanion> team,PetState owner)
    {
        waterCheck-=dt;stayAway-=dt;
        if(waterTrip is {} current)
        {
            if(current.Stage is WaterStage.Approach or WaterStage.Think or WaterStage.Walk && Flat(current.Player,player)>6)
            {
                CancelWaterPlanning();
                waterCheck=1;
            }
            return;
        }
        if(!ReadyForDiscovery || waterCheck>0 && (waterCheck<8 || Flat(lastWaterTarget,player)<6))return;
        waterCheck=1.15f;
        if(Pet.State.Energy<8 || FindWater(nav,player) is not {} route)return;
        lastWaterTarget=player;
        var trip=new WaterTrip(route,player) { Called=waterCall,Structures=StructuresNear(route,nav),Known=KnowsWayOver(route,nav),Doubts=doubts };
        waterCall=false;
        float affinity=-1;
        foreach(var companion in team)
        {
            if(companion==this || companion.waterTrip is not { Stage:WaterStage.Cross } peer ||
                peer.Route.Source!=route.Source || Flat(peer.Route.Near,route.Near)>6)continue;
            float relation=owner.SocialLink(Pet.Id,companion.Pet.Id)?.ScoreFrom(Pet.Id) ?? 0;
            if(relation<0 || relation<affinity)continue;
            trip.Peer=companion;
            affinity=relation;
        }
        waterTrip=trip;
        UpdateGoal(route.Near);
    }

    private int doubts;
    private float stayAway;
    private WaterChoice? lastCrossing;
    internal string? LastCrossingChoice=>lastCrossing?.ToString();
    internal int CrossingDecisions { get; private set; }

    // Once over this river it knows that it can be crossed, and by which way.
    private bool KnowsWayOver(WaterRoute route,ExpeditionNavigation nav)
    {
        foreach(var e in Pet.State.History.Events)
            if(e.Valence>0 && (e.Source==route.Source || route.Source=="crossing/river" && nav.Crossings.Any(c=>c.Id==e.Source)))return true;
        return false;
    }
    private IReadOnlyList<WaterStructure> StructuresNear(WaterRoute route,ExpeditionNavigation nav)
    {
        var found=new List<WaterStructure>();
        if(route.Source!="crossing/river" || TamagochiWalkingPace.Crawls(Pet.State.Run))return found;
        foreach(var way in nav.Crossings)
        {
            // It has to stand at the one end, and the player be on the side of the other.
            bool east=Flat(Body.Position,way.West)+Flat(route.Far,way.East)<Flat(Body.Position,way.East)+Flat(route.Far,way.West);
            float walk=Flat(Body.Position,east ? way.West : way.East)+way.Length+Flat(east ? way.East : way.West,route.Far);
            if(walk<58)found.Add(new(way,east,walk));
        }
        return found;
    }
    // The dry way round, without the bridge and the stones.
    private Vector3[] DryPlan(ExpeditionNavigation nav,Vector3 to)
    {
        bool before=dryOnly;dryOnly=true;
        try{return nav.Plan(Body,to,null,out _);}finally{dryOnly=before;}
    }
    private bool dryOnly;

    private WaterRoute? FindWater(ExpeditionNavigation nav,Vector3 player)
    {
        if(nav.Area!=WorldCatalog.Meadow)return null;
        float distance=Flat(Body.Position,player);
        if(distance<1.15f || distance>24)return null;
        var origin=Body.Position;
        var direction=player-origin;direction.Y=0;direction=direction.Normalized();
        var water=nav.Water;
        float depth=0,first=-1;
        bool clear=true;
        for(float t=.25f;t<=Mathf.Min(distance+13,30);t+=.25f)
        {
            var point=origin+direction*t;
            Vector2 xz=new(point.X,point.Z);
            float wet=water.Depth(xz);
            if(wet>.018f)
            {
                if(first<0)
                {
                    if(t>distance || t>10)return null;
                    first=t;
                }
                depth=Mathf.Max(depth,wet);
                point.Y=water.LevelAt(xz)-.08f;
                if(!nav.ClearWaterLine(point))clear=false;
                continue;
            }
            if(first<0)continue;
            var near=origin+direction*Mathf.Max(0,first-.62f);
            var far=point+direction*.55f;
            near.Y=nav.Height(near.X,near.Z)+.025f;
            far.Y=nav.Height(far.X,far.Z)+.025f;
            if(!nav.Safe(near) || !nav.Safe(far))return null;
            float land=0;
            var path=DryPlan(nav,far);
            for(int i=1;i<path.Length;i++)land+=Flat(path[i-1],path[i]);
            if(path.Length==0)land=180;
            var middle=near.Lerp(far,.5f);
            string source=middle.X<24 ? "crossing/pond" : middle.Z<-30 ? "crossing/lake" : "crossing/river";
            bool landing=Mathf.Abs(near.Y-far.Y)<.44f;
            return new(near,far,direction,t-first,depth,clear,landing,land,source);
        }
        if(first<0)return null;
        var bank=origin+direction*Mathf.Max(0,first-.62f);
        bank.Y=nav.Height(bank.X,bank.Z)+.025f;
        if(!nav.Safe(bank))return null;
        var other=nav.Nearest(player);
        var detour=DryPlan(nav,other);
        float length=0;
        for(int i=1;i<detour.Length;i++)length+=Flat(detour[i-1],detour[i]);
        var sourceId=bank.X<24 ? "crossing/pond" : bank.Z<-30 ? "crossing/lake" : "crossing/river";
        return new(bank,other,direction,30,depth,false,false,detour.Length>0 ? length : 180,sourceId);
    }

    private sealed record WaterFacts(string? Blocked,float Effort,float Seconds,float Success,float Danger);

    private WaterFacts CrossingFacts(WaterChoice choice,WaterTrip trip,ExpeditionNavigation nav,float dt)
    {
        var p=Pet.State;var route=trip.Route;
        float run=TamagochiWalkingPace.Evaluate(p.Run,p.RunAbility,true);
        float waterSpeed=TamagochiTraversalProfile.FreeSwimPace(p);
        float swimSeconds=TamagochiTraversalProfile.WaterTravelSeconds(route.Width,waterSpeed);
        bool SafeBank()=>nav.Safe(route.Far);
        bool TouchesWater(Vector3 at)
        {
            var point=new Vector2(at.X,at.Z);
            return TamagochiTraversalProfile.InWater(nav.Water.Depth(point),at.Y,nav.Water.LevelAt(point));
        }
        switch(choice)
        {
            case WaterChoice.Refuse:return new(null,0,0,1,0);
            case WaterChoice.Wait:return new(null,0,5,.61f,.01f);
            case WaterChoice.Call:return new(null,0,7,.65f,.01f);
            case WaterChoice.Detour:
                return new(route.Detour<179 && SafeBank() ? null : "No safe dry bypass",
                    Mathf.Min(2,route.Detour/(run*26)),route.Detour/run,1,.03f);
            case WaterChoice.Wade:
                return new(route.Depth<.18f && route.Swimmable && SafeBank() ? null : "Not a shallow clear route to a safe bank",
                    route.Width/(run*8),route.Width/run,.98f,.08f);
            case WaterChoice.Swim:
            case WaterChoice.FollowPeer:
                var peer=trip.Peer;
                bool together=choice==WaterChoice.FollowPeer;
                bool peerAvailable=peer!=null && GodotObject.IsInstanceValid(peer.Body) && !peer.Held &&
                    peer.Pet.State.CanAct && peer.waterTrip is { Stage:WaterStage.Cross } activePeer &&
                    activePeer.Route.Source==route.Source;
                bool swim=TamagochiTraversalProfile.CanStartSwimCrossing(p,route.Swimmable,SafeBank(),swimSeconds);
                float reach=.75f+waterSpeed*(4+p.Energy/100f*9);
                float bank=nav.Water.LevelAt(new(route.Far.X,route.Far.Z));
                float success=reach/Mathf.Max(.5f,route.Width)-Mathf.Max(0,route.Far.Y-bank-.2f)*(.48f-p.PowerAbility*.0003f);
                return new(!swim ? "Swimming capability, energy or safe bank requirement failed" :
                    together && !peerAvailable ? "No available crossing partner" : null,
                    swimSeconds/(together ? 17 : 16),swimSeconds,success,together ? .44f : .58f);
            case WaterChoice.Jump:
                var jump=TamagochiTraversalProfile.WaterJump(p);
                float range=jump.LandingRange(route.Far.Y-Body.Position.Y,dt);
                bool jumpSafe=!TamagochiWalkingPace.Crawls(p.Run) && route.Landable && SafeBank()
                    && range>=Flat(Body.Position,route.Far)-.55f
                    && TamagochiMotion.TryJumpLanding(Body,jump,JumpHeading(route.Far),dt,out var landing,TouchesWater)
                    && Flat(landing,route.Far)<.55f && nav.Safe(landing);
                return new(jumpSafe ? null : "No physically reachable safe jump landing",.38f,jumpSafe ? jump.DescendingTime(route.Far.Y-Body.Position.Y,dt) : 0,
                    range/Mathf.Max(.25f,Flat(route.Near,route.Far)),.60f);
            case WaterChoice.Fly:
                var landed=Body.Position;
                var flightProfile=TamagochiTraversalProfile.Flight(p);
                bool flight=!TamagochiWalkingPace.Crawls(p.Run) && TamagochiTraversalProfile.CanConsiderCrossingFlight(p) && SafeBank()
                    && TamagochiMotion.TryFlightLanding(Body,flightProfile,JumpHeading(route.Far),dt,out landed,TouchesWater)
                    && Flat(landed,route.Far)<.55f && nav.Safe(landed);
                return new(flight ? null : "No physically reachable safe flight landing",.32f,flight ? flightProfile.Landing(route.Far.Y-Body.Position.Y,dt).Seconds : 0,
                    Flat(Body.Position,landed)/Mathf.Max(.25f,Flat(route.Near,route.Far)),.46f);
            case WaterChoice.Bridge:
            case WaterChoice.Stones:
                bool stones=choice==WaterChoice.Stones;
                foreach(var s in trip.Structures)if(s.Stones==stones)
                    return new(CrossingCost(s.Way,nav.Area)==null ? "Cannot jump over the gaps" : null,Mathf.Min(1.4f,s.Walk/(run*30)),s.Walk/run,stones ? .9f : .95f,stones ? .16f : .12f);
                return new(stones ? "No stepping stones near" : "No bridge near",0,0,0,0);
            default:throw new ArgumentOutOfRangeException(nameof(choice));
        }
    }

    private WaterChoice ChooseCrossing(WaterTrip trip,ExpeditionNavigation nav,float dt=1f/60) =>
        ChooseCrossing(trip,nav,dt,out _);

    private WaterChoice ChooseCrossing(WaterTrip trip,ExpeditionNavigation nav,float dt,out TamagochiDecisionSnapshot decision)
    {
        var p=Pet.State;var route=trip.Route;
        var traits=TamagochiPersonalityActivityWeights.Normalize(p.Personality);
        float energy=p.Energy/100f,initiative=p.Initiative/990f;
        float experience=p.History.ObjectBias(route.Source,nav.Area);
        var mood=p.Mood.Snapshot;
        float risk=Mathf.Clamp(.5f+(mood.DominantEmotion==TamagochiEmotion.Afraid ? mood.EmotionIntensity*.12f : 0),.12f,.88f);
        float temperament=traits.Energetic*.12f+(traits.Curious+DiscoveryDecisions.Curiosity(p)-.5f)*.045f;
        float social=Mathf.Clamp(p.Sociability/100f+(p.Manners-50)*.001f-traits.Solitude*.30f+traits.Kindness*.15f,0,1);
        float attraction=Mathf.Clamp(mood.Valence,-1,1)*.035f+Mathf.Clamp(p.Bond/100f,-1,1)*.13f;
        float familiarity=Mathf.Clamp(Mathf.Abs(experience)*2,0,1);
        const float scale=1f/4;
        var temper=TamagochiConflictPolicy.Temper(p);
        float Taste(string what)=>TamagochiCreativeSkills.Individual(Pet.Id,"crossing/"+what)-.5f;
        // What this Pet leans to. The facts above say what it can do; this is what it would rather do.
        float Leaning(WaterChoice choice)=>choice switch
        {
            WaterChoice.Bridge=>.44f*Taste("bridge")+.16f*temper.Calm+.22f*temper.Timid+.10f*traits.Naive-.10f*traits.Curious,
            WaterChoice.Stones=>.44f*Taste("stones")+.16f*traits.Curious+.12f*traits.Carefree+.08f*traits.Skillful-.18f*temper.Timid,
            WaterChoice.Swim=>.62f*WaterLiking(Pet.Id,p,nav.Area),
            WaterChoice.Jump or WaterChoice.Fly=>.30f*Taste("leap")+.18f*traits.Energetic+.12f*traits.Carefree-.30f*temper.Timid,
            WaterChoice.FollowPeer=>.18f*Taste("together")+.22f*temper.Timid+.10f*traits.Chatty-.20f*traits.Solitude,
            WaterChoice.Call=>.24f*temper.Timid,WaterChoice.Refuse or WaterChoice.Detour=>.40f*temper.Timid-.14f*trip.Doubts,
            _=>0
        };
        string? StructureId(WaterChoice choice)
        {
            foreach(var s in trip.Structures)if(choice==(s.Stones ? WaterChoice.Stones : WaterChoice.Bridge))return s.Way.Id;
            return null;
        }
        bool wayOver=false;
        var rows=new List<TamagochiOptionScore>();
        var variation=new Dictionary<string,float>();
        TamagochiOptionScore? best=null;
        float bestValue=float.NegativeInfinity;

        void Option(WaterChoice choice,float baseline,float active=0,float socialWeight=0,float learned=0)
        {
            var facts=CrossingFacts(choice,trip,nav,dt);
            bool attempt=choice is WaterChoice.Wade or WaterChoice.Swim or WaterChoice.FollowPeer or WaterChoice.Jump or WaterChoice.Fly or WaterChoice.Bridge or WaterChoice.Stones;
            // Whoever has been over before goes over again, by whichever way it likes: it neither runs round nor stays behind.
            if(facts.Blocked==null && !attempt && trip.Known && wayOver && p.Energy>=20)facts=facts with { Blocked="Knows a way over the water" };
            if(facts.Blocked==null && attempt)wayOver=true;
            baseline+=Leaning(choice);
            if(lastCrossing==choice)baseline+=.05f-.13f*Mathf.Max(0,traits.Curious)-.10f*Mathf.Max(0,traits.Fickle);
            if(StructureId(choice) is {} known)baseline+=.45f*p.History.ObjectBias(known,nav.Area);
            var option=new TamagochiOption(choice.ToString(),route.Source,
                facts.Blocked!=null ? TamagochiFeasibility.Unavailable : attempt ? TamagochiFeasibility.Attemptable : TamagochiFeasibility.Routine,
                facts.Blocked ?? "Mandatory route checks passed",facts.Blocked!=null ? 0 : facts.Seconds,
                attempt ? Mathf.Clamp(facts.Effort,0,1) : null,
                facts.Blocked!=null ? null : facts.Effort,attempt ? risk : null,1-familiarity,
                SocialValue:socialWeight,ExpectedOutcome:"Reach safe bank or stay on shore",
                EstimatedSuccess:attempt ? Mathf.Clamp(facts.Success,0,1) : null,
                PhysicalDanger:attempt ? facts.Danger : null);
            var assessment=TamagochiDecisionEngine.Assess(option,p.IntelligenceAbility,traits,p.History.Confidence,AssessmentRandom);
            var factors=new TamagochiDecisionFactors(1+baseline+attraction*active-.37f*(float.IsFinite(facts.Effort) ? facts.Effort : 0)+
                (attempt ? .15f : .30f*facts.Success-risk*facts.Danger),
                active*energy*.40f,active*temperament+socialWeight*social,
                Experience:learned*experience,Initiative:active*initiative*.25f);
            var row=TamagochiDecisionEngine.Evaluate(option,TamagochiDecisionEngine.Scale(factors,scale),
                assessment:assessment,weights:new(.30f*scale,facts.Danger*scale,0,.06f*scale));
            rows.Add(row);
            if(facts.Blocked!=null)return;
            float jitter=traits.Fickle>0 ? TamagochiDecisionEngine.Variation(ChoiceVariation,.035f*traits.Fickle*scale) : 0;
            variation.Add(option.ActionId,jitter);
            float value=row.FinalScore+jitter;
            if(value>bestValue){best=row;bestValue=value;}
        }
        Option(WaterChoice.Bridge,.62f,1);
        Option(WaterChoice.Stones,.60f,1);
        Option(WaterChoice.Wade,.68f,1,learned:.18f);
        Option(WaterChoice.Swim,.60f,1,learned:.48f);
        Option(WaterChoice.FollowPeer,.46f,.68f,.46f);
        Option(WaterChoice.Jump,.57f,1);
        Option(WaterChoice.Fly,.59f,1);
        Option(WaterChoice.Refuse,.43f+(1-energy)*.45f);
        Option(WaterChoice.Wait,.29f+(trip.Peer!=null ? .17f : 0),socialWeight:.42f);
        Option(WaterChoice.Call,.39f+(1-initiative)*.17f,socialWeight:.27f);
        Option(WaterChoice.Detour,.55f,.4f);
        var thought=TamagochiDecisionEngine.Deliberate(p,new(route.Source,"Evaluate crossing",1-familiarity,
            familiarity,experience,best?.Assessment?.Difficulty ?? best?.Option.Difficulty ?? .15f,
            best?.Assessment?.Risk ?? 0,variation.Count));
        decision=new("Water crossing",new(best?.Option,"Highest eligible crossing score"),rows.AsReadOnly(),
            thought,new System.Collections.ObjectModel.ReadOnlyDictionary<string,float>(variation));
        return best==null ? WaterChoice.Refuse : Enum.Parse<WaterChoice>(best.Option.ActionId);
    }

    private static bool ClearCrossingWater(WaterRoute route,ExpeditionNavigation nav)
    {
        float length=Flat(route.Near,route.Far);
        int samples=Math.Max(1,(int)MathF.Ceiling(length/.25f));
        for(int i=0;i<=samples;i++)
        {
            var point=route.Near.Lerp(route.Far,i/(float)samples);
            var xz=new Vector2(point.X,point.Z);
            float depth=nav.Water.Depth(xz);
            if(depth<=.018f)continue;
            if(depth>.18f && route.Depth<.18f)return false;
            point.Y=nav.Water.LevelAt(xz)-.08f;
            if(!nav.ClearWaterLine(point))return false;
        }
        return true;
    }

    private Vector3 JumpHeading(Vector3 target)
    {
        var delta=target-Body.Position;
        delta.Y=0;
        return delta.Normalized();
    }

    private bool IsImmersed(ExpeditionNavigation nav)
    {
        if(motion.Airborne)return false;
        var point=new Vector2(Body.Position.X,Body.Position.Z);
        return TamagochiTraversalProfile.InDeepWater(nav.Water.Depth(point),TamagochiBody.FeetY(Body),nav.Water.LevelAt(point));
    }

    private bool StepWater(float dt,ExpeditionNavigation nav,Vector3 player)
    {
        if(bath!=null)return StepBath(dt,nav,player);
        var point=new Vector2(Body.Position.X,Body.Position.Z);
        float depth=nav.Water.Depth(point);
        float surface=nav.Water.LevelAt(point);
        bool immersed=IsImmersed(nav);
        if(!immersed)blockedWaterPosition=null;
        else if(crossing is {} fallen)FellIn(fallen,nav);
        if(waterTrip is not { Stage:WaterStage.Cross or WaterStage.Retreat } && immersed)
        {
            if(blockedWaterPosition is {} blocked && Flat(Body.Position,blocked)<.35f)
            {
                Move(Vector3.Zero,Pet.State,false,true,dt,surface);
                phase+=dt*4;
                ImportedTamagochi.MovePose(Art,phase,false,true,TamagochiTraversalProfile.CanSwim(Pet.State),false,false,false);
                return true;
            }
            if(Pet.State.Deliberation is not {State:"Thinking"})ImportedTamagochi.EndThink(Art);
            var bank=nav.Nearest(Body.Position);
            var rescue=new WaterRoute(bank,bank,Vector3.Zero,Flat(Body.Position,bank),depth,false,false,180,"");
            waterTrip=new WaterTrip(rescue,player){Stage=WaterStage.Retreat,ReturnPoint=bank,RecoveryOnly=true};
        }
        if(waterTrip is not {} trip)return false;
        var route=trip.Route;
        var p=Pet.State;
        trip.Time+=dt;
        if(trip.Stage==WaterStage.Approach)
        {
            TargetTolerance=.22f;
            if(Flat(Body.Position,route.Near)>.43f)
            {
                if(trip.Time>18)EndWater(trip,nav,false);
                return false;
            }
            trip.Stage=WaterStage.Think;
            trip.Time=0;
            trip.Choice=ChooseCrossing(trip,nav,dt,out var decision);
            p.ExpeditionDecision=trip.Decision=decision;
            if(!TamagochiDecisionEngine.BeginThought(p,trip,decision.Thought!))
            {
                EndWater(trip,nav,false);
                return false;
            }
        }
        if(trip.Stage==WaterStage.Think)
        {
            if(TamagochiDecisionEngine.CriticalNeed(p) || Flat(Body.Position,route.Near)>.65f)
            {
                EndWater(trip,nav,false);
                return false;
            }
            Face(trip.Peer?.Body.Position ?? route.Far,dt);
            if(TamagochiThought.Continue(Art,p,trip,dt))return true;
            string? blocked=CrossingFacts(trip.Choice,trip,nav,dt).Blocked;
            if(blocked==null && trip.Choice==WaterChoice.Detour && DryPlan(nav,route.Far).Length==0)
                blocked="Dry bypass is no longer reachable";
            if(blocked==null && trip.Choice is WaterChoice.Wade or WaterChoice.Swim or WaterChoice.FollowPeer)
                blocked=ClearCrossingWater(route,nav) ? null : "The water corridor is no longer clear";
            if(blocked!=null)
            {
                FinishCrossingDecision(trip,"Cancelled",blocked);
                EndWater(trip,nav,false);
                return false;
            }
            trip.Time=trip.Stall=0;CrossingDecisions++;
            if(trip.Choice is WaterChoice.Call or WaterChoice.Refuse or WaterChoice.Wait or WaterChoice.Detour)doubts++;
            else{doubts=0;lastCrossing=trip.Choice;}
            if(trip.Choice is WaterChoice.Bridge or WaterChoice.Stones)
            {
                Orb?.SetIdea(this,"!",true);trip.Stage=WaterStage.Walk;dryOnly=false;
                UpdateGoal(StructureOf(trip)!.Value.Near);
                return true;
            }
            if(trip.Choice==WaterChoice.Detour)
            {
                dryOnly=true;ResetGroundRoute("chose the dry way round");
                trip.Stage=WaterStage.Detour;
                UpdateGoal(nav.Nearest(route.Far));
                return true;
            }
            if(trip.Choice==WaterChoice.Wait)
            {
                trip.Stage=WaterStage.Wait;
                return true;
            }
            if(trip.Choice is WaterChoice.Call or WaterChoice.Refuse)
            {
                Face(player,dt*4);
                if(trip.Choice==WaterChoice.Call)TamagochiSounds.Play(Art,"voice");
                else stayAway=9;
                trip.Stage=WaterStage.Wait;
                return true;
            }
            Orb?.SetIdea(this,"!",true);
            trip.Stage=WaterStage.Cross;
        }
        if(trip.Stage==WaterStage.Walk)
        {
            if(trip.Time>1)Orb?.SetIdea(this,null,false);
            TargetTolerance=.4f;
            if(StructureOf(trip) is not {} chosen || trip.Time>40){EndWater(trip,nav,false);return false;}
            if(Flat(Body.Position,chosen.Near)>.6f)return false;
            FinishCrossingDecision(trip,"Completed","Went onto the "+chosen.Way.Name);
            EndWater(trip,nav,false);waterCheck=9;
            BeginCrossing(chosen.Way,chosen.Eastward);
            return true;
        }
        if(trip.Stage==WaterStage.Detour)
        {
            if(Flat(Body.Position,Goal)<.55f || trip.Time>Mathf.Min(160,route.Detour/Mathf.Max(.25f,TamagochiWalkingPace.Evaluate(p.Run,p.RunAbility,true))+10) ||
               Flat(trip.Player,player)>10)
                EndWater(trip,nav,false);
            return false;
        }
        if(trip.Stage==WaterStage.Wait)
        {
            Face(trip.Peer?.Body.Position ?? player,dt);
            if(trip.Time>(trip.Choice==WaterChoice.Call ? 7 : 5) || RecordObservation(trip,nav))
                EndWater(trip,nav,false);
            return true;
        }
        RecordObservation(trip,nav);
        var water=nav.Water;
        bool returning=trip.Stage==WaterStage.Retreat;
        if(!returning && trip.Choice is (WaterChoice.Swim or WaterChoice.FollowPeer) && !TamagochiTraversalProfile.CanSwim(p))
        {
            trip.Failed=true;
            BeginRetreat(trip);
            returning=true;
        }
        var destination=returning ? trip.ReturnPoint : route.Far;
        var delta=destination-Body.Position;delta.Y=0;
        bool swim=TamagochiTraversalProfile.InDeepWater(depth,TamagochiBody.FeetY(Body),surface);
        if(!trip.Launched && trip.Choice is WaterChoice.Fly or WaterChoice.Jump)
        {
            trip.Launched=true;
            bool fly=trip.Choice==WaterChoice.Fly;
            if(!motion.LaunchWaterJump(Body,JumpHeading(route.Far),p,fly))
            {trip.Failed=true;BeginRetreat(trip);return true;}
        }
        if(swim)
        {
            trip.Entered=true;
            if(trip.Called && Flat(Body.Position,player)<2.8f && (player-trip.LastPlayer).Dot(route.Heading)>.008f &&
                (player-Body.Position).Dot(route.Heading)>.25f)trip.Guided=true;
            if(trip.Peer is {} peer && peer.waterTrip is { Stage:WaterStage.Cross } peerTrip &&
                peerTrip.Route.Source==route.Source && Flat(peer.Body.Position,Body.Position)<2.8f)trip.Together=true;
            if(trip.Choice is WaterChoice.Jump or WaterChoice.Fly && !motion.Airborne)trip.Failed=true;
        }
        trip.LastPlayer=player;
        bool afloat=(returning || trip.Choice!=WaterChoice.Wade) && TamagochiTraversalProfile.InWater(depth,TamagochiBody.FeetY(Body),surface);
        bool flying=motion.Flying;
        bool moving=Move(delta,p,false,afloat,dt,surface);
        if(!returning && trip.Choice==WaterChoice.Fly && flying && !motion.Flying)
        {
            var at=Body.Position;
            if(motion.Airborne || Flat(at,route.Far)>=.64f || !nav.Safe(at))
            {
                trip.Failed=true;
                BeginRetreat(trip);
                return true;
            }
        }
        phase+=motion.GroundSpeed*dt*9;
        ImportedTamagochi.MovePose(Art,phase,moving,swim,TamagochiTraversalProfile.CanSwim(p),false,motion.Airborne,motion.GuidedFlight);
        if(trip.Time>.8f)Orb?.SetIdea(this,null,false);
        if(!motion.Airborne && !water.Contains(Body.Position) && water.Depth(new(Body.Position.X,Body.Position.Z))<=.004f && delta.Length()<.64f)
        {
            EndWater(trip,nav,!returning && !trip.Failed);
            return true;
        }
        trip.Stall=motion.GroundSpeed<.12f && !motion.Airborne ? trip.Stall+dt : 0;
        float nominalSeconds=TamagochiTraversalProfile.WaterTravelSeconds(route.Width,TamagochiTraversalProfile.FreeSwimPace(p));
        float allowed=trip.Choice is WaterChoice.Jump or WaterChoice.Fly ? 9 :
            TamagochiTraversalProfile.CrossingTimeLimit(nominalSeconds,p.Energy);
        if(!returning && (trip.Stall>2.4f || trip.Time>allowed || p.Energy<7))
        {
            trip.Failed=true;
            p.ObserveEvent(TamagochiStateEvent.Frightened,route.Source);
            BeginRetreat(trip);
        }
        else if(returning && !motion.Airborne && (trip.Time>18 || trip.Stall>5))
        {
            // One alternate bank per retreat. If both exits are blocked, stay in
            // the water under physical control until displaced (for example by pickup).
            if(depth>.004f && !trip.TriedAlternateExit && AlternateBank(nav,trip.ReturnPoint) is {} bank)
            {
                trip.TriedAlternateExit=true;
                trip.ReturnPoint=bank;
                trip.Stall=trip.Time=0;
            }
            else
            {
                if(immersed)blockedWaterPosition=Body.Position;
                EndWater(trip,nav,false);
            }
        }
        return true;
    }

    private static WaterStructure? StructureOf(WaterTrip trip)
    {
        foreach(var s in trip.Structures)if(s.Stones==(trip.Choice==WaterChoice.Stones))return s;
        return null;
    }
    private Vector3? AlternateBank(ExpeditionNavigation nav,Vector3 previous)
    {
        Vector3? nearest=null;
        float best=float.PositiveInfinity;
        foreach(var direction in new[]{Vector3.Left,Vector3.Right,Vector3.Forward,Vector3.Back})
        {
            var candidate=nav.Nearest(Body.Position+direction*4);
            float distance=Flat(Body.Position,candidate);
            if(Flat(candidate,previous)<.75f || distance>=best || !nav.Safe(candidate))continue;
            nearest=candidate;
            best=distance;
        }
        return nearest;
    }

    private void BeginRetreat(WaterTrip trip)
    {
        trip.Stage=WaterStage.Retreat;
        trip.ReturnPoint=Flat(Body.Position,trip.Route.Near)<=Flat(Body.Position,trip.Route.Far) ? trip.Route.Near : trip.Route.Far;
        trip.Time=trip.Stall=0;
    }

    private bool RecordObservation(WaterTrip trip,ExpeditionNavigation nav)
    {
        if(trip.RecordedObservation || trip.Peer is not {} peer || peer.lastWaterResult.Source!=trip.Route.Source ||
            peer.Pet.State.History.Seconds-peer.lastWaterResult.Time>24 || Flat(peer.Body.Position,Body.Position)>12)return false;
        trip.RecordedObservation=true;
        Pet.State.History.Record(peer.lastWaterResult.Success ? TamagochiMemoryKind.IndependentStudy : TamagochiMemoryKind.Unpleasant,
            trip.Route.Source,nav.Area,peer.lastWaterResult.Success ? "Watched a companion cross the water." :
                "Saw a companion struggle in the water.",peer.lastWaterResult.Success ? .32f : -.32f,.35f,new[]{peer.Pet.Id});
        return true;
    }

    private void FinishCrossingDecision(WaterTrip trip,string status,string reason)
    {
        if(trip.Decision is {} decision && ReferenceEquals(decision,Pet.State.ExpeditionDecision))
            Pet.State.ExpeditionDecision=decision with { Status=status,Outcome=reason };
    }

    private void EndWater(WaterTrip trip,ExpeditionNavigation nav,bool success)
    {
        bool bypass=trip.Stage==WaterStage.Detour && Flat(Body.Position,Goal)<.55f;
        bool completed=success || bypass || trip.Stage==WaterStage.Wait;
        FinishCrossingDecision(trip,completed ? "Completed" : trip.Failed ? "Failed" : "Cancelled",
            success ? "Reached the far bank" : bypass ? "Completed the dry bypass" :
            trip.Stage==WaterStage.Wait ? "Shore response ended" :
            trip.Failed ? "Returned to a safe bank" : "Crossing conditions changed");
        if(trip.Stage==WaterStage.Think)
            TamagochiDecisionEngine.CancelThought(Pet.State,trip,"Crossing conditions changed");
        if(!trip.RecoveryOnly && trip.Stage is WaterStage.Cross or WaterStage.Retreat && (success || trip.Entered || trip.Launched))
        {
            var memory=Pet.State.History;
            var participants=trip.Together && trip.Peer is {} peer && trip.Choice==WaterChoice.FollowPeer ? new[]{peer.Pet.Id} : null;
            bool helped=success && trip.Guided && Flat(trip.LastPlayer,trip.Route.Far)<3 && !nav.Water.Contains(trip.LastPlayer);
            bool overcameFear=success && memory.ObjectBias(trip.Route.Source,nav.Area)<-.04f;
            memory.Record(success ? helped ? TamagochiMemoryKind.HelpReceived : TamagochiMemoryKind.Pleasant : TamagochiMemoryKind.FailedAttempt,
                trip.Route.Source,nav.Area,
                success ? helped ? "Followed the player to safety." : participants!=null ? "Crossed water with another Tamagochi." : "Crossed the water safely." :
                    "Had trouble crossing the water and sought the bank.",success ? .55f : -.55f,.55f,
                helped ? new[]{GameContext.ActiveCharacter} : participants);
            if(overcameFear)memory.Record(TamagochiMemoryKind.IndependentStudy,trip.Route.Source,nav.Area,
                "Tried the crossing again despite an earlier bad experience.",.42f,.40f);
            lastWaterResult=(trip.Route.Source,success,memory.Seconds);
        }
        waterTrip=null;dryOnly=false;
        TargetTolerance=.45f;
        // Whoever has only hesitated thinks again soon.
        waterCheck=trip.Stage==WaterStage.Wait ? 9 : 25;
        TamagochiThought.Clear(Art,Pet.State,trip);
    }
}
