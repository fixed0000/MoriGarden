using System;
using System.Collections.Generic;
using System.Globalization;

namespace Mori;

// U.6 universal physiology. PetState keeps the only saved meters (Energy, Fullness, Fun, Joy,
// SocialNeed, Bond, CourtshipReadiness); this runtime component is the only code that advances them
// over time. Mori, garden residents, expedition companions, the stadium entrant and any future
// context step the same instance through a TamagochiSimulationContext that owns the update:
// exactly one context, at most one update per context step.
public enum TamagochiPhysiologicalState { Awake, Resting, Sleeping, Held }

// One active simulation context (garden, expedition area, stadium, a test location). A context only
// supplies its step counter and its rest parameters; it never implements a formula of its own.
public sealed class TamagochiSimulationContext
{
    public string Name { get; }
    public TamagochiRestContext Rest { get; }
    public long Step { get; private set; }
    // G.3B: whether a new illness may start in this context (false in a race or a karate bout: the
    // health clock still runs there, its due checks pass without a roll).
    public bool IllnessOnset { get; }
    public TamagochiSimulationContext(string name,TamagochiRestContext rest,bool illnessOnset=true){Name=name;Rest=rest;IllnessOnset=illnessOnset;}
    // Called once per simulation step of this context, before its Tamagochi are updated.
    public long BeginStep()=>++Step;
    public override string ToString()=>Name;
}

public sealed class TamagochiPhysiology
{
    // The published PetState.Tick coefficients (U.6 keeps them unchanged).
    public const float FullnessDecay=.035f, JoyDecay=.018f, SleepRecovery=5f, AwakeEnergyDrain=.045f, FunDecay=.07f,
        CalmRestRecovery=.15f, CourtshipPerSecond=1f/72;
    // G.2A: one bloom lasts BloomSeconds of game time (the existing 300 s period): the readiness falls
    // from 100 to 0 at BloomDecayPerSecond from the moment the flowers appear.
    public const float BloomSeconds=300f, BloomDecayPerSecond=100f/BloomSeconds;

    private readonly PetState pet;
    private TamagochiSimulationContext? owner;
    private Func<bool>? ownerActive;
    private TamagochiSimulationContext? lastContext;
    private long lastStep=-1;
    // Activity effect only. The frame owner still advances the ordinary needs clock once.
    internal void PlayTag(float dt)
    {
        pet.Energy=Math.Max(0,pet.Energy-.18f*dt);
        pet.Fun=Math.Min(100,pet.Fun+.65f*dt);
        pet.Needs.PositiveContact(.35f*dt);
    }
    internal TamagochiPhysiology(PetState pet)=>this.pet=pet;

    public TamagochiPhysiologicalState State { get; private set; }
    // The explicit owner (an expedition, the stadium) or else the context that stepped it last.
    public string ActiveContext=>owner?.Name ?? lastContext?.Name ?? "none";
    public double Seconds { get; private set; }
    public long Steps { get; private set; }
    public int DuplicateRefusals { get; private set; }
    public int ForeignRefusals { get; private set; }
    public int ContextChanges { get; private set; }
    public string EnergyDrainSource { get; private set; }="";
    public string EnergyRecoverySource { get; private set; }="";
    public float LastSeconds { get; private set; }
    public (float Energy,float Fullness,float Fun,float Joy,float SocialNeed) LastNet { get; private set; }
    public string LastEvent { get; private set; }="";
    public double LastEventAt { get; private set; }=-1;
    // G.3B: the last onset or recovery of an illness (the game reads and clears it to notify).
    public TamagochiHealthEvent? HealthEvent { get; set; }
    // G.3B: the onset generator (null: the default hashed source; checks pass a controlled one).
    internal ITamagochiHealthRandom? HealthRandom { get; set; }
    private readonly Queue<string> eventOrder=new();
    private readonly HashSet<string> events=new(StringComparer.Ordinal);

