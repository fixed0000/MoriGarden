using System;

namespace Mori;

// Game rules independent of graphics and input.
public sealed partial class PetState
{
    public GardenSaveLocation? ManualLocation { get; set; }
    public ExpeditionProgress Expedition { get; set; }=new();
    public int Version { get; set; } = 1;
    public string Name { get; set; } = "Mori";
    public float Fullness { get; set; } = 72;
    public float Joy { get; set; } = 65;
    public float Energy { get; set; } = 90;
    public System.Collections.Generic.List<TamagochiRelationship> SocialLinks { get; set; } = new();

    public TamagochiRelationship? SocialLink(string first,string second,bool create=false)
    {
        if (first==second) return null;
        var link=SocialLinks.Find(entry=>entry.Matches(first,second));
        if (link==null && create)
        {
            link=new TamagochiRelationship { First=first, Second=second };
            SocialLinks.Add(link);
        }
        return link;
    }

    public int Care { get; set; }
    public int Agility { get; set; }
    // The player's star balance (shop and stadium). It lives on the profile's root state only.
    public int Stars { get; set; }
    // Highest balance the Tamagochi Editor may set: far below int.MaxValue, so stadium rewards never overflow.
    public const int MaxStars=999_999_999;
    public TamagochiMemory History { get; set; }=new();
    public TamagochiAthletics Athletics { get; set; }=new();
    public StadiumProgress Stadium { get; set; }=new();
    public WildlifeProgress Wildlife { get; set; }=new();
    // G.3A: what this Tamagochi learned at the Tamagochi Academy (lesson id -> level, see TamagochiLessonCatalog).
    public System.Collections.Generic.Dictionary<string,int> Skills { get; set; }=new();
    // G.3A: the school itself (lessons in progress, its active clock); used on the profile owner only.
    public AcademyState Academy { get; set; }=new();
    // G.3B: the one saved health record of this Tamagochi (illness, its timing, the last treatment).
    public TamagochiHealthState? Health { get; set; }
    // G.5: this Tamagochi's album of finished drawings (compact records; the pictures are rebuilt from them).
    public System.Collections.Generic.List<TamagochiDrawingRecord> Drawings { get; set; }=new();
    public int BagFruit { get; set; }
    public System.Collections.Generic.Dictionary<string,int> SpecialFruitBag { get; set; } = new();
    public System.Collections.Generic.Dictionary<string,int> SeedBag { get; set; } = new();
    public System.Collections.Generic.List<GardenTreeState>? GardenTrees { get; set; }
    public System.Collections.Generic.List<GardenEggShellState> GardenEggShells { get; set; } = new();
    public int BagHeartFruit { get; set; }
    public float CourtshipReadiness { get; set; }
    // G.2A: true from the moment the flowers appear until the readiness is spent (egg) or decays to 0
    // (TamagochiPhysiology.BloomDecayPerSecond). The same CourtshipReadiness scale is the remaining period.
    public bool CourtshipBlooming { get; set; }
    // Legacy (before G.2A): seconds left of a bloom. Read once by Normalize and migrated.
    public float BloomRemaining { get; set; }
    public System.Collections.Generic.List<GardenEggState> GardenEggs { get; set; } = new()
    {
        new GardenEggState { Color="White", X=-2, Z=6 }
    };
    public int BestScore { get; set; }
    public double GardenSeconds { get; set; }
    // From this number the weather of every day is made (WeatherPlan); 0 = not drawn yet.
    public int WeatherSeed { get; set; }
    public double AgeSeconds { get; set; }
    public const int SecondsPerTamagochiYear = 192 * 60;
    public int AgeYears => (int)Math.Min(int.MaxValue,AgeSeconds/SecondsPerTamagochiYear);
    public bool LikesToyCars { get; set; } = true;
    public string FavoriteToy { get; set; } = "";
    // The first Tamagochi only: a random mark for looks given at birth (its id is "main" in every save; the others
    // have ids of their own). Given once, when a save without one is opened.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? BirthMark { get; set; }
    public string FavoriteFruit { get; set; } = FruitKinds.NewFavorite();
    public string FavoriteInstrument { get; set; } = "Flute";

