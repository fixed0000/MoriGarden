using System;
using System.Linq;
using Mori;
internal static class GardenSubtypeDistribution
{
    internal static void Run()
    {
        for(int i=0;i<3;i++)
        {
            var p=new PetState {Energy=80,Fullness=80,Personality=new TamagochiPersonality
                {Curious=i==0 ? 90 : -40,Energetic=i==0 ? 85 : -80,Chatty=i==1 ? 90 : -30,Solitude=i==2 ? 80 : 0}};
            var destinations=LeisureDestinationCatalog.For(LeisureDestinationCatalog.Area);
            var rows=TamagochiLeisurePreferenceScorer.Candidates(p.History,LeisureDestinationCatalog.Area,destinations.Select(d=>d.Id));
            var social=new int[Enum.GetValues<TamagochiSocialActivityKind>().Length];var rng=new Random(1450);int calm=0,toss=0,observe=0;
            var toys=TamagochiToyAutonomy.For(p);toys.Bind("distribution-"+i);
            for(int n=0;n<20000;n++)
            {
                calm+=TamagochiLeisurePreferenceScorer.Choose(rows,rng)!.Type==LeisureDestinationType.Route ? 0 : 1;
                social[(int)TamagochiSocialActivityChoice.Order(p,Enum.GetValues<TamagochiSocialActivityKind>(),rng)[0]]++;
                toss+=toys.ChooseBallVariant(p,true,true)==BallVariant.Toss ? 1 : 0;
                observe+=rng.NextDouble()<TamagochiObservationPolicy.Probability(p) ? 1 : 0;
            }
            Console.WriteLine($"{i}: calm={calm}; social={string.Join(',',social)}; toss={toss}; observe={observe}");
        }
    }
}