    internal TamagochiPhysiology CopyFor(PetState next)
    {
        var copy=new TamagochiPhysiology(next){owner=owner,ownerActive=ownerActive,lastContext=lastContext,lastStep=lastStep,State=State,Seconds=Seconds,Steps=Steps,
            DuplicateRefusals=DuplicateRefusals,ForeignRefusals=ForeignRefusals,ContextChanges=ContextChanges,EnergyDrainSource=EnergyDrainSource,
            EnergyRecoverySource=EnergyRecoverySource,LastSeconds=LastSeconds,LastNet=LastNet,LastEvent=LastEvent,LastEventAt=LastEventAt,HealthRandom=HealthRandom};
        foreach(var id in eventOrder){copy.eventOrder.Enqueue(id);copy.events.Add(id);}
        return copy;
    }
    // A replaced PetState never advances again: its runtime moved to the successor.
    internal void Retire(){owner=null;ownerActive=()=>false;retired=true;}
    private bool retired;

    private void Lapse(){if(owner!=null && ownerActive!=null && !ownerActive()){owner=null;ownerActive=null;}}
    // A context that takes this Tamagochi in (an expedition, the stadium) owns its updates while active.
    public void Enter(TamagochiSimulationContext context,Func<bool>? active=null)
    {
        if(retired)return;
        Lapse();if(!ReferenceEquals(owner ?? lastContext,context))ContextChanges++;
        owner=context;ownerActive=active;
    }
    public void Leave(TamagochiSimulationContext context){if(ReferenceEquals(owner,context)){owner=null;ownerActive=null;}}
    public bool Owns(TamagochiSimulationContext context){Lapse();return ReferenceEquals(owner,context);}

    // The only time step. Returns false (and changes nothing) for a foreign context, a second call in
    // the same context step, or a retired state.
    public bool Step(TamagochiSimulationContext context,float seconds)
    {
        if(!float.IsFinite(seconds) || seconds<0)throw new ArgumentException("Invalid Tamagochi update interval");
        if(retired){ForeignRefusals++;return false;}
        Lapse();
        // Only an explicit claim (Enter) is exclusive; the garden and direct drivers step an unclaimed Tamagochi.
        if(owner!=null && !ReferenceEquals(owner,context)){ForeignRefusals++;return false;}
        if(owner==null && lastContext!=null && !ReferenceEquals(lastContext,context))ContextChanges++;
        if(ReferenceEquals(lastContext,context) && lastStep==context.Step){DuplicateRefusals++;return false;}
        lastContext=context;lastStep=context.Step;
        Apply(seconds,Resolve());
        // G.3B: the health clock advances with the accepted step only (never twice per step).
        if(TamagochiHealth.Advance(pet,seconds,context.IllnessOnset,random:HealthRandom) is {} health)HealthEvent=health;
        return true;
    }

    // The physiological state comes from the shared carry and rest contracts, never from a role.
    public TamagochiPhysiologicalState Resolve()=>pet.Carry.Held ? TamagochiPhysiologicalState.Held : pet.RestCycle.Physiological;