    public string PreferredToy => string.IsNullOrEmpty(FavoriteToy) ? (LikesToyCars ? "Toy Car" : "Rattle") : FavoriteToy;
    public bool EnjoysToyCars => LikesToyCars || FavoriteToy=="Toy Car";
    public float Fun { get; set; } = 65;
    public int Sociability { get; set; } = 50;
    public int ActivityPreference { get; set; } = 3;
    public bool Clumsy { get; set; }
    public bool Dexterous { get; set; }
    public static float BallMissChance(PetState p) => Math.Clamp(.12f+(p.Clumsy ? .40f : 0)+(3-p.ActivityPreference)*.065f-(p.Dexterous ? .09f : 0),.025f,.85f);
    public int Manners { get; set; } = 50;
    public int Aggressiveness { get; set; }
    public int Initiative { get; set; }
    public bool FindsFood => IntelligenceAbility>=80 && Initiative>=65;

    public bool IsEgg { get; set; }
    public float EggSeconds { get; set; }
    public float ChildSeconds { get; set; }
    public float CocoonSeconds { get; set; }
    // Active garden time; food contributes equivalent development time.
    public const float FirstEvolutionSeconds=3*60*60;
    public const float SecondEvolutionSeconds=12*60*60;
    public const float FullSecondEvolutionSeconds=14.5f*60*60;
    public float AdultSeconds { get; set; }
    public float EvolutionFoodSeconds { get; set; }
    public float SecondEvolutionProgress => grown!=Adult || IsEgg ? 0 : Math.Clamp((AdultSeconds+EvolutionFoodSeconds)/SecondEvolutionSeconds,0,1.2f);
    public string? RecentAnimalSkill { get; set; }

    public bool InCocoon => CocoonSeconds > 0;
    public bool CanAct => !IsEgg && !InCocoon;
    public string LifeStage => IsEgg ? "Egg" : InCocoon ? "Cocoon" : grown==Child ? "Child" : grown==Chaos ? "Chaos" : SecondEvolutionProgress>=1 ? "Second evolution" : "Adult";

    // U.9.1b: checks may pass a seeded source; the game keeps Random.Shared (random==null).
    public static PetState NewEgg(Random? random=null)
    {
        var pet=new PetState { IsEgg=true,EggSeconds=28 };
        if(random!=null)pet.FavoriteFruit=FruitKinds.NewFavorite(random);
        pet.InitializeFreshStatistics(random);pet.InitializeFreshPersonality(random);return pet;
    }

    public bool Hatch()
    {
        if (!IsEgg) return false;
        IsEgg = false;
        EggSeconds = 0;
        return true;
    }

    public bool AdvanceLife(float seconds)
    {
        if(!float.IsFinite(seconds) || seconds<0)throw new ArgumentException("Invalid life interval");
        if(seconds==0)return false;
        if (IsEgg)
        {
            EggSeconds = Math.Max(0,EggSeconds-seconds);
            return EggSeconds == 0 && Hatch();
        }
        if (InCocoon)
        {
            CocoonSeconds = Math.Max(0,CocoonSeconds-seconds);
            return CocoonSeconds == 0 && (ChaosCocoon ? EmergeChaos() : Evolve());
        }
        if(grown==Chaos)return false;
        if (grown!=Child)
        {
            if(BeginChaosCocoon(ChaosEvolutionSource.Natural))return true;
            bool developed=SecondEvolutionProgress>=1;
            AdultSeconds=Math.Min(FullSecondEvolutionSeconds,AdultSeconds+seconds);
            return !developed && SecondEvolutionProgress>=1;
        }
        ChildSeconds = Math.Min(FirstEvolutionSeconds,ChildSeconds+seconds);
        if (ChildSeconds+EvolutionFoodSeconds < FirstEvolutionSeconds) return false;
        return BeginGrowingCocoon();
    }

    public int Growth => Math.Min(100, Care * 10 + Agility * 10);

    // Direct application of the shared physiology without a simulation context (unit checks and the
    // tiny prototype). Every game context steps TamagochiPhysiology.Step(context, seconds) instead.
    public void Tick(float seconds, bool sleeping)
        => Physiology.Apply(seconds,sleeping ? TamagochiPhysiologicalState.Sleeping : TamagochiPhysiologicalState.Awake);

