using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mori;

internal static class GardenDecisionBaseline
{
    internal static string Run()
    {
        var random=new Random(71341);
        int[] counts=new int[6];
        using var data=new MemoryStream();
        using var writer=new BinaryWriter(data);
        for(int i=0;i<12000;i++)
        {
            var pet=new PetState {
                Energy=random.Next(101), Fullness=random.Next(101), Fun=random.Next(101), SocialNeed=random.Next(101),
                Personality=new TamagochiPersonality {
                    Energetic=random.Next(-100,101), Curious=random.Next(-100,101), Fickle=random.Next(-100,101),
                    Solitude=random.Next(-100,101), BigEater=random.Next(-100,101), Carefree=random.Next(-100,101)
                }
            };
            pet.ActivityHabits.Entries["Play"]=new(){Bias=.1f,ExperienceCount=1};
            var choices=Enum.GetValues<TamagochiActivity>().Select(a=>new ActivityAvailability(a,random.Next(5)>0,"fixture",8,
                ActivityInterruptibility.LongOptional,random.Next(5)>0 ? 1 : 0)).ToArray();
            var coordinator=new TamagochiActivityCoordinator(new Random(i));
            if(i%3==0){coordinator.Adopt((TamagochiActivity)(i%6),"previous",ActivityInterruptibility.LongOptional);coordinator.Complete();}
            if(i%7==0){coordinator.Adopt((TamagochiActivity)(i%6),"previous",ActivityInterruptibility.LongOptional);coordinator.Fail("fixture");}
            var selected=coordinator.Choose(pet,choices,new GardenRhythmContext(i%600,"garden","fixture",true));
            if(selected is {} activity)counts[(int)activity]++;
            writer.Write(selected is {} a ? (int)a : -1);
            foreach(var row in coordinator.Scores)
            {
                writer.Write(row.Availability.Available);
                writer.Write(row.BaseScore);writer.Write(row.Score);writer.Write(row.RandomVariation);
            }
        }
        return Convert.ToHexString(SHA256.HashData(data.ToArray()))+" "+string.Join(",",counts);
    }
}
