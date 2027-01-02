using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Sea and Palm are Coastal Cove targets; Fish and Dragonfly are the Mori Garden pond animals (3.5).
internal enum GardenObservationKind { Tree, Pond, LookAround, Sea, Palm, Fish, Dragonfly, Fountain, Statue, Flower }
// Follow: a moving target (fish school, dragonfly) the Tamagochi keeps looking at.
internal sealed record GardenObservationTarget(GardenObservationKind Kind,Node3D Source,Vector3 Goal,Vector3 Look,Func<Vector3>? Follow=null)
{internal bool Animal=>Kind is GardenObservationKind.Fish or GardenObservationKind.Dragonfly;}

// A short branch of TamagochiLeisure, using the same navigation and motion, not a second AI.
internal sealed class TamagochiGardenObservation
{
    private TamagochiIndividualAction? individual;
    private TamagochiAction? action;
    private TamagochiAttentionOwner attentionOwner;
    internal void BindLifecycle(TamagochiIndividualAction binding)=>individual=binding;
    private Node3D? world;
    private string area="";
    private Random random=new(2791);
    private bool bound;
    private double now,nextAllowed,cacheUntil,lastCompletedAt;
    private ulong recentSource;
    private GardenObservationKind? recentKind;
    private Vector3 cachedAt;
    private GardenObservationTarget[] cached=Array.Empty<GardenObservationTarget>();
    private GardenObservationTarget? target;
    private readonly TamagochiWander route=new();
    private float elapsed,watch,duration,gait,verify;
    internal bool Active=>target!=null;
    private Vector3 Focus=>target?.Follow?.Invoke() ?? target?.Look ?? Vector3.Zero;
    internal Vector3? ActiveFocus=>Active ? Focus : null;
    internal string LastAdmission { get; private set; }="Not evaluated";
    internal bool Watching=>Active && Phase=="Observe";
    internal string Phase {get;private set;}="Inactive";
    internal GardenObservationKind? Kind=>target?.Kind;
    internal Vector3? Goal=>target?.Goal;
    internal int Completed {get;private set;}
    internal int Cancelled {get;private set;}
    internal string LastReason {get;private set;}="None";
    internal double CooldownRemaining=>Math.Max(0,nextAllowed-now);
    internal void Bind(Node3D? scene,string areaId,string stableId,double seconds)
    {
        if(!bound){int seed=2791;foreach(char c in stableId)seed=unchecked(seed*31+c);random=new(seed);bound=true;nextAllowed=seconds+10+random.NextDouble()*20;}
        if(world!=scene){cached=Array.Empty<GardenObservationTarget>();cacheUntil=0;world=scene;}
        if(seconds<now){nextAllowed=seconds+15;cacheUntil=0;}
        if(area!=areaId){cached=Array.Empty<GardenObservationTarget>();cacheUntil=0;}
        area=areaId;now=seconds;route.GardenLandmarks=LeisureAreas.Landmarks(areaId);route.ContextOverride=LeisureAreas.Context(areaId);
    }
    private bool Ready=>world!=null && GodotObject.IsInstanceValid(world) && LeisureDestinationCatalog.HasArea(area) && now>=nextAllowed;
    private NavigationContext Ground=>LeisureAreas.Context(area);
    private static bool Valid(Node3D node)=>GodotObject.IsInstanceValid(node) && node.IsInsideTree() && !node.IsQueuedForDeletion();
    private static float Flat(Vector3 p)=>new Vector2(p.X,p.Z).Length();
    private bool Visible(CharacterBody3D actor,Node3D source,Vector3 focus,Vector3? from=null)
        =>TamagochiPerception.Check(actor,focus,source==world ? null : source,observerPosition:from).Visible;
    private bool Safe(CharacterBody3D actor,Vector3 point,out Vector3 floor)
    {
        floor=default;
        foreach(var offset in new[]{Vector3.Zero,Vector3.Left*.3f,Vector3.Right*.3f,Vector3.Forward*.3f,Vector3.Back*.3f})
        {
            var probe=TamagochiGroundNavigation.CheckPoint(actor,point+offset,Ground,actor.Position.Y);
            if(!probe.Ok)return false;if(offset==Vector3.Zero)floor=probe.Floor;
        }
        return true;
    }
    private bool Reachable(CharacterBody3D actor,Vector3 goal)=>TamagochiGroundNavigation.CheckSegment(actor,actor.Position,goal,Ground)==GroundRejection.None ||
        TamagochiGroundNavigation.FindDetour(actor,actor.Position,goal,Ground)!=null;
    internal IReadOnlyList<GardenObservationTarget> Targets(CharacterBody3D actor)
    {
        if(!Ready)return Array.Empty<GardenObservationTarget>();
        if(now<cacheUntil && actor.Position.DistanceTo(cachedAt)<1)return cached;
        cacheUntil=now+4;cachedAt=actor.Position;var found=new List<GardenObservationTarget>();
        void Add(GardenObservationKind kind,Node3D source,Vector3 goal,Vector3 look,float reach=5.5f,Func<Vector3>? follow=null)
        {
            if(kind is GardenObservationKind.Pond or GardenObservationKind.Fish && !GardenArt.IsPondWater(look))return;
            if(kind==GardenObservationKind.Sea && !MarbleIsle.Here && CoastalCove.Water.Depth(new(look.X,look.Z))<.3f)return;
            if(recentKind==kind && recentSource==source.GetInstanceId() && now-lastCompletedAt<180)return;
            if(Flat(goal-actor.Position)>reach || !Visible(actor,source,look) || !Safe(actor,goal,out var floor) || !Visible(actor,source,look,floor) || !Reachable(actor,floor))return;
            found.Add(new(kind,source,floor,look,follow));
        }
        foreach(var flower in world!.GetChildren().OfType<GardenFlower>()
            .Where(f=>f.InBloom && Flat(f.Position-actor.Position)<5).OrderBy(f=>f.Position.DistanceSquaredTo(actor.Position)).Take(2))
        {
            var away=(actor.Position-flower.Position) with {Y=0};
            if(away.LengthSquared()<.01f)away=Vector3.Back;
            Add(GardenObservationKind.Flower,flower,flower.Position+away.Normalized()*.72f,flower.Focus);
        }
        if(area==WorldCatalog.Isle)
        {
            if(world!.GetNodeOrNull<Node3D>("WhiteFountain") is {} fountain)
            {var way=(actor.Position with{Y=0}).Normalized();Add(GardenObservationKind.Fountain,fountain,way*(MarbleIsle.Basin+.95f),way*1.2f+Vector3.Up*2.2f,6);}
            foreach(var statue in MarbleIsle.Statues.OrderBy(s=>s.DistanceSquaredTo(actor.Position)).Take(2))
            {var way=(actor.Position-statue) with{Y=0};if(way.LengthSquared()>.01f)Add(GardenObservationKind.Statue,world,statue+way.Normalized()*1.35f,statue+Vector3.Up*1.4f);}
            foreach(var (place,stand,high) in new[]{(MarbleIsle.Quarter(0),2.45f,.4f),(MarbleIsle.Quarter(1),1.15f,.95f)})
            {var way=(actor.Position-place) with{Y=0};if(way.LengthSquared()>.01f)Add(GardenObservationKind.Statue,world,place+way.Normalized()*stand,place+way.Normalized()*(stand-1)+Vector3.Up*high);}
            var shore=(actor.Position with{Y=0}).Normalized()*(MarbleIsle.Edge-.8f);if(shore.LengthSquared()>1)Add(GardenObservationKind.Sea,world,shore,MarbleIsle.SeaFocus(shore),8,world.GetNodeOrNull<IsleWonders>("IsleWonders") is {} wonders ? ()=>Valid(wonders) && wonders.Catch(shore) is {} seen ? seen : MarbleIsle.SeaFocus(shore) : null);
            Add(GardenObservationKind.LookAround,world,actor.Position,actor.Position+actor.Basis.Z*2+Vector3.Up*.45f);
            cached=found.ToArray();return cached;
        }
        if(LeisureAreas.Coastal(area))
        {
            // Palms: the existing trunk colliders are the landmarks; the Tamagochi stands a step away and looks up at the crown.
            foreach(var palm in world!.GetChildren().OfType<StaticBody3D>().Where(b=>b.HasMeta("coastal_palm") && Flat(b.Position-actor.Position)<6.5f).OrderBy(b=>b.Position.DistanceSquaredTo(actor.Position)).Take(3))
            {
                var offset=actor.Position-palm.Position;offset.Y=0;if(offset.LengthSquared()<.01f)continue;
                var foot=palm.Position+Vector3.Down*1.55f;
                Add(GardenObservationKind.Palm,palm,foot+offset.Normalized()*1.35f,foot+Vector3.Up*2.7f);
            }
            // The sea: a dry spot a little above the waterline, looking straight out over the water.
            if(world.FindChild(CoastalCove.Water.Id,false,false) is Node3D sea && actor.Position.X-CoastalCove.Shore(actor.Position.Z)<9)
                foreach(float dz in new[]{0f,2.2f,-2.2f})
                {
                    float z=actor.Position.Z+dz;
                    var spot=new Vector3(CoastalCove.Shore(z)+1.9f,0,z);spot.Y=CoastalCove.Height(spot.X,spot.Z);
                    Add(GardenObservationKind.Sea,sea,spot,LeisureAreas.SeaFocus(spot),8);
                }
            Add(GardenObservationKind.LookAround,world,actor.Position,actor.Position+actor.Basis.Z*2+Vector3.Up*.45f);
            cached=found.ToArray();return cached;
        }
        foreach(var tree in world!.GetChildren().OfType<FruitTree>().Where(t=>!t.IsFeeder && !t.IsBranchSlot && Flat(t.Position-actor.Position)<5.5f).OrderBy(t=>t.Position.DistanceSquaredTo(actor.Position)).Take(3))
        {
            var offset=actor.Position-tree.Position;offset.Y=0;if(offset.LengthSquared()<.01f)continue;
            if(actor.Basis.Z.Dot(-offset.Normalized())<-.3f)continue;
            Add(GardenObservationKind.Tree,tree,tree.Position+offset.Normalized()*(1.4f*tree.Scale.X),tree.Position+Vector3.Up*.7f);
        }
        if(world.FindChild("PondGrassRim",true,false) is Node3D pond)
        {
            var radial=actor.Position-GardenArt.Pond;radial.Y=0;
            if(radial.Length()>GardenArt.PondRadius && radial.Length()<GardenArt.PondRadius+6)
                foreach(float angle in new[]{0f,.32f,-.32f})
                {
                    var direction=radial.Normalized().Rotated(Vector3.Up,angle);
                    Add(GardenObservationKind.Pond,pond,GardenArt.Pond+direction*(GardenArt.PondRadius+1.2f),GardenArt.Pond+direction*(GardenArt.PondRadius-1)+Vector3.Down*.03f);
                }
        }
        if(world.GetChildren().OfType<GardenPondLife>().FirstOrDefault() is {} life)
        {
            // Fish: from a dry spot on the bank, facing the nearest schools out in the water.
            var radial=actor.Position-GardenArt.Pond;radial.Y=0;
            if(radial.Length()>GardenArt.PondRadius && radial.Length()<GardenArt.PondRadius+6.5f)
                foreach(var school in life.Schools.OrderBy(s=>Flat(s.Center-actor.Position)).Take(2))
                {
                    var toward=school.Center-GardenArt.Pond;toward.Y=0;if(toward.LengthSquared()<.01f)continue;
                    var bank=GardenArt.Pond+toward.Normalized()*(GardenArt.PondRadius+1.2f);
                    if(Flat(school.Center-bank)>7.5f)continue;
                    var s=school;Add(GardenObservationKind.Fish,s,bank,s.Center,7,()=>s.Center);
                }
            // Dragonflies: one close by is watched from where the Tamagochi stands; it is never followed into the water.
            foreach(var fly in life.Dragonflies.Where(f=>Flat(f.Position-actor.Position)<4.5f).OrderBy(f=>Flat(f.Position-actor.Position)).Take(2))
            {var f=fly;Add(GardenObservationKind.Dragonfly,f,actor.Position,f.Position,.3f,()=>f.Position);}
        }
        Add(GardenObservationKind.LookAround,world,actor.Position,actor.Position+actor.Basis.Z*2+Vector3.Up*.45f);
        cached=found.ToArray();return cached;
    }
    internal bool TryBegin(CharacterBody3D actor,Node3D art,PetState state,GardenObservationKind? specific=null,float? probability=null)
    {
        if(Active || !Ready || (probability ?? TamagochiObservationPolicy.Probability(state))<=0)
        {
            LastAdmission=Active ? "Observation already active" : !Ready ? "Context or cooldown" : "No positive interest";
            return false;
        }
        var options=Targets(actor).Where(t=>specific==null || t.Kind==specific).ToArray();
        if(options.Length==0){LastAdmission="No visible reachable target of this kind";return false;}
        float curious=TamagochiPersonalityActivityWeights.Normalize(state.Personality).Curious;
        var rows=options.Select(option=>TamagochiDecisionEngine.Evaluate(
            new(option.Kind.ToString(),option.Source.Name,TamagochiFeasibility.Routine,"Candidate passed observation route checks",0),
            new((option.Animal ? 1.4f : 1)*.25f,0,option.Animal ? .2f*curious : 0))).ToArray();
        var picked=options.Any(o=>o.Animal)
            ? TamagochiDecisionEngine.PickRelative(rows,row=>row.FinalScore,random.NextDouble,rows.Sum(row=>row.FinalScore))!
            : rows[random.Next(rows.Length)];
        var choice=options[Array.IndexOf(rows,picked)];
        var focus=choice.Follow?.Invoke() ?? choice.Look;
        if(!Valid(choice.Source) || !Safe(actor,choice.Goal,out var floor) || !Reachable(actor,choice.Goal) ||
            !Visible(actor,choice.Source,focus) || !Visible(actor,choice.Source,focus,floor))
        {
            LastAdmission="Selected target changed before execution";
            return false;
        }
        var decision=new TamagochiDecision(picked.Option,"Selected reachable scenery");
        if(individual!=null)
        {
            action=individual.Plan(nameof(TamagochiGardenObservation),"Observation",choice.Source.Name.ToString(),TamagochiActivity.Leisure,
                ActivityInterruptibility.LongOptional,"Selected reachable scenery",(result,reason)=>Cancel(art,reason,result),
                decision,replaceWander:true);
            if(action==null){LastAdmission="Action slot unavailable";return false;}
            if(!individual.Confirm(action,TamagochiActionPhase.Approaching))
            {
                individual.End(action,TamagochiActionOutcome.StartFailed,"Observation confirmation refused");
                action=null;
                LastAdmission="Observation confirmation refused";
                return false;
            }
        }
        // The fish get a little longer to follow the school. This is presentation, not another choice.
        attentionOwner=action is {} owned ? new(nameof(TamagochiGardenObservation),owned.Id) :
            TamagochiAttentionOwner.Runtime(nameof(TamagochiGardenObservation));
        target=choice;elapsed=watch=gait=verify=0;
        duration=TamagochiObservationPolicy.Duration(state,random.NextDouble())+(choice.Kind==GardenObservationKind.Fish ? 1.5f : 0);
        Phase="Notice";LastReason="None";LastAdmission="Accepted";
        state.RecordGardenDecision(GardenDecisionStage.Observation,new("Observation target",
            decision,Array.AsReadOnly(rows),Measure:"Relative weight",Probability:probability));
        state.Mood.React(TamagochiEmotion.Curious,.22f,Math.Min(12,duration+3),"garden-observation",20);return true;
    }
    internal bool MaybeBegin(CharacterBody3D actor,Node3D art,PetState state)
    {
        if(!Ready)return false;
        float probability=TamagochiObservationPolicy.Probability(state);
        return TamagochiDecisionEngine.PassesProbability(random.NextDouble(),probability) &&
            TryBegin(actor,art,state,probability:probability);
    }
    // Returns false only once the branch has ended; completion does not credit memory or habits.
    internal bool Step(CharacterBody3D actor,Node3D art,PetState state,TamagochiMotion motion,float dt)
    {
        if(target==null)return false;
        elapsed+=dt;verify-=dt;
        if(!Valid(target.Source) || elapsed>30 || state.Fullness<=20 || state.Energy<=20 || motion.Airborne || motion.IsSwimmingAt(actor))
        {Cancel(art,"Unavailable target or urgent physical state",TamagochiActionOutcome.ExecutionFailed);return false;}
        if(verify<=0)
        {
            verify=.8f;
            if(!TamagochiGroundNavigation.CheckPoint(actor,actor.Position,Ground,actor.Position.Y).Ok || Watching && !Visible(actor,target.Source,Focus))
            {Cancel(art,"Observation no longer safe or visible",TamagochiActionOutcome.ExecutionFailed);return false;}
        }
        if(Phase=="Notice" && elapsed>=.65f)Phase="Approach";
        if(Phase=="Approach" && Flat(target.Goal-actor.Position)<.22f)Phase="Observe";
        individual?.Progress(action,Watching ? TamagochiActionPhase.Executing : TamagochiActionPhase.Approaching,Phase,
            Watching ? ActivityInterruptibility.ShortSafe : ActivityInterruptibility.LongOptional);
        if(Phase=="Approach")
        {
            var aim=route.Next(actor,target.Goal);var toward=aim-actor.Position;toward.Y=0;toward=TamagochiMotion.AvoidNeighbors(actor,route.Steer(actor,toward,dt));
            bool moved=motion.Step(actor,toward,state,false,false,dt,false,out _);gait+=dt*Mathf.Clamp(motion.GroundSpeed*9,4,19);
            ImportedTamagochi.MovePose(art,gait,moved,false,false,false,false,false);
            if(route.Track(actor,aim,true,dt,TamagochiWalkingPace.Evaluate(state.Run,state.RunAbility,false))==WanderStatus.Failed){Cancel(art,"Observation approach blocked",TamagochiActionOutcome.ExecutionFailed);return false;}
        }
        else
        {
            var towardLook=Focus-actor.Position;towardLook.Y=0;
            if(towardLook.LengthSquared()>.01f)actor.Rotation=new(0,Mathf.LerpAngle(actor.Rotation.Y,Mathf.Atan2(towardLook.X,towardLook.Z),1-Mathf.Exp(-4*dt)),0);
            motion.Step(actor,Vector3.Zero,state,false,false,dt,false,out _);ImportedTamagochi.MovePose(art,gait,false,false,false,false,false,false);
            if(Phase=="Observe")watch+=dt;
        }
        var focus=Focus;
        // A moving animal leads the eyes by itself; still scenery gets a slow look from side to side.
        if(target.Animal)
        {
            if(Phase!="Approach")ImportedTamagochi.Express(art,this,TamagochiExpression.Curious,.3f,.8f,action);
            // Gone out of sight range (flown off, swum away): end calmly, never chase it.
            if(Flat(focus-actor.Position)>(target.Kind==GardenObservationKind.Fish ? 9.5f : 6.5f))
            {
                if(watch>=2){Completed++;recentKind=target.Kind;recentSource=target.Source.GetInstanceId();lastCompletedAt=now;nextAllowed=now+75+random.NextDouble()*40;End(art,TamagochiActionOutcome.Success,"Animal moved on after being watched");LastReason="Succeeded (animal moved on)";return false;}
                Cancel(art,"Animal moved out of sight");return false;
            }
        }
        else if(Watching && target.Kind==GardenObservationKind.Flower)
        {
            float sniff=Mathf.Pow(Mathf.Max(0,Mathf.Sin(watch*4.4f)),2);
            focus+=Vector3.Down*(.03f+sniff*.04f);
            ImportedTamagochi.Express(art,this,TamagochiExpression.Curious,.23f,.30f,action);
        }
        else if(Watching)focus+=actor.Basis.X*(Mathf.Sin(watch*(target.Kind==GardenObservationKind.Sea ? .6f : 1.1f))*(target.Kind switch{GardenObservationKind.LookAround=>1.2f,GardenObservationKind.Sea=>2.4f,_=>.28f}));
        ImportedTamagochi.Attend(art,attentionOwner,focus-target.Source.GlobalPosition,55,target:target.Source,action:action);
        if(watch>=duration)
        {
            Completed++;recentKind=target.Kind;recentSource=target.Source.GetInstanceId();lastCompletedAt=now;
            nextAllowed=now+75+random.NextDouble()*40;End(art,TamagochiActionOutcome.Success,"Finished watching");LastReason="Succeeded";return false;
        }
        return true;
    }
    internal void Cancel(Node3D art,string reason="Interrupted",TamagochiActionOutcome result=TamagochiActionOutcome.Cancelled)
    {if(!Active)return;Cancelled++;nextAllowed=Math.Max(nextAllowed,now+45);LastReason=reason;End(art,result,reason);}
    private void End(Node3D art,TamagochiActionOutcome result,string reason)
    {
        ImportedTamagochi.ReleaseAttention(art,attentionOwner);
        target=null;route.ClearRoute();cacheUntil=0;cached=Array.Empty<GardenObservationTarget>();Phase="Inactive";
        if(Valid(art))ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
        individual?.End(action,result,reason);action=null;
    }
}