    // Exact published formulas. Calm rest keeps the published net effect of the expedition rest:
    // the ordinary awake drain first, then +0.15 Energy/s.
    internal void Apply(float seconds,TamagochiPhysiologicalState state)
    {
        if(!float.IsFinite(seconds) || seconds<0)throw new ArgumentException("Invalid Tamagochi update interval");
        float energy=pet.Energy,fullness=pet.Fullness,fun=pet.Fun,joy=pet.Joy,social=pet.SocialNeed;
        bool sleeping=state==TamagochiPhysiologicalState.Sleeping;
        pet.History.Advance(seconds);
        pet.Fullness=Math.Clamp(pet.Fullness-seconds*FullnessDecay,0,100);
        pet.Joy=Math.Clamp(pet.Joy-seconds*JoyDecay,0,100);
        float drain=AwakeEnergyDrain/(1+pet.StaminaAbility*.002f);
        pet.Energy=Math.Clamp(pet.Energy+seconds*(sleeping ? SleepRecovery : -drain),0,100);
        if(state==TamagochiPhysiologicalState.Resting)pet.Energy=Math.Min(100,pet.Energy+seconds*CalmRestRecovery);
        if(pet.CourtshipBlooming)
        {
            pet.CourtshipReadiness=Math.Max(0,pet.CourtshipReadiness-seconds*BloomDecayPerSecond);
            if(pet.CourtshipReadiness<=0 || !pet.CanAct)pet.EndCourtshipBloom("readiness period ended");
        }
        else if(pet.CanAct)pet.CourtshipReadiness=Math.Min(100,pet.CourtshipReadiness+seconds*CourtshipPerSecond);
        if(!sleeping)pet.Fun=Math.Max(0,pet.Fun-seconds*FunDecay);
        pet.AdvanceCurrentState(seconds,sleeping);
        pet.RestCycle.Advance(seconds);pet.Carry.Advance(seconds);
        State=state;Seconds+=seconds;Steps++;LastSeconds=seconds;
        EnergyDrainSource=sleeping ? "" : state==TamagochiPhysiologicalState.Held ? "Awake drain while held" : "Awake drain";
        EnergyRecoverySource=sleeping ? $"Sleep +{SleepRecovery}/s ({pet.RestCycle.Kind})" : state==TamagochiPhysiologicalState.Resting ? $"Calm rest +{CalmRestRecovery}/s ({pet.RestCycle.Kind})" : "";
        LastNet=(pet.Energy-energy,pet.Fullness-fullness,pet.Fun-fun,pet.Joy-joy,pet.SocialNeed-social);
    }

    // Completed one-shot events may pass an identity; a repeated callback with the same identity is
    // ignored. Continuous effects pass none and are applied for their real simulated interval.
    internal bool Accept(string source,string? eventId)
    {
        if(eventId==null)return true;
        string id=source+":"+eventId;
        if(!events.Add(id))return false;
        eventOrder.Enqueue(id);while(eventOrder.Count>256)events.Remove(eventOrder.Dequeue());
        return true;
    }
    internal void Record(string text){LastEvent=text;LastEventAt=pet.Mood.Now;}

    // Why sleep is or is not available now: the shared readiness of the active (or last) context,
    // plus the context's place probe where it has one (the garden's safe free dry place).
    public object SleepAvailability()
    {
        var context=owner ?? lastContext;
        var readiness=TamagochiRestPolicy.SleepReadiness(pet,context?.Rest ?? TamagochiRestContext.Garden,pet.DailyRhythm);
        return new{context=context?.Name ?? "none",ready=readiness.Allowed,reason=readiness.Reason,
            place=context?.Rest==TamagochiRestContext.Garden ? pet.GardenSleepAvailability : context?.Rest==TamagochiRestContext.Expedition ? "Requires a safe resting surface of the area" : "No sleep in this context",
            criticalFatigue=TamagochiRestPolicy.CriticalFatigue(pet)};
    }
    public object Snapshot()=>new
    {
        state=Resolve().ToString(),lastAppliedState=State.ToString(),context=ActiveContext,seconds=Math.Round(Seconds,2),steps=Steps,
        duplicateRefusals=DuplicateRefusals,foreignRefusals=ForeignRefusals,contextChanges=ContextChanges,
        meters=new{energy=pet.Energy,fullness=pet.Fullness,fun=pet.Fun,joy=pet.Joy,socialNeed=pet.SocialNeed,bond=pet.Bond,courtshipReadiness=pet.CourtshipReadiness},
        energyDrain=EnergyDrainSource,energyRecovery=EnergyRecoverySource,
        lastStep=new{seconds=LastSeconds,energy=LastNet.Energy,fullness=LastNet.Fullness,fun=LastNet.Fun,joy=LastNet.Joy,socialNeed=LastNet.SocialNeed},
        rest=pet.RestCycle.Snapshot(),carry=pet.Carry.Snapshot(),
        sleep=SleepAvailability(),
        lastEvent=LastEvent,lastEventAt=LastEventAt
    };
}

