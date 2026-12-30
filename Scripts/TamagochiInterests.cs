using System.Collections.Generic;
using System;
using System.Linq;
using Godot;

namespace Mori;

internal sealed class TamagochiInterests
{
    internal ResourceReservation? ReservedTarget { get; set; }
    private ResourceReservation? startedPlayback;
    private TamagochiIndividualAction? individual;
    private TamagochiAction? action;
    internal void BindLifecycle(TamagochiIndividualAction binding)=>individual=binding;
    internal void ForgetFinishedPlayback(Node3D art)
    {if(stage==Stage.Play && action is {Outcome:not null})Finish(art);}
    internal bool ConfirmSelected(CharacterBody3D actor,Node3D art,GardenActivityClaims claims,TamagochiDecision? decision)
    {
        if(individual==null || Target is not {} target)return false;
        var planned=individual.Plan(nameof(TamagochiInterests),toy!=null ? "Individual toy" : tree ? "Harvest fruit" : "Eat fruit",
            target.Name.ToString(),Category,Interruptibility,"Coordinator chose an available item",
            (outcome,reason)=>Cancel(actor,art,outcome,reason),decision);
        if(planned==null){Finish(art);return false;}
        action=planned;
        ReservedTarget=claims.Acquire(target,actor,individual.Lifecycle,planned);
        if(ReservedTarget==null){Finish(art,TamagochiActionOutcome.StartFailed,"Item reservation rejected");return false;}
        individual.Confirm(planned,TamagochiActionPhase.Approaching);
        PublishPhase();
        return true;
    }
    private void PublishPhase()=>individual?.Progress(action,stage switch
        {
            Stage.Approach=>TamagochiActionPhase.Approaching,
            Stage.Idea=>TamagochiActionPhase.Evaluating,
            _=>TamagochiActionPhase.Executing
        },stage.ToString(),Interruptibility);
    private enum Stage { Idle, Approach, Idea, Play, Meal, Shake }
    private Stage stage;
    private ToyCar? toy;
    private FruitTree? fruit;
    private bool tree;
    private bool favorite;
    private PetState? thinkingPet;
    private float delay=5, elapsed, gait;
    private FruitMeal meal=new();
    private string? mealGiver;
    private readonly TamagochiRising rising=new();
    private readonly TamagochiWander approach=new();
    internal void ContinueGivenMeal(FruitTree food,FruitMeal progress)
    {
        // The player-offering session owns the handoff; the existing bite schedule continues.
        fruit=food; toy=null; tree=false; stage=Stage.Meal; elapsed=0; meal=progress; mealGiver=progress.Giver ?? GameContext.ActiveCharacter;
    }

    internal void RebindState(PetState state)
    {
        if(thinkingPet!=null)thinkingPet=state;
    }

    public void Reconsider() => delay=0;

    public bool Busy => stage!=Stage.Idle;
    internal bool CanPauseForSocial => stage is Stage.Idle or Stage.Approach;
    public bool HasMeal => stage==Stage.Meal;
    internal Node3D? Target=>toy is {} t ? t : fruit;
    internal TamagochiActivity Category=>toy!=null ? TamagochiActivity.Play : TamagochiActivity.Eat;
    internal ActivityInterruptibility Interruptibility=>rising.Active || stage is Stage.Meal or Stage.Play or Stage.Shake ? ActivityInterruptibility.Atomic : stage==Stage.Idea ? ActivityInterruptibility.ShortSafe : ActivityInterruptibility.LongOptional;
    internal string LastFailureReason { get; private set; }="";
    internal bool BeginSelected(TamagochiActivity category,CharacterBody3D actor,PetState state,IEnumerable<FruitTree> fruits,IEnumerable<ToyCar> toys,System.Func<Node3D,bool> usable)
    {
        if(Busy)return false;LastFailureReason="";delay=0;Choose(actor,state,fruits,toys,category,usable);return Busy;
    }
    internal static int CountTargets(TamagochiActivity category,CharacterBody3D actor,PetState state,IEnumerable<FruitTree> fruits,IEnumerable<ToyCar> toys,System.Func<Node3D,bool> usable)=>
        category==TamagochiActivity.Play ? toys.Count(t=>t.Available(actor,state) && usable(t) && TamagochiToyAutonomy.For(state).CanRepeatToy(state,t.PreferenceId)) : fruits.Count(f=>(FoodAvailable(f,actor,state) || CanShake(f,actor,state)) && usable(f));
    private static bool CanShake(FruitTree food,CharacterBody3D actor,PetState tamagochi)=>
        (!food.IsSpecial || IsFavorite(food,tamagochi)) && !FoodAvailable(food,actor,tamagochi) && tamagochi.PowerAbility>=100 && tamagochi.Fullness<72 && food.CanShake && actor.Position.DistanceTo(food.Position)<7;

