using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// G.6: who is dancing right now. Dancers register for the length of their dance; watchers, the other
// executors' choice of a place and the editor read it. Presentation registry only, never saved.
internal static class ChaoDanceStage
{
    internal sealed record Dancer(CharacterBody3D Body,Node3D Art,string Id,int Dance,DancePerformance Performance,Vector3 Spot,float Radius,string Area)
    {
        internal int Watchers;
        internal bool Finished;
        internal string Phase="";
        internal float Progress;
        internal float Time;
    }
    private static readonly List<Dancer> dancers=new();
    private static int dances;
    // At most this many Pets dance at once in one area (each for itself, no crowd); at most this many
    // come over to watch one dancer.
    internal const int MaximumDancers=3, MaximumWatchers=2;
    internal static int Next()=>++dances;
    private static bool Live(Dancer d)=>GodotObject.IsInstanceValid(d.Body) && d.Body.IsInsideTree() && GodotObject.IsInstanceValid(d.Art);
    private static void Clean(){dancers.RemoveAll(d=>!Live(d));Publish();}
    private static void Publish()=>ChaoCreativeSkills.SetPerformers(ChaoCreativeSkills.Dancing,dancers.Select(d=>d.Id));
    internal static IReadOnlyList<Dancer> Active{get{Clean();return dancers.ToArray();}}
    internal static int ActiveIn(World3D? world){Clean();return dancers.Count(d=>d.Body.GetWorld3D()==world);}
    internal static Dancer Begin(Dancer dancer){Clean();dancers.RemoveAll(d=>d.Body==dancer.Body);dancers.Add(dancer);Publish();return dancer;}
    internal static void End(CharacterBody3D body){dancers.RemoveAll(d=>d.Body==body || !Live(d));Publish();}
    internal static Dancer? Of(CharacterBody3D body)=>Active.FirstOrDefault(d=>d.Body==body);
    internal static Dancer? OfId(string id)=>Active.FirstOrDefault(d=>d.Id==id);
    // Is this point clear of every dance floor (a drawer looks for its own spot elsewhere)?
    internal static bool Clear(World3D? world,Vector3 at,float margin)=>dancers.Count==0 ||
        !Active.Any(d=>d.Body.GetWorld3D()==world && new Vector2(d.Spot.X-at.X,d.Spot.Z-at.Z).Length()<d.Radius+margin);
}

// G.6: a Pet dances on its own: a branch of ChaoLeisure next to singing, drawing and observation, one
// lifecycle action "Dancing" of the Leisure category. In a free leisure moment the shared creative
// policy decides whether this Pet feels like dancing. It then looks for a dry, level, open place with
// room for every step of the dance (checked for the whole step area and reserved), walks there with the
// shared navigation, gathers itself, dances one whole dance (ChaoDanceBook: the phrase from its own
// taste, the quality from its level) and ends it. No new thought per move. A pick-up, sleep, a critical
// need, a symptom, a zone change, a higher-priority action, a level set to 0, somebody in the way or
// lost ground ends it at once: pose, reservation and stage are released, and an unfinished dance gives
// nothing. Dancing never raises the level. A Pet without the skill never draws a random number here.
internal sealed class ChaoDancing
{
    private ChaoIndividualAction? individual;
    private ChaoAction? action;
    private CharacterBody3D? body;
    private Node3D? art;
    private string id="",area="";
    private Random random=new(6607);
    private bool bound,stepped;
    private double now,readyAt,lastCompletedAt=double.NegativeInfinity;
    private float unstepped,phaseTime,danceTime,gait,verify,stuck,blocked,prepare;
    private readonly ChaoWander route=new();
    private ChaoDanceStage.Dancer? dancer;
    private DancePerformance? dance;
    private Vector3 spot,facing;
    private float radius,heading;
    private int dances;

    internal const float UnsteppedLimit=.6f, FinishSeconds=1.1f, SettleSeconds=.5f, ArrivedWithin=.18f;
    // Room kept free around the steps, and the distance between two dancers.
    internal const float FloorMargin=.10f, BodyRadius=.18f, NeighbourGap=.55f, DancerGap=.55f, LevelTolerance=.03f;