public enum TamagochiRestKind { None, Sleep, IslandNap, CalmRest, SkyWatch, SharedRest, WaitForPlayer }
public enum TamagochiRestPhase { None, Seeking, Approaching, Preparing, Resting, Sleeping, Waking, Rising, Finished, Recovering }
public enum TamagochiWakeCause { Natural, Command, Interrupted, PickedUp, LostSupport, Replaced }

// The shared sleep/rest contract. An executor (TamagochiRest at the bed, IslandNap, an expedition rest,
// a shared rest) owns the route, the surface and the animation; it reports its logical phase here,
// and only this phase decides whether the Tamagochi is physiologically asleep or resting.
public sealed class TamagochiRestCycle
{
    private readonly PetState pet;
    private object? owner;
    private bool disturbedReported;
    internal TamagochiRestCycle(PetState pet)=>this.pet=pet;
    public TamagochiRestKind Kind { get; private set; }
    public TamagochiRestPhase Phase { get; private set; }
    public string OwnerName { get; private set; }="";
    public string Place { get; private set; }="";
    public double PhaseSeconds { get; private set; }
    public double EpisodeSleepSeconds { get; private set; }
    public double TotalSleepSeconds { get; private set; }
    public double TotalRestSeconds { get; private set; }
    public int Episodes { get; private set; }
    public int NaturalWakes { get; private set; }
    public int DisturbedWakes { get; private set; }
    public TamagochiWakeCause? LastWake { get; private set; }

    internal TamagochiRestCycle CopyFor(PetState next)=>new(next){owner=owner,disturbedReported=disturbedReported,Kind=Kind,Phase=Phase,OwnerName=OwnerName,Place=Place,
        PhaseSeconds=PhaseSeconds,EpisodeSleepSeconds=EpisodeSleepSeconds,TotalSleepSeconds=TotalSleepSeconds,TotalRestSeconds=TotalRestSeconds,
        Episodes=Episodes,NaturalWakes=NaturalWakes,DisturbedWakes=DisturbedWakes,LastWake=LastWake};

    public TamagochiPhysiologicalState Physiological=>Phase==TamagochiRestPhase.Sleeping ? TamagochiPhysiologicalState.Sleeping
        : Phase==TamagochiRestPhase.Resting && Kind==TamagochiRestKind.CalmRest ? TamagochiPhysiologicalState.Resting : TamagochiPhysiologicalState.Awake;
    public bool Owns(object who)=>owner!=null && ReferenceEquals(owner,who);
    public bool IsSleeping(object? who=null)=>Phase==TamagochiRestPhase.Sleeping && (who==null || Owns(who));
    public bool Active=>Phase is not (TamagochiRestPhase.None or TamagochiRestPhase.Finished);

