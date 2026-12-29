using System;
using System.Linq;

namespace Mori;

public sealed record GardenTamagochiSlot(int Index,string? Id,string Name,bool Egg);

// Mori is separate. The twelve existing resident places include unhatched eggs.
internal static class GardenTamagochiSlots
{
    internal const int Capacity=12;
    internal static GardenTamagochiSlot[] Capture(PetState root)
    {
        var slots=Enumerable.Range(0,Capacity).Select(i=>new GardenTamagochiSlot(i,null,"Empty slot",false)).ToArray();
        if(root.GardenEggs.Count>Capacity)throw new ArgumentException("Garden is full.");
        void Put(GardenEggState egg,int slot)
        {
            if(slot<0 || slot>=Capacity || slots[slot].Id!=null)throw new ArgumentException("Invalid or duplicate garden slot.");
            slots[slot]=new(slot,egg.Id,egg.Tamagochi is {} state ? state.Name+(egg.Hatched ? "" : " (Egg)") : TamagochiGenome.ColourTitle(egg.Color)+" Egg",!egg.Hatched);
        }
        foreach(var egg in root.GardenEggs.Where(e=>e.Slot.HasValue))Put(egg,egg.Slot!.Value);
        foreach(var egg in root.GardenEggs.Where(e=>!e.Slot.HasValue))
        {int free=Array.FindIndex(slots,s=>s.Id==null);if(free<0)throw new ArgumentException("Garden is full.");Put(egg,free);}
        return slots;
    }
    internal static GardenEggState Create(PetState root,int slot,string kind)
    {
        var slots=Capture(root);
        if(slot<0 || slot>=Capacity || slots[slot].Id!=null)throw new ArgumentException("Selected slot is occupied or unavailable.");
        if(kind is not ("tamagochi" or "egg"))throw new ArgumentException("Choose New Tamagochi or New Egg.");
        var state=kind=="egg" ? PetState.NewEgg() : new PetState();
        if(kind=="tamagochi"){state.InitializeFreshStatistics();state.InitializeFreshPersonality();}
        state.GardenEggs.Clear(); // A resident is not another garden owner.
        state.Name="New Tamagochi";state.EnsureStatistics();state.Genome=TamagochiGenome.Fresh(state.Statistics!,"White",false,Random.Shared);
        var entry=new GardenEggState{Slot=slot,Color="White",Tamagochi=state,Hatched=kind=="tamagochi",X=-2-(slot%4)*.85f,Z=6+(slot/4)*.95f};
        while(root.GardenEggs.Any(e=>e.Id==entry.Id))entry.Id=Guid.NewGuid().ToString("N");
        return entry;
    }
}