    internal void BindLifecycle(ChaoIndividualAction binding)=>individual=binding;
    internal void Bind(string stableId,string areaId,double seconds)
    {
        if(!bound)
        {
            int seed=6607;foreach(char c in stableId)seed=unchecked(seed*31+c);random=new(seed);bound=true;id=stableId;
            readyAt=seconds+25+ChaoCreativeSkills.Individual(stableId,"dance/first")*45; // not straight after loading
        }
        if(seconds<now)readyAt=Math.Min(readyAt,seconds+30);
        now=seconds;area=areaId;
        route.GardenLandmarks=!LeisureAreas.Coastal(areaId);route.ContextOverride=LeisureAreas.Context(areaId);
    }
    internal bool Active=>Phase!="Inactive";
    internal string Phase { get; private set; }="Inactive";
    internal int Started { get; private set; }
    internal int Completed { get; private set; }
    internal int Cancelled { get; private set; }
    internal int Considered { get; private set; }
    internal int Wished { get; private set; }
    internal string LastReason { get; private set; }="None";
    internal CharacterBody3D? LastInTheWay { get; private set; }
    internal string LastAdmission { get; private set; }="Not evaluated";
    internal CreativeDesire? LastDesire { get; private set; }
    internal DancePerformance? Current=>dance;
    internal int Level=>dance?.Level ?? 0;
    internal bool Sitting=>dance?.Sitting ?? false;
    internal float DanceTime=>danceTime;
    internal Vector3 Spot=>spot;
    internal float Radius=>radius;
    internal double ReadyIn=>Math.Max(0,readyAt-now);
    internal ResourceReservation? Reservation { get; private set; }
    internal ActivityInterruptibility Interruptibility=>Phase is "Dance" or "Finish" ? ActivityInterruptibility.ShortSafe : ActivityInterruptibility.LongOptional;
    internal void BeginFrame(float dt,PetState? chao=null)
    {
        unstepped=stepped || !Active ? 0 : unstepped+dt;
        stepped=false;
        // Asleep or in the player's arms: the frame never reaches the leisure step, so it ends here at once.
        if(Active && chao!=null && (chao.RestCycle.IsSleeping() || chao.Carry.Held)){Cancel(chao.Carry.Held ? "Picked up by player" : "Fell asleep",ChaoActionOutcome.Interrupted);return;}
        if(Active && unstepped>UnsteppedLimit)Cancel("Another action took the body",ChaoActionOutcome.Interrupted);
    }
    private static bool Valid(Node? node)=>node!=null && GodotObject.IsInstanceValid(node) && node.IsInsideTree();
    private static float Flat(Vector3 v)=>new Vector2(v.X,v.Z).Length();
    internal int Targets(PetState chao)=>ChaoCreativeSkills.Level(chao,ChaoCreativeSkills.Dancing)>0 && now>=readyAt ? 1 : 0;

    // ---- Where to dance ---------------------------------------------------------------------------
    internal static float RadiusOf(DancePerformance d,Node3D visual)=>(d.Travel+BodyRadius)*ImportedChao.DanceScale(visual)+FloorMargin;
    // The whole step area is dry, level and free, the body fits at its edge, other Pets keep their
    // distance, and there is open ground to walk past on at least three quarters of the way round
    // (a dance never closes a passage).
    internal bool Suitable(CharacterBody3D actor,Vector3 at,float r,out Vector3 floor,out string why)
    {
        floor=at;why="";
        var context=LeisureAreas.Context(area);bool coast=LeisureAreas.Coastal(area);
        bool Dry(Vector3 p)=>coast || !GardenArt.IsPondWater(p+Vector3.Up*.1f);
        if(!Dry(at)){why="Water";return false;}
        var centre=ChaoGroundNavigation.CheckPoint(actor,at,context,actor.Position.Y,.35f,true);
        if(!centre.Ok){why=centre.Reason.ToString();return false;}
        floor=centre.Floor;
        if(!LeisureAreas.OnGround(area,floor)){why="Not on open ground";return false;}
        int open=0;
        for(int i=0;i<8;i++)
        {
            float a=Mathf.Tau*i/8;var dir=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
            var edge=floor+dir*r;
            if(!Dry(edge)){why="Water";return false;}
            var probe=ChaoGroundNavigation.CheckPoint(actor,edge,context,floor.Y,.35f,true);
            if(!probe.Ok){why=probe.Reason.ToString();return false;}
            if(Mathf.Abs(probe.Floor.Y-floor.Y)>LevelTolerance){why="Not level";return false;}
            var past=ChaoGroundNavigation.CheckPoint(actor,floor+dir*(r+.45f),context,floor.Y,.35f,true);
            if(past.Ok || past.Reason==GroundRejection.OutOfBounds)open++;
        }
        if(open<6){why="Would block the way";return false;}
        var middle=floor;
        foreach(var node in actor.GetTree().GetNodesInGroup("GardenChao"))
            if(node is CharacterBody3D other && other!=actor && other.Visible && other.IsInsideTree() && other.GetWorld3D()==actor.GetWorld3D() && Flat(other.Position-middle)<r+NeighbourGap){why="Somebody is there";return false;}
        if(ChaoDanceStage.Active.Any(d=>d.Body!=actor && d.Body.GetWorld3D()==actor.GetWorld3D() && Flat(d.Spot-middle)<d.Radius+r+DancerGap)){why="Another dancer";return false;}
        if(ChaoDrawingStage.Active.Any(d=>d.Body.GetWorld3D()==actor.GetWorld3D() && Flat(d.Sheet.GlobalPosition-middle)<r+.75f) ||
           ChaoGroundDrawings.All.Any(d=>!d.Fading && d.Sheet.GetWorld3D()==actor.GetWorld3D() && Flat(d.Sheet.GlobalPosition-middle)<r+.25f)){why="A drawing";return false;} // never over somebody's picture
        if(Things(actor).Any(p=>Mathf.Abs(p.Y-middle.Y)<.6f && Flat(p-middle)<r-FloorMargin+ThingRadius)){why="Something lies there";return false;}
        return true;
    }
    // Toys, fruit, shells and the watering can lying in the garden (they have no ground collision of their own).
    internal const float ThingRadius=.15f;
    private static IEnumerable<Vector3> Things(CharacterBody3D actor)
    {
        if(actor.GetParent() is not {} place)yield break;
        foreach(var node in place.GetChildren())
            switch(node)
            {
                case FruitTree tree when tree.HasFruitOnGround:yield return tree.FruitPosition;break;
                case ToyCar toy when toy.Visible:yield return toy.GlobalPosition;break;
                case WateringCan can when can.Visible:yield return can.GlobalPosition;break;
                case GardenEggShell pair:foreach(var half in pair.GetChildren().OfType<EggShellBody>())yield return half.GlobalPosition;break;
            }
    }
    private sealed record Floor(Vector3 At,float Radius);
    private static ResourceRequest SpotRequest(ChaoReservations registry,string areaId,Vector3 at,float r,Node actor)=>new(
        registry.Key(areaId,"DanceSpot",$"{Mathf.RoundToInt(at.X*4)}:{Mathf.RoundToInt(at.Z*4)}"),new Floor(at,r),
        Valid:()=>GodotObject.IsInstanceValid(actor) && actor.IsInsideTree() && !actor.IsQueuedForDeletion(),
        Conflicts:other=>other.Request.Data switch
        {
            Floor f when other.Request.Key.Kind=="DanceSpot"=>Flat(f.At-at)<f.Radius+r+DancerGap,
            Vector3 p when other.Request.Key.Kind=="DrawingSpot"=>Flat(p-at)<r+.9f,
            Vector3 p when other.Request.Key.Kind==ChaoDanceWatcher.PlaceKind=>Flat(p-at)<r+.30f,
            _=>false
        });
    private (Vector3 At,Vector3 Forward)? FindSpot(CharacterBody3D actor,float r,out string why)
    {
        why="No suitable place";
        var registry=ChaoPerchChoice.Registry(actor);
        var own=actor.GlobalBasis.Z;own.Y=0;own=own.LengthSquared()>.01f ? own.Normalized() : Vector3.Back;
        var candidates=new List<(Vector3,Vector3)>{(actor.Position,own)};
        float start=ChaoCreativeSkills.Individual(dances+"/"+id,"dance/spot")*Mathf.Tau;
        foreach(float ring in new[]{1.0f,2.0f,3.0f})
            for(int i=0;i<8;i++)
            {
                float a=start+Mathf.Tau*i/8;var dir=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                candidates.Add((actor.Position+dir*ring,dir));
            }
        foreach(var (at,forward) in candidates)
        {
            if(!Suitable(actor,at,r,out var floor,out var reason)){if(at==actor.Position)why="No suitable place: "+reason;continue;}
            if(!registry.IsAvailable(SpotRequest(registry,area,floor,r,actor)))continue;
            if(Flat(floor-actor.Position)>.2f && ChaoGroundNavigation.CheckSegment(actor,actor.Position,floor,LeisureAreas.Context(area))!=GroundRejection.None &&
               ChaoGroundNavigation.FindDetour(actor,actor.Position,floor,LeisureAreas.Context(area))==null)continue;
            return (floor,forward);
        }
        return null;
    }

