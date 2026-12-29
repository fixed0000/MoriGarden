using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public enum SkyKind { Sunny,Cloudy,Rain,Storm,Fog,Wind }
public enum SeasonKind { Spring,Summer,Autumn,Winter }

// What each Tamagochi likes and dislikes about the weather and the seasons. It belongs to the Pet from its birth, like
// its other tastes: nothing is saved, the character only shifts it. There are no seasons in the game yet; a place has
// the feel of one, and that is what the taste answers to.
public sealed record WeatherTaste(SkyKind Loved,SkyKind Disliked,SeasonKind LovedSeason,SeasonKind DislikedSeason,IReadOnlyDictionary<SkyKind,float> Weather,IReadOnlyDictionary<SeasonKind,float> Seasons)
{
    public static WeatherTaste For(string id,PetState pet)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);var temper=TamagochiConflictPolicy.Temper(pet);
        float Own(string what)=>TamagochiCreativeSkills.Individual(id,"taste/"+what)*2-1;
        float swim=pet.SwimAbility/990f,fly=pet.FlyAbility/990f;
        var sky=new Dictionary<SkyKind,float>
        {
            [SkyKind.Sunny]=.16f+.46f*Own("sun")+.14f*t.Energetic+.12f*t.Carefree,
            [SkyKind.Cloudy]=.04f+.42f*Own("clouds")+.20f*temper.Calm+.16f*t.Solitude-.10f*t.Energetic,
            // The same two tastes that decide what it does in a shower and in a gust on a walk.
            [SkyKind.Rain]=Rain(id,pet),
            [SkyKind.Wind]=Wind(id,pet),
            [SkyKind.Storm]=-.26f+.46f*Own("storm")+.22f*t.Energetic+.20f*temper.Irritable-.70f*temper.Timid,
            [SkyKind.Fog]=-.10f+.46f*Own("fog")+.24f*t.Curious+.14f*t.Solitude-.30f*temper.Timid
        };
        var seasons=new Dictionary<SeasonKind,float>
        {
            [SeasonKind.Spring]=.06f+.50f*Own("spring")+.14f*t.Kindness,
            [SeasonKind.Summer]=.50f*Own("summer")+.14f*t.Energetic+.18f*swim,
            [SeasonKind.Autumn]=.50f*Own("autumn")+.16f*t.Curious+.12f*t.BigEater,
            [SeasonKind.Winter]=-.06f+.50f*Own("winter")+.18f*t.Vitality+.10f*t.Carefree
        };
        foreach(var k in sky.Keys.ToArray())sky[k]=Math.Clamp(sky[k],-1,1);foreach(var k in seasons.Keys.ToArray())seasons[k]=Math.Clamp(seasons[k],-1,1);
        return new(sky.MaxBy(p=>p.Value).Key,sky.MinBy(p=>p.Value).Key,seasons.MaxBy(p=>p.Value).Key,seasons.MinBy(p=>p.Value).Key,sky,seasons);
    }
    // -1 (hates it) .. 1 (nothing better).
    public static float Rain(string id,PetState pet)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        return Math.Clamp(.10f+.48f*(TamagochiCreativeSkills.Individual(id,"taste/rain")*2-1)+.24f*pet.SwimAbility/990f+.18f*t.Energetic+.16f*t.Carefree-.30f*TamagochiConflictPolicy.Temper(pet).Timid,-1,1);
    }
    public static float Wind(string id,PetState pet)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        return Math.Clamp(.10f+.46f*(TamagochiCreativeSkills.Individual(id,"taste/wind")*2-1)+.24f*pet.FlyAbility/990f+.20f*t.Carefree+.16f*t.Energetic-.34f*TamagochiConflictPolicy.Temper(pet).Timid,-1,1);
    }
    public static SeasonKind? SeasonOf(string area)=>area switch
    {
        "garden"=>SeasonKind.Spring,"coastal-cove"=>SeasonKind.Summer,WorldCatalog.Meadow=>SeasonKind.Autumn,WorldCatalog.Greenhouse=>SeasonKind.Spring,
        WorldCatalog.Isle=>SeasonKind.Summer,WorldCatalog.Birches=>SeasonKind.Autumn,WorldCatalog.SnowPass=>SeasonKind.Winter,_=>null
    };
    // How the place and the sky feel to it now, -1..1: the loved and the disliked count in full, the rest only a little.
    public float Feeling(string area,SkyKind? sky)
    {
        float sum=0;
        if(sky is {} s)sum+=s==Loved ? .65f : s==Disliked ? -.65f : .25f*Weather[s];
        if(SeasonOf(area) is {} season)sum+=season==LovedSeason ? .45f : season==DislikedSeason ? -.45f : .12f*Seasons[season];
        return Math.Clamp(sum,-1,1);
    }
    public static string Name(SkyKind sky)=>sky switch{SkyKind.Sunny=>"Sunshine",SkyKind.Cloudy=>"Clouds",SkyKind.Rain=>"Rain",SkyKind.Storm=>"Thunderstorms",SkyKind.Fog=>"Fog",_=>"Wind"};
    // Joy slowly drifts with it, but the weather alone makes nobody blissful or miserable.
    public static float Drift(float joy,float feeling,float seconds)
    {
        float goal=feeling>0 ? 88 : 32;if(MathF.Abs(feeling)<.12f || feeling>0 && joy>=goal || feeling<0 && joy<=goal)return joy;
        float step=MathF.Abs(feeling)*.045f*seconds;return feeling>0 ? MathF.Min(goal,joy+step) : MathF.Max(goal,joy-step);
    }
}
