using System;
using Mori;

internal static class ClimbingChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var weak=new PetState{Energy=100,Joy=100};
        var strong=new PetState{Energy=100,Joy=100};strong.Stat("Power").Points=2500;
        check(TamagochiTraversalProfile.ClimbSpeed(strong)>TamagochiTraversalProfile.ClimbSpeed(weak),"Power increases the shared climbing pace");
        foreach(var pet in new[]{weak,strong})
        {
            float speed=TamagochiTraversalProfile.ClimbSpeed(pet);
            check(Math.Abs(TamagochiRace.Pace(pet,RaceSurface.Power,1)-speed)<.00001f,"Race Power traversal uses the shared climbing profile");
            check(TamagochiTraversalProfile.MountSeconds(pet) is >=.6f and <=1.05f,"Pull-up duration stays bounded");
        }
        check(TamagochiTraversalProfile.MountSeconds(strong)<=TamagochiTraversalProfile.MountSeconds(weak),"Stronger climbers pull up faster");
        foreach(int stamina in new[]{0,50,400,1600,3266})
        {
            var pet=new PetState{Stamina=stamina};
            float reach=0,pace=0,descent=0,seconds=float.PositiveInfinity;
            for(int points=0;points<=3266;points++)
            {
                pet.Power=points;
                float nextReach=TamagochiTraversalProfile.ClimbReach(pet);
                float nextPace=TamagochiTraversalProfile.ClimbSpeed(pet);
                float nextDescent=TamagochiTraversalProfile.DescentSpeed(pet);
                float nextSeconds=TamagochiTraversalProfile.ClimbSeconds(pet,1.7f);
                if(nextReach<reach || nextPace<pace || nextDescent<descent || nextSeconds>seconds)
                    throw new InvalidOperationException($"Non-monotonic climbing at Power {points} Stamina {stamina}");
                reach=nextReach;pace=nextPace;descent=nextDescent;seconds=nextSeconds;
            }
            check(reach>0,$"Monotonic climb progression across Power at Stamina {stamina}");
        }
        foreach(int power in new[]{0,50,400,1600,3266})
        {
            var pet=new PetState{Power=power};
            float grip=0, ascentPace=TamagochiTraversalProfile.ClimbSpeed(pet);
            for(int points=0;points<=3266;points++)
            {
                pet.Stamina=points;
                float next=TamagochiTraversalProfile.GripSeconds(pet);
                if(next<grip || TamagochiTraversalProfile.ClimbSpeed(pet)!=ascentPace)
                    throw new InvalidOperationException($"Grip or pace regression at Power {power} Stamina {points}");
                grip=next;
            }
            check(grip>10,$"Stamina extends reach and preserves base pace at Power {power}");
        }
        check(TamagochiTraversalProfile.CanReachClimbTop(weak,0,1.7f) &&
              TamagochiTraversalProfile.CanReachClimbTop(weak,5,6.7f) &&
              !TamagochiTraversalProfile.CanReachClimbTop(weak,5,7f) &&
              !TamagochiTraversalProfile.CanReachClimbTop(weak,5,4f),"Reach uses relative height and permits a weak Tamagochi on a low face");
        check(TamagochiTraversalProfile.FlightSkill(weak)==0,"Untrained Fly starts at zero skill");
        strong.Stat("Fly").Points=100000;
        check(TamagochiTraversalProfile.FlightSkill(strong)==1,"Flight normalization is bounded");
    }
}