    // ---- Admission --------------------------------------------------------------------------------
    private static int Dancers(CharacterBody3D actor)=>Math.Max(ChaoDanceStage.ActiveIn(actor.GetWorld3D()),
        ChaoPerchChoice.Registry(actor).Entries.Count(e=>e.Request.Key.Kind=="DanceSpot"));
    internal CreativeDesire Desire(CharacterBody3D actor,PetState chao,ChaoMotion motion)=>
        ChaoCreativePolicy.Evaluate(chao,id,ChaoCreativeSkills.Dancing,new CreativeContext(now,readyAt,
            ChaoSongStage.Audience(actor,ChaoCreativeSkills.AudienceRadius),!motion.IsSwimmingAt(actor) && !motion.Airborne && LeisureAreas.OnGround(area,actor.Position),
            now-lastCompletedAt<2*ChaoCreativeSkills.Dancing.CooldownSeconds));

    // A free leisure moment: maybe dance. One draw per moment, none at all without the skill.
    internal bool MaybeBegin(CharacterBody3D actor,Node3D visual,PetState chao,ChaoMotion motion)
    {
        if(Active || ChaoCreativeSkills.Level(chao,ChaoCreativeSkills.Dancing)<=0){LastAdmission="Dancing not learned";return false;}
        if(now<readyAt){LastAdmission="Re-use period";return false;}
        if(Dancers(actor)>=ChaoDanceStage.MaximumDancers){LastAdmission="Enough dancers nearby";return false;}
        var desire=Desire(actor,chao,motion);LastDesire=desire;Considered++;
        if(!desire.Wants){LastAdmission=desire.Reason;return false;}
        Wished++;
        if(!ChaoDecisionEngine.PassesProbability(random.NextDouble(),desire.Probability)){LastAdmission="Chose something else";readyAt=now+10;return false;}
        return TryBegin(actor,visual,chao,desire,motion);
    }