    public FruitTree? TakeMeal(Node3D art,PetState tamagochi)
    {
        if (!HasMeal) return null;
        var taken=fruit;
        tamagochi.ChangeRelationship(-.65f);
        Finish(art,TamagochiActionOutcome.Interrupted,"Player took the meal");
        return taken;
    }

    public bool InterruptMeal(CharacterBody3D actor,Node3D art)
    {
        if (!HasMeal || fruit==null) return false;
        var at=actor.Position+actor.Basis.Z*.55f;
        var floor=actor.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.5f,at-Vector3.Up,1));
        fruit.Place((floor.Count>0 ? (Vector3)floor["position"] : at)+Vector3.Up*.18f);
        Finish(art,TamagochiActionOutcome.Interrupted,"Player interrupted the meal"); return true;
    }

    public void Cancel(CharacterBody3D actor,Node3D art,TamagochiActionOutcome outcome=TamagochiActionOutcome.Cancelled,string reason="Item activity interrupted")
    {
        if (stage==Stage.Idle) return;
        if (HasMeal) fruit?.Release(Vector3.Zero);
        if(stage==Stage.Play && GodotObject.IsInstanceValid(toy) && ReferenceEquals(toy!.PlayReservation,startedPlayback))
            toy.CancelManagedPlay(actor,outcome,reason);
        Finish(art,outcome,reason);
    }

    public bool Step(CharacterBody3D actor,Node3D art,PetState tamagochi,TamagochiMotion motion,float dt,
        bool canStart,IEnumerable<FruitTree> fruits,IEnumerable<ToyCar> toys,out bool changed)
    {
        changed=false;
        if(stage==Stage.Idea)thinkingPet=tamagochi;
        if (rising.Active) { rising.Step(art,dt); ImportedTamagochi.ClearActionPause(art); return true; }
        if (stage==Stage.Idle)
        {
            delay=Mathf.Max(0,delay-dt);
            if (!canStart || delay>0) return false;
            delay=6;
            Choose(actor,tamagochi,fruits,toys);
            if (stage==Stage.Idle) return false;
        }
        elapsed+=dt;
        var orb=Orb(art);
        switch (stage)
        {
            case Stage.Approach:
            case Stage.Idea:
                if (!Available(actor,tamagochi) || elapsed>(TamagochiWalkingPace.Crawls(tamagochi.Run) ? 54 : 24)) { LastFailureReason="Target unavailable or approach timed out";Finish(art,TamagochiActionOutcome.ExecutionFailed,LastFailureReason); return false; }
                Vector3 target=toy?.Position ?? (tree ? fruit!.Position : fruit!.FruitPosition);
                Vector3 offset=target-actor.Position;
                offset.Y=0;
                float reach=tree ? 1.48f : toy?.ApproachReach ?? .51f;
                if (stage==Stage.Approach)
                {
                    if (offset.Length()>reach || motion.Airborne)
                    {
                        bool wet=motion.IsSwimmingAt(actor);
                        var destination=target-offset.Normalized()*Mathf.Max(.05f,reach-.23f);
                        destination.Y=actor.Position.Y;
                        var exit=motion.RouteOffUpperPlatform(actor.Position,destination);
                        bool ground=!wet && !motion.Airborne && exit==destination;
                        var aim=ground ? approach.Next(actor,destination,.22f,arrivalRadius:.09f) : exit;
                        var toward=aim-actor.Position;toward.Y=0;
                        if(ground)toward=approach.Steer(actor,toward,dt);
                        else if(approach.CurrentGoal.HasValue)approach.ClearRoute("special item approach");
                        bool moving=motion.Step(actor,TamagochiMotion.AvoidNeighbors(actor,toward),tamagochi,false,wet,dt,true,out _);
                        if(ground && approach.Track(actor,aim,true,dt,TamagochiWalkingPace.Evaluate(tamagochi.Run,tamagochi.RunAbility,false),.09f)==WanderStatus.Failed)
                        {LastFailureReason="Item approach blocked";Finish(art,TamagochiActionOutcome.ExecutionFailed,LastFailureReason);return true;}
                        gait+=dt*Mathf.Clamp(motion.GroundSpeed*9,4,19);
                        ImportedTamagochi.MovePose(art,gait,moving,wet,TamagochiTraversalProfile.CanSwim(tamagochi),motion.Sprinting,motion.Airborne,motion.GuidedFlight);
                        return true;
                    }
                    approach.ClearRoute("within interaction distance");
                    Face(actor,offset);
                    Next(Stage.Idea);
                    thinkingPet=tamagochi;
                    float familiarity=toy==null && !tree ? 1 : .35f;
                    float experience=0;
                    if(toy!=null)
                    {
                        if(tamagochi.LearnedPreferences.ToyPreferences.TryGetValue(toy.PreferenceId,out var entry))
                            familiarity=Mathf.Clamp(.55f+.13f*entry.ExperienceCount,0,1);
                        experience=tamagochi.LearnedPreferences.EffectiveBias(LearnedItemGroup.Toy,
                            toy.PreferenceId,tamagochi.History.Seconds);
                    }
                    if(toy?.IsBeachBall!=true) // The ball session considers the variant once.
                        TamagochiDecisionEngine.BeginThought(tamagochi,this,TamagochiDecisionEngine.Deliberate(tamagochi,new(
                            toy?.PreferenceId ?? fruit!.Kind,"Consider garden item",1-familiarity,familiarity,
                            experience,tree ? .4f : .15f,.10f,1)));
                    if (art.Basis.Y.Normalized().Dot(Vector3.Up)<.8f) { rising.Begin(art); return true; }
                    ImportedTamagochi.StandForAction(art);
                }
                if (offset.Length()>reach+.20f || motion.IsSwimmingAt(actor))
                {
                    TamagochiDecisionEngine.CancelThought(tamagochi,this,"Item moved out of reach");
                    TamagochiThought.Clear(art,tamagochi,this);
                    Next(Stage.Approach);
                    return true;
                }
                if(toy?.IsBeachBall==true)TamagochiThought.Clear(art,tamagochi,this);
                else if(TamagochiThought.Continue(art,tamagochi,this,dt))return true;
                Face(actor,offset);
                ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
                if (toy!=null)
                {
                    if (!toy.BeginReservedPlay(actor,tamagochi,ReservedTarget,individual,action))
                    { Finish(art,TamagochiActionOutcome.ExecutionFailed,"Toy could not begin play"); return false; }
                    startedPlayback=toy.PlayReservation;
                    Next(Stage.Play);
                    toy.PlayPose(actor,art);
                }
                else if (tree)
                {
                    fruit!.Shake();
                    Next(Stage.Shake);
                }
                else
                {
                    fruit!.Hold(target);
                    meal.Begin(fruit,tamagochi,target);
                    Next(Stage.Meal);
                }
                return true;
            case Stage.Play:
                if (GodotObject.IsInstanceValid(toy) && toy!.PlayedBy(actor) && ReferenceEquals(toy.PlayReservation,startedPlayback))
                    return true;
                Finish(art,TamagochiActionOutcome.ExecutionFailed,"Toy executor ended without a result");
                return false;
            case Stage.Shake:
                if (elapsed<FruitTree.ShakeDuration)
                {
                    ImportedTamagochi.ReceivePose(art,.82f+.13f*Mathf.Sin(elapsed*22));
                    return true;
                }
                bool harvested=GodotObject.IsInstanceValid(fruit) && fruit!.HasFruitOnGround;
                Finish(art,harvested ? TamagochiActionOutcome.Success : TamagochiActionOutcome.ExecutionFailed,
                    harvested ? "Fruit obtained from tree" : "Tree did not drop fruit");
                return false;
            case Stage.Meal:
                if(!GodotObject.IsInstanceValid(fruit))
                {Finish(art,TamagochiActionOutcome.ExecutionFailed,"Fruit was removed");return false;}
                var mouth=actor.Position+new Vector3(0,.225f,.135f).Rotated(Vector3.Up,actor.Rotation.Y);
                int previousBites=fruit!.Bites;
                meal.Advance(dt,fruit!,tamagochi,art,mouth);
                if (mealGiver!=null && fruit.Bites>previousBites) tamagochi.ChangeRelationship(.12f*(fruit.Bites-previousBites),mealGiver);
                if (!meal.Rejected && fruit!.Bites<FruitTree.BiteCount) return true;
                if (meal.Rejected) meal.ThrowBehind(fruit!,actor,art);
                else fruit!.Regrow();
                Finish(art,meal.Rejected ? TamagochiActionOutcome.Declined : TamagochiActionOutcome.Success,
                    meal.Rejected ? meal.RejectedForTaste ? "Fruit rejected for taste" : "Stopped eating before the last bite" : "Finished eating fruit");
                changed=true;
                return true;
            default:
                return false;
        }
    }

    private sealed record ItemCandidate(Node3D Node,TamagochiOptionScore Row,bool Favorite,bool Shake=false);

    private void Choose(CharacterBody3D actor,PetState tamagochi,IEnumerable<FruitTree> fruits,IEnumerable<ToyCar> toys,TamagochiActivity? category=null,System.Func<Node3D,bool>? usable=null)
    {
        var targets=new List<ItemCandidate>();
        var foods=new List<ItemCandidate>();
        const float scale=1f/512;
        void Add(List<ItemCandidate> list,Node3D node,TamagochiActivity action,string id,bool available,bool preferred,
            float motivation,float distance,float family,float learned,bool shake=false)
        {
            float baseWeight=family/(1+distance*.19f);
            float preferredWeight=baseWeight*(preferred ? 2.15f : 1);
            float motivated=motivation*preferredWeight;
            var option=new TamagochiOption(action.ToString(),$"{id}/{node.Name}",
                available ? TamagochiFeasibility.Routine : TamagochiFeasibility.Unavailable,
                available ? "Usable, reachable and free" : "Unavailable, reserved or wrong activity",0,Effort:distance);
            var factors=category==null
                ? new TamagochiDecisionFactors(baseWeight,(motivation-1)*preferredWeight,0,
                    Preference:preferredWeight-baseWeight+motivated*(learned-1))
                : new TamagochiDecisionFactors(baseWeight,0,0,Preference:preferredWeight*learned-baseWeight);
            // Scores have one binary scale, so the distance and preference ratios
            // survive the normalization and the squared toy transformation.
            list.Add(new(node,TamagochiDecisionEngine.Evaluate(option,TamagochiDecisionEngine.Scale(factors,scale)),preferred,shake));
        }
        foreach(var item in toys)
        {
            if(category==TamagochiActivity.Eat)break;
            bool available=item.Available(actor,tamagochi) && usable?.Invoke(item)!=false && tamagochi.Fun<100 &&
                TamagochiToyAutonomy.For(tamagochi).CanRepeatToy(tamagochi,item.PreferenceId);
            Add(targets,item,TamagochiActivity.Play,item.PreferenceId,available,item.IsFavorite(tamagochi),
                100-tamagochi.Fun,actor.Position.DistanceTo(item.Position),
                TamagochiToyAutonomy.TargetMultiplier(tamagochi,item.IsInstrument,item.IsBeachBall) *
                    TamagochiToyAutonomy.ToyMotivation(tamagochi,item.IsBeachBall,item.IsInstrument),
                tamagochi.LearnedPreferences.Multiplier(LearnedItemGroup.Toy,item.PreferenceId,tamagochi.History.Seconds));
        }
        var eligible=targets.Where(t=>t.Row.FinalScore>0).ToArray();
        int instruments=Math.Max(1,eligible.Count(t=>t.Node is ToyCar { IsInstrument:true }));
        float Weight(ItemCandidate t)=>t.Row.FinalScore*t.Row.FinalScore/(t.Node is ToyCar {IsInstrument:true} ? instruments : 1);
        var selected=TamagochiDecisionEngine.PickRelative(eligible,t=>Weight(t),TamagochiToyAutonomy.For(tamagochi).Random.NextDouble,
            eligible.Sum(Weight),inclusive:true);
        foreach(var food in fruits)
        {
            if(category==TamagochiActivity.Play)break;
            bool loose=FoodAvailable(food,actor,tamagochi),canShake=CanShake(food,actor,tamagochi);
            bool available=(loose || canShake) && usable?.Invoke(food)!=false;
            Add(foods,food,TamagochiActivity.Eat,food.Kind,available,IsFavorite(food,tamagochi),
                100-tamagochi.Fullness,actor.Position.DistanceTo(loose ? food.FruitPosition : food.Position),loose ? 1.15f : .74f,
                tamagochi.LearnedPreferences.Multiplier(LearnedItemGroup.Fruit,food.Kind,tamagochi.History.Seconds),canShake);
        }
        foreach(var food in foods)
            if(food.Row.FinalScore>(selected?.Row.FinalScore ?? 0))selected=food;
        if(selected==null)return;
        toy=selected.Node as ToyCar;fruit=selected.Node as FruitTree;favorite=selected.Favorite;tree=selected.Shake;
        var weights=new Dictionary<string,float>();
        foreach(var candidate in targets)
            weights[candidate.Row.Option.TargetId!]=candidate.Row.FinalScore>0
                ? Weight(candidate) : 0;
        tamagochi.RecordGardenDecision(GardenDecisionStage.Item,new("Garden item target",
            new(selected.Row.Option,selected.Node is ToyCar ? "Weighted draw among eligible toys" : "Highest fruit score"),
            Array.AsReadOnly(targets.Concat(foods).Select(t=>t.Row).ToArray()),
            Measure:"Toy draw weight or maximum fruit score",UsedWeights:new System.Collections.ObjectModel.ReadOnlyDictionary<string,float>(weights)));
        Next(Stage.Approach);
    }

    private static bool IsFavorite(FruitTree fruit,PetState tamagochi) =>
        tamagochi.FavoriteFruit==fruit.Kind;

    private static bool FoodAvailable(FruitTree food,CharacterBody3D actor,PetState tamagochi)
    {
        bool favorite=IsFavorite(food,tamagochi);
        return (!food.IsFeeder || food.SingleUse) && (!food.IsSpecial || favorite) && food.HasFruitOnGround &&
            (tamagochi.FindsFood ? tamagochi.Fullness<76 : tamagochi.Fullness<45 && !food.IsHeartFruit) &&
            actor.Position.DistanceTo(food.FruitPosition)<(favorite ? 12 : 8);
    }

    private bool Available(CharacterBody3D actor,PetState tamagochi) =>
        GodotObject.IsInstanceValid(toy) ? toy!.Available(actor,tamagochi) :
        GodotObject.IsInstanceValid(fruit) && (tree ? fruit!.CanShake : FoodAvailable(fruit!,actor,tamagochi));

    private void Finish(Node3D art,TamagochiActionOutcome result=TamagochiActionOutcome.Cancelled,string reason="Item activity interrupted")
    {
        meal.ReleaseGrip();
        individual?.End(action,result,reason);
        action=null;
        if(thinkingPet!=null)
        {
            TamagochiDecisionEngine.CancelThought(thinkingPet,this,
                string.IsNullOrEmpty(LastFailureReason) ? "Item activity ended" : LastFailureReason);
            TamagochiThought.Clear(art,thinkingPet,this);
        }
        thinkingPet=null;
        ReservedTarget=null;
        startedPlayback=null;
        rising.Cancel();
        approach.ClearRoute("item action ended");
        if (stage is Stage.Meal or Stage.Shake) ImportedTamagochi.PauseAfterAction(art);
        delay=favorite ? 5 : 11;
        Next(Stage.Idle);
        toy=null;
        fruit=null;
        mealGiver=null;
        tree=favorite=false;
        Orb(art)?.SetMealUpset(false);
        Orb(art)?.SetMealHappy(false);

    }

    private void Next(Stage next) { stage=next; elapsed=0;if(next!=Stage.Idle)PublishPhase(); }

    private static EmotionOrb? Orb(Node3D art) => art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb);

    private static void Face(CharacterBody3D actor,Vector3 direction)
    {
        if (direction.LengthSquared()>.001f)
            actor.Rotation=new(0,Mathf.Atan2(direction.X,direction.Z),0);
    }
}
