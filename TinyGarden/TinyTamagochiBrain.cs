using System;
using System.Collections.Generic;
using System.Numerics;

namespace Mori.Tiny;

public enum TinyAction { Idle, Walk, Rest, Sleep, Eat, Happy, Sad }
// Every action has a visible start, a body and an end (sit down / sit / stand up).
public enum TinyStage { Starting, Doing, Ending }
public enum TinyFacing { Front, Back, Side }

// Autonomous life of one Tamagochi in its 2D map. It reads the shared PetState (needs, personality,
// abilities) and uses its existing rules (FeedBite); it owns only the 2D position, the walk path and
// the current action, which are never written into PetState. Each Tamagochi has its own brain, random
// source, timers and facing. Walking follows a TinyNavigationMap path around obstacles.
public sealed class TinyTamagochiBrain
{
    public const float StartSeconds=.45f,EndSeconds=.45f,BiteSeconds=.9f;
    public const int Bites=4; // the 3D garden eats a fruit in four bites as well
    public const float SleepBelowEnergy=25,WakeAtEnergy=95,MaxSleepSeconds=90;
    // Replanning is limited: at most one new path per ReplanSeconds, and a walk gives up after MaxReplans.
    public const float ReplanSeconds=.75f;public const int MaxReplans=3;
    private TinyNavigationMap nav;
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
    // A fruit that could not be reached (path blocked) is handed back to the bag by the simulation.
    public string? ReturnedFruit {get;private set;}
    public string AreaId=>nav.Area.Id;
    public IReadOnlyList<Vector2> Path=>path;
    public int Replans {get;private set;}
    public int PathsPlanned {get;private set;}
    public float HoldTime {get;private set;}
    private readonly List<Vector2> path=new();
    private int pathIndex,pathVersion,replansThisWalk;
    private float replanWait,hold;
    private TinyAction afterWalk=TinyAction.Idle;
    private float lookTimer=1.5f;
    public TinyTamagochiBrain(TinyNavigationMap nav,Vector2 start,int seed)
    {
        this.nav=nav;random=new(seed);
        Position=nav.Clear(start) ? start : nav.NearestClear(start,null,600);Target=Position;
    }
    // Moves the Tamagochi to another map (an explicit player action); the current action ends.
    public void MoveTo(TinyNavigationMap map,Vector2 at)
    {
        nav=map;Position=map.Clear(at) ? at : map.NearestClear(at,null,600);Target=Position;path.Clear();afterWalk=TinyAction.Idle;
        if(FruitKind!=null && BitesTaken==0)ReturnedFruit=FruitKind;
        FruitKind=null;FruitAt=null;BitesTaken=0;Facing=TinyFacing.Front;Begin(TinyAction.Idle,1.5f,"Arrived in "+map.Area.Title,false);
    }
    public string? TakeReturnedFruit(){var kind=ReturnedFruit;ReturnedFruit=null;return kind;}
    // Only the Doing stage of sleep restores energy through PetState.Tick(…, sleeping: true).
    public bool Sleeping=>Action==TinyAction.Sleep && Stage==TinyStage.Doing;
    public bool Busy=>Action is TinyAction.Eat || Action==TinyAction.Walk && afterWalk==TinyAction.Eat;
    public bool Walking=>Action==TinyAction.Walk && Stage==TinyStage.Doing && path.Count>0;
    // Where the Tamagochi is stepping next (the next corner of its path).
    public Vector2 NextWaypoint=>pathIndex<path.Count ? path[pathIndex] : Target;
    public bool CanReplan=>replanWait<=0;
    public bool CanBePetted=>Action is not (TinyAction.Sleep or TinyAction.Eat) && !(Action==TinyAction.Walk && afterWalk==TinyAction.Eat);
    // Animation name for the sprite set.
    public string Pose=>Action switch
    {
        TinyAction.Walk=>hold>0 ? "idle" : "walk",TinyAction.Rest=>"sit",TinyAction.Eat=>"eat",TinyAction.Happy=>"happy",TinyAction.Sad=>"sad",
        TinyAction.Sleep=>Stage==TinyStage.Doing ? "sleep" : "sit",_=>"idle"
    };
    public float StageProgress=>Stage switch{TinyStage.Starting=>Math.Clamp(StageTime/StartSeconds,0,1),TinyStage.Ending=>Math.Clamp(StageTime/EndSeconds,0,1),_=>Duration>0 ? Math.Clamp(StageTime/Duration,0,1) : 1};

    private void Begin(TinyAction action,float duration,string reason,bool withStart=true)
    {
        Action=action;Duration=duration;Reason=reason;StageTime=0;Stage=withStart ? TinyStage.Starting : TinyStage.Doing;
    }
    // Plans a walk; returns false (and changes nothing) when the target cannot be reached.
    private bool WalkTo(Vector2 target,TinyAction then,string reason,IReadOnlyList<TinyCircle>? avoid=null)
    {
        var found=nav.Find(Position,target,avoid);PathsPlanned++;
        if(!found.Ok)return false;
        path.Clear();path.AddRange(found.Points);pathIndex=1;pathVersion=nav.Version;replansThisWalk=0;hold=0;
        Target=target;afterWalk=then;Begin(TinyAction.Walk,0,reason,false);return true;
    }
    public static float WalkSpeed(PetState pet)=>58+Math.Clamp(pet.RunAbility,0,990)*.035f;

