using System;
using System.Text.Json;
using Mori;

internal static class ObservationChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var p=new PetState{GardenEggs=new(),Energy=85,Fullness=85,Fun=100};p.EnsurePersonality();
        p.Personality!.Curious=-100;float low=TamagochiObservationPolicy.Probability(p);p.Personality.Curious=100;
        check(TamagochiObservationPolicy.Probability(p)>low && low>0,"existing Curious changes interest without forbidding quiet Tamagochi");
        p.Personality.Energetic=-100;float calm=TamagochiObservationPolicy.Duration(p,.5);p.Personality.Energetic=100;
        check(calm>TamagochiObservationPolicy.Duration(p,.5),"calm Tamagochi look longer; energetic Tamagochi return sooner");
        foreach(int energetic in new[]{-100,0,100})foreach(int carefree in new[]{-100,0,100})foreach(double variation in new[]{0d,1d})
        {p.Personality.Energetic=energetic;p.Personality.Carefree=carefree;float d=TamagochiObservationPolicy.Duration(p,variation);if(!float.IsFinite(d) || d<4 || d>8)throw new Exception("Observation duration bounds");}
        check(true,"all allowed duration combinations remain within 4–8 seconds");
        float healthy=TamagochiObservationPolicy.Probability(p);p.Energy=50;
        check(TamagochiObservationPolicy.Probability(p)<healthy,"fatigue reduces optional observation priority");p.Energy=85;p.Fullness=45;
        check(TamagochiObservationPolicy.Probability(p)<healthy,"hunger reduces optional observation priority");p.Fullness=10;
        check(TamagochiObservationPolicy.Probability(p)==0,"critical hunger prevents beginning an observation");p.Fullness=85;p.Energy=15;
        check(TamagochiObservationPolicy.Probability(p)==0,"critical fatigue prevents beginning an observation");p.Energy=85;
        p.EnsureStatisticsTree();string before=JsonSerializer.Serialize(p);for(int i=0;i<100;i++){TamagochiObservationPolicy.Probability(p);TamagochiObservationPolicy.Duration(p,.5);}
        check(JsonSerializer.Serialize(p)==before,"observation scoring mutates no saved state or innate traits");
    }
}
