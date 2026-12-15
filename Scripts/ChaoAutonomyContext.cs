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
    Func<float> Random);
