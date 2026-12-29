using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mori;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TamagochiNeed { Hunger, Fatigue, Boredom, SocialNeed }
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NeedUrgency { Low, Moderate, High, Critical }
public enum NeedActionContext { None, ShortSafe, LongOptional }
public sealed record NeedPriority(TamagochiNeed Need,float Value,NeedUrgency Level,float Weight,
    bool CanInterruptCurrentAction,double LevelSeconds,string Reason);
public sealed record NeedEvaluation(IReadOnlyList<NeedPriority> Priorities);

// A view of the existing meters, plus runtime-only classification/history.
// It never owns another fullness, energy or fun value and never selects actions.
public sealed class TamagochiNeeds
{
    private readonly PetState pet;
    private readonly Dictionary<TamagochiNeed,(NeedUrgency Level,double Seconds)> levels=new();
    private static readonly TamagochiNeed[] AllNeeds=Enum.GetValues<TamagochiNeed>();
    private double aloneSeconds;
    // Points on the shared 0–100 need scale that a context asked about, with their latched state.
    private readonly Dictionary<(TamagochiNeed Need,float Point),bool> crossings=new();
    private readonly Dictionary<(TamagochiNeed Need,float Point),float> bands=new();
    // The same 5-point band the urgency levels use to fall back (a level drops below level*25-5).
    public const float HysteresisBand=5;
    public const float AwakeSocialRate=.02f, SleepingSocialRate=.001f, LonelySocialRate=.015f;
    public const double LonelyAfterSeconds=1200;
    internal TamagochiNeeds(PetState pet) => this.pet=pet;
    internal TamagochiNeeds CopyFor(PetState owner)
    {
        var copy=new TamagochiNeeds(owner){aloneSeconds=aloneSeconds};
        foreach(var entry in levels)copy.levels[entry.Key]=entry.Value;
        foreach(var entry in crossings)copy.crossings[entry.Key]=entry.Value;
        foreach(var entry in bands)copy.bands[entry.Key]=entry.Value;
        return copy;
    }
    public float Hunger => 100-Meter(pet.Fullness);
    public float Fatigue => 100-Meter(pet.Energy);
    public float Boredom => 100-Meter(pet.Fun);
    public float SocialNeed => Meter(pet.SocialNeed);
    private static float Meter(float value) => float.IsFinite(value) ? Math.Clamp(value,0,100) : throw new ArgumentException("A need meter is not finite.");
    private float Value(TamagochiNeed need) => need switch
    { TamagochiNeed.Hunger=>Hunger,TamagochiNeed.Fatigue=>Fatigue,TamagochiNeed.Boredom=>Boredom,_=>SocialNeed };
    private void Refresh()
    {
        foreach(var need in AllNeeds)
        {
            float value=Value(need);
            var raw=(NeedUrgency)(value>=75 ? 3 : value>=50 ? 2 : value>=25 ? 1 : 0);
            if(!levels.TryGetValue(need,out var previous)){levels[need]=(raw,0);continue;}
            int level=(int)previous.Level;
            if(raw>previous.Level)level=(int)raw;
            else while(level>0 && value<level*25-5)level--;
            levels[need]=((NeedUrgency)level,level==(int)previous.Level ? previous.Seconds : 0);
        }
    }
    internal void Advance(float seconds,bool sleeping)
    {
        double prior=aloneSeconds;
        if(!sleeping)aloneSeconds=Math.Min(1e9,aloneSeconds+seconds);
        // Integrate only the portion of this tick actually past the loneliness threshold.
        double lonelyTime=sleeping ? 0 : Math.Max(0,aloneSeconds-LonelyAfterSeconds)-Math.Max(0,prior-LonelyAfterSeconds);
        pet.SocialNeed=Math.Clamp(pet.SocialNeed+seconds*(sleeping ? SleepingSocialRate : AwakeSocialRate)+(float)lonelyTime*LonelySocialRate,0,100);
        Refresh();
        foreach(var key in AllNeeds){var state=levels[key];levels[key]=(state.Level,Math.Min(1e9,state.Seconds+seconds));}
        // Latched points follow every physiological step, so reading them (diagnostics) never decides.
        foreach(var point in crossings.Keys.ToArray())Past(point.Need,point.Point,bands[point]);
    }
    internal void PositiveContact(float relief)
    { pet.SocialNeed=Math.Clamp(pet.SocialNeed-relief,0,100);aloneSeconds=0;Refresh(); }
    internal int UrgencySignature(out bool urgent)
    {
        Refresh();
        urgent=levels[TamagochiNeed.Hunger].Level>=NeedUrgency.High || levels[TamagochiNeed.Fatigue].Level>=NeedUrgency.High;
        int signature=0;
        foreach(var need in AllNeeds) signature=(signature<<2)|(int)levels[need].Level;
        return signature;
    }

    // A context's point on the shared scale (e.g. expedition sleep at Fatigue 60): passed above the
    // point, and it stays passed until the value falls below point - band.
    public bool Past(TamagochiNeed need,float point,float band=HysteresisBand)
    {
        float value=Value(need);
        bool was=Latched(need,point);
        bool now=value>point || was && band>0 && value>point-band;
        crossings[(need,point)]=now;bands[(need,point)]=band;
        return now;
    }
    public bool Latched(TamagochiNeed need,float point)=>crossings.TryGetValue((need,point),out bool latched) && latched;

    public NeedEvaluation Evaluate(NeedActionContext context=NeedActionContext.None)
    {
        Refresh();
        return new(AllNeeds.Select(need=>
        {
            var state=levels[need];float value=Value(need);bool essential=need is TamagochiNeed.Hunger or TamagochiNeed.Fatigue;
            float weight=Math.Clamp(value/100*(essential ? .92f : .76f)+(state.Level==NeedUrgency.Critical ? .06f : 0)+(float)Math.Min(.06,state.Seconds/6000),0,1);
            bool interrupt=essential && state.Level>=NeedUrgency.High && context==NeedActionContext.LongOptional;
            return new NeedPriority(need,value,state.Level,weight,interrupt,state.Seconds,
                $"{need}: {state.Level}, {value:0.0}/100; same level for {state.Seconds:0}s. "+
                (interrupt ? "May interrupt a long optional action." : "No immediate interruption; finish a short safe action."));
        }).ToArray());
    }
    public static NeedEvaluation EvaluateNeeds(PetState pet,NeedActionContext context=NeedActionContext.None) => pet.Needs.Evaluate(context);
}