    internal bool TryBegin(CharacterBody3D actor,Node3D visual,PetState chao,CreativeDesire? desire,ChaoMotion motion,string? family=null)
    {
        int level=ChaoCreativeSkills.Level(chao,ChaoCreativeSkills.Dancing);
        bool No(string why){LastAdmission=why;return false;}
        if(Active || level<=0)return No(Active ? "Already dancing" : "Dancing not learned");
        if(chao.Carry.Held)return No("Held");
        if(!chao.CanAct || chao.RestCycle.IsSleeping())return No("Asleep");
        if(chao.Fullness<=ChaoCreativeSkills.Dancing.MinimumFullness)return No("Too hungry");
        if(chao.Energy<=ChaoCreativeSkills.Dancing.MinimumEnergy || ChaoDecisionEngine.CriticalNeed(chao))return No("Too tired");
        if(motion.IsSwimmingAt(actor) || motion.Airborne || motion.LeavingPond || !LeisureAreas.OnGround(area,actor.Position))return No("No suitable place");
        if(chao.Health?.ShowingSymptom!=null)return No("Showing a symptom");
        if(Dancers(actor)>=ChaoDanceStage.MaximumDancers)return No("Enough dancers nearby");
        var planned=ChaoDanceBook.Perform(family ?? ChaoDanceBook.FamilyFor(id,dances),level,id,dances,ImportedChao.CrawlsByNature(visual));
        float r=RadiusOf(planned,visual);
        var found=FindSpot(actor,r,out var why);
        if(found==null){readyAt=Math.Max(readyAt,now+20);return No(why);}
        var option=new ChaoOption("Dancing",planned.Family,ChaoFeasibility.Routine,"Knows how to dance (level "+level+")",0,
            NeedSatisfaction:chao.Needs.Evaluate().Priorities.First(n=>n.Need==ChaoNeed.Boredom).Weight);
        var decision=new ChaoDecision(option,desire?.Reason ?? "Feels like dancing");
        if(individual!=null)
        {
            action=individual.Plan(nameof(ChaoDancing),"Dancing",planned.Title,ChaoActivity.Leisure,ActivityInterruptibility.LongOptional,
                "Feels like dancing",(result,reason)=>Cancel(reason,result),decision,replaceWander:true);
            if(action==null)return No("Action slot unavailable");
            if(!individual.Confirm(action,ChaoActionPhase.Approaching))
            {individual.End(action,ChaoActionOutcome.StartFailed,"Dancing confirmation refused");action=null;return No("Confirmation refused");}
            // The dance floor is reserved for the action and released by the action's own cleanup.
            Reservation=ChaoPerchChoice.Registry(actor).AcquireForAction(SpotRequest(ChaoPerchChoice.Registry(actor),area,found.Value.At,r,actor),individual.Lifecycle,action);
            if(Reservation==null){individual.End(action,ChaoActionOutcome.StartFailed,"Dance spot taken");action=null;return No("Spot taken");}
            action.ExecutionPhase="Going to an open spot";
        }
        body=actor;art=visual;dance=planned;spot=found.Value.At;facing=found.Value.Forward;radius=r;heading=Mathf.Atan2(facing.X,facing.Z);
        dances++;Started++;
        phaseTime=danceTime=gait=stuck=blocked=0;verify=.4f;
        // An unsure dancer needs a little longer to gather its courage.
        prepare=.6f+.9f*(1-planned.Mastery.Confidence)+.6f*ChaoCreativeSkills.Individual(dances+"/"+id,"dance/prepare");
        Phase=Flat(spot-actor.Position)<ArrivedWithin ? "Settle" : "Approach";LastAdmission="Accepted";LastReason="None";
        route.ClearRoute("new dance spot");
        stepped=true;
        return true;
    }

