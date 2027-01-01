using System;
using System.Collections.Generic;

namespace Mori;

public enum WeatherSpell { Clear,Overcast,Fog,Wind,Rain,Storm }
public enum DayPart { Morning,Afternoon,Evening,Night }
// One spell of weather in a part of a day; the seconds count from dawn. The rest of the part is clear.
public readonly record struct PlannedSpell(WeatherSpell Kind,float From,float Until);

// The weather of every place, written down beforehand from the save's own number: the same day always has the same weather,
// so the news in the plaza can tell the truth. MeadowWeather plays it, PlazaNews reads it out.
public static class WeatherPlan
{
    public const int Parts=4;public const float PartSeconds=(float)GardenDayCycle.Period/Parts,GatherSeconds=16,ClearSeconds=18;
    // A day of the plan begins with the dawn, twenty seconds before the cycle does.
    private const double Dawn=GardenDayCycle.ClockOffset+20;
    public static long DayOf(double seconds)=>(long)Math.Floor((seconds+Dawn)/GardenDayCycle.Period);
    public static float Since(double seconds)=>(float)((((seconds+Dawn)%GardenDayCycle.Period)+GardenDayCycle.Period)%GardenDayCycle.Period);
    public static DayPart PartOf(double seconds)=>(DayPart)Math.Clamp((int)(Since(seconds)/PartSeconds),0,Parts-1);
    // The gardens know every weather, the meadow its showers; the other places keep their clear sky.
    public static bool Changes(string area)=>Garden(area) || area==WorldCatalog.Meadow;
    private static bool Garden(string area)=>area is "garden" or WorldCatalog.Cove or WorldCatalog.Isle or WorldCatalog.Village;

    public static IReadOnlyList<PlannedSpell> Of(int seed,string area,long day)
    {
        var plan=new PlannedSpell[Parts];if(!Changes(area))return plan;
        ulong state=14695981039346656037UL;foreach(char c in area)state=(state^c)*1099511628211UL;state^=(ulong)(uint)seed*0x9E3779B97F4A7C15UL;state^=(ulong)day*0xD1B54A32D192ED03UL;
        double Next(){state+=0x9E3779B97F4A7C15UL;ulong z=state;z=(z^(z>>30))*0xBF58476D1CE4E5B9UL;z=(z^(z>>27))*0x94D049BB133111EBUL;return ((z^(z>>31))>>11)/(double)(1UL<<53);}
        for(int part=0;part<Parts;part++)
        {
            double any=Next(),which=Next(),storm=Next(),place=Next(),length=Next();
            if(any>=(Garden(area) ? .48 : .32))continue;
            var kind=!Garden(area) || which<.46 ? WeatherSpell.Rain : which<.64 ? WeatherSpell.Wind : which<.82 ? WeatherSpell.Fog : WeatherSpell.Overcast;
            if(kind==WeatherSpell.Rain && Garden(area) && storm<.28)kind=WeatherSpell.Storm;
            float lasts=kind is WeatherSpell.Rain or WeatherSpell.Storm ? 104+34*(float)length : 84+46*(float)length,from=part*PartSeconds+4+(PartSeconds-lasts-6)*(float)place;
            plan[part]=new(kind,from,from+lasts);
        }
        return plan;
    }
    // What the sky does at a moment: the spell, how long it has been going on and how long it still will.
    public static (WeatherSpell Kind,float Gone,float Left) At(int seed,string area,double seconds)
    {
        float now=Since(seconds);var spell=Of(seed,area,DayOf(seconds))[(int)PartOf(seconds)];
        return spell.Kind!=WeatherSpell.Clear && now>=spell.From && now<spell.Until ? (spell.Kind,now-spell.From,spell.Until-now) : (WeatherSpell.Clear,0,1);
    }
    public static string Name(WeatherSpell spell)=>spell switch { WeatherSpell.Overcast=>"clouds",WeatherSpell.Fog=>"fog",WeatherSpell.Wind=>"wind",WeatherSpell.Rain=>"rain",WeatherSpell.Storm=>"a thunderstorm",_=>"a clear sky" };
}
