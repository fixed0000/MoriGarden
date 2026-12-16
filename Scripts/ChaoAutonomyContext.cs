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
    Func<GardenActivityAdapter> Actor,
    // State: the Chao's PetState and its id (wander pauses, reservations).
    PetState State,
    string Id,
    // Environment: the garden scene (social use, social wander goal, garden clock), null outside it;
    // the items of this frame; the courtship scene part and the owner's colour for it.
    GardenGame? Garden,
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
    AudioStreamPlayer3D SwimSound,
    // Physiology step of this owner (garden context or its standalone one, U.6).
    Action<float> StepPhysiology,
    // Reserved for a player offer: the loop only keeps physiology running.
    bool Reserved,
    // Random source. Today the global GD.Randf (consumption unchanged).
    Func<float> Random,
    // ---- U.8.2: what Mori's loop still does differently (all default to the resident's behaviour). ----
    // Rules: the switches of ChaoAutonomyVariant; null = the resident's rules.
    ChaoAutonomyVariant? Variant=null,
    // U.8.3 (row 17, decision 3): the owner's petting session ends with the touch (Mori).
    Action? TouchEnded=null,
    // A meal finished in this frame: the owner saves at once (Mori). The resident reports it as the
    // step's result instead.
    Action? MealFinished=null,
    // U.8.3 (row 15, decision 2): the live leader of a call (Mori follows the player as he moves).
    Vector3 Leader=default,
    // The owner's wake ring on the water (Mori): visible; pulse = also set its breathing scale.
    Action<bool,bool>? Wake=null,
    // U.8.3 (rows 2, 4, 5; decision 1): the owner's ground filter of a point (Mori: KeepInGarden: pond,
    // trees, kitchen; allowWater). Null: no filter (resident).
    Func<Vector3,bool,Vector3>? Keep=null,
    // The owner's splashes while paddling (Mori).
    Action<bool>? Splash=null,
    // U.8.3а: what the area offers (ChaoAutonomyEnvironment.For(zone)); null = Mori Garden.
    ChaoAutonomyEnvironment? Environment=null)
{
    internal ChaoAutonomyVariant Rules=>Variant ?? ChaoAutonomyVariant.Resident;
    internal ChaoAutonomyEnvironment Place=>Environment ?? ChaoAutonomyEnvironment.Garden;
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
    bool GardenLandmarks)
{
    internal static readonly ChaoAutonomyEnvironment Garden=For(GardenZone.Garden);
    internal static ChaoAutonomyEnvironment For(GardenZone zone,bool coordinatorSuspended=false)=>new(
        HomeGarden:zone==GardenZone.Garden,
        Coordinated:!coordinatorSuspended && zone is GardenZone.Garden or GardenZone.CoastalCove,
        LeisurePlaces:zone is GardenZone.Garden or GardenZone.CoastalCove,
        WaterCounts:zone==GardenZone.Garden,
        CoveLand:zone==GardenZone.CoastalCove,
        GardenLandmarks:zone==GardenZone.Garden);
}

// U.8.2: the remaining differences of Mori's loop as data. Every switch defaults to the resident's
// behaviour; GardenGame sets Mori's values in ONE place (MoriRules). U.8.3 removed the resident-canon
// switches; what remains is Mori's mechanics, decided in U.8.4–U.8.5 (designer decisions 1–6).
internal sealed record ChaoAutonomyVariant
{
    internal static readonly ChaoAutonomyVariant Resident=new();
    // U.8.3 (row 6; decisions 3, 6): Mori's swim trip (SwimmingTrip, started with the wander decision,
    // steered in the walk) instead of the resident's swim outing that owns the frame.
    internal bool TripSwim { get; init; }
    // U.8.3 (row 16; decision 2): the call counts down after leisure, just before the walk (Mori);
    // before that, "called" is only "the call timer runs".
    internal bool CallAfterLeisure { get; init; }
    // U.8.3 (row 15; decision 2): the call follows the live Leader and ends on arrival (flat distance
    // 1.25 m, Mori); resident: the fixed call point, 1.2 m, until the timer ends.
    internal bool LiveCall { get; init; }
    // U.8.3 (row 9; decision 5): the gait rate of the walk to the bed (resident 12/s, Mori 6/s) and
    // whether it advances only while the rest executor leaves the pose to the loop (Mori).
    internal float RestGait { get; init; }=12;
    internal bool RestGaitWithPose { get; init; }
    // U.8.3 (row 5; decision 1): leaving the pond leads to this exit (Mori: GardenArt.SwimExit);
    // null: the resident keeps its wander goal.
    internal Vector3? PondExit { get; init; }
    // U.8.3 (row 2; decision 1): wander pick radius and the hold after a found goal (base + 2r),
    // and whether a new pick forgets being blocked (resident).
    internal float WanderRadius { get; init; }=4.7f;
    internal float WanderHold { get; init; }=4.6f;
    internal bool ClearBlockedOnPick { get; init; }=true;
    // U.8.4 (row 7; decision 8, U.8.3 designer decision б): a rock route holds the next wander decision
    // this long (Mori 3 s). Without it a wander pick every few seconds breaks the wall steering on a
    // blocked rock route (mountain-check "mori-blocked"); the shared rule is decided in U.8.4.
    internal float? CliffRoam { get; init; }
}

// U.8.2: an item list read only when a step first enumerates it, and then reused for the rest of the
// frame (Mori's fruit slots and toys were read lazily at the step that used them).
internal sealed class ChaoDeferredItems<T>(Func<IEnumerable<T>> source) : IEnumerable<T>
{
    private IEnumerable<T>? items;
    public IEnumerator<T> GetEnumerator()=>(items ??= source()).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>GetEnumerator();
}