    // ---- One frame --------------------------------------------------------------------------------
    internal bool Step(CharacterBody3D actor,Node3D visual,PetState chao,ChaoMotion motion,float dt)
    {
        if(!Active)return false;
        stepped=true;
        if(!ReferenceEquals(actor,body) || !Valid(actor) || !GodotObject.IsInstanceValid(visual)){Cancel("Body changed",ChaoActionOutcome.Interrupted);return false;}
        art=visual;
        if(ChaoCreativeSkills.Level(chao,ChaoCreativeSkills.Dancing)<=0){Cancel("Dancing level set to 0",ChaoActionOutcome.Cancelled);return false;}
        if(chao.RestCycle.IsSleeping() || ChaoDecisionEngine.CriticalNeed(chao) || chao.Energy<=ChaoCreativeSkills.Dancing.MinimumEnergy-8 ||
           motion.Airborne || motion.IsSwimmingAt(actor) || chao.Carry.Held)
        {Cancel("Urgent physical state",ChaoActionOutcome.Interrupted);return false;}
        if(chao.Health?.ShowingSymptom!=null){Cancel("Showing a symptom",ChaoActionOutcome.Interrupted);return false;}
        phaseTime+=dt;
        if(Phase=="Approach")
        {
            var aim=route.Next(actor,spot);var toward=aim-actor.Position;toward.Y=0;toward=ChaoMotion.AvoidNeighbors(actor,route.Steer(actor,toward,dt));
            bool moved=motion.Step(actor,toward,chao,false,false,dt,false,out _);gait+=dt*Mathf.Clamp(motion.GroundSpeed*9,4,19);
            ImportedChao.MovePose(visual,gait,moved,false,false,false,false,false);
            stuck=motion.GroundSpeed<.05f ? stuck+dt : 0;
            // The walk stops a little before an exact point (0.16 m); the dance begins from where the Pet
            // really stands, which is checked again while it settles.
            if(Flat(spot-actor.Position)<ArrivedWithin){Phase="Settle";phaseTime=0;route.ClearRoute("arrived");return true;}
            if(route.Track(actor,aim,true,dt,ChaoWalkingPace.Evaluate(chao.Run,chao.RunAbility,false))==WanderStatus.Failed || stuck>3 || phaseTime>16)
            {Cancel("Could not reach the dance spot",ChaoActionOutcome.ExecutionFailed);return false;}
            return true;
        }
        motion.Step(actor,Vector3.Zero,chao,false,false,dt,false,out _);
        if(Phase=="Settle")
        {
            // Turn to the open side; the dance begins from where the Pet really stands.
            actor.Rotation=new(0,Mathf.LerpAngle(actor.Rotation.Y,heading,1-Mathf.Exp(-8*dt)),0);
            ImportedChao.MovePose(visual,0,false,false,false,false,false,false);
            if(phaseTime>=SettleSeconds && Mathf.Abs(Mathf.AngleDifference(actor.Rotation.Y,heading))<.05f)
            {
                spot=new(actor.Position.X,actor.Position.Y,actor.Position.Z);heading=actor.Rotation.Y;
                if(!Suitable(actor,spot,radius,out _,out var why)){Cancel("The place is no longer free: "+why,ChaoActionOutcome.ExecutionFailed);return false;}
                Phase="Prepare";phaseTime=0;
                dancer=ChaoDanceStage.Begin(new(actor,visual,id,ChaoDanceStage.Next(),dance!,spot,radius,area){Phase="Prepare"});
                individual?.Progress(action,ChaoActionPhase.Executing,"Getting ready to dance",ActivityInterruptibility.LongOptional);
            }
            else if(phaseTime>3){Cancel("Could not settle",ChaoActionOutcome.ExecutionFailed);return false;}
            return true;
        }
        verify-=dt;
        if(verify<=0){verify=.4f;if(!StillSafe(actor,out var why)){Cancel(why,ChaoActionOutcome.ExecutionFailed);return false;}}
        switch(Phase)
        {
            case "Prepare":
                Show(visual,0,Mathf.SmoothStep(0,1,Mathf.Clamp(phaseTime/.45f,0,1)));
                Face(visual,0);
                if(phaseTime>=prepare)
                {
                    Phase="Dance";phaseTime=danceTime=0;if(dancer!=null)dancer.Phase="Dance";
                    individual?.Progress(action,ChaoActionPhase.Executing,"Dancing "+dance!.Title+" (level "+dance.Level+")",ActivityInterruptibility.ShortSafe);
                }
                return true;
            case "Dance":
                danceTime=Math.Min(danceTime+dt,dance!.Seconds);
                if(!Move(actor,visual,dt)){Cancel("Something is in the way",ChaoActionOutcome.ExecutionFailed);return false;}
                Show(visual,danceTime,1);
                Face(visual,danceTime);
                if(dancer!=null){dancer.Time=danceTime;dancer.Progress=danceTime/Math.Max(.01f,dance.Seconds);}
                if(danceTime>=dance.Seconds)
                {
                    Phase="Finish";phaseTime=0;if(dancer!=null)dancer.Phase="Finish";
                    individual?.Progress(action,ChaoActionPhase.Evaluating,"Finishing the dance",ActivityInterruptibility.LongOptional);
                }
                return true;
            default:
            {
                Show(visual,dance!.Seconds,1-Mathf.SmoothStep(0,1,Mathf.Clamp((phaseTime-.3f)/(FinishSeconds-.3f),0,1)));
                ImportedChao.Express(visual,this,Content(chao,dance.Level) ? ChaoExpression.Happy : ChaoExpression.Neutral,.3f,.5f+.08f*dance.Level);
                if(phaseTime<FinishSeconds)return true;
                int level=dance.Level;
                Completed++;lastCompletedAt=now;
                readyAt=now+ChaoCreativeSkills.Cooldown(ChaoCreativeSkills.Dancing,id);
                if(dancer!=null)dancer.Finished=true;
                chao.Mood.React(ChaoEmotion.Happy,.12f+.04f*level,6,"dancing",15);
                End(ChaoActionOutcome.Success,"Finished the dance");LastReason="Succeeded";
                return false;
            }
        }
    }
    private void Show(Node3D visual,float t,float weight)=>
        ImportedChao.DancePose(visual,this,new(dance!.At(t),spot,heading,dance.Sitting,weight));
    // The Pet itself goes along with its steps (no teleport: a few millimetres per frame, never through
    // anything). Blocked for a moment is a stop; blocked for longer ends the dance.
    private bool Move(CharacterBody3D actor,Node3D visual,float dt)
    {
        if(dance!.Sitting){return Flat(actor.Position-spot)<.10f;}
        var (at,yaw)=ImportedChao.DancePlace(visual,dance.At(danceTime),spot,heading);
        var delta=at-actor.Position;delta.Y=0;
        if(delta.Length()>.12f)return false; // pushed off its marks
        actor.Rotation=new(0,yaw,0);
        if(delta.LengthSquared()<1e-10f)return true;
        var raised=actor.GlobalTransform;raised.Origin+=Vector3.Up*.03f;
        if(actor.TestMove(raised,delta)){blocked+=dt;danceTime=Math.Max(0,danceTime-dt);return blocked<.25f;}
        blocked=0;actor.Position+=delta;
        return true;
    }
    // Still level, dry ground under the steps, and nobody walked into them.
    private bool StillSafe(CharacterBody3D actor,out string why)
    {
        why="";
        var context=LeisureAreas.Context(area);
        foreach(var p in new[]{spot,spot+Vector3.Right*radius*.8f,spot+Vector3.Left*radius*.8f,spot+Vector3.Back*radius*.8f,spot+Vector3.Forward*radius*.8f})
        {
            var probe=ChaoGroundNavigation.CheckPoint(actor,p,context,spot.Y,.35f,false);
            if(!probe.Ok || Mathf.Abs(probe.Floor.Y-spot.Y)>LevelTolerance*1.6f){why="The ground is no longer safe";return false;}
        }
        float body=BodyRadius*ImportedChao.DanceScale(art!);
        foreach(var node in actor.GetTree().GetNodesInGroup("GardenChao"))
            if(node is CharacterBody3D other && other!=actor && other.Visible && other.IsInsideTree() && other.GetWorld3D()==actor.GetWorld3D() && Mathf.Abs(other.Position.Y-actor.Position.Y)<.6f &&
               Flat(other.Position-actor.Position)<body*2+.04f){why="Somebody is in the way";LastInTheWay=other;return false;}
        if(Things(actor).Any(p=>Mathf.Abs(p.Y-actor.Position.Y)<.4f && Flat(p-actor.Position)<body*.6f+.06f)){why="Something is in the way";return false;} // rolled or thrown under its feet
        return true;
    }
    // Concentration at first, a light smile from the third level on; it is only lent for the dance.
    private void Face(Node3D visual,float t)
    {
        var face=dance!.Level<=1 ? ChaoExpression.Focused : dance.Level==2 ? (dance.At(t).Pausing ? ChaoExpression.Focused : ChaoExpression.Neutral) : ChaoExpression.Happy;
        ImportedChao.Express(visual,this,face,.3f,.35f+.10f*dance.Level);
    }
    // How a Pet takes its own dance: a sad one, or one that expects more of itself, only breathes out.
    internal static bool Content(PetState chao,int level)
    {
        var t=ChaoPersonalityActivityWeights.Normalize(chao.Personality);
        return .15f+.12f*level+.35f*chao.Mood.Snapshot.Valence+.25f*t.Carefree+.10f*t.Naive-.25f*Math.Max(0,t.Skillful)>.18f;
    }