    // An executor starts or moves to a phase. Entering Sleeping starts a new sleep episode.
    public bool Enter(object who,TamagochiRestKind kind,TamagochiRestPhase phase,string place="")
    {
        if(Active && owner!=null && !Owns(who))return false;
        if(!Owns(who)){owner=who;OwnerName=who.GetType().Name;disturbedReported=false;}
        if(Kind!=kind)Kind=kind;
        if(place.Length>0)Place=place;
        SetPhase(phase);
        return true;
    }
    // Only the owning executor changes its phase.
    public bool Progress(object who,TamagochiRestPhase phase)
    {
        if(!Owns(who))return false;
        SetPhase(phase);return true;
    }
    private void SetPhase(TamagochiRestPhase phase)
    {
        if(Phase==phase)return;
        if(phase==TamagochiRestPhase.Sleeping){Episodes++;EpisodeSleepSeconds=0;disturbedReported=false;}
        Phase=phase;PhaseSeconds=0;
    }
    // Ends sleep or rest. A disturbing cause raises WakeDisturbed once per episode, here and nowhere
    // else; natural and commanded wakes are not unpleasant. Returns whether the Tamagochi was asleep.
    public bool Wake(object who,TamagochiWakeCause cause,bool rising=true)
    {
        if(!Owns(who))return false;
        return WakeCurrent(cause,rising);
    }
    // Any external interruption (pickup) of whatever executor currently owns the rest.
    public bool Interrupt(TamagochiWakeCause cause)
    {
        if(owner==null)return false;
        bool asleep=WakeCurrent(cause,false);
        ReleaseAll();
        return asleep;
    }
    private void ReleaseAll(){owner=null;Kind=TamagochiRestKind.None;Phase=TamagochiRestPhase.None;PhaseSeconds=0;Place="";OwnerName="";}
    private bool WakeCurrent(TamagochiWakeCause cause,bool rising)
    {
        bool asleep=Phase==TamagochiRestPhase.Sleeping;
        if(!Active)return false;
        if(Phase is TamagochiRestPhase.Sleeping or TamagochiRestPhase.Resting or TamagochiRestPhase.Preparing)
        {
            LastWake=cause;
            if(asleep && cause==TamagochiWakeCause.Natural)NaturalWakes++;
            if(asleep && cause is TamagochiWakeCause.PickedUp or TamagochiWakeCause.LostSupport)
            {
                DisturbedWakes++;
                if(!disturbedReported){disturbedReported=true;pet.ObserveEvent(TamagochiStateEvent.WakeDisturbed,cause==TamagochiWakeCause.PickedUp ? "picked-up" : "rest-support-lost");}
            }
            SetPhase(rising ? TamagochiRestPhase.Rising : TamagochiRestPhase.Waking);
        }
        return asleep;
    }
    // The executor finished (after rising) or abandoned its rest.
    public void Finish(object who){if(Owns(who))ReleaseAll();}
    public void Release(object who){if(Owns(who))ReleaseAll();}

    internal void Advance(float seconds)
    {
        if(!Active)return;
        PhaseSeconds+=seconds;
        if(Phase==TamagochiRestPhase.Sleeping){EpisodeSleepSeconds+=seconds;TotalSleepSeconds+=seconds;}
        else if(Phase==TamagochiRestPhase.Resting)TotalRestSeconds+=seconds;
    }
    public object Snapshot()=>new{kind=Kind.ToString(),phase=Phase.ToString(),owner=OwnerName,place=Place,physiological=Physiological.ToString(),
        phaseSeconds=Math.Round(PhaseSeconds,1),episodeSleepSeconds=Math.Round(EpisodeSleepSeconds,1),totalSleepSeconds=Math.Round(TotalSleepSeconds,1),
        totalRestSeconds=Math.Round(TotalRestSeconds,1),episodes=Episodes,naturalWakes=NaturalWakes,disturbedWakes=DisturbedWakes,lastWake=LastWake?.ToString()};
}

public enum TamagochiCarryPhase { None, Lifting, Held, Lowering }

// The shared carry contract: one carried identity, one external Held state. Picking up is an
// external physical state, not a voluntary action: the carrier's adapter supplies the cancellation
// of the previous action, the contract orders it, wakes the rest once and owns the held time.
public sealed class TamagochiCarryState
{
    public const float SetDownRecoverySeconds=1.2f;
    private readonly PetState pet;
    private object? carrier;
    private Func<bool>? attached;
    internal TamagochiCarryState(PetState pet)=>this.pet=pet;
    public TamagochiCarryPhase Phase { get; private set; }
    public string CarrierName { get; private set; }="";
    public double HeldSeconds { get; private set; }
    public bool WokeOnPickup { get; private set; }
    public int Pickups { get; private set; }
    public string LastSetDown { get; private set; }="";
    public string LastRefusal { get; private set; }="";
    public float RecoveryRemaining { get; private set; }
    public bool Recovering=>RecoveryRemaining>0;
    // The carrier's adapter keeps the physical attachment; a carry whose attachment ended (the
    // carrier's node or the executor's hold is gone) is released instead of staying Held forever.
    // Reading never changes the state (diagnostics read it too); Advance clears an ended carry.
    public bool Held=>Phase!=TamagochiCarryPhase.None && (attached==null || attached());
    public bool HeldBy(object who)=>Held && ReferenceEquals(carrier,who);
    internal TamagochiCarryState CopyFor(PetState next)=>new(next){carrier=carrier,attached=attached,Phase=Phase,CarrierName=CarrierName,HeldSeconds=HeldSeconds,
        WokeOnPickup=WokeOnPickup,Pickups=Pickups,LastSetDown=LastSetDown,LastRefusal=LastRefusal,RecoveryRemaining=RecoveryRemaining};

