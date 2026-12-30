using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// `--forecast-check`: what the screen in the plaza promises is what the sky then does, in every place and for two days.
public partial class GardenGame
{
    private bool forecastStarted;
    private async void RunForecastCheck()
    {
        if(forecastStarted)return;forecastStarted=true;
        try
        {
            int checks=0;void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("FORECAST: "+text);}
            SetPhysicsProcess(false);pet.WeatherSeed=0;Check(WeatherSeed!=0 && WeatherSeed==pet.WeatherSeed,"The save draws its own weather once");
            foreach(int seed in new[]{4711,90210})
            {
                pet.WeatherSeed=seed;
                foreach(var (area,go) in new (string,GardenZone)[]{("garden",GardenZone.Garden),(WorldCatalog.Cove,GardenZone.CoastalCove),(WorldCatalog.Isle,GardenZone.MarbleIsle),(WorldCatalog.Meadow,GardenZone.Expedition)})
                {
                    if(go==GardenZone.Expedition)travel.ExpeditionArea=area;pet.GardenSeconds=435;SwitchZone(go);
                    // Every spell of two days: told by the news before, and there when its time has come.
                    int told=0,clear=0;var kinds=new HashSet<WeatherSpell>();const float dt=1f/20;bool right=true;string wrong="";double end=pet.GardenSeconds+1200;
                    while(pet.GardenSeconds<end)
                    {
                        pet.GardenSeconds+=dt;MeadowWeather.Advance(dt);var (kind,gone,left)=WeatherPlan.At(seed,area,pet.GardenSeconds);
                        if(kind!=WeatherSpell.Clear && gone>30 && left>24)
                        {
                            bool shown=kind switch { WeatherSpell.Rain=>MeadowWeather.Raining && !MeadowWeather.Stormy,WeatherSpell.Storm=>MeadowWeather.Raining && MeadowWeather.Stormy,WeatherSpell.Fog=>MeadowWeather.Mist>.9f,WeatherSpell.Wind=>MeadowWeather.Breeze>.4f,_=>MeadowWeather.Cloud>.7f };
                            if(!shown){right=false;wrong=$"{kind} at {pet.GardenSeconds:0}: rain {MeadowWeather.Rain:0.0} mist {MeadowWeather.Mist:0.0} wind {MeadowWeather.Breeze:0.0} cloud {MeadowWeather.Cloud:0.0}";}
                            if(kinds.Add(kind))told++;
                        }
                        if(kind==WeatherSpell.Clear && MeadowWeather.Raining){right=false;wrong=$"rain that nobody told of at {pet.GardenSeconds:0}";}
                        if(kind==WeatherSpell.Clear)clear++;
                    }
                    Check(right,$"{area} {seed}: the sky keeps the promise for two days ({string.Join(", ",kinds)}) {wrong}");Check(clear>0,"and there are clear hours");
                }
                // Coming late: the rain is already there.
                for(int day=1;day<40;day++)if(WeatherPlan.Of(seed,"garden",day)[1] is {Kind:WeatherSpell.Rain or WeatherSpell.Storm} spell)
                {
                    SwitchZone(GardenZone.Lobby);pet.GardenSeconds=day*600-165+spell.From+60;
                    SwitchZone(GardenZone.Garden);Check(MeadowWeather.Raining && MeadowWeather.Wet>.8f,$"Who comes into the garden in the middle of a shower gets wet at once: rain {MeadowWeather.Rain:0.0}, ground {MeadowWeather.Wet:0.0}");break;
                }
            }
            // The words of the news.
            var lines=PlazaNews.Lines(4711,1000);Check(lines.Count==PlazaNews.Places.Length*2 && lines.All(l=>l.EndsWith('.') && l.Length<120),"The news have a sentence for every place and day: "+string.Join(" ",lines));
            SwitchZone(GardenZone.Lobby);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);Check(world.GetNodeOrNull<PlazaNews>("PlazaNews")!=null && MeadowWeather.Sky==null,"The screen hangs in the plaza, and indoors there is no weather");
            GD.Print($"FORECAST_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("FORECAST_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
}