    internal void Cancel(string reason="Interrupted",ChaoActionOutcome result=ChaoActionOutcome.Cancelled)
    {
        if(!Active)return;
        Cancelled++;LastReason=reason;readyAt=Math.Max(readyAt,now+60);
        End(result,reason);
    }
    private void End(ChaoActionOutcome result,string reason)
    {
        var visual=art;var actor=body;
        Phase="Inactive";phaseTime=danceTime=0;dance=null;dancer=null;
        route.ClearRoute("dance ended");
        if(visual!=null && GodotObject.IsInstanceValid(visual))ImportedChao.EndDancePose(visual,this);
        if(actor!=null)ChaoDanceStage.End(actor);
        body=null;art=null;
        var ended=action;action=null;Reservation=null;
        individual?.End(ended,result,reason);
    }
    internal object Snapshot()=>new{active=Active,phase=Phase,level=Level,family=dance?.Family,danceTime=MathF.Round(danceTime,2),seconds=dance==null ? 0 : MathF.Round(dance.Seconds,2),
        sitting=Sitting,started=Started,completed=Completed,cancelled=Cancelled,lastReason=LastReason,lastAdmission=LastAdmission,readyIn=Math.Round(ReadyIn,1),
        probability=LastDesire?.Probability ?? 0,considered=Considered,wished=Wished};
}

// G.6: how a Pet takes another Pet dancing nearby (phase 8e of its own autonomy frame). Seen with the
// existing sight system: once per dance it decides, by its own character, relationship, mood and what it
// is doing, to come over and watch from a reserved place outside the dance floor (free time only, never
// more than two per dancer), to glance over, or to carry on. No action is ever cancelled for it.
internal sealed class ChaoDanceWatcher
{
    internal const string PlaceKind="DanceWatchPlace";
    internal const float SightRadius=6.5f;
    private const float ApproachLimit=14, PlaceGap=.55f;
    private float scan,left,gait,glanceLeft,walked;
    private int reacted=-1,glancedAt=-1;
    private ChaoDanceStage.Dancer? watching,glancing;
    private Vector3 place;
    private ResourceReservation? lease;
    private ChaoReservations? registry;
    private readonly ChaoWander route=new();
    private bool arrived,cheered,steppedThisFrame,steppedLastFrame;
    private ChaoAction? host;
    private string hostPhase="";
    private readonly object glanceOwner=new();
    internal int Watched { get; private set; }
    internal int Glanced { get; private set; }
    internal int Ignored { get; private set; }
    internal int FreeDecisions { get; private set; }
    internal int Cheered { get; private set; }
    internal string LastChoice { get; private set; }="None";
    internal string LastStop { get; private set; }="None";
    internal bool Watching=>watching!=null;
    internal bool Arrived=>watching!=null && arrived;
    internal Vector3? Place=>watching!=null ? place : null;
    // The owner's relationships (watcher → dancer, -100..100); unset: neutral.
    internal static Func<string,string,float>? Affection;

    internal void BeginFrame(Node3D? art)
    {
        steppedLastFrame=steppedThisFrame;steppedThisFrame=false;
        if(watching!=null && !steppedLastFrame)Stop(art,"interrupted");
    }