    // Returns false when this carrier already holds the Tamagochi (a moved area keeps the same carry:
    // no second reaction, no reset of the held time).
    public bool PickUp(object who,string name,Action? cancelPrevious=null,Func<bool>? attachment=null)
    {
        if(HeldBy(who)){if(attachment!=null)attached=attachment;return false;}
        cancelPrevious?.Invoke();
        RecoveryRemaining=0;
        WokeOnPickup=pet.RestCycle.Interrupt(TamagochiWakeCause.PickedUp);
        carrier=who;attached=attachment;CarrierName=name;Phase=TamagochiCarryPhase.Lifting;HeldSeconds=0;Pickups++;
        return true;
    }
    public void Lifted(object who){if(HeldBy(who))Phase=TamagochiCarryPhase.Held;}
    public void Lowering(object who){if(HeldBy(who))Phase=TamagochiCarryPhase.Lowering;}
    public void Refused(string reason)=>LastRefusal=reason;
    internal void Settled()=>RecoveryRemaining=SetDownRecoverySeconds;
    // Back to autonomy.
    // The carrier's own release: valid even if its adapter already dropped the attachment flag.
    public void Release(object who,string setDown)
    {
        if(Phase==TamagochiCarryPhase.None || !ReferenceEquals(carrier,who))return;
        carrier=null;attached=null;Phase=TamagochiCarryPhase.None;CarrierName="";LastSetDown=setDown;
    }
    internal void Advance(float seconds)
    {
        if(Phase!=TamagochiCarryPhase.None && !Held){LastSetDown="attachment ended";carrier=null;attached=null;Phase=TamagochiCarryPhase.None;CarrierName="";}
        if(Held)HeldSeconds+=seconds;
        else RecoveryRemaining=RecoveryRemaining-seconds<=.00001f ? 0 : RecoveryRemaining-seconds;
    }
    public object Snapshot()=>new{phase=Phase.ToString(),carrier=CarrierName,heldSeconds=Math.Round(HeldSeconds,1),wokeOnPickup=WokeOnPickup,
        pickups=Pickups,lastSetDown=LastSetDown,lastRefusal=LastRefusal,recoveryRemaining=Math.Round(RecoveryRemaining,3)};
}

public sealed record TamagochiRestReadiness(bool Allowed,string Reason);

// Context parameters of the shared rest policy. The values are the published per-context rules,
// kept as explicit parameters instead of separate implementations.
// FatigueHysteresis > 0 (U.6 FIX, the expedition): readiness is a point on the shared TamagochiNeeds Fatigue
// scale (FatiguePoint = 100 - SleepBelowEnergy) latched with that band, not an Energy comparison.
public sealed record TamagochiRestContext(string Name,float SleepBelowEnergy,float? NightSleepAtOrBelowEnergy,float NightIntensity,bool UsesDailyRhythm,string NotTiredReason,float FatigueHysteresis=0)
{
    public float FatiguePoint=>100-SleepBelowEnergy;
    public static readonly TamagochiRestContext Garden=new("garden",58,75,.60f,true,"");
    public static readonly TamagochiRestContext Expedition=new("expedition",40,null,0,false,"Not tired enough to sleep",TamagochiNeeds.HysteresisBand);
    public static readonly TamagochiRestContext None=new("no rest",0,null,0,false,"Sleep is not available here");
}

