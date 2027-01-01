using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

// U.8.1: what one autonomy frame of one Tamagochi sees. Built by the owner for a single step and never kept:
// every difference between Tamagochi (body, presentation, area, items, the player's call) comes in here,
// never as a branch inside TamagochiAutonomyExecutor.
internal readonly record struct TamagochiAutonomyContext(
    // Owner: the physical body and the presentation the executor moves and poses.
    CharacterBody3D Owner,
    Node3D Visual,
    // Actor: the coordinator adapter (activity choice, leases, cancel). Lazy, like the owner's own
    // property, so a frame that never reaches the choice does not create it.
    Func<ITamagochiAutonomyActivities?> Actor,
    // State: the Tamagochi's PetState and its id (wander pauses, reservations).
    PetState State,
    string Id,
    // Optional scene services, the items of this frame, courtship and the owner's colour.
    ITamagochiAutonomyLocation? Location,
    Node3D World,
    IEnumerable<FruitTree> FruitSlots,
    IEnumerable<ToyCar> Toys,
    Vector3? FruitCarrier,
    WateringCan? WateringCan,
    GardenCourtship? Courtship,
    string Color,
    // Body services the owner keeps (shared with throw and landing code outside the loop).
    TamagochiMotion Motion,
    TamagochiDistress Distress,
    TamagochiImpact Impact,
    AudioStreamPlayer3D? SwimSound,
    TamagochiInteractionLayer Interaction,
    // Reserved for a player offer: the loop only keeps physiology running.
    bool Reserved,
    // Random source. Today the global GD.Randf (consumption unchanged).
    Func<float> Random,
    // U.8.5е: no owner hooks: the petting session is the Tamagochi's own (its layer), a finished meal is
    // the step's result, the call's leader is the garden's player and the water effects are the
    // executor's own component.
    // U.8.3а: what the area offers (TamagochiAutonomyEnvironment.For(zone)); null = Mori Garden.
    TamagochiAutonomyEnvironment? Environment=null,
    ITamagochiFrameEnvironment? FrameEnvironment=null)
{
    internal TamagochiAutonomyEnvironment Place=>Environment ?? TamagochiAutonomyEnvironment.Garden;
}

// U.9.2: the operations of an environment inside the one frame of TamagochiAutonomyExecutor.Step. The
// executor owns the order of the phases; an environment answers each phase with its own executors
// (the garden: TamagochiAutonomyExecutor.GardenFrame; an expedition: ExpeditionCompanion.FieldFrame).
// None of them runs physiology, clocks, voice, recovery, the call, the choice or the thought itself.
internal interface ITamagochiFrameEnvironment
{
    // Phase 1: a rest whose surface is gone ends before rest recovery is credited.
    void ValidateRestSupport();
    // Phase 3: the clock of the environment's current action.
    void AdvanceActivityTime(float dt);
    // Phase 6: the body stands on something (the distress pose holds only then); its water.
    bool PoseSupported { get; }
    bool InWater { get; }
    void RouteInterrupted(string reason);
    // Phase 7: the call ended this frame; a priority action of the water (a crossing). True: frame ends.
    void CallEnded();
    bool TraverseWater(float dt);
    // Phase 8: care the player already started. True: frame ends with "changed".
    bool StepPlayerCare(float dt,out bool changed);
    // Phase 9: the environment's current action before the choice. True: frame ends.
    bool StepCurrentAction(float dt,bool mayChoose);
    // Phase 10–11: the candidates and starts of this environment, and the owner of their thought.
    ITamagochiDecisionSource? Decisions { get; }
    object? ThoughtOwner { get; }
    void FaceThought(float dt);
    void ThoughtInterrupted();
    // Phase 12–13: the action's executor, movement, result and presentation.
    bool Execute(float dt,bool inWater,bool called,ref bool usingGroundRoute);
    Vector3 PlayerPosition { get; }
    // G.3B (phase 8b): an illness symptom may show now (no action but free roaming owns the body), and
    // the roaming action it then belongs to. Environments without such a notion never show symptoms.
    // A stage on which everything is laid down beforehand (the camp): nothing is chosen, noticed or thought about.
    bool Rehearsed=>false;
    bool SymptomAllowed=>false;
    TamagochiAction? SymptomHost=>null;
}