    internal bool Step(in ChaoAutonomyContext c,IChaoFrameEnvironment env,float dt,bool bodyFree)
    {
        var self=c.Owner;
        if(watching!=null)
        {
            bool going=ChaoDanceStage.Active.Contains(watching);
            if(!bodyFree || !GodotObject.IsInstanceValid(watching.Body) || !going && !watching.Finished || lease!=null && registry?.Owns(lease)!=true)
            {Stop(c.Visual,!bodyFree ? "called away" : going ? "place lost" : "dance over");return false;}
            steppedThisFrame=true;
            if(!arrived)
            {
                walked+=dt;
                var toward=place-self.Position;toward.Y=0;
                if(toward.Length()<.16f){arrived=true;route.ClearRoute("beside the dance");}
                else
                {
                    var aim=route.Next(self,place);var steer=aim-self.Position;steer.Y=0;
                    bool moved=c.Motion.Step(self,ChaoMotion.AvoidNeighbors(self,route.Steer(self,steer,dt)),c.State,false,false,dt,false,out _);
                    gait+=dt*Mathf.Clamp(c.Motion.GroundSpeed*9,4,19);
                    ImportedChao.MovePose(c.Visual,gait,moved,false,false,false,false,false);
                    if(route.Track(self,aim,true,dt,ChaoWalkingPace.Evaluate(c.State.Run,c.State.RunAbility,false))==WanderStatus.Failed || walked>ApproachLimit || !going)
                    {Stop(c.Visual,"could not come over");return false;}
                    return true;
                }
            }
            left-=dt;
            c.Motion.Step(self,Vector3.Zero,c.State,false,false,dt,false,out _);
            var look=watching.Body.Position-self.Position;look.Y=0;
            if(look.LengthSquared()>.01f)self.Rotation=new(0,Mathf.LerpAngle(self.Rotation.Y,Mathf.Atan2(look.X,look.Z),1-Mathf.Exp(-3*dt)),0);
            ImportedChao.MovePose(c.Visual,0,false,false,false,false,false,false);
            ImportedChao.Attend(c.Visual,this,watching.Body.Position+Vector3.Up*.25f,40,.3f);
            if(watching.Finished && !cheered)
            {
                cheered=true;Cheered++;left=Math.Min(left,1.5f);
                c.State.Mood.React(ChaoEmotion.Happy,.08f,6,"liked-dance",15);
            }
            if(watching.Finished)ImportedChao.IdeaPose(c.Visual,.6f*Mathf.Clamp(left/.4f,0,1));
            ImportedChao.Express(c.Visual,this,c.State.Mood.Snapshot.Valence>=0 ? ChaoExpression.Happy : ChaoExpression.Curious,.3f,.6f);
            if(left<=0){Stop(c.Visual,"watched");return false;}
            return true;
        }
        if(glancing!=null)
        {
            glanceLeft-=dt;
            if(glanceLeft<=0 || !GodotObject.IsInstanceValid(glancing.Body))glancing=null;
            else ImportedChao.Attend(c.Visual,glanceOwner,glancing.Body.Position+Vector3.Up*.25f,25,.3f);
        }
        scan-=dt;
        if(scan>0)return false;
        scan=.6f;
        if(c.State.RestCycle.IsSleeping() || ChaoDanceStage.Of(self)!=null)return false;
        var dancer=ChaoDanceStage.Active.Where(d=>d.Body!=self && d.Body.GetWorld3D()==self.GetWorld3D() && d.Body.Position.DistanceTo(self.Position)<=SightRadius)
            .OrderBy(d=>d.Body.Position.DistanceSquaredTo(self.Position)).FirstOrDefault();
        if(dancer==null || dancer.Dance==reacted || !ChaoPerception.SeesPeer(self,dancer.Body))return false;
        bool free=bodyFree && env.SymptomAllowed && dancer.Watchers<ChaoDanceStage.MaximumWatchers;
        float affection=Affection?.Invoke(c.Id,dancer.Id) ?? 0;
        // Busy: at most one glance; whether to come over is decided once it is free, while the dance lasts.
        if(!free)
        {
            if(glancedAt==dancer.Dance)return false;
            glancedAt=dancer.Dance;
            LastChoice=Choose(c.State,c.Id,dancer,false,affection);
            if(LastChoice=="glance")Glance(c.Id,dancer);else Ignored++;
            return false;
        }
        reacted=dancer.Dance;FreeDecisions++;
        var choice=Choose(c.State,c.Id,dancer,true,affection);
        if(choice=="watch" && !Reserve(c.Id,self,dancer))choice="glance";
        LastChoice=choice;
        if(choice=="watch")
        {
            Watched++;watching=dancer;dancer.Watchers++;arrived=cheered=false;walked=0;
            route.GardenLandmarks=!LeisureAreas.Coastal(dancer.Area);route.ContextOverride=LeisureAreas.Context(dancer.Area);route.ClearRoute("to a dancer");
            // Some look on for a while, some stay to the very end.
            float rest=dancer.Performance.Seconds-dancer.Time,share=.45f+.9f*ChaoCreativeSkills.Individual(dancer.Dance+"/"+c.Id,"dance-watch/length");
            left=share>.8f ? rest+8 : Math.Max(6,rest*share);
            host=env.SymptomHost;
            if(host!=null){hostPhase=host.ExecutionPhase;host.ExecutionPhase="Watching a dance";host.Navigation="Paused";}
            c.State.Mood.React(ChaoEmotion.Curious,.08f,6,"saw-dancing",12);
            steppedThisFrame=true;
            return true;
        }
        if(choice=="glance"){if(glancedAt!=dancer.Dance)Glance(c.Id,dancer);}else Ignored++;
        return false;
    }
    private void Glance(string id,ChaoDanceStage.Dancer dancer)
    {Glanced++;glancing=dancer;glanceLeft=1.2f+1.4f*ChaoCreativeSkills.Individual(dancer.Dance+"/"+id,"dance-glance/length");}

