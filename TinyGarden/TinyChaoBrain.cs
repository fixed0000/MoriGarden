using System;
using System.Numerics;

namespace Mori.Tiny;

public enum TinyAction { Idle, Walk, Rest, Sleep, Eat, Happy, Sad }
// Every action has a visible start, a body and an end (sit down / sit / stand up).
public enum TinyStage { Starting, Doing, Ending }
public enum TinyFacing { Front, Back, Side }

// Autonomous life of the single Chao in the 2D garden. It reads the shared PetState
// (needs, personality, abilities) and uses its existing rules (Tick, FeedBite); it owns
// only the 2D position and the current action, which are never written into PetState.
public sealed class TinyChaoBrain
{
    public const float StartSeconds=.45f,EndSeconds=.45f,BiteSeconds=.9f;
    public const int Bites=4; // the 3D garden eats a fruit in four bites as well
    public const float SleepBelowEnergy=25,WakeAtEnergy=95,MaxSleepSeconds=90;
    private readonly TinyGardenLayout layout;
    private readonly Random random;
    public TinyAction Action {get;private set;}=TinyAction.Idle;
    public TinyStage Stage {get;private set;}=TinyStage.Doing;
    public float StageTime {get;private set;}
    public float Duration {get;private set;}=2;
    public Vector2 Position {get;private set;}
    public Vector2 Target {get;private set;}
    public TinyFacing Facing {get;private set;}=TinyFacing.Front;
    public bool FacingLeft {get;private set;}
    public int BitesTaken {get;private set;}
    public string? FruitKind {get;private set;}
    public Vector2? FruitAt {get;private set;}
    public string Reason {get;private set;}="Start";
    private TinyAction afterWalk=TinyAction.Idle;
    private float lookTimer=1.5f;
    public TinyChaoBrain(TinyGardenLayout layout,Vector2 start,int seed)
    {
        this.layout=layout;random=new(seed);
        Position=layout.Walkable(start) ? start : layout.NearestWalkable(start,layout.RestSpot);Target=Position;
    }
    // Only the Doing stage of sleep restores energy through PetState.Tick(…, sleeping: true).
    public bool Sleeping=>Action==TinyAction.Sleep && Stage==TinyStage.Doing;
    public bool Busy=>Action is TinyAction.Eat || Action==TinyAction.Walk && afterWalk==TinyAction.Eat;
    public bool CanBePetted=>Action is not (TinyAction.Sleep or TinyAction.Eat) && !(Action==TinyAction.Walk && afterWalk==TinyAction.Eat);
    // Animation name for the sprite set.
    public string Pose=>Action switch
    {
        TinyAction.Walk=>"walk",TinyAction.Rest=>"sit",TinyAction.Eat=>"eat",TinyAction.Happy=>"happy",TinyAction.Sad=>"sad",
        TinyAction.Sleep=>Stage==TinyStage.Doing ? "sleep" : "sit",_=>"idle"
    };
    public float StageProgress=>Stage switch{TinyStage.Starting=>Math.Clamp(StageTime/StartSeconds,0,1),TinyStage.Ending=>Math.Clamp(StageTime/EndSeconds,0,1),_=>Duration>0 ? Math.Clamp(StageTime/Duration,0,1) : 1};

    private void Begin(TinyAction action,float duration,string reason,bool withStart=true)
    {
        Action=action;Duration=duration;Reason=reason;StageTime=0;Stage=withStart ? TinyStage.Starting : TinyStage.Doing;
    }
    private void WalkTo(Vector2 target,TinyAction then,string reason)
    {
        Target=target;afterWalk=then;Begin(TinyAction.Walk,0,reason,false);
    }
    public static float WalkSpeed(PetState pet)=>58+Math.Clamp(pet.RunAbility,0,990)*.035f;

