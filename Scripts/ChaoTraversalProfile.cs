using System;

namespace Mori;

// MoriGarden world-unit tuning, shared by races and garden traversal. The original
// games establish the Power/Fly dependencies, not these numerical coefficients.
internal static class ChaoTraversalProfile
{
    // Exact developmental threshold in Points. Each route still decides whether its water is traversable.
    internal static bool CanSwim(PetState pet) => pet.Swim >= 100;
    // Shared world-unit pace across the garden and expeditions. Paddling
    // blends continuously into swimming, including across acquisition at 100.
    internal static float FreeSwimPace(PetState pet)
    {
        int ability=pet.SwimAbility;
        float blend=Math.Clamp((pet.Swim-50)/200f,0,1);
        blend=blend*blend*(3-2*blend);
        float paddle=.30f+ability*.001f;
        float swim=.65f+ability*.0019f;
        return paddle+(swim-paddle)*blend;
    }

    // The track's pace is calibrated separately. All entrants can paddle;
    // race-specific stamina and boost multipliers are applied by ChaoRace.
    internal static float RaceSwimPace(PetState pet) => .36f+pet.SwimAbility*.0042f;

    internal static bool InWater(float depth,float feetY,float surfaceY) =>
        depth>.004f && feetY<surfaceY+.08f;

    internal static bool InDeepWater(float depth,float feetY,float surfaceY) =>
        depth>.12f && InWater(depth,feetY,surfaceY);

    internal static float WaterTravelSeconds(float metres,float pace) => metres/pace;

    internal static float CrossingTimeLimit(float nominalSeconds,float energy) =>
        5+nominalSeconds*(.75f+energy*.009f);

    internal static bool CanStartSwimCrossing(PetState pet,bool clearWater,bool safeBank,float nominalSeconds) =>
        CanSwim(pet) && clearWater && safeBank && pet.Energy>=8 &&
        nominalSeconds<=CrossingTimeLimit(nominalSeconds,pet.Energy);

    internal const float ClimbPhasePerMetre=14;
    internal static float ClimbSpeed(PetState pet) => .19f+pet.PowerAbility*.0023f;
    internal static float MountSeconds(PetState pet) => Math.Clamp(1.05f-.45f*Math.Clamp(pet.PowerAbility/600f,0,1),.6f,1.05f);
    internal static float FlightSkill(PetState pet) => Math.Clamp(pet.FlyAbility/450f,0,1);
}
