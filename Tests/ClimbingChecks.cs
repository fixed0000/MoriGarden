using System;
using Mori;

internal static class ClimbingChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var weak=new PetState{Energy=100,Joy=100};
        var strong=new PetState{Energy=100,Joy=100};strong.Stat("Power").Points=2500;
        check(ChaoTraversalProfile.ClimbSpeed(strong)>ChaoTraversalProfile.ClimbSpeed(weak),"Power increases the shared climbing pace");
        foreach(var pet in new[]{weak,strong})
        {
            float speed=ChaoTraversalProfile.ClimbSpeed(pet);
            check(Math.Abs(ChaoRace.Pace(pet,RaceSurface.Power,1)-speed)<.00001f,"Race Power traversal uses the shared climbing profile");
            check(ChaoTraversalProfile.MountSeconds(pet) is >=.6f and <=1.05f,"Pull-up duration stays bounded");
        }
        check(ChaoTraversalProfile.MountSeconds(strong)<=ChaoTraversalProfile.MountSeconds(weak),"Stronger climbers pull up faster");
        check(ChaoTraversalProfile.FlightSkill(weak)==0,"Untrained Fly starts at zero skill");
        strong.Stat("Fly").Points=100000;
        check(ChaoTraversalProfile.FlightSkill(strong)==1,"Flight normalization is bounded");
    }
}