    // Player offers a fruit (already taken out of the bag by the caller). The fruit is put on the nearest
    // open ground this Tamagochi can walk to; false when there is none (the caller returns the fruit).
    public bool OfferFruit(string kind,Vector2 wish)
    {
        if(FruitKind!=null || string.IsNullOrWhiteSpace(kind))return false;
        var at=nav.NearestClear(wish,Position,160);
        if(!nav.Clear(at) || nav.ComponentOf(at)!=nav.ComponentOf(Position))return false;
        FruitKind=kind;FruitAt=at;BitesTaken=0;ReturnedFruit=null;
        if(Action==TinyAction.Sleep)return true; // eats after waking
        Stage=TinyStage.Ending;StageTime=0;if(Action is TinyAction.Idle or TinyAction.Walk)GoEat();
        return true;
    }
    private void GoEat()
    {
        var at=FruitAt!.Value;var stand=nav.NearestClear(at+new Vector2(FacingLeft ? 34 : -34,8),Position,80);
        if(Vector2.Distance(stand,Position)<6){StartEating();return;}
        if(!WalkTo(stand,TinyAction.Eat,"Going to the offered fruit"))CancelFruit("The fruit cannot be reached");
    }
    private void CancelFruit(string reason)
    {
        if(FruitKind!=null && BitesTaken==0)ReturnedFruit=FruitKind;
        FruitKind=null;FruitAt=null;path.Clear();afterWalk=TinyAction.Idle;Facing=TinyFacing.Front;Begin(TinyAction.Idle,1.2f,reason,false);
    }
    private void StartEating()
    {
        if(FruitAt is {} fruit){FacingLeft=fruit.X<Position.X;Facing=TinyFacing.Side;}
        BitesTaken=0;path.Clear();Begin(TinyAction.Eat,BiteSeconds*Bites,"Eating the offered fruit");
    }
    public bool ReactHappy()
    {
        if(!CanBePetted)return false;
        path.Clear();Begin(TinyAction.Happy,1.3f,"Petted",false);Facing=TinyFacing.Front;return true;
    }
    // Another Tamagochi is in the way: wait a moment instead of pushing through.
    public void Hold(float seconds){if(Action==TinyAction.Walk)hold=Math.Max(hold,seconds);}
    // Still blocked after waiting: plan once around the others (counts as a replan).
    public bool Detour(IReadOnlyList<TinyCircle> others)
    {
        if(Action!=TinyAction.Walk || replanWait>0 || path.Count==0)return false;
        var then=afterWalk;var target=Target;int used=replansThisWalk;replanWait=ReplanSeconds;Replans++;
        if(WalkTo(target,then,Reason,others)){replansThisWalk=used+1;HoldTime=0;if(replansThisWalk>MaxReplans){GiveUp();return false;}return true;}
        if(++replansThisWalk>=MaxReplans)GiveUp();
        return false;
    }
    // Small separation step (when two Tamagochi stand on top of each other); only onto open ground.
    public void Nudge(Vector2 delta){var next=Position+delta;if(nav.Clear(next))Position=next;}

