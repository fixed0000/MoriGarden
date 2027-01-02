using System;
using System.Linq;
using System.Text.Json;
using Mori;

internal static class GardenPlantChecks
{
    internal static void Run(Action<bool,string> check)
    {
        GardenTreeState Plant(GardenPlantSpecies kind,float wet=.2f)=>new() { FruitKind=kind.Id,Moisture=wet,GrowthSeconds=0,PlayerPlanted=true };
        var tree=GardenPlants.Get(FruitKinds.Garden);
        check(GardenPlants.Flowers.Select(p=>p.Growth).Distinct().Count()==3 &&
            GardenPlants.Flowers.All(p=>p.Flower && p.Radius<tree.Radius),"Plant catalog has distinct flowers and adult footprints");
        foreach(var kind in GardenPlants.Inventory)
        {
            var dry=Plant(kind);
            var rainy=Plant(kind);
            GardenPlants.Step(dry,20,0);
            GardenPlants.Step(rainy,20,1);
            check(dry.Progress>0 && rainy.Progress>dry.Progress && rainy.Moisture>dry.Moisture,"Rain nourishes "+kind.Title);
            var slow=Plant(kind);var fast=Plant(kind);
            for(int i=0;i<1200;i++)GardenPlants.Step(slow,.02f,.75f);
            for(int i=0;i<4800;i++)GardenPlants.Step(fast,.005f,.75f);
            check(Math.Abs(slow.Progress-fast.Progress)<.00025f && Math.Abs(slow.Moisture-fast.Moisture)<.00025f,
                "Growth is stable across step sizes for "+kind.Title);
            GardenPlants.Water(dry);check(dry.Moisture>0.45f,"Water reaches soil for "+kind.Title);
            GardenPlants.Step(dry,kind.Growth*3,0);
            check(dry.Stage==4 && dry.Progress==1,"Dry plant eventually grows "+kind.Title);
        }
        var old=JsonSerializer.Deserialize<GardenTreeState>("""{"FruitKind":"Garden Fruit","X":8,"Z":4,"GrowthSeconds":81}""")!;
        var legacy=new PetState { GardenTrees=new(){old} };
        legacy.Validate();
        check(old.Area==GardenPlants.MainGarden && old.Moisture==.7f && old.Id.Length>0 && old.GrowthSeconds==81,"Legacy tree retains growth and defaults to its old home");
        var plant=Plant(GardenPlants.Flowers[0]);plant.Id="flower-stable";plant.Area=WorldCatalog.Isle;plant.Y=.05f;GardenPlants.Step(plant,34,.8f);
        var restored=JsonSerializer.Deserialize<GardenTreeState>(JsonSerializer.Serialize(plant))!;
        var repeated=new PetState { GardenTrees=new(){plant,restored} };
        repeated.Validate();
        check(repeated.GardenTrees.Count==1,"A repeated save entry never duplicates a plant");
        check(restored.Id==plant.Id && restored.Area==plant.Area && restored.Stage==plant.Stage && restored.Moisture==plant.Moisture && restored.GrowthSeconds==plant.GrowthSeconds,"Plant identity, stage and soil round trip");
    }
}
