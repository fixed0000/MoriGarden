using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// U.6 measurement for the seeded garden and expedition simulations. It reads only views that exist
// before and after the physiology migration (the old sleep flags, Mood.Now as the clock of advanced
// state time, the real meters), so the same probe measures both versions.
internal sealed class PhysiologyProbe
{
    private sealed class Track
    {
        public double StartClock=double.NaN, LastClock, SleepSeconds, RestSeconds, HeldSeconds, Seconds;
        public int SleepEpisodes, NaturalWakes, InterruptedWakes, Samples;
        public bool WasSleeping;
        public float EnergyStart=float.NaN, EnergyMin=float.MaxValue, EnergyEnd, FullnessStart=float.NaN, FullnessEnd, FunEnd, SocialEnd, JoyEnd;
        public double EnergySum, FullnessSum;
    }
    private readonly Dictionary<string,Track> tracks=new();

    public void Sample(string id,PetState pet,bool sleeping,bool resting,bool held,float dt)
    {
        if(!tracks.TryGetValue(id,out var t))tracks[id]=t=new Track();
        if(double.IsNaN(t.StartClock)){t.StartClock=pet.Mood.Now;t.EnergyStart=pet.Energy;t.FullnessStart=pet.Fullness;}
        t.LastClock=pet.Mood.Now;t.Seconds+=dt;t.Samples++;
        if(sleeping)t.SleepSeconds+=dt;
        if(resting)t.RestSeconds+=dt;
        if(held)t.HeldSeconds+=dt;
        if(sleeping && !t.WasSleeping)t.SleepEpisodes++;
        if(!sleeping && t.WasSleeping){if(pet.Energy>=99.5f)t.NaturalWakes++;else t.InterruptedWakes++;}
        t.WasSleeping=sleeping;
        t.EnergyMin=Math.Min(t.EnergyMin,pet.Energy);t.EnergyEnd=pet.Energy;t.FullnessEnd=pet.Fullness;t.FunEnd=pet.Fun;t.SocialEnd=pet.SocialNeed;t.JoyEnd=pet.Joy;
        t.EnergySum+=pet.Energy;t.FullnessSum+=pet.Fullness;
    }

    public object Result() => tracks.OrderBy(e=>e.Key,StringComparer.Ordinal).ToDictionary(e=>e.Key,e=>
    {
        var t=e.Value;
        return (object)new
        {
            simulatedSeconds=Math.Round(t.Seconds,2),stateSeconds=Math.Round(t.LastClock-t.StartClock,2),
            sleepSeconds=Math.Round(t.SleepSeconds,1),restSeconds=Math.Round(t.RestSeconds,1),heldSeconds=Math.Round(t.HeldSeconds,1),
            sleepEpisodes=t.SleepEpisodes,naturalWakes=t.NaturalWakes,interruptedWakes=t.InterruptedWakes,
            energy=new{start=Math.Round(t.EnergyStart,2),min=Math.Round(t.EnergyMin,2),end=Math.Round(t.EnergyEnd,2),mean=Math.Round(t.EnergySum/Math.Max(1,t.Samples),2)},
            fullness=new{start=Math.Round(t.FullnessStart,2),end=Math.Round(t.FullnessEnd,2),mean=Math.Round(t.FullnessSum/Math.Max(1,t.Samples),2)},
            funEnd=Math.Round(t.FunEnd,2),socialEnd=Math.Round(t.SocialEnd,2),joyEnd=Math.Round(t.JoyEnd,2)
        };
    });
}

public partial class GardenGame
{
    private PhysiologyProbe? physiologyProbe;

    private void SampleGardenPhysiology(float dt)
    {
        physiologyProbe??=new();
        physiologyProbe.Sample("main",pet,sleeping || moriIslandNap.IsNapping,sharedRest.Uses(friend),carrying,dt);
        foreach(var egg in GardenResidents.Where(e=>e.Tamagochi!=null))
            physiologyProbe.Sample(egg.Data.Id,egg.Tamagochi!,egg.SleepingView,sharedRest.Uses(egg),egg.IsCarried,dt);
    }

    private void SampleExpeditionPhysiology(ExpeditionTeam team,float dt)
    {
        physiologyProbe??=new();
        foreach(var m in team.Members)physiologyProbe.Sample(m.Pet.Id,m.Pet.State,m.Sleeping,m.RestingHere,m.Held,dt);
    }
}
