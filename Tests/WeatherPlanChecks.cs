using System;
using System.Collections.Generic;
using System.Linq;
using Mori;

// The weather written down beforehand (WeatherPlan), without any scene.
internal static class WeatherPlanChecks
{
    public static void Run(Action<bool,string> check)
    {
        string[] gardens={"garden",WorldCatalog.Cove,WorldCatalog.Isle};bool sound=true,same=true,differ=false;var kinds=new Dictionary<WeatherSpell,int>();int parts=0,wet=0,meadow=0;
        for(int seed=1;seed<=20;seed++)for(long day=0;day<100;day++)
        {
            foreach(string area in gardens)
            {
                var plan=WeatherPlan.Of(seed,area,day);same&=plan.SequenceEqual(WeatherPlan.Of(seed,area,day));differ|=!plan.SequenceEqual(WeatherPlan.Of(seed,area,day+1));
                for(int p=0;p<4;p++){parts++;kinds[plan[p].Kind]=kinds.GetValueOrDefault(plan[p].Kind)+1;if(plan[p].Kind!=WeatherSpell.Clear)sound&=plan[p].From>=p*150 && plan[p].Until<=(p+1)*150 && plan[p].Until-plan[p].From>80;}
            }
            foreach(var spell in WeatherPlan.Of(seed,WorldCatalog.Meadow,day)){meadow++;if(spell.Kind!=WeatherSpell.Clear)wet++;sound&=spell.Kind is WeatherSpell.Clear or WeatherSpell.Rain;}
        }
        check(sound,"Every spell lies inside its part of the day");check(same && differ,"The same day always has the same weather, the next one another");
        check(kinds.Count==6 && kinds[WeatherSpell.Clear] is >2700*4 and <3600*4,$"The gardens know all six: {string.Join(", ",kinds.OrderBy(k=>k.Key).Select(k=>$"{k.Key} {100.0*k.Value/parts:0} %"))}");
        check(wet/(double)meadow is >.27 and <.37,$"On the meadow it rains in {100.0*wet/meadow:0} % of the parts of a day");
        check(!WeatherPlan.Of(3,WorldCatalog.SnowPass,9).Any(s=>s.Kind!=WeatherSpell.Clear),"Other places keep their clear sky");
        bool parts4=true;for(double t=0;t<1300;t+=3){float cycle=(float)GardenDayCycle.GetCyclePosition(t);bool night=cycle is >=430 and <580;parts4&=(WeatherPlan.PartOf(t)==DayPart.Night)==night;}
        check(parts4,"Night in the news is night in the garden");
        check(WeatherPlan.DayOf(434)==0 && WeatherPlan.DayOf(436)==1 && WeatherPlan.PartOf(436)==DayPart.Morning,"A new day begins with the dawn");
        check(new PetState().WeatherSeed==0,"A save without a number draws one when it is needed");
    }
}
