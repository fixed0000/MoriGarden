using System;

namespace Mori;

// MoriGarden world-unit tuning, shared by races and garden traversal. The original
// games establish the Power/Fly dependencies, not these numerical coefficients.
internal static class ChaoTraversalProfile
{
    // Exact developmental threshold in Points. Each route still decides whether its water is traversable.
    internal static bool CanSwim(PetState pet) => pet.Swim >= 100;
    internal const float ClimbPhasePerMetre=14;
    internal static float ClimbSpeed(PetState pet) => .19f+pet.PowerAbility*.0023f;
    internal static float MountSeconds(PetState pet) => Math.Clamp(1.05f-.45f*Math.Clamp(pet.PowerAbility/600f,0,1),.6f,1.05f);
    internal static float FlightSkill(PetState pet) => Math.Clamp(pet.FlyAbility/450f,0,1);
}