    // Player offers a fruit (already taken out of the bag by the caller).
    public bool OfferFruit(string kind,Vector2 wish)
    {
        if(FruitKind!=null || string.IsNullOrWhiteSpace(kind))return false;
        FruitKind=kind;FruitAt=layout.NearestWalkable(wish,Position);BitesTaken=0;
        if(Action==TinyAction.Sleep)return true; // eats after waking
        Stage=TinyStage.Ending;StageTime=0;if(Action is TinyAction.Idle or TinyAction.Walk)GoEat();
        return true;
    }
    private void GoEat(){var at=FruitAt!.Value;var stand=at+new Vector2(FacingLeft ? 34 : -34,8);stand=layout.NearestWalkable(stand,Position);if(Vector2.Distance(stand,Position)<6 || !layout.SegmentClear(Position,stand))stand=Position;WalkTo(stand,TinyAction.Eat,"Going to the offered fruit");}
    public bool ReactHappy()
    {
        if(!CanBePetted)return false;
        Begin(TinyAction.Happy,1.3f,"Petted",false);Facing=TinyFacing.Front;return true;
    }

    public void Update(float dt,PetState pet)
    {
        if(!float.IsFinite(dt) || dt<=0)return;
        StageTime+=dt;
        switch(Stage)
        {
            case TinyStage.Starting:if(StageTime>=StartSeconds){Stage=TinyStage.Doing;StageTime=0;}return;
            case TinyStage.Ending:if(StageTime>=EndSeconds)Choose(pet);return;
        }
        switch(Action)
        {
            case TinyAction.Walk:StepWalk(dt,pet);return;
            case TinyAction.Idle:
                lookTimer-=dt;
                if(lookTimer<=0)
                {
                    // Look around: turn to a side or back to the front now and then.
                    lookTimer=1.2f+(float)random.NextDouble()*2.2f;int look=random.Next(3);
                    Facing=look==0 ? TinyFacing.Front : TinyFacing.Side;FacingLeft=look==2;
                }
                if(StageTime>=Duration)Choose(pet);
                return;
            case TinyAction.Sleep:
                if(pet.Energy>=WakeAtEnergy || StageTime>=MaxSleepSeconds){Stage=TinyStage.Ending;StageTime=0;Reason="Woke up rested";}
                return;
            case TinyAction.Eat:
                if(FruitKind==null){End();return;}
                // First bite half a beat in, then one per BiteSeconds; the last bite completes the meal.
                int due=StageTime<BiteSeconds*.5f ? 0 : Math.Min(Bites,(int)((StageTime-BiteSeconds*.5f)/BiteSeconds)+1);
                while(BitesTaken<due)
                {
                    BitesTaken++;pet.FeedBite(BitesTaken==Bites,FruitKind);
                }
                if(BitesTaken>=Bites && StageTime>=BiteSeconds*Bites){FruitKind=null;FruitAt=null;End();}
                return;
            default:
                if(StageTime>=Duration)End();
                return;
        }
    }
    // Sitting, sleeping and eating stand up visibly; standing actions hand over at once.
    private void End(){Stage=TinyStage.Ending;StageTime=Action is TinyAction.Happy or TinyAction.Idle or TinyAction.Walk ? EndSeconds : 0;}
    private void StepWalk(float dt,PetState pet)
    {
        var to=Target-Position;float distance=to.Length();
        if(distance>.5f)
        {
            var dir=to/distance;float step=Math.Min(distance,WalkSpeed(pet)*dt);var next=Position+dir*step;
            if(!layout.Walkable(next)){Target=Position;distance=0;}
            else
            {
                Position=next;
                if(MathF.Abs(dir.X)>MathF.Abs(dir.Y)*.8f){Facing=TinyFacing.Side;FacingLeft=dir.X<0;}
                else{Facing=dir.Y<0 ? TinyFacing.Back : TinyFacing.Front;}
                distance-=step;
            }
        }
        if(distance>.5f)return;
        var then=afterWalk;afterWalk=TinyAction.Idle;
        switch(then)
        {
            case TinyAction.Eat:
                if(FruitAt is {} fruit){FacingLeft=fruit.X<Position.X;Facing=TinyFacing.Side;}
                BitesTaken=0;Begin(TinyAction.Eat,BiteSeconds*Bites,"Eating the offered fruit");return;
            case TinyAction.Sleep:Facing=TinyFacing.Front;Begin(TinyAction.Sleep,MaxSleepSeconds,"Tired: Energy "+pet.Energy.ToString("0"));return;
            case TinyAction.Rest:Facing=TinyFacing.Front;Begin(TinyAction.Rest,RestSeconds(pet),"Resting");return;
            default:Facing=TinyFacing.Front;Begin(TinyAction.Idle,IdleSeconds(pet),"Arrived",false);return;
        }
    }
    private float IdleSeconds(PetState pet)=>2+(float)random.NextDouble()*3+Math.Max(0,(pet.Personality?.Carefree ?? 0)/100f);
    private float RestSeconds(PetState pet)=>4+(float)random.NextDouble()*5-(pet.Personality?.Energetic ?? 0)/50f;

