using System;
using Mori;

internal static class JumpProfileChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var pet=new PetState();
        pet.EnsureStatistics();
        foreach(float dt in new[]{1f/30,1f/60,1f/120})
        {
            foreach(int fixedPoints in new[]{0,50,200,400,1000,3266})
            {
                float previousRun=-1,previousPower=-1;
                for(int points=0;points<=3266;points++)
                {
                    pet.Run=points;pet.Power=fixedPoints;
                    float run=TamagochiTraversalProfile.WaterJump(pet).LandingRange(0,dt);
                    pet.Run=fixedPoints;pet.Power=points;
                    float power=TamagochiTraversalProfile.WaterJump(pet).LandingRange(0,dt);
                    if(run<previousRun || power<previousPower)
                        throw new Exception($"Non-monotonic Run or Power: {dt}, {fixedPoints}, {points}");
                    previousRun=run;previousPower=power;
                }
                check(true,$"Exhaustive monotonic Run/Power range at {fixedPoints} Points, dt={dt}");
            }
            pet.Power=pet.Run=0;
            var weak=TamagochiTraversalProfile.WaterJump(pet);
            check(weak.DescendingTime(-.45f,dt)>weak.DescendingTime(0,dt) &&
                weak.DescendingTime(0,dt)>weak.DescendingTime(.45f,dt),"Landing height changes flight time");
            check(weak.LandingRange(weak.Apex(dt)+.001f,dt)==0,"Above the apex is unreachable");
            check(TamagochiTraversalProfile.Drop(2).Apex(dt)==0 &&
                TamagochiTraversalProfile.Drop(2).LandingRange(0,dt)==0,"A drop has no upward impulse");
        }
    }
}
