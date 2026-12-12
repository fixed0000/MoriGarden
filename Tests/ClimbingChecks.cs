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
        foreach(int stamina in new[]{0,50,400,1600,3266})
        {
            var pet=new PetState{Stamina=stamina};
            float reach=0,pace=0,descent=0,seconds=float.PositiveInfinity;
            for(int points=0;points<=3266;points++)
            {
                pet.Power=points;
                float nextReach=ChaoTraversalProfile.ClimbReach(pet);
                float nextPace=ChaoTraversalProfile.ClimbSpeed(pet);
                float nextDescent=ChaoTraversalProfile.DescentSpeed(pet);
                float nextSeconds=ChaoTraversalProfile.ClimbSeconds(pet,1.7f);
                if(nextReach<reach || nextPace<pace || nextDescent<descent || nextSeconds>seconds)
                    throw new InvalidOperationException($"Non-monotonic climbing at Power {points} Stamina {stamina}");
                reach=nextReach;pace=nextPace;descent=nextDescent;seconds=nextSeconds;
            }
            check(reach>0,$"Monotonic climb progression across Power at Stamina {stamina}");
        }
        foreach(int power in new[]{0,50,400,1600,3266})
        {
            var pet=new PetState{Power=power};
            float grip=0, ascentPace=ChaoTraversalProfile.ClimbSpeed(pet);
            for(int points=0;points<=3266;points++)
            {
                pet.Stamina=points;
                float next=ChaoTraversalProfile.GripSeconds(pet);
                if(next<grip || ChaoTraversalProfile.ClimbSpeed(pet)!=ascentPace)
                    throw new InvalidOperationException($"Grip or pace regression at Power {power} Stamina {points}");
                grip=next;
            }
            check(grip>10,$"Stamina extends reach and preserves base pace at Power {power}");
        }
        check(ChaoTraversalProfile.CanReachClimbTop(weak,0,1.7f) &&
              ChaoTraversalProfile.CanReachClimbTop(weak,5,6.7f) &&
              !ChaoTraversalProfile.CanReachClimbTop(weak,5,7f) &&
              !ChaoTraversalProfile.CanReachClimbTop(weak,5,4f),"Reach uses relative height and permits a weak Chao on a low face");
        check(ChaoTraversalProfile.FlightSkill(weak)==0,"Untrained Fly starts at zero skill");
        strong.Stat("Fly").Points=100000;
        check(ChaoTraversalProfile.FlightSkill(strong)==1,"Flight normalization is bounded");
    }
}
