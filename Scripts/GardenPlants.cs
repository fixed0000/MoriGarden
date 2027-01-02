using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public sealed record GardenPlantSpecies(string Id,string Title,bool Flower,float Radius,float Height,float Growth,
    float Drying,float RainAbsorption,float IdealMoisture,float Ripening,int Price)
{
    private static readonly string[] TreeStages={"Seed","Sprout","Sapling","Young tree","Adult tree"};
    private static readonly string[] FlowerStages={"Seed","Sprout","Leaves","Bud","Open flower"};
    private static readonly float[] TreeStarts={0,.06f,.19f,.43f,.78f};
    private static readonly float[] FlowerStarts={0,.09f,.24f,.52f,1};

    public string StageName(int stage)=>(Flower ? FlowerStages : TreeStages)[stage];
    public float Start(int stage)=>(Flower ? FlowerStarts : TreeStarts)[stage];
    public int Stage(float progress)
    {
        for(int i=4;i>0;i--)if(progress>=Start(i))return i;
        return 0;
    }
}

public static class GardenPlants
{
    public const string MainGarden="garden";
    public const int TreeLimit=7, FlowerLimit=36;
    private static readonly GardenPlantSpecies[] trees=FruitKinds.Growable.Select((id,i)=>
        new GardenPlantSpecies(id,id,false,3.88f+(i%3)*.10f,7.65f,180,.0015f+i*.0001f,.053f,.55f,92+i*3,3)).ToArray();
    public static readonly GardenPlantSpecies[] Flowers={
        new("tide-bell","Tide Bell",true,.43f,.64f,65,.002f,.063f,.58f,0,2),
        new("amber-pinwheel","Amber Pinwheel",true,.39f,.49f,88,.0015f,.052f,.49f,0,2),
        new("blush-star","Blush Star",true,.49f,.72f,113,.0016f,.055f,.68f,0,2)
    };
    private static readonly Dictionary<string,GardenPlantSpecies> species=trees.Concat(Flowers).ToDictionary(p=>p.Id,StringComparer.Ordinal);
    public static readonly GardenPlantSpecies[] Inventory=trees.Concat(Flowers).ToArray();
    public static readonly GardenPlantSpecies[] Shop=FruitKinds.ShopSeeds.Select(Get).Concat(Flowers).ToArray();
    public static GardenPlantSpecies Get(string id)=>species[id];
    public static bool Known(string? id)=>id!=null && species.ContainsKey(id);

    public static string LegacyId(GardenTreeState plant)=>
        FormattableString.Invariant($"orchard:{plant.Area}:{plant.X:R}:{plant.Z:R}");

    public static float Rate(GardenTreeState plant)
    {
        float wet=Math.Clamp(plant.Moisture/plant.Species.IdealMoisture,0,1);
        return .42f+.58f*wet;
    }

    // Integrate the rate across the moisture thresholds rather than making it dependent on the render step.
    // Return weighted time available for fruit once the plant has reached the end of structural growth.
    public static float Step(GardenTreeState plant,float seconds,float rain)
    {
        if(!(seconds>0) || !float.IsFinite(seconds))return 0;
        var kind=plant.Species;
        float speed=Math.Clamp(rain,0,1)*kind.RainAbsorption-kind.Drying;
        float wet=plant.Moisture;
        float meanWet=MeanSaturation(wet,speed,seconds,kind.IdealMoisture);
        plant.Moisture=Math.Clamp(wet+speed*seconds,0,1);
        float time=seconds*(.42f+.58f*meanWet);
        float remaining=Math.Max(0,kind.Growth-plant.GrowthSeconds);
        plant.GrowthSeconds=Math.Min(kind.Growth,plant.GrowthSeconds+time);
        return Math.Max(0,time-remaining);
    }

    private static float MeanSaturation(float start,float speed,float time,float ideal)
    {
        if(Math.Abs(speed)<1e-7f)return Math.Clamp(start/ideal,0,1);
        // Primitive of clamp(x / ideal, 0, 1).
        double Area(double x)=>x<=0 ? 0 : x>=ideal ? x-ideal/2d : x*x/(2d*ideal);
        double end=start+(double)speed*time;
        return Math.Clamp((float)((Area(end)-Area(start))/(end-start)),0,1);
    }

    public static void Water(GardenTreeState plant,float dose=.48f)=>plant.Moisture=Math.Min(1,plant.Moisture+dose);
}