    public bool Feed()
    {
        if (!CanAct || Fullness >= 100) return false;
        Fullness = Math.Min(100, Fullness + 24);
        Care++;
        ChangeBond(1,GameContext.ActiveCharacter);
        TrainProgress("Stamina",40);
        ObserveEvent(TamagochiStateEvent.MealFinished,"feeding");
        return true;
    }

    // Only a meal from somebody's hands ties the Pet to them; fruit it finds itself is just food.
    public void FeedBite(bool last,string kind="Garden Fruit",string? giver=null)
    {
        if(!CanAct)return;
        EvolutionFoodSeconds+=grown==Child ? 52.5f : 54f;
        Fullness=Math.Min(100,Fullness+6);
        TrainProgress("Stamina",FruitTraining.Progress(kind,last));
        ObserveEvent(last ? TamagochiStateEvent.MealFinished : TamagochiStateEvent.FoodBite,"food-"+kind);
        if (!last) return;
        Care++;
        if(giver!=null)ChangeBond(1,giver);
    }

    // A wary Pet puts up with being stroked: it mends a little, but it is no treat yet.
    public void Pet(string? character=null)
    {
        if (!CanAct) return;
        character??=GameContext.ActiveCharacter;
        bool wary=WaryOf(character);
        ChangeRelationship(.38f,character);
        Joy = Math.Min(100, Joy + (wary ? 2 : 12));
        if(!wary)ChangeBond(1,character);
        Care++;
    }

    public void TrainWithAnimal(string skill)
    {
        if (!CanAct) return;
        TrainWithSpecies(skill switch { "Swim"=>"penguin","Fly"=>"songbird","Run"=>"rabbit","Power"=>"bear-cub",_=>throw new ArgumentException("Unknown animal skill") });
    }

    public void CompleteRace(int score)
    {
        score = Math.Clamp(score, 0, 8);
        Stars += score;
        TrainProgress("Run",score);
        BestScore = Math.Max(BestScore, score);
        Agility += score >= 6 ? 3 : score >= 3 ? 2 : score > 0 ? 1 : 0;
        Joy = Math.Min(100, Joy + score * 2);
        SpendEnergy(10,"race result");
    }

    public static string RankGift(string specialization)=>specialization is "Swim" or "Fly" or "Run" or "Power" ? specialization : "Stamina";
    public bool Evolve()
    {
        if (IsEgg || InCocoon || grown!=Child || Growth<100 && ChildSeconds<FirstEvolutionSeconds) return false;
        EnsureStatistics();
        // The cocoon looks back at everything the child practised; from here on the specialization never changes.
        specialization=DominantAbility;grown=Adult;SettleLook();
        AdultSeconds=0;EvolutionFoodSeconds=0;
        // One rank up in what it has become good at, once in a life, and with it the gene that shows.
        string gift=RankGift(specialization);if(Genome is not {Raised.Length:>0}){Statistics!.Promote(gift);Genome?.Raise(gift);}
        return true;
    }

    public void EnsureFavoriteFruit()
    {
        if (!FruitKinds.IsSpecial(FavoriteFruit)) FavoriteFruit=FruitKinds.NewFavorite();
    }

    public int FruitCount(string kind) => kind==FruitKinds.Garden ? BagFruit : kind==FruitKinds.Heart ? BagHeartFruit :
        SpecialFruitBag.TryGetValue(kind,out int count) ? count : 0;

    public void AddFruit(string kind,int amount)
    {
        if (kind==FruitKinds.Garden) BagFruit=Math.Clamp(BagFruit+amount,0,12);
        else if (kind==FruitKinds.Heart) BagHeartFruit=Math.Clamp(BagHeartFruit+amount,0,12);
        else if (FruitKinds.CanBag(kind)) SpecialFruitBag[kind]=Math.Clamp(FruitCount(kind)+amount,0,12);
    }

    public int SeedCount(string kind) => SeedBag.TryGetValue(kind,out int count) ? count : 0;

