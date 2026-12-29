using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mori;

// G.3B Tamagochi Health: one source of illness data for every game mode. The saved record is
// PetState.Health (TamagochiHealthState); this class holds the only rules that read or change it: onset
// checks in active game time, natural recovery, diagnosis, treatment, symptom timing and the editor's
// validated changes. An illness is kept apart from every other meter: Hunger/Fullness, Energy, Stamina,
// Joy, emotions, courtship readiness and abilities are never read or written here, and an exhausted or
// sleepy Tamagochi is not ill. Illness never kills, never lowers a stat and never changes the life span.

// One illness kind. The differences between illnesses are configuration (symptom timing, gesture,
// face, texts); storage, onset, diagnosis, symptoms and treatment are shared. Id is a stable save key.
public sealed record IllnessDefinition(string Id,string Title,string Symptom,string Diagnosis,string Treatment,
    TamagochiSymptomGesture Gesture,float SymptomSeconds,float MinInterval,float MaxInterval,float Weight=1);

// The presentation gesture of a symptom (ImportedTamagochi.SymptomPose draws each one).
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TamagochiSymptomGesture { Cough, Sneeze, Scratch, WipeNose, Hiccup, HoldBelly }

public static class TamagochiIllnessCatalog
{
    public const string Cough="cough", Cold="cold", Rash="rash", RunnyNose="runny-nose", Hiccups="hiccups", StomachAche="stomach-ache";
    public static readonly IReadOnlyList<IllnessDefinition> All=new IllnessDefinition[]
    {
        new(Cough,"Cough","Coughs now and then, with small nods of the head and body.",
            "A little cough. The throat is a bit sore.","A spoon of warm honey syrup.",TamagochiSymptomGesture.Cough,1.6f,28,52),
        new(Cold,"Cold","Sneezes and shivers for a moment.",
            "A cold. Sneezing and a little chill.","A warm herbal drop and a cosy rest.",TamagochiSymptomGesture.Sneeze,1.7f,30,58),
        new(Rash,"Rash","Tries to scratch an itchy spot.",
            "A rash. The skin is itchy.","A cooling ointment on the itchy spot.",TamagochiSymptomGesture.Scratch,1.8f,26,48),
        new(RunnyNose,"Runny Nose","Wipes its nose with a paw.",
            "A runny nose.","Nose drops and a soft tissue.",TamagochiSymptomGesture.WipeNose,1.5f,24,46),
        new(Hiccups,"Hiccups","Jumps with short, rhythmic hiccups.",
            "Hiccups.","A sip of water, slowly.",TamagochiSymptomGesture.Hiccup,1.8f,22,44),
        new(StomachAche,"Stomach Ache","Holds its tummy with both paws and frowns.",
            "A stomach ache.","A spoon of mint syrup for the tummy.",TamagochiSymptomGesture.HoldBelly,2.0f,32,60)
    };
    public static IllnessDefinition? Find(string? id)=>All.FirstOrDefault(i=>i.Id==id);
}

// Future factors of the onset chance (weather, cold, heat, long time outdoors, rest conditions, a
// Tamagochi's own traits). G.3B registers none: the system only offers the hook, every factor is 1.
public sealed record TamagochiHealthConditions(bool Raining=false,bool Cold=false,bool Hot=false,double OutdoorSeconds=0,float RestQuality=1)
{
    public static readonly TamagochiHealthConditions Neutral=new();
}
public interface ITamagochiIllnessModifier
{
    string Name { get; }
    // A non-negative multiplier of the base chance.
    double Multiplier(PetState pet,TamagochiHealthConditions conditions);
}

// The random source of onset checks. The default is a pure function of the Tamagochi's health seed and
// the check's number: a check that already ran gives the same answer after a reload (it is never
// re-rolled), and no shared game generator is consumed. Checks pass a controlled source.
public interface ITamagochiHealthRandom
{
    // Uniform [0,1) for this Tamagochi's check number `index` and draw `salt`.
    double Next(TamagochiHealthState health,long index,int salt);
}
public sealed class HashedHealthRandom : ITamagochiHealthRandom
{
    public static readonly HashedHealthRandom Instance=new();
    public double Next(TamagochiHealthState health,long index,int salt)=>TamagochiHealth.Unit(health.Seed,index,salt);
}

