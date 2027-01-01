using System;
using System.Linq;

namespace Mori;

public sealed record GardenRhythmContext(double GardenSeconds,string AreaId,string StableTamagochiId,bool UseGardenTime,double PersonalPhaseOffset=0)
{
    public bool Enabled=>UseGardenTime && AreaId is "garden" or "coastal-cove" or WorldCatalog.Isle or WorldCatalog.Village && double.IsFinite(GardenSeconds) && !string.IsNullOrWhiteSpace(StableTamagochiId);
    // FNV-1a over explicitly ordered UTF-16 LE bytes, independent of runtime hashes.
    public static double OffsetFor(string id)
    {
        if(string.IsNullOrWhiteSpace(id))return 0;
        uint hash=2166136261;
        foreach(char c in id){hash=unchecked((hash^(byte)c)*16777619);hash=unchecked((hash^(byte)(c>>8))*16777619);}
        return -20+40*(hash/(double)uint.MaxValue);
    }
    public static GardenRhythmContext ForPet(double seconds,string area,string id,bool enabled=true)=>new(seconds,area,id,enabled,OffsetFor(id));
}
public sealed record DailyRhythmScore(TamagochiActivity Activity,float Adjustment,float DawnContribution,float DayContribution,float DuskContribution,float NightContribution,string Reason);
public sealed record NightRestEligibility(bool Allowed,string Reason);
public static class TamagochiDailyRhythmScorer
{
    public static DailyRhythmScore Evaluate(TamagochiActivity activity,GardenRhythmContext? context)
    {
        if(context is not {Enabled:true})return new(activity,0,0,0,0,0,"No active garden time context");
        var w=GardenDayCycle.Evaluate(context.GardenSeconds+Math.Clamp(context.PersonalPhaseOffset,-20,20)).Weights;
        (float dawn,float day,float dusk,float night)=activity switch
        {TamagochiActivity.Sleep=>(.025f,0,.035f,.080f),TamagochiActivity.Play=>(.020f,.050f,.015f,-.025f),
            TamagochiActivity.Socialize=>(.010f,.030f,.045f,-.015f),TamagochiActivity.Leisure=>(.050f,.035f,.025f,-.025f),_=>(0,0,0,0)};
        float a=w.Dawn*dawn,b=w.Day*day,c=w.Dusk*dusk,d=w.Night*night;
        return new(activity,Math.Clamp(a+b+c+d,-.05f,.08f),a,b,c,d,"Personal phase weights; existing needs and availability remain authoritative");
    }
    // The garden parameters of the shared rest policy (U.6): rhythm widens readiness at night only.
    public static NightRestEligibility RestEligibility(float energy,GardenRhythmContext? context)
    {
        var readiness=TamagochiRestPolicy.SleepReadiness(energy,TamagochiRestContext.Garden,context);
        return new(readiness.Allowed,readiness.Reason);
    }
    public static object Capture(PetState pet,GardenRhythmContext? context)=>new
    {
        active=context?.Enabled ?? false, gardenSeconds=context?.GardenSeconds,areaId=context?.AreaId,
        cycle=context is {Enabled:true} ? GardenDayCycle.Evaluate(context.GardenSeconds) : null,
        personalPhaseOffset=context?.PersonalPhaseOffset ?? 0,energy=pet.Energy,
        restEligibility=RestEligibility(pet.Energy,context),safePlace=pet.GardenSleepAvailability,
        adjustments=Enum.GetValues<TamagochiActivity>().Select(a=>Evaluate(a,context)).ToArray(),
        habits=pet.ActivityHabitDiagnostics()
    };
}