    public void Validate()
    {
        EnsurePersonalityTree();ValidateLearnedPreferences();ValidateActivityHabits();
        if(!float.IsFinite(SocialNeed) || SocialNeed is <0 or >100)throw new ArgumentException("SocialNeed must be between 0 and 100.");
        Expedition??=new(); Expedition.Validate();
        if (Version != 1 || !float.IsFinite(Fullness) || !float.IsFinite(Joy) || !float.IsFinite(Energy)
            || !double.IsFinite(AgeSeconds) || AgeSeconds<0 || !double.IsFinite(GardenSeconds) || GardenSeconds<0 || !float.IsFinite(Fun)
            || Care < 0 || Agility < 0 || Care > 100000 || Agility > 100000 || Stars < 0
            || BestScore < 0 || BestScore > 8)
            throw new ArgumentException("Unsupported or corrupt save");
        if (!float.IsFinite(EggSeconds) || !float.IsFinite(ChildSeconds) || !float.IsFinite(CocoonSeconds)
            || EggSeconds < 0 || ChildSeconds < 0 || CocoonSeconds < 0
            || grown!=Child && (IsEgg || InCocoon && !(ChaosCocoon && grown==Adult)) || (IsEgg && InCocoon)
            || RecentAnimalSkill is not (null or "Swim" or "Fly" or "Run" or "Power"))
            throw new ArgumentException("Unsupported or corrupt life stage");
        ValidateEvolution();
        Name = string.IsNullOrWhiteSpace(Name) ? "Mori" : Name.Trim();
        if (Name.Length>18) Name=Name[..18];
        FavoriteToy=FavoriteToy is "Toy Car" or "Rattle" or "Beach Ball" or "Building Blocks" ? FavoriteToy : "";
        EnsureFavoriteFruit();
        FavoriteInstrument=FavoriteInstrument is "None" or "Drums" or "Electric Guitar" or "Synthesizer" ? FavoriteInstrument : "Flute";
        ActivityPreference=Math.Clamp(ActivityPreference,1,5);
        if (!float.IsFinite(AdultSeconds) || AdultSeconds<0 || !float.IsFinite(EvolutionFoodSeconds) || EvolutionFoodSeconds<0) throw new ArgumentException("Invalid evolution time");
        History ??=new();History.Validate();
        ValidateSpecialMarks();
        Athletics ??=new();Athletics.Validate();Stadium ??=new();Stadium.Validate();
        Wildlife ??=new();Wildlife.Validate();
        SpecialFruitBag ??= new();
        SeedBag ??= new();
        foreach (var key in new System.Collections.Generic.List<string>(SpecialFruitBag.Keys))
        {
            if (!FruitKinds.CanBag(key)) SpecialFruitBag.Remove(key);
            else SpecialFruitBag[key]=Math.Clamp(SpecialFruitBag[key],0,12);
        }
        foreach (var key in new System.Collections.Generic.List<string>(SeedBag.Keys))
        {
            if (!GardenPlants.Known(key)) SeedBag.Remove(key);
            else SeedBag[key]=Math.Clamp(SeedBag[key],0,12);
        }
        if (GardenTrees!=null && (GardenTrees.Count>129 || GardenTrees.Exists(tree=>tree==null ||
            !GardenPlants.Known(tree.FruitKind) || !float.IsFinite(tree.X) || !float.IsFinite(tree.Y) || !float.IsFinite(tree.Z) ||
            !float.IsFinite(tree.GrowthSeconds) || tree.GrowthSeconds<0)))
            throw new ArgumentException("Unsupported garden tree layout");
        if (GardenTrees!=null)
        {
            var plantIds=new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            var plots=new System.Collections.Generic.HashSet<(string,float,float)>();
            GardenTrees.RemoveAll(tree=>
            {
                tree.Area=tree.Area==WorldCatalog.Isle ? tree.Area : GardenPlants.MainGarden;
                if(string.IsNullOrWhiteSpace(tree.Id))tree.Id=GardenPlants.LegacyId(tree);
                return !plantIds.Add(tree.Id) || !plots.Add((tree.Area,tree.X,tree.Z));
            });
            foreach(var tree in GardenTrees)
            {
                tree.GrowthSeconds=Math.Min(tree.GrowthSeconds,tree.Species.Growth);
                tree.Moisture=float.IsFinite(tree.Moisture) ? Math.Clamp(tree.Moisture,0,1) : .7f;
                if(tree.Species.Flower)tree.Fruits=null;
            }
        }
        if (GardenTrees!=null)
            foreach (var tree in GardenTrees)
                if (tree.Fruits!=null && (tree.Fruits.Length>3 ||
                    Array.Exists(tree.Fruits,fruit=>fruit==null || !float.IsFinite(fruit.Growth) ||
                        fruit.Bites<0 || fruit.Bites>4 ||
                        fruit.X.HasValue && !float.IsFinite(fruit.X.Value) ||
                        fruit.Y.HasValue && !float.IsFinite(fruit.Y.Value) ||
                        fruit.Z.HasValue && !float.IsFinite(fruit.Z.Value))))
                    throw new ArgumentException("Unsupported garden tree fruit state");
        BagFruit = Math.Clamp(BagFruit,0,12);
        CheckWear();foreach(var egg in GardenEggs ?? new())egg?.Tamagochi?.CheckWear();
        BagHeartFruit=Math.Clamp(BagHeartFruit,0,12);
        CourtshipReadiness=float.IsFinite(CourtshipReadiness) ? Math.Clamp(CourtshipReadiness,0,100) : 0;
        BloomRemaining=float.IsFinite(BloomRemaining) ? Math.Clamp(BloomRemaining,0,TamagochiPhysiology.BloomSeconds) : 0;
        // G.2A migration: an old save in the middle of a bloom keeps its remaining period on the one scale.
        if(BloomRemaining>0)
        {
            if(CourtshipReadiness>=100){CourtshipBlooming=true;CourtshipReadiness=BloomRemaining/TamagochiPhysiology.BloomSeconds*100;}
            BloomRemaining=0;
        }
        if(CourtshipBlooming && (CourtshipReadiness<=0 || IsEgg || InCocoon))CourtshipBlooming=false;
        SocialLinks ??= new();
        var known=new System.Collections.Generic.HashSet<(string,string)>();
        SocialLinks.RemoveAll(link=>link==null || string.IsNullOrWhiteSpace(link.First) ||
            string.IsNullOrWhiteSpace(link.Second) || link.First==link.Second ||
            !known.Add(string.CompareOrdinal(link.First,link.Second)<0 ? (link.First,link.Second) : (link.Second,link.First)));
        foreach (var link in SocialLinks)
        {
            link.Score=Math.Clamp(link.Score,-100,100);
            if (link.ReverseScore is int reverse) link.ReverseScore=Math.Clamp(reverse,-100,100);
            link.Introduced|=link.Met;
            link.Grievance=TamagochiGrievance.Checked(link.Grievance,GardenSeconds);
        }
        ValidateCharacters();
        GardenEggShellState.Validate(GardenEggShells);
        GardenEggs ??= new();
        if (GardenEggs.Count>12 || GardenEggs.Exists(egg=>egg==null || !float.IsFinite(egg.X) || !float.IsFinite(egg.Y) || !float.IsFinite(egg.Z)))
            throw new ArgumentException("Unsupported garden egg data");
        GardenTamagochiSlots.Capture(this);
        foreach (var egg in GardenEggs)
            if(egg.Tamagochi is {} resident){resident.ValidateEvolution();resident.EnsureFavoriteFruit();resident.History ??=new();resident.History.Validate();resident.Athletics ??=new();resident.Athletics.Validate();TamagochiAcademy.ValidateSkills(resident);TamagochiAlbum.Validate(resident);TamagochiHealth.Validate(resident,"resident|"+egg.Id);}
        Stadium.Collect(this);
        TamagochiAcademy.ValidateSkills(this);
        TamagochiAlbum.Validate(this);
        TamagochiHealth.Validate(this,"main|"+TamagochiHealth.Identity(this));
        Academy ??=new();Academy.Validate(this);
        EnsureStatisticsTree();
        Sociability=Math.Clamp(Sociability,0,100);
        Manners = Math.Clamp(Manners,0,100);
        Kindness = Math.Clamp(Kindness,-100,100);
        Aggressiveness = Math.Clamp(Aggressiveness,-100,100);
        Curiosity = Math.Clamp(Curiosity,-100,100);
        Initiative = Math.Clamp(Initiative,0,990);
        Fullness = Math.Clamp(Fullness, 0, 100);
        Joy = Math.Clamp(Joy, 0, 100);
        Energy = Math.Clamp(Energy, 0, 100);
        Fun = Math.Clamp(Fun,0,100);
    }
}