// MoriGarden start values. BaseChancePer30Minutes ≈ 1% for a healthy Tamagochi per 30 minutes of eligible
// active game time; the chance is spread over checks every CheckSeconds so it does not depend on the
// frame rate: p(check) = 1 − (1 − base·factors)^(CheckSeconds/1800).
public sealed record TamagochiHealthConfig(double BaseChancePer30Minutes,double CheckSeconds,float MinDuration,float MaxDuration,
    float EditorMinDuration,float EditorMaxDuration,double ProtectionSeconds,IReadOnlyList<ITamagochiIllnessModifier> Modifiers)
{
    public static readonly TamagochiHealthConfig Default=new(.01,300,40*60,120*60,60,240*60,30*60,Array.Empty<ITamagochiIllnessModifier>());
    public double ChancePerCheck(double factor=1)
    {
        double chance=Math.Clamp(BaseChancePer30Minutes*Math.Max(0,factor),0,1);
        return 1-Math.Pow(1-chance,CheckSeconds/1800);
    }
    public TamagochiHealthConfig Checked()
    {
        if(!double.IsFinite(BaseChancePer30Minutes) || BaseChancePer30Minutes is <0 or >1 || !double.IsFinite(CheckSeconds) || CheckSeconds<=0 ||
           !float.IsFinite(MinDuration) || MinDuration<=0 || MaxDuration<MinDuration || EditorMinDuration<=0 || EditorMaxDuration<EditorMinDuration ||
           !double.IsFinite(ProtectionSeconds) || ProtectionSeconds<0)
            throw new ArgumentException("Invalid health configuration.");
        return this;
    }
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TamagochiHealthOutcome { None, Treated, Recovered, EditorCleared }

// The one saved health record of a Tamagochi (PetState.Health). ActiveSeconds is the Tamagochi's own health clock:
// it advances only with the Tamagochi's physiology step (one per simulation step, any context), so a reload,
// a zone change or a pick-up never resets or doubles it. Every other time below is on this clock.
public sealed class TamagochiHealthState
{
    public int Version { get; set; }=1;
    public long Seed { get; set; }
    public double ActiveSeconds { get; set; }
    public double NextCheckAt { get; set; }
    public long Checks { get; set; }
    public string? Illness { get; set; }
    public double IllnessStartedAt { get; set; }
    public float IllnessDuration { get; set; }
    public double LastSymptomAt { get; set; }=-1;
    public double NextSymptomAt { get; set; }
    public long Symptoms { get; set; }
    public double ProtectedUntil { get; set; }
    public string? LastIllness { get; set; }
    public TamagochiHealthOutcome LastOutcome { get; set; }
    public double LastEndedAt { get; set; }=-1;
    public long Examinations { get; set; }
    [JsonIgnore] public bool Ill=>Illness!=null;
    // Runtime only: the symptom gesture being shown right now (set by the autonomy frame's symptom player).
    [JsonIgnore] public string? ShowingSymptom { get; set; }
    [JsonIgnore] public IllnessDefinition? Definition=>TamagochiIllnessCatalog.Find(Illness);
    [JsonIgnore] public double IllFor=>Ill ? Math.Max(0,ActiveSeconds-IllnessStartedAt) : 0;
    [JsonIgnore] public double RemainingIllness=>Ill ? Math.Max(0,IllnessStartedAt+IllnessDuration-ActiveSeconds) : 0;
    [JsonIgnore] public bool Protected=>!Ill && ActiveSeconds<ProtectedUntil;
}

public sealed record TamagochiHealthEvent(string Kind,string Illness,double At);
public sealed record TamagochiDiagnosis(bool Healthy,string? Illness,string Title,string Text);

public static class TamagochiHealth
{
    // ---- Time ----------------------------------------------------------------------------------
    // One step of a Tamagochi's health clock (called only from TamagochiPhysiology.Step, after the step was
    // accepted, so a duplicate or foreign step never advances it). onsetAllowed is false in contexts
    // that must not start an illness (a race, a karate bout): their due checks pass without a roll.
    public static TamagochiHealthEvent? Advance(PetState pet,double seconds,bool onsetAllowed,
        TamagochiHealthConfig? config=null,ITamagochiHealthRandom? random=null,TamagochiHealthConditions? conditions=null)
    {
        if(!double.IsFinite(seconds) || seconds<0)throw new ArgumentException("Invalid health interval");
        if(!pet.CanAct)return null; // an egg or a cocoon keeps its health record unchanged
        var h=Ensure(pet);config??=TamagochiHealthConfig.Default;random??=HashedHealthRandom.Instance;
        if(h.Seed==0)h.Seed=StableSeed(Identity(pet));
        if(h.NextCheckAt<=0)h.NextCheckAt=h.ActiveSeconds+config.CheckSeconds;
        h.ActiveSeconds+=seconds;
        if(h.Ill)
        {
            // The checks do not run while ill (one illness at a time); they resume after recovery.
            if(h.ActiveSeconds<h.IllnessStartedAt+h.IllnessDuration)return null;
            string ended=h.Illness!;
            End(h,TamagochiHealthOutcome.Recovered,config);
            return new("recovered",ended,h.ActiveSeconds);
        }
        while(h.ActiveSeconds>=h.NextCheckAt)
        {
            double at=h.NextCheckAt;long index=h.Checks;
            h.NextCheckAt+=config.CheckSeconds;h.Checks++;
            if(!onsetAllowed || at<h.ProtectedUntil)continue;
            double factor=Factor(pet,config,conditions ?? TamagochiHealthConditions.Neutral);
            if(random.Next(h,index,0)>=config.ChancePerCheck(factor))continue;
            var kind=Choose(random.Next(h,index,1));
            float duration=config.MinDuration+(float)random.Next(h,index,2)*(config.MaxDuration-config.MinDuration);
            Start(h,kind.Id,at,duration);
            // Checks that were already due wait for the next healthy period (one illness at a time).
            while(h.NextCheckAt<=h.ActiveSeconds){h.NextCheckAt+=config.CheckSeconds;h.Checks++;}
            return new("onset",kind.Id,at);
        }
        return null;
    }

    public static double Factor(PetState pet,TamagochiHealthConfig config,TamagochiHealthConditions conditions)
    {
        double factor=1;
        foreach(var modifier in config.Modifiers)factor*=Math.Max(0,modifier.Multiplier(pet,conditions));
        return factor;
    }

    private static IllnessDefinition Choose(double roll)
    {
        float total=TamagochiIllnessCatalog.All.Sum(i=>i.Weight);double at=roll*total;
        foreach(var kind in TamagochiIllnessCatalog.All){if(at<kind.Weight)return kind;at-=kind.Weight;}
        return TamagochiIllnessCatalog.All[^1];
    }

    private static void Start(TamagochiHealthState h,string id,double at,float duration)
    {
        h.Illness=id;h.IllnessStartedAt=at;h.IllnessDuration=duration;
        h.LastSymptomAt=-1;h.NextSymptomAt=at+FirstSymptomDelay;
    }
    // The first symptom shows soon after the onset, then at the illness's own interval.
    public const float FirstSymptomDelay=6;

    private static void End(TamagochiHealthState h,TamagochiHealthOutcome outcome,TamagochiHealthConfig config)
    {
        h.LastIllness=h.Illness;h.LastOutcome=outcome;h.LastEndedAt=h.ActiveSeconds;
        h.Illness=null;h.IllnessStartedAt=0;h.IllnessDuration=0;h.NextSymptomAt=0;
        h.ProtectedUntil=h.ActiveSeconds+config.ProtectionSeconds;
        // No check is owed for the time spent ill.
        if(h.NextCheckAt<h.ActiveSeconds)
        {
            long missed=(long)Math.Ceiling((h.ActiveSeconds-h.NextCheckAt)/config.CheckSeconds);
            h.NextCheckAt+=missed*config.CheckSeconds;h.Checks+=missed;
        }
    }

    // ---- Symptoms ------------------------------------------------------------------------------
    public static bool SymptomDue(PetState pet)=>pet.Health is {Ill:true} h && h.ActiveSeconds>=h.NextSymptomAt && h.Definition!=null;
    // A symptom was shown: the next one comes after the illness's own interval (a pure function of the
    // seed and the symptom's number, so presentation never draws from a game generator).
    public static void MarkSymptom(PetState pet)
    {
        var h=Ensure(pet);if(h.Definition is not {} kind)return;
        h.LastSymptomAt=h.ActiveSeconds;h.Symptoms++;
        h.NextSymptomAt=h.ActiveSeconds+kind.MinInterval+Unit(h.Seed,h.Symptoms,7)*(kind.MaxInterval-kind.MinInterval);
    }

    // ---- The doctor ----------------------------------------------------------------------------
    public static TamagochiDiagnosis Diagnose(PetState pet)
    {
        var h=Ensure(pet);h.Examinations++;
        if(h.Definition is not {} kind)
            return new(true,null,"Healthy",$"{pet.Name} is perfectly healthy. No illness found."+
                (h.Protected ? " Recently recovered, so extra resistant for a while." : ""));
        return new(false,kind.Id,kind.Title,$"{kind.Diagnosis} {kind.Symptom}");
    }
    // Treatment clears the illness in one visit, free of charge. Needs and abilities stay as they are.
    public static bool Cure(PetState pet,TamagochiHealthConfig? config=null)
    {
        var h=Ensure(pet);if(!h.Ill)return false;
        End(h,TamagochiHealthOutcome.Treated,config ?? TamagochiHealthConfig.Default);return true;
    }

    // ---- Editor and checks ---------------------------------------------------------------------
    // Gives the Tamagochi this illness now (replacing any other: never two at once).
    public static void Infect(PetState pet,string id,float? duration=null,TamagochiHealthConfig? config=null)
    {
        config??=TamagochiHealthConfig.Default;var h=Ensure(pet);
        if(TamagochiIllnessCatalog.Find(id)==null)throw new ArgumentException("Unknown illness: "+id);
        float length=duration ?? (config.MinDuration+config.MaxDuration)/2;
        ValidateDuration(length,config);
        Start(h,id,h.ActiveSeconds,length);
    }
    public static void ValidateDuration(float seconds,TamagochiHealthConfig? config=null)
    {
        config??=TamagochiHealthConfig.Default;
        if(!float.IsFinite(seconds) || seconds<config.EditorMinDuration || seconds>config.EditorMaxDuration)
            throw new ArgumentException($"Illness duration must be {config.EditorMinDuration/60:0}–{config.EditorMaxDuration/60:0} minutes.");
    }
    // The editor's one change: illness ("none" = healthy) and, optionally, its total duration.
    public static void ApplyEditor(PetState pet,string illness,float? duration,TamagochiHealthConfig? config=null)
    {
        config??=TamagochiHealthConfig.Default;var h=Ensure(pet);
        if(illness is "" or "none" or "healthy")
        {
            if(duration!=null)throw new ArgumentException("A healthy Tamagochi has no illness duration.");
            if(h.Ill)End(h,TamagochiHealthOutcome.EditorCleared,config);
            return;
        }
        if(TamagochiIllnessCatalog.Find(illness)==null)throw new ArgumentException("Unknown illness: "+illness);
        if(h.Illness==illness)
        {
            if(duration is not {} length)return;
            ValidateDuration(length,config);
            if(length<=h.IllFor)throw new ArgumentException("The new duration must be longer than the time already ill.");
            h.IllnessDuration=length;return;
        }
        Infect(pet,illness,duration,config);
    }

    // ---- Save ----------------------------------------------------------------------------------
    // An old save gets a healthy record; a missing seed comes from the Tamagochi's stable identity (the
    // resident's record id, or the main Tamagochi's name and innate traits), never from a game generator.
    public static TamagochiHealthState Ensure(PetState pet)
    {
        pet.Health??=new();
        return pet.Health;
    }
    public static void Validate(PetState pet,string identity,TamagochiHealthConfig? config=null)
    {
        config??=TamagochiHealthConfig.Default;var h=Ensure(pet);
        if(h.Version!=1)throw new ArgumentException("Unsupported health record. The save was kept.");
        if(h.Seed==0)h.Seed=StableSeed(identity);
        static double Time(double v)=>double.IsFinite(v) ? Math.Clamp(v,0,1e12) : 0;
        h.ActiveSeconds=Time(h.ActiveSeconds);h.NextCheckAt=Time(h.NextCheckAt);h.ProtectedUntil=Time(h.ProtectedUntil);
        if(h.NextCheckAt<=0)h.NextCheckAt=h.ActiveSeconds+config.CheckSeconds;
        h.Checks=Math.Max(0,h.Checks);h.Symptoms=Math.Max(0,h.Symptoms);h.Examinations=Math.Max(0,h.Examinations);
        if(h.Illness!=null && TamagochiIllnessCatalog.Find(h.Illness)==null)h.Illness=null;
        if(h.Ill)
        {
            h.IllnessStartedAt=Math.Min(Time(h.IllnessStartedAt),h.ActiveSeconds);
            h.IllnessDuration=float.IsFinite(h.IllnessDuration) ? Math.Clamp(h.IllnessDuration,config.EditorMinDuration,config.EditorMaxDuration) : config.MinDuration;
            h.NextSymptomAt=Time(h.NextSymptomAt);
        }
        else {h.IllnessStartedAt=0;h.IllnessDuration=0;h.NextSymptomAt=0;}
        if(h.LastIllness!=null && TamagochiIllnessCatalog.Find(h.LastIllness)==null)h.LastIllness=null;
        h.LastSymptomAt=double.IsFinite(h.LastSymptomAt) ? Math.Max(-1,h.LastSymptomAt) : -1;
        h.LastEndedAt=double.IsFinite(h.LastEndedAt) ? Math.Max(-1,h.LastEndedAt) : -1;
    }
    // A stable identity for a Tamagochi that has no saved seed yet (a Tamagochi hatched in this session).
    public static string Identity(PetState pet)=>pet.Name+"|"+(pet.Personality is {} p ?
        string.Join(",",p.Curious,p.Kindness,p.Energetic,p.Naive,p.Solitude,p.Vitality,p.BigEater,p.Regain,p.Skillful,p.Charm,p.Chatty,p.Carefree,p.Fickle) : "");
    public static long StableSeed(string identity)
    {
        ulong hash=1469598103934665603UL;
        foreach(char ch in identity){hash^=ch;hash*=1099511628211UL;}
        long seed=(long)(Mix(hash)&0x7FFFFFFFFFFFFFFFUL);
        return seed==0 ? 1 : seed;
    }
    internal static ulong Mix(ulong z)
    {
        z+=0x9E3779B97F4A7C15UL;z=(z^(z>>30))*0xBF58476D1CE4E5B9UL;z=(z^(z>>27))*0x94D049BB133111EBUL;return z^(z>>31);
    }
    public static double Unit(long seed,long index,int salt)=>
        (Mix((ulong)seed^Mix((ulong)index*0x2545F4914F6CDD1DUL+(ulong)salt))>>11)*(1.0/(1UL<<53));

    // A plain status line for the chart, the editor and diagnostics.
    public static string Status(PetState pet)
    {
        var h=Ensure(pet);
        if(h.Definition is {} kind)return $"{kind.Title} (ill for {Minutes(h.IllFor)}, about {Minutes(h.RemainingIllness)} left without treatment)";
        if(h.Protected)return $"Healthy · recovered recently ({(h.LastOutcome==TamagochiHealthOutcome.Treated ? "treated" : h.LastOutcome==TamagochiHealthOutcome.Recovered ? "got well" : "cleared")})";
        return "Healthy";
    }
    public static string Minutes(double seconds)=>seconds<60 ? $"{Math.Ceiling(seconds):0} s" : $"{Math.Round(seconds/60):0} min";
}