    // A free, level place outside the steps, the nearer side first; reserved until the watching ends.
    private bool Reserve(string id,CharacterBody3D self,ChaoDanceStage.Dancer d)
    {
        registry=ChaoPerchChoice.Registry(self);
        var from=self.Position-d.Spot;from.Y=0;float a0=from.LengthSquared()>.01f ? Mathf.Atan2(from.X,from.Z) : 0;
        foreach(float distance in new[]{d.Radius+.50f,d.Radius+.80f})
            foreach(float turn in new[]{0,.5f,-.5f,1.0f,-1.0f,1.6f,-1.6f})
            {
                var at=d.Spot+new Vector3(Mathf.Sin(a0+turn),0,Mathf.Cos(a0+turn))*distance;
                if(self.Position.DistanceTo(at)>5)continue;
                var context=LeisureAreas.Context(d.Area);
                var probe=ChaoGroundNavigation.CheckPoint(self,at,context,self.Position.Y,.35f);
                if(!probe.Ok || !LeisureAreas.OnGround(d.Area,probe.Floor) || !LeisureAreas.Coastal(d.Area) && GardenArt.IsPondWater(at+Vector3.Up*.1f))continue;
                if(!ChaoGroundDrawings.Free(self.GetWorld3D(),probe.Floor))continue;
                bool taken=false;
                foreach(var node in self.GetTree().GetNodesInGroup("GardenChao"))
                    if(node is CharacterBody3D other && other!=self && other.Visible && other.GetWorld3D()==self.GetWorld3D() && new Vector2(other.Position.X-at.X,other.Position.Z-at.Z).Length()<PlaceGap)taken=true;
                if(taken)continue;
                var floor=probe.Floor;
                lease=registry.Acquire(new(registry.Key(d.Area,PlaceKind,$"{Mathf.RoundToInt(at.X*4)}:{Mathf.RoundToInt(at.Z*4)}"),floor,
                    Valid:()=>GodotObject.IsInstanceValid(self) && self.IsInsideTree() && !self.IsQueuedForDeletion(),
                    Conflicts:other=>other.Request.Data is Vector3 p && other.Request.Key.Kind==PlaceKind && new Vector2(p.X-floor.X,p.Z-floor.Z).Length()<PlaceGap),registry.Begin(id,nameof(ChaoDanceWatcher)));
                if(lease==null)continue;
                place=floor;return true;
            }
        return false;
    }
    internal static string Choose(PetState state,string watcherId,ChaoDanceStage.Dancer dancer,bool free,float affection)=>
        Choose(state,watcherId,dancer.Id,dancer.Dance,dancer.Performance.Level,free,affection);
    internal static string Choose(PetState state,string watcherId,string dancerId,int number,int level,bool free,float affection)
    {
        var mood=state.Mood.Snapshot;
        if(mood.DominantEmotion is ChaoEmotion.Afraid or ChaoEmotion.Frustrated or ChaoEmotion.Sleepy && mood.EmotionIntensity>.4f)return "ignore";
        var t=ChaoPersonalityActivityWeights.Normalize(state.Personality);
        float fond=Math.Clamp(affection/100f,-1,1);
        float watch=free ? Math.Max(0,.18f+.16f*t.Curious+.10f*t.Energetic+.08f*t.Kindness-.14f*t.Solitude+.20f*fond+.08f*Math.Max(0,mood.Valence)+.02f*level) : 0;
        float glance=Math.Max(.05f,.38f+.12f*t.Curious-.08f*t.Solitude+.08f*fond);
        float ignore=Math.Max(.08f,.34f+.25f*t.Solitude-.10f*t.Curious-.18f*fond+(free ? 0 : .2f));
        float u=ChaoCreativeSkills.Individual(number+"/"+watcherId+"/"+dancerId,"dance-watcher")*(watch+glance+ignore);
        return u<watch ? "watch" : u<watch+glance ? "glance" : "ignore";
    }
    private void Stop(Node3D? art,string reason)
    {
        if(watching!=null){watching.Watchers=Math.Max(0,watching.Watchers-1);LastStop=reason;}
        if(host is {Outcome:null} walk && walk.ExecutionPhase=="Watching a dance")walk.ExecutionPhase=hostPhase;
        if(watching!=null)route.ClearRoute(reason);
        if(lease!=null){registry?.Release(lease);lease=null;}
        host=null;hostPhase="";watching=null;left=0;arrived=false;
        if(art!=null && GodotObject.IsInstanceValid(art)){ImportedChao.ReleaseAttention(art,this);ImportedChao.ClearExpression(art,this);}
    }
    internal void Cancel(Node3D? art){Stop(art,"cancelled");glancing=null;}
    internal object Snapshot()=>new{watching=Watching,watched=Watched,glanced=Glanced,ignored=Ignored,cheered=Cheered,lastChoice=LastChoice,lastStop=LastStop};
}
