using System.Collections.Generic;
using System;
using System.Linq;
using Godot;

namespace Mori;

internal sealed class ChaoInterests
{
    internal ResourceReservation? ReservedTarget { get; set; }
    private ResourceReservation? startedPlayback;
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
    private readonly ChaoRising rising=new();
    private readonly ChaoWander approach=new();
    internal void ContinueGivenMeal(FruitTree food,FruitMeal progress)
    {
        fruit=food; toy=null; tree=false; stage=Stage.Meal; elapsed=0; meal=progress; mealGiver=PetState.CurrentHero;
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
    internal ChaoActivity Category=>toy!=null ? ChaoActivity.Play : ChaoActivity.Eat;
    internal ActivityInterruptibility Interruptibility=>rising.Active || stage is Stage.Meal or Stage.Play or Stage.Shake ? ActivityInterruptibility.Atomic : stage==Stage.Idea ? ActivityInterruptibility.ShortSafe : ActivityInterruptibility.LongOptional;
    internal string LastFailureReason { get; private set; }="";
    internal bool BeginSelected(ChaoActivity category,CharacterBody3D actor,PetState state,IEnumerable<FruitTree> fruits,IEnumerable<ToyCar> toys,System.Func<Node3D,bool> usable)
    {
        if(Busy)return false;LastFailureReason="";delay=0;Choose(actor,state,fruits,toys,category,usable);return Busy;
    }
    internal static int CountTargets(ChaoActivity category,CharacterBody3D actor,PetState state,IEnumerable<FruitTree> fruits,IEnumerable<ToyCar> toys,System.Func<Node3D,bool> usable)=>
        category==ChaoActivity.Play ? toys.Count(t=>t.Available(actor,state) && usable(t)) : fruits.Count(f=>(FoodAvailable(f,actor,state) || CanShake(f,actor,state)) && usable(f));
    private static bool CanShake(FruitTree food,CharacterBody3D actor,PetState chao)=>
        (!food.IsSpecial || IsFavorite(food,chao)) && !FoodAvailable(food,actor,chao) && chao.PowerAbility>=100 && chao.Fullness<72 && food.CanShake && actor.Position.DistanceTo(food.Position)<7;

    public FruitTree? TakeMeal(Node3D art,PetState chao)
    {
        if (!HasMeal) return null;
        var taken=fruit;
        chao.ChangeRelationship(-.65f);
        Finish(art);
        return taken;
    }

    public bool InterruptMeal(CharacterBody3D actor,Node3D art)
    {
        if (!HasMeal || fruit==null) return false;
        var at=actor.Position+actor.Basis.Z*.55f;
        var floor=actor.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.5f,at-Vector3.Up,1));
        fruit.Place((floor.Count>0 ? (Vector3)floor["position"] : at)+Vector3.Up*.18f);
        Finish(art); return true;
    }

    public void Cancel(CharacterBody3D actor,Node3D art)
    {
        if (stage==Stage.Idle) return;
        if (HasMeal) fruit?.Release(Vector3.Zero);
        if(stage==Stage.Play && GodotObject.IsInstanceValid(toy) && ReferenceEquals(toy!.PlayReservation,startedPlayback))
            toy.CancelPlay(actor);
        Finish(art);
    }

    public bool Step(CharacterBody3D actor,Node3D art,PetState chao,ChaoMotion motion,float dt,
        bool canStart,IEnumerable<FruitTree> fruits,IEnumerable<ToyCar> toys,out bool changed)
    {
        changed=false;
        if(stage==Stage.Idea)thinkingPet=chao;
        if (rising.Active) { rising.Step(art,dt); ImportedChao.ClearActionPause(art); return true; }
        if (stage==Stage.Idle)
        {
            delay=Mathf.Max(0,delay-dt);
            if (!canStart || delay>0) return false;
            delay=6;
            Choose(actor,chao,fruits,toys);
            if (stage==Stage.Idle) return false;
        }
        elapsed+=dt;
        var orb=Orb(art);
        switch (stage)
        {
            case Stage.Approach:
            case Stage.Idea:
                if (!Available(actor,chao) || elapsed>(ChaoWalkingPace.Crawls(chao.Run) ? 54 : 24)) { LastFailureReason="Target unavailable or approach timed out";Finish(art); return false; }
                Vector3 target=toy?.Position ?? (tree ? fruit!.Position : fruit!.FruitPosition);
                Vector3 offset=target-actor.Position;
                offset.Y=0;
                float reach=tree ? 1.48f : toy?.ApproachReach ?? .51f;
                if (stage==Stage.Approach)
                {
                    if (offset.Length()>reach || motion.Airborne)
                    {
                        bool wet=motion.IsSwimmingAt(actor.Position);
                        var destination=target-offset.Normalized()*Mathf.Max(.05f,reach-.23f);
                        destination.Y=actor.Position.Y;
                        var exit=motion.RouteOffUpperPlatform(actor.Position,destination);
                        bool ground=!wet && !motion.Airborne && exit==destination;
                        var aim=ground ? approach.Next(actor,destination,.22f,arrivalRadius:.09f) : exit;
                        var toward=aim-actor.Position;toward.Y=0;
                        if(ground)toward=approach.Steer(actor,toward,dt);
                        else if(approach.CurrentGoal.HasValue)approach.ClearRoute("special item approach");
                        bool moving=motion.Step(actor,ChaoMotion.AvoidNeighbors(actor,toward),chao,false,wet,dt,true,out _);
                        if(ground && approach.Track(actor,aim,true,dt,ChaoWalkingPace.Evaluate(chao.Run,chao.RunAbility,false),.09f)==WanderStatus.Failed)
                        {LastFailureReason="Item approach blocked";Finish(art);return true;}
                        gait+=dt*Mathf.Clamp(motion.GroundSpeed*9,4,19);
                        ImportedChao.MovePose(art,gait,moving,wet,ChaoTraversalProfile.CanSwim(chao),motion.Sprinting,motion.Airborne,motion.Flying);
                        return true;
                    }
                    approach.ClearRoute("within interaction distance");
                    Face(actor,offset);
                    Next(Stage.Idea);
                    thinkingPet=chao;
                    float familiarity=toy==null && !tree ? 1 : .35f;
                    float experience=0;
                    if(toy!=null)
                    {
                        if(chao.LearnedPreferences.ToyPreferences.TryGetValue(toy.PreferenceId,out var entry))
                            familiarity=Mathf.Clamp(.55f+.13f*entry.ExperienceCount,0,1);
                        experience=chao.LearnedPreferences.EffectiveBias(LearnedItemGroup.Toy,
                            toy.PreferenceId,chao.History.Seconds);
                    }
                    if(toy?.IsBeachBall!=true) // The ball session considers the variant once.
                        ChaoDecisionEngine.BeginThought(chao,this,ChaoDecisionEngine.Deliberate(chao,new(
                            toy?.PreferenceId ?? fruit!.Kind,"Consider garden item",1-familiarity,familiarity,
                            experience,tree ? .4f : .15f,.10f,1)));
                    if (art.Basis.Y.Normalized().Dot(Vector3.Up)<.8f) { rising.Begin(art); return true; }
                    ImportedChao.StandForAction(art);
                }
                if (offset.Length()>reach+.20f || motion.IsSwimmingAt(actor.Position))
                {
                    ChaoDecisionEngine.CancelThought(chao,this,"Item moved out of reach");
                    ChaoThought.Clear(art,chao,this);
                    Next(Stage.Approach);
                    return true;
                }
                if (toy?.IsBeachBall!=true && !ChaoDecisionEngine.AdvanceThought(chao,this,dt))
                {
                    ChaoThought.Present(art,chao,this);
                    return true;
                }
                ChaoThought.Clear(art,chao,this);
                Face(actor,offset);
                ImportedChao.MovePose(art,0,false,false,false,false,false,false);
                if (toy!=null)
                {
                    if (!toy.BeginReservedPlay(actor,chao,ReservedTarget)) { Finish(art); return false; }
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
                    meal.Begin(fruit,chao,target);
                    Next(Stage.Meal);
                }
                return true;
            case Stage.Play:
                if (GodotObject.IsInstanceValid(toy) && toy!.PlayedBy(actor) && ReferenceEquals(toy.PlayReservation,startedPlayback))
                    return true;
                Finish(art);
                return false;
            case Stage.Shake:
                if (elapsed<FruitTree.ShakeDuration)
                {
                    ImportedChao.ReceivePose(art,.82f+.13f*Mathf.Sin(elapsed*22));
                    return true;
                }
                Finish(art);
                return false;
            case Stage.Meal:
                var mouth=actor.Position+new Vector3(0,.225f,.135f).Rotated(Vector3.Up,actor.Rotation.Y);
                int previousBites=fruit!.Bites;
                meal.Advance(dt,fruit!,chao,art,mouth);
                if (mealGiver!=null && fruit.Bites>previousBites) chao.ChangeRelationship(.12f*(fruit.Bites-previousBites),mealGiver);
                if (!meal.Rejected && fruit!.Bites<FruitTree.BiteCount) return true;
                if (meal.Rejected) meal.ThrowBehind(fruit!,actor,art);
                else fruit!.Regrow();
                Finish(art);
                changed=true;
                return true;
            default:
                return false;
        }
    }

    private sealed record ItemCandidate(Node3D Node,ChaoOptionScore Row,bool Favorite,bool Shake=false);

    private void Choose(CharacterBody3D actor,PetState chao,IEnumerable<FruitTree> fruits,IEnumerable<ToyCar> toys,ChaoActivity? category=null,System.Func<Node3D,bool>? usable=null)
    {
        var targets=new List<ItemCandidate>();
        var foods=new List<ItemCandidate>();
        const float scale=1f/512;
        void Add(List<ItemCandidate> list,Node3D node,ChaoActivity action,string id,bool available,bool preferred,
            float motivation,float distance,float family,float learned,bool shake=false)
        {
            float baseWeight=family/(1+distance*.19f);
            float preferredWeight=baseWeight*(preferred ? 2.15f : 1);
            float motivated=motivation*preferredWeight;
            var option=new ChaoOption(action.ToString(),$"{id}/{node.Name}",
                available ? ChaoFeasibility.Routine : ChaoFeasibility.Unavailable,
                available ? "Usable, reachable and free" : "Unavailable, reserved or wrong activity",0,Effort:distance);
            var factors=category==null
                ? new ChaoDecisionFactors(baseWeight,(motivation-1)*preferredWeight,0,
                    Preference:preferredWeight-baseWeight+motivated*(learned-1))
                : new ChaoDecisionFactors(baseWeight,0,0,Preference:preferredWeight*learned-baseWeight);
            // Scores have one binary scale, so the distance and preference ratios
            // survive the normalization and the squared toy transformation.
            list.Add(new(node,ChaoDecisionEngine.Evaluate(option,ChaoDecisionEngine.Scale(factors,scale)),preferred,shake));
        }
        foreach(var item in toys)
        {
            if(category==ChaoActivity.Eat)break;
            bool available=item.Available(actor,chao) && usable?.Invoke(item)!=false && chao.Fun<100;
            Add(targets,item,ChaoActivity.Play,item.PreferenceId,available,item.IsFavorite(chao),
                100-chao.Fun,actor.Position.DistanceTo(item.Position),
                ChaoToyAutonomy.TargetMultiplier(chao,item.IsInstrument,item.IsBeachBall),
                chao.LearnedPreferences.Multiplier(LearnedItemGroup.Toy,item.PreferenceId,chao.History.Seconds));
        }
        float high=targets.Select(t=>t.Row.FinalScore).DefaultIfEmpty(0).Max();
        var close=targets.Where(t=>t.Row.FinalScore>0 && t.Row.FinalScore>=high*.45f).ToArray();
        int instruments=Math.Max(1,close.Count(t=>t.Node is ToyCar { IsInstrument:true }));
        float Weight(ItemCandidate t)=>t.Row.FinalScore*t.Row.FinalScore/(t.Node is ToyCar {IsInstrument:true} ? instruments : 1);
        var selected=ChaoDecisionEngine.PickRelative(close,t=>Weight(t),ChaoToyAutonomy.For(chao).Random.NextDouble,
            close.Sum(Weight),inclusive:true);
        foreach(var food in fruits)
        {
            if(category==ChaoActivity.Play)break;
            bool loose=FoodAvailable(food,actor,chao),canShake=CanShake(food,actor,chao);
            bool available=(loose || canShake) && usable?.Invoke(food)!=false;
            Add(foods,food,ChaoActivity.Eat,food.Kind,available,IsFavorite(food,chao),
                100-chao.Fullness,actor.Position.DistanceTo(loose ? food.FruitPosition : food.Position),loose ? 1.15f : .74f,
                chao.LearnedPreferences.Multiplier(LearnedItemGroup.Fruit,food.Kind,chao.History.Seconds),canShake);
        }
        foreach(var food in foods)
            if(food.Row.FinalScore>(selected?.Row.FinalScore ?? 0))selected=food;
        if(selected==null)return;
        toy=selected.Node as ToyCar;fruit=selected.Node as FruitTree;favorite=selected.Favorite;tree=selected.Shake;
        var weights=new Dictionary<string,float>();
        foreach(var candidate in targets)
            weights[candidate.Row.Option.TargetId!]=candidate.Row.FinalScore>0 && candidate.Row.FinalScore>=high*.45f
                ? Weight(candidate) : 0;
        chao.RecordGardenDecision(GardenDecisionStage.Item,new("Garden item target",
            new(selected.Row.Option,selected.Node is ToyCar ? "Weighted draw among close toys" : "Highest fruit score"),
            Array.AsReadOnly(targets.Concat(foods).Select(t=>t.Row).ToArray()),
            Measure:"Toy draw weight or maximum fruit score",UsedWeights:new System.Collections.ObjectModel.ReadOnlyDictionary<string,float>(weights)));
        Next(Stage.Approach);
    }

    private static bool IsFavorite(FruitTree fruit,PetState chao) =>
        chao.FavoriteFruit==fruit.Kind;

    private static bool FoodAvailable(FruitTree food,CharacterBody3D actor,PetState chao)
    {
        bool favorite=IsFavorite(food,chao);
        return (!food.IsFeeder || food.SingleUse) && (!food.IsSpecial || favorite) && food.HasFruitOnGround &&
            (chao.FindsFood ? chao.Fullness<76 : chao.Fullness<45 && !food.IsHeartFruit) &&
            actor.Position.DistanceTo(food.FruitPosition)<(favorite ? 12 : 8);
    }

    private bool Available(CharacterBody3D actor,PetState chao) =>
        GodotObject.IsInstanceValid(toy) ? toy!.Available(actor,chao) :
        GodotObject.IsInstanceValid(fruit) && (tree ? fruit!.CanShake : FoodAvailable(fruit!,actor,chao));

    private void Finish(Node3D art)
    {
        if(thinkingPet!=null)
        {
            ChaoDecisionEngine.CancelThought(thinkingPet,this,
                string.IsNullOrEmpty(LastFailureReason) ? "Item activity ended" : LastFailureReason);
            ChaoThought.Clear(art,thinkingPet,this);
        }
        thinkingPet=null;
        ReservedTarget=null;
        startedPlayback=null;
        rising.Cancel();
        approach.ClearRoute("item action ended");
        if (stage is Stage.Meal or Stage.Shake) ImportedChao.PauseAfterAction(art);
        delay=favorite ? 5 : 11;
        Next(Stage.Idle);
        toy=null;
        fruit=null;
        mealGiver=null;
        tree=favorite=false;
        Orb(art)?.SetMealUpset(false);
        Orb(art)?.SetMealHappy(false);

    }

    private void Next(Stage next) { stage=next; elapsed=0; }

    private static EmotionOrb? Orb(Node3D art) => art.GetNodeOrNull<EmotionOrb>("MoodOrb");

    private static void Face(CharacterBody3D actor,Vector3 direction)
    {
        if (direction.LengthSquared()>.001f)
            actor.Rotation=new(0,Mathf.Atan2(direction.X,direction.Z),0);
    }
}