public static class TamagochiRestPolicy
{
    // Explicit conditions of specialised executors (documented as their own mechanics, not as a
    // second fatigue scale): the island nap starts below 91 Energy after a stroll, is skipped at 99
    // and declined at 100; a shared rest needs 30 Energy; rock routes and companion walks need 45/40.
    public const float Rested=100, IslandNapAfterStroll=91, IslandNapSkip=99, SharedRestMinimum=30, CompanionWalkMinimum=40, CliffRouteMinimum=45;

    // Physiological readiness to sleep. Fatigue itself comes from TamagochiNeeds; the night rule only
    // widens readiness where the context really has garden time.
    // A context on the shared Fatigue scale decides from the Tamagochi's own TamagochiNeeds, with hysteresis.
    public static TamagochiRestReadiness SleepReadiness(PetState pet,TamagochiRestContext context,GardenRhythmContext? rhythm=null)
    {
        if(context.FatigueHysteresis<=0)return SleepReadiness(pet.Energy,context,rhythm);
        float point=context.FatiguePoint;
        if(!pet.Needs.Past(TamagochiNeed.Fatigue,point,context.FatigueHysteresis))return new(false,context.NotTiredReason);
        return pet.Needs.Fatigue>point ? new(true,$"Tired: Fatigue > {point:0}")
            : new(true,$"Still tired: Fatigue > {point-context.FatigueHysteresis:0} since passing {point:0}");
    }
    public static TamagochiRestReadiness SleepReadiness(float energy,TamagochiRestContext context,GardenRhythmContext? rhythm=null)
    {
        if(context.NightSleepAtOrBelowEnergy is not {} night)
            return energy<context.SleepBelowEnergy ? new(true,$"Tired: Energy < {context.SleepBelowEnergy:0}") : new(false,context.NotTiredReason);
        if(energy<context.SleepBelowEnergy)return new(true,$"Ordinary fatigue: Energy < {context.SleepBelowEnergy:0}");
        if(energy>night)return new(false,$"Not tired enough: Energy > {night:0}");
        if(!context.UsesDailyRhythm || rhythm is not {Enabled:true})return new(false,$"Ordinary daytime threshold: Energy must be < {context.SleepBelowEnergy:0}");
        return GardenDayCycle.Evaluate(rhythm.GardenSeconds).NightIntensity>=context.NightIntensity
            ? new(true,$"Mild night fatigue: Energy <= {night:0} and actual night >= {context.NightIntensity:0.00}")
            : new(false,$"Actual night < {context.NightIntensity:0.00}: Energy must be < {context.SleepBelowEnergy:0}");
    }
    // The sleep need factor scale used by expedition decisions (0 at the readiness threshold).
    // Bed and ground sleep (Mori and residents): the minimum sleep has passed and Energy is full.
    public static bool WakesNaturally(float minimumSleepLeft,float energy)=>minimumSleepLeft<=0 && energy>=Rested;
    public static float SleepNeed(float energy,TamagochiRestContext context)=>Math.Max(0,(context.SleepBelowEnergy-energy)/5f);
    // The same factor measured on the shared Fatigue scale: (Fatigue - point)/5, 0 at the point.
    public static float SleepNeed(PetState pet,TamagochiRestContext context)=>Math.Max(0,(pet.Needs.Fatigue-context.FatiguePoint)/5f);
    public static bool CriticalFatigue(PetState pet)=>pet.Needs.Evaluate().Priorities[(int)TamagochiNeed.Fatigue].Level==NeedUrgency.Critical;
    public static bool CriticalHunger(PetState pet)=>pet.Needs.Evaluate().Priorities[(int)TamagochiNeed.Hunger].Level==NeedUrgency.Critical;
    internal static string Format(float value)=>value.ToString("0.##",CultureInfo.InvariantCulture);
}
