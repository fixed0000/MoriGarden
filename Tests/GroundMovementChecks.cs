using System;
using Mori;

internal static class GroundMovementChecks
{
    internal static void Run(Action<bool,string> check)
    {
        PetState Pet(int points)=>new(){Statistics=new(){Run=new(){Points=points}},StatSchemaVersion=1};
        var slow=Pet(0);
        float previous=0;
        foreach(int points in new[]{0,49,50,51,100,200,399,400,401,3266})
        {
            var pet=Pet(points);
            float pace=TamagochiWalkingPace.Evaluate(pet.Run,pet.RunAbility,false);
            check(pace>=previous && TamagochiWalkingPace.Crawls(pet.Run)==(points<50),$"Run progression at {points}");
            float travel=TamagochiCompanionWalkPolicy.ExpeditionTravelSeconds(pet,2,slow,0);
            check(Math.Abs(travel*pace-2)<.00001f,$"Planning matches walking pace at {points}");
            if(points is 50 or 51 or 400 or 401)
                check(Math.Abs(pace-previous)<.01f,$"Continuous transition at {points}");
            previous=pace;
        }
        foreach(var pair in new[]{(0,49),(49,50),(50,51),(49,3266)})
        {
            var first=Pet(pair.Item1);var second=Pet(pair.Item2);
            float travel=TamagochiCompanionWalkPolicy.ExpeditionTravelSeconds(first,4,second,4);
            check(Math.Abs(travel*TamagochiWalkingPace.Evaluate(first.Run,first.RunAbility,false)-4)<.00001f,
                $"Pair budget allows slower companion ({pair})");
            check(travel==TamagochiCompanionWalkPolicy.ExpeditionTravelSeconds(second,4,first,4),"Order independent budget");
        }
        check(TamagochiCompanionWalkPolicy.ExpeditionTravelSeconds(Pet(3266),8,slow,0)<3,"Stationary companion does not slow the travelling companion");
        check(TamagochiCompanionWalkPolicy.ExpeditionTravelSeconds(slow,100,slow,100)==55,"Bounded wait when a route is too long");
    }
}