internal enum TamagochiStartAttempt { NoCandidate, Started, Retry }

internal interface ITamagochiDecisionSource
{
    bool PrepareDecision();
    TamagochiStartAttempt TryStartDecision();
}

internal interface ITamagochiAutonomyActivities : ITamagochiDecisionSource
{
    TamagochiIndividualAction Individual { get; }
    bool Allows(TamagochiActivity activity);
    void PauseWander();
    void ObserveWander(Vector3? goal,WanderStatus status,int replans);
}

internal interface ITamagochiAutonomyLocation
{
    Vector3 PlayerPosition { get; }
    float PresentationTime { get; }
    double ActivitySeconds { get; }
    bool SocialOwns(CharacterBody3D body);
    Vector3 ConstrainGoal(GardenZone area,Vector3 point,bool allowWater);
    Vector3 SocialWanderGoal(CharacterBody3D body,Node3D art,PetState state,string id,Vector3 goal,TamagochiWander route);
}

// U.8.3а: the environment of an area, the same for every Tamagochi in it (one function of the zone, not a
// per-Tamagochi switch). Mori Garden: everything a resident does there; Coastal Cove: leisure and land goals
// of the cove; Expedition (and other areas): nothing of the garden.
internal readonly record struct TamagochiAutonomyEnvironment(
    // Garden places: courtship seat, rock route, interests, fruit reaction, island nap, perch choice,
    // the upper-platform exit and the garden pond in the body's physics.
    bool HomeGarden,
    // Fruit trees stand here (Mori Garden and Marble Isle): fruit and toys may be sought, a fruit in the hands noticed.
    bool Orchard,
    // The activity coordinator chooses (garden areas). The navigation checks suspend it for their
    // wander-only fixture (GardenGame.navigationWanderOnly); residents are not part of that fixture.
    bool Coordinated,
    // Leisure places exist (Mori Garden and Coastal Cove).
    bool LeisurePlaces,
    // The pond counts as water for the walk (Mori Garden).
    bool WaterCounts,
    // Walk goals are kept on the cove's land (Coastal Cove).
    bool CoveLand,
    // The wander route uses the garden landmarks (Mori Garden); elsewhere open ground.
    bool GardenLandmarks,
    // U.8.4г (decision 1): the area itself, for its ground filter (GardenGame.KeepInZone), the same
    // service for every Tamagochi in it.
    GardenZone Zone)
{
    internal static readonly TamagochiAutonomyEnvironment Garden=For(GardenZone.Garden);
    internal static TamagochiAutonomyEnvironment For(GardenZone zone,bool coordinatorSuspended=false)=>new(
        HomeGarden:zone==GardenZone.Garden,
        Orchard:zone is GardenZone.Garden or GardenZone.MarbleIsle or GardenZone.Village,
        Coordinated:!coordinatorSuspended && zone is GardenZone.Garden or GardenZone.CoastalCove or GardenZone.MarbleIsle or GardenZone.Village,
        LeisurePlaces:zone is GardenZone.Garden or GardenZone.CoastalCove or GardenZone.MarbleIsle or GardenZone.Village,
        WaterCounts:zone==GardenZone.Garden,
        CoveLand:zone==GardenZone.CoastalCove,
        GardenLandmarks:zone==GardenZone.Garden,
        Zone:zone);
}

// U.8.2: an item list read only when a step first enumerates it, and then reused for the rest of the
// frame (Mori's fruit slots and toys were read lazily at the step that used them).
internal sealed class TamagochiDeferredItems<T>(Func<IEnumerable<T>> source) : IEnumerable<T>
{
    private IEnumerable<T>? items;
    public IEnumerator<T> GetEnumerator()=>(items ??= source()).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>GetEnumerator();
}
