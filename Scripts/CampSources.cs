using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// What can be found round a camp. The places are on the stage, so everybody sees who goes where and what it brings.
public static class CampSources
{
    public static IReadOnlyList<ResourceSource> At(CampSite site)
    {
        ResourceSource S(string id,ResourceKind kind,float x,float z,int most,float minutes,bool high=false,bool deep=false)=>new(site.Id+"/"+id,site.Area,kind,x,z,most,minutes,high,deep);
        return new[]
        {
            S("brushwood",ResourceKind.Brushwood,2.62f,.62f,12,3),S("pool",ResourceKind.Water,-2.72f,.95f,14,2),S("timber",ResourceKind.Timber,2.95f,-.28f,10,5),S("stone",ResourceKind.Stone,-2.95f,.15f,10,6),
            S("fibre",ResourceKind.Fibre,2.45f,1.45f,9,4),S("reeds",ResourceKind.Fibre,-2.98f,1.30f,9,4,deep:true),S("berries",ResourceKind.Berries,-2.35f,-.55f,8,4),S("fruit",ResourceKind.Fruit,-2.62f,-.78f,7,5,high:true),
            S("fallen",ResourceKind.Fruit,-2.30f,-.12f,6,5),S("herbs",ResourceKind.Herbs,2.95f,1.00f,7,4),S("seeds",ResourceKind.Seeds,2.20f,1.72f,6,6)
        };
    }
    public static ResourceKind[] Asked(CampDeed deed)=>deed switch
    {
        CampDeed.Fetch=>new[]{ResourceKind.Brushwood,ResourceKind.Water},CampDeed.Forage=>new[]{ResourceKind.Fruit,ResourceKind.Berries,ResourceKind.Herbs},
        CampDeed.Gather=>new[]{ResourceKind.Timber,ResourceKind.Stone,ResourceKind.Fibre,ResourceKind.Seeds},_=>Array.Empty<ResourceKind>()
    };
    public static CampDeed DeedFor(ResourceKind kind)=>kind switch { ResourceKind.Brushwood or ResourceKind.Water=>CampDeed.Fetch,ResourceKind.Fruit or ResourceKind.Berries or ResourceKind.Herbs=>CampDeed.Forage,_=>CampDeed.Gather };
    // One stroke of work at the new thing; whoever it is, it is never nothing.
    public static float Stroke(PetState pet,bool friend)=>(.30f+.45f*Math.Clamp(pet.Power/1000f,0,1)+.15f*Math.Clamp(pet.Intelligence/1000f,0,1)+.03f*pet.BuildingLevel)*(friend ? GatherRules.TogetherPace : 1)*(pet.Grown ? 1 : .8f);
}