    public void Update(float dt,PetState pet)
    {
        if(!float.IsFinite(dt) || dt<=0)return;
        StageTime+=dt;replanWait=Math.Max(0,replanWait-dt);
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
                    BitesTaken++;pet.FeedBite(BitesTaken==Bites,FruitKind,GameContext.ActiveCharacter);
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
    private void GiveUp()
    {
        if(afterWalk==TinyAction.Eat){CancelFruit("The way to the fruit is blocked");return;}
        // The rest spot cannot be reached (another Tamagochi is there): sleep or rest right here instead.
        if(afterWalk is TinyAction.Sleep or TinyAction.Rest)
        {
            var then=afterWalk;path.Clear();afterWalk=TinyAction.Idle;Facing=TinyFacing.Front;
            Begin(then,then==TinyAction.Sleep ? MaxSleepSeconds : 5,then==TinyAction.Sleep ? "Too tired to go further" : "Resting here");return;
        }
        path.Clear();afterWalk=TinyAction.Idle;Facing=TinyFacing.Front;Begin(TinyAction.Idle,IdleSecondsFixed,"The way is blocked",false);
    }
    private const float IdleSecondsFixed=1.5f;
    private void StepWalk(float dt,PetState pet)
    {
        if(hold>0){hold=Math.Max(0,hold-dt);HoldTime+=dt;return;}
        // The map changed under the path (an object was put down): plan again, a limited number of times.
        if(pathVersion!=nav.Version && pathIndex<path.Count && !nav.SegmentClear(Position,path[pathIndex]))
        {
            if(replanWait>0)return;
            replanWait=ReplanSeconds;Replans++;var resume=afterWalk;var target=Target;int used=replansThisWalk;
            // A new path keeps walking (until the replan budget is used up); no path ends the walk.
            if(WalkTo(target,resume,Reason)){replansThisWalk=used+1;if(replansThisWalk>=MaxReplans)GiveUp();}
            else GiveUp();
            return;
        }
        float budget=WalkSpeed(pet)*dt;HoldTime=0;
        while(budget>0 && pathIndex<path.Count)
        {
            var to=path[pathIndex]-Position;float distance=to.Length();
            if(distance<.01f){pathIndex++;continue;}
            var dir=to/distance;float step=Math.Min(distance,budget);Position+=dir*step;budget-=step;
            if(MathF.Abs(dir.X)>MathF.Abs(dir.Y)*.8f){Facing=TinyFacing.Side;FacingLeft=dir.X<0;}
            else{Facing=dir.Y<0 ? TinyFacing.Back : TinyFacing.Front;}
            if(step>=distance-.001f)pathIndex++;
        }
        if(pathIndex<path.Count)return;
        path.Clear();HoldTime=0;
        var then=afterWalk;afterWalk=TinyAction.Idle;
        switch(then)
        {
            case TinyAction.Eat:StartEating();return;
            case TinyAction.Sleep:Facing=TinyFacing.Front;Begin(TinyAction.Sleep,MaxSleepSeconds,"Tired: Energy "+pet.Energy.ToString("0"));return;
            case TinyAction.Rest:Facing=TinyFacing.Front;Begin(TinyAction.Rest,RestSeconds(pet),"Resting");return;
            default:Facing=TinyFacing.Front;Begin(TinyAction.Idle,IdleSeconds(pet),"Arrived",false);return;
        }
    }
    private float IdleSeconds(PetState pet)=>2+(float)random.NextDouble()*3+Math.Max(0,(pet.Personality?.Carefree ?? 0)/100f);
    private float RestSeconds(PetState pet)=>4+(float)random.NextDouble()*5-(pet.Personality?.Energetic ?? 0)/50f;
    // The nearest rest spot of this map the Tamagochi can walk to.
    private Vector2? Bed()
    {
        Vector2? best=null;float bestDistance=float.MaxValue;
        foreach(var spot in nav.Area.RestSpots){float d=Vector2.Distance(spot,Position);if(d<bestDistance){best=spot;bestDistance=d;}}
        return best;
    }

    // Picks the next action from the shared needs and character.
    public void Choose(PetState pet)
    {
        if(FruitKind!=null && Action!=TinyAction.Eat){GoEat();return;}
        if(pet.Energy<SleepBelowEnergy)
        {
            if(Bed() is {} bed && Vector2.Distance(bed,Position)>12 && WalkTo(bed,TinyAction.Sleep,"Tired: going to the rest spot"))return;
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
            for(int attempt=0;attempt<6;attempt++)
            {
                // Wander within a stroll of the current place, around anything in the way.
                if(nav.RandomClear(random,Position,Position,420) is {} target && Vector2.Distance(target,Position)>60 && WalkTo(target,TinyAction.Idle,"Wandering"))return;
            }
        }
        else if((draw-=idle)>=0 && (draw-=rest)<0)
        {
            if(random.NextDouble()<.45 && Bed() is {} bed && Vector2.Distance(bed,Position)>12 && WalkTo(bed,TinyAction.Rest,"Going to rest"))return;
            Facing=TinyFacing.Front;Begin(TinyAction.Rest,RestSeconds(pet),"Resting");return;
        }
        else if(sad>0 && draw>=0){Facing=TinyFacing.Front;Begin(TinyAction.Sad,3,"Feeling low ("+mood.DominantEmotion+")");return;}
        Facing=TinyFacing.Front;Begin(TinyAction.Idle,IdleSeconds(pet),"Standing",false);
    }
    // For checks: start a particular action now. A walk that cannot be planned returns false.
    public bool Force(TinyAction action,PetState pet,Vector2? target=null)
    {
        switch(action)
        {
            case TinyAction.Walk:return WalkTo(target ?? nav.RandomClear(random,Position) ?? Position,TinyAction.Idle,"Forced walk");
            case TinyAction.Rest:Facing=TinyFacing.Front;path.Clear();Begin(TinyAction.Rest,target==null ? RestSeconds(pet) : 3,"Forced rest");return true;
            case TinyAction.Sleep:Facing=TinyFacing.Front;path.Clear();Begin(TinyAction.Sleep,MaxSleepSeconds,"Forced sleep");return true;
            default:path.Clear();Begin(action,2,"Forced",action!=TinyAction.Idle);return true;
        }
    }
    public void PlaceAt(Vector2 at){if(nav.Clear(at)){Position=at;Target=at;path.Clear();}}
}