    // Picks the next action from the shared needs and character.
    public void Choose(PetState pet)
    {
        if(FruitKind!=null && Action!=TinyAction.Eat){GoEat();return;}
        if(pet.Energy<SleepBelowEnergy)
        {
            var bed=layout.RestSpot;
            if(Vector2.Distance(bed,Position)>12 && layout.SegmentClear(Position,bed)){WalkTo(bed,TinyAction.Sleep,"Tired: going to the cushion");return;}
            Facing=TinyFacing.Front;Begin(TinyAction.Sleep,MaxSleepSeconds,"Tired: Energy "+pet.Energy.ToString("0"));return;
        }
        var personality=pet.Personality;float energetic=(personality?.Energetic ?? 0)/100f,curious=(personality?.Curious ?? 0)/100f,carefree=(personality?.Carefree ?? 0)/100f;
        var mood=pet.Mood.Snapshot;
        double walk=Math.Max(.08,.45+energetic*.20+curious*.12+(pet.ActivityPreference-3)*.07+(pet.Energy-50)/400.0);
        double idle=Math.Max(.08,.30+carefree*.10);
        double rest=Math.Max(.05,.14-energetic*.08+(100-pet.Energy)/300.0);
        double sad=mood.Valence< -.35f ? .25 : 0;
        double draw=random.NextDouble()*(walk+idle+rest+sad);
        if((draw-=walk)<0)
        {
            for(int attempt=0;attempt<12;attempt++)
            {
                var target=layout.RandomWalkable(random);
                if(Vector2.Distance(target,Position)>60 && layout.SegmentClear(Position,target)){WalkTo(target,TinyAction.Idle,"Wandering");return;}
            }
        }
        else if((draw-=idle)>=0 && (draw-=rest)<0)
        {
            var bed=layout.RestSpot;
            if(random.NextDouble()<.45 && Vector2.Distance(bed,Position)>12 && layout.SegmentClear(Position,bed)){WalkTo(bed,TinyAction.Rest,"Going to rest");return;}
            Facing=TinyFacing.Front;Begin(TinyAction.Rest,RestSeconds(pet),"Resting");return;
        }
        else if(sad>0 && draw>=0){Facing=TinyFacing.Front;Begin(TinyAction.Sad,3,"Feeling low ("+mood.DominantEmotion+")");return;}
        Facing=TinyFacing.Front;Begin(TinyAction.Idle,IdleSeconds(pet),"Standing",false);
    }
    // For checks: start a particular action now.
    public void Force(TinyAction action,PetState pet,Vector2? target=null)
    {
        switch(action)
        {
            case TinyAction.Walk:WalkTo(target ?? layout.RandomWalkable(random),TinyAction.Idle,"Forced walk");break;
            case TinyAction.Rest:Facing=TinyFacing.Front;Begin(TinyAction.Rest,target==null ? RestSeconds(pet) : 3,"Forced rest");break;
            case TinyAction.Sleep:Facing=TinyFacing.Front;Begin(TinyAction.Sleep,MaxSleepSeconds,"Forced sleep");break;
            default:Begin(action,2,"Forced",action!=TinyAction.Idle);break;
        }
    }
    public void PlaceAt(Vector2 at){if(layout.Walkable(at)){Position=at;Target=at;}}
}