public sealed class GardenEggState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Slot { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string[]? ParentIds { get; set; }
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Color { get; set; } = "White";
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public bool Hatched { get; set; }
    // The area it lives in when that is not the first garden (the marble island).
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Home { get; set; }
    public PetState? Tamagochi { get; set; }
}


public sealed record GardenSaveLocation(int Zone,int MoriZone,float PlayerX,float PlayerY,float PlayerZ,
    float MoriX,float MoriY,float MoriZ,GardenFruitSave[]? Trees=null,string? AreaId=null);

public sealed record GardenFruitSave(float X,float Z,GardenFruitSlotSave[] Slots);
public sealed record GardenFruitSlotSave(float Growth,int Bites,float? X,float? Y,float? Z);


public sealed class TamagochiRelationship
{
    public string First { get; set; } = "";
    public string Second { get; set; } = "";
    public int Score { get; set; }
    public int? ReverseScore { get; set; }
    public int ScoreFrom(string id) => id==Second ? ReverseScore ?? Score : Score;
    public void SetScoreFrom(string id,int score)
    {
        score=Math.Clamp(score,-100,100);
        if (id==Second) ReverseScore=score;
        else { ReverseScore ??= Score; Score=score; }
    }
    public bool Met { get; set; }
    public bool Introduced { get; set; }
    public bool Partner { get; set; }
    // G.8A: a conflict these two have not made up yet. Absent from the file when there is none.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TamagochiGrievance? Grievance { get; set; }

