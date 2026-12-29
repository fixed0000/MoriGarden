using System;
using System.Linq;

namespace Mori;

internal sealed record TamagochiParent(string Id,PetState State,string Color);

// Birth-time generation into the existing PetState, never a parallel set of abilities or DNA.
internal static class TamagochiGenetics
{
    internal static GardenEggState Create(TamagochiParent a,TamagochiParent b,Random random)
    {
        if(!DiscoveryMemory.ValidId(a.Id) || !DiscoveryMemory.ValidId(b.Id) || a.Id==b.Id)throw new ArgumentException("Two distinct stable parent IDs are required");
        // Read legacy parents without normalizing or changing their original state.
        TamagochiStatistics Stats(PetState p)=>p.Statistics ?? TamagochiStatistics.Legacy(p.Swim,p.Fly,p.Run,p.Power,p.Stamina,p.Luck,p.Intelligence);
        TamagochiPersonality Traits(PetState p)=>p.Personality ?? new(){Curious=p.Curiosity,Kindness=p.Kindness,BigEater=p.Glutton ? 75 : 0,Energetic=p.Crybaby ? -75 : 0};
        var sa=Stats(a.State);var sb=Stats(b.State);var pa=Traits(a.State);var pb=Traits(b.State);
        var child=PetState.NewEgg();child.GardenEggs.Clear();
        foreach(string name in TamagochiStatistics.Names)
        {
            var stat=child.Stat(name);int grade=random.Next(2)==0 ? sa.Get(name).Grade : sb.Get(name).Grade;
            if(random.NextDouble()<.20)grade+=random.Next(2)==0 ? -1 : 1;
            stat.Grade=Math.Clamp(grade,0,TamagochiStatistics.Hidden(name) ? 255 : 5);stat.Level=stat.Points=stat.Progress=0;
        }
        var personality=new TamagochiPersonality();
        foreach(var trait in typeof(TamagochiPersonality).GetProperties().Where(p=>p.PropertyType==typeof(int) && p.CanWrite))
        {
            int x=(int)trait.GetValue(pa)!,y=(int)trait.GetValue(pb)!;double mode=random.NextDouble();
            int value=mode<.4 ? x : mode<.8 ? y : (int)Math.Round((x+y)/2d);
            trait.SetValue(personality,Math.Clamp(value+random.Next(-5,6)+random.Next(-5,6),-100,100));
        }
        child.Personality=personality;
        child.Sociability=Math.Clamp((random.Next(2)==0 ? a.State.Sociability : b.State.Sociability)+random.Next(-5,6),0,100);
        bool Flag(bool x,bool y)=>random.NextDouble()<.10 ? random.Next(2)==0 : random.Next(2)==0 ? x : y;
        child.Clumsy=Flag(a.State.Clumsy,b.State.Clumsy);child.Dexterous=Flag(a.State.Dexterous,b.State.Dexterous);
        child.LikesToyCars=Flag(a.State.LikesToyCars,b.State.LikesToyCars);
        string Favorite(string x,string y,string fallback)=>random.NextDouble()<.75 ? random.Next(2)==0 ? x : y : fallback;
        child.FavoriteFruit=Favorite(a.State.FavoriteFruit,b.State.FavoriteFruit,child.FavoriteFruit);
        child.FavoriteToy=Favorite(a.State.FavoriteToy,b.State.FavoriteToy,child.FavoriteToy);
        child.FavoriteInstrument=Favorite(a.State.FavoriteInstrument,b.State.FavoriteInstrument,child.FavoriteInstrument);
        string color=random.Next(2)==0 ? a.Color : b.Color;child.Name=color+" Tamagochi";
        return new(){Color=color,Tamagochi=child,ParentIds=new[]{a.Id,b.Id}};
    }
}
