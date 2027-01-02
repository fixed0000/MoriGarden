using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// What the village builds, where, and what it takes. Pure rules; the builders and the walkers are in VillageWorks.
public static class VillageProjects
{
    public const float Near=3.4f;
    public static readonly IReadOnlyList<VillageProject> All=new VillageProject[]
    {
        new("awning","Mend the awning of the old slab","A dry place to lie by the south path",new(Timber:4,Fibre:5),9,-7.6f,14.6f,.9f),
        new("paths","Stepping stones to the spring","From the square road to the spring and round to the south path",new(Stone:10),10,12.6f,2.2f),
        new("bridge","Little bridge over the spring","The short way between the north bank and the south path",new(Timber:9,Stone:4,Fibre:2),14,16.5f,8),
        new("fountain","Small fountain on the square","Clean water where everybody passes by",new(Stone:9,Water:4),13,-3.0f,-2.9f),
        new("green","Flower beds at the gate road","Flowers and young trees on both sides of the road",new(Seeds:6,Water:6,Herbs:3),8,3.4f,25.0f),
        new("store","Covered store","Timber, stones and baskets under one roof",new(Timber:10,Stone:5,Fibre:4),16,-25.0f,-1.6f,1.35f),
        new("home","New home for everybody","Stone below, straw above, and nests in every corner",new(Timber:12,Stone:12,Fibre:8),24,-26.6f,-10.2f,1.1f)
    };
    public static VillageProject? Find(string? id)=>All.FirstOrDefault(p=>p.Id==id);
    public static IReadOnlyList<ResourceSource> Sources { get; }=new ResourceSource[]
    {
        new("village/brushwood",WorldCatalog.Village,ResourceKind.Brushwood,-11.6f,22.9f,8,4),new("village/timber",WorldCatalog.Village,ResourceKind.Timber,13.4f,-16.6f,12,4),new("village/fallen",WorldCatalog.Village,ResourceKind.Timber,-20.6f,13.6f,8,5),
        new("village/stone",WorldCatalog.Village,ResourceKind.Stone,-12.8f,-14.4f,12,4),new("village/rubble",WorldCatalog.Village,ResourceKind.Stone,10.0f,-8.4f,10,5),new("village/reeds",WorldCatalog.Village,ResourceKind.Fibre,12.4f,10.4f,10,4),
        new("village/grass",WorldCatalog.Village,ResourceKind.Fibre,-12.2f,15.9f,9,4),new("village/herbs",WorldCatalog.Village,ResourceKind.Herbs,-12.4f,-10.6f,8,4),new("village/seeds",WorldCatalog.Village,ResourceKind.Seeds,-3.0f,18.4f,9,4),
        new("village/water",WorldCatalog.Village,ResourceKind.Water,12.0f,8.6f,14,2),new("village/berries",WorldCatalog.Village,ResourceKind.Berries,-6.6f,20.2f,7,5)
    };
    // What is there already sets how far the work can go: half the material, half the house.
    public static float Supplied(VillageProject p,ProjectRecord r)=>p.Cost.Total==0 ? 1 : p.Cost.Parts().Sum(c=>Math.Min(c.Count,r.Delivered.Count(c.Kind)))/(float)p.Cost.Total;
    public static int Missing(VillageProject p,ProjectRecord r,ResourceKind kind)=>Math.Max(0,p.Cost.Parts().Where(c=>c.Kind==kind).Sum(c=>c.Count)-r.Delivered.Count(kind));
    public static int Deliver(VillageProject p,ProjectRecord r,ResourceKind kind,int count)=>r.Done || !r.Begun ? 0 : r.Delivered.Add(kind,Math.Min(count,Missing(p,r,kind)),99);
    // From a heap to the site: everything that is still wanted there.
    public static int Bring(VillageProject p,ProjectRecord r,ResourceStore from)
    {
        int all=0;if(r.Done || !r.Begun)return 0;foreach(var (kind,_) in p.Cost.Parts()){int n=Deliver(p,r,kind,from.Count(kind));from.Take(kind,n);all+=n;}return all;
    }
    // Work on it; never further than the material reaches. Returns how much of it really counted.
    public static float Work(VillageProject p,ProjectRecord r,string who,float amount)
    {
        if(r.Done || !r.Begun || !float.IsFinite(amount) || amount<=0)return 0;
        float most=Supplied(p,r),now=Math.Min(amount/p.Work,Math.Max(0,most-r.Progress));if(now<=0)return 0;
        r.Progress+=now;r.Help(who,now*p.Work);if(r.Progress>=.999f){r.Progress=1;r.Done=true;}return now*p.Work;
    }
    public static int Stage(ProjectRecord r)=>r.Done ? 4 : r.Begun ? (int)(r.Progress*4) : 0;
}