    public bool Matches(string first,string second) =>
        First==first && Second==second || First==second && Second==first;

    public string Status => StatusFrom(First);
    public string StatusFrom(string id) => Partner ? "Partner" : ScoreFrom(id)<=-60 ? "Enemy" : ScoreFrom(id)<=-25 ? "Rival" :
        ScoreFrom(id)>=30 && Met ? "Friend" : Met ? "Acquaintance" : "Stranger";
}


public static class FruitKinds
{
    public const string Garden="Garden Fruit";
    public const string Heart="Heart Fruit";
    public const string Blue="Blue Square Fruit";
    public const string Yellow="Yellow Triangle Fruit";
    public const string Red="Red Round Fruit";
    public const string Green="Green Diamond Fruit";
    public static readonly string[] Special={Blue,Yellow,Red,Green};
    public const string Moonblossom="Moonblossom Fruit";
    public static readonly string[] ShopSeeds={Garden,Blue,Yellow,Red,Green};
    public static readonly string[] Growable={Garden,Blue,Yellow,Red,Green,Moonblossom};
    public static readonly string[] BagKinds={Blue,Yellow,Red,Green,Moonblossom};
    public static bool CanBag(string kind)=>IsSpecial(kind) || kind==Moonblossom;
    public static bool IsSpecial(string kind) => Array.IndexOf(Special,kind)>=0;
    public static bool CanGrow(string kind) => Array.IndexOf(Growable,kind)>=0;
    public static string NewFavorite(Random? random=null) => Special[(random ?? Random.Shared).Next(Special.Length)];
}

public sealed class GardenTreeState
{
    public string Id { get; set; } = "";
    public string Area { get; set; } = GardenPlants.MainGarden;
    // FruitKind is the original save key. It now identifies any species in the plant catalog.
    public string FruitKind { get; set; } = FruitKinds.Garden;
    public float X { get; set; }
    public float Y { get; set; }
    public float Moisture { get; set; } = .7f;
    public bool PlayerPlanted { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public GardenPlantSpecies Species => GardenPlants.Get(FruitKind);
    [System.Text.Json.Serialization.JsonIgnore] public float Progress => Math.Clamp(GrowthSeconds/Species.Growth,0,1);
    [System.Text.Json.Serialization.JsonIgnore] public int Stage => Species.Stage(Progress);
    public float Z { get; set; }
    public float GrowthSeconds { get; set; } = 180;
    public GardenFruitSlotSave[]? Fruits { get; set; }
}
