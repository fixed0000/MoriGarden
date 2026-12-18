using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

// U.8.1: what one autonomy frame of one Chao sees. Built by the owner for a single step and never kept:
// every difference between Chao (body, presentation, area, items, the player's call) comes in here,
// never as a branch inside ChaoAutonomyExecutor.
internal readonly record struct ChaoAutonomyContext(
    // Owner: the physical body and the presentation the executor moves and poses.
    CharacterBody3D Owner,
    Node3D Visual,
    // Actor: the coordinator adapter (activity choice, leases, cancel). Lazy, like the owner's own
    // property, so a frame that never reaches the choice does not create it.
    Func<IChaoAutonomyActivities?> Actor,
    // State: the Chao's PetState and its id (wander pauses, reservations).
    PetState State,
    string Id,
    // Optional scene services, the items of this frame, courtship and the owner's colour.
    IChaoAutonomyLocation? Location,
    Node3D World,
    IEnumerable<FruitTree> FruitSlots,
    IEnumerable<ToyCar> Toys,
    Vector3? FruitCarrier,
    WateringCan? WateringCan,
    GardenCourtship? Courtship,
    string Color,
    // Body services the owner keeps (shared with throw and landing code outside the loop).
    ChaoMotion Motion,
    ChaoDistress Distress,
    ChaoImpact Impact,
    AudioStreamPlayer3D? SwimSound,
    ChaoInteractionLayer Interaction,
    // Reserved for a player offer: the loop only keeps physiology running.
    bool Reserved,
    // Random source. Today the global GD.Randf (consumption unchanged).
    Func<float> Random,
    // U.8.5е: no owner hooks: the petting session is the Chao's own (its layer), a finished meal is
    // the step's result, the call's leader is the garden's player and the water effects are the
    // executor's own component.
    // U.8.3а: what the area offers (ChaoAutonomyEnvironment.For(zone)); null = Mori Garden.
    ChaoAutonomyEnvironment? Environment=null,
    IChaoFieldActivity? FieldActivity=null)
{
    internal ChaoAutonomyEnvironment Place=>Environment ?? ChaoAutonomyEnvironment.Garden;
}

// A location can supply an activity with its own target, traversal and choreography.
// The executor still owns the ordering, physics gates and player intervention.
internal interface IChaoFieldActivity : IChaoDecisionSource
{
    void ValidateRestSupport();
    void AdvanceActivityTime(float dt);
    void CallEnded();
    void RouteInterrupted(string reason);
    void RefreshTarget(float dt);
    void StepObjectAction(float dt,bool mayChoose);
    void FaceThought(float dt);
    void ThoughtInterrupted();
    bool TraverseWater(float dt);
    bool MoveToTarget(float dt);
    void PresentAtTarget(float dt);
    void SaveCare();
    Vector3 PlayerPosition { get; }
    bool InWater { get; }
    object ThoughtOwner { get; }
}

internal enum ChaoStartAttempt { NoCandidate, Started, Retry }

internal interface IChaoDecisionSource
{
    bool PrepareDecision();
    ChaoStartAttempt TryStartDecision();
}

internal interface IChaoAutonomyActivities : IChaoDecisionSource
{
    ChaoIndividualAction Individual { get; }
    bool Allows(ChaoActivity activity);
    void PauseWander();
    void ObserveWander(Vector3? goal,WanderStatus status,int replans);
}

internal interface IChaoAutonomyLocation
{
    Vector3 PlayerPosition { get; }
    float PresentationTime { get; }
    double ActivitySeconds { get; }
    bool SocialOwns(CharacterBody3D body);
    Vector3 ConstrainGoal(GardenZone area,Vector3 point,bool allowWater);
    Vector3 SocialWanderGoal(CharacterBody3D body,Node3D art,PetState state,string id,Vector3 goal,ChaoWander route);
}

// U.8.3а: the environment of an area, the same for every Chao in it (one function of the zone, not a
// per-Chao switch). Mori Garden: everything a resident does there; Coastal Cove: leisure and land goals
// of the cove; Expedition (and other areas): nothing of the garden.
internal readonly record struct ChaoAutonomyEnvironment(
    // Garden places: courtship seat, rock route, interests, fruit reaction, island nap, perch choice,
    // the upper-platform exit and the garden pond in the body's physics.
    bool HomeGarden,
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
    // service for every Chao in it.
    GardenZone Zone)
{
    internal static readonly ChaoAutonomyEnvironment Garden=For(GardenZone.Garden);
    internal static ChaoAutonomyEnvironment For(GardenZone zone,bool coordinatorSuspended=false)=>new(
        HomeGarden:zone==GardenZone.Garden,
        Coordinated:!coordinatorSuspended && zone is GardenZone.Garden or GardenZone.CoastalCove,
        LeisurePlaces:zone is GardenZone.Garden or GardenZone.CoastalCove,
        WaterCounts:zone==GardenZone.Garden,
        CoveLand:zone==GardenZone.CoastalCove,
        GardenLandmarks:zone==GardenZone.Garden,
        Zone:zone);
}

// U.8.2: an item list read only when a step first enumerates it, and then reused for the rest of the
// frame (Mori's fruit slots and toys were read lazily at the step that used them).
internal sealed class ChaoDeferredItems<T>(Func<IEnumerable<T>> source) : IEnumerable<T>
{
    private IEnumerable<T>? items;
    public IEnumerator<T> GetEnumerator()=>(items ??= source()).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>GetEnumerator();
}
