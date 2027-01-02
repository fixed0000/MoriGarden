using System;
using System.Linq;
using Mori;

// Supplies, sources, the work of the Pets and the plan of a camp (ResourceKit), without any scene.
internal static class ResourceChecks
{
    internal static void Run(Action<bool,string> check)
    {
        static PetState Pet(int power=0,int run=0,int stamina=0,int clever=0,float energy=80)=>new(){Power=power,Run=run,Stamina=stamina,Intelligence=clever,Energy=energy};
        var a=new ResourceStore();var b=new ResourceStore();check(a.Add(ResourceKind.Timber,9,6)==6 && a.Count(ResourceKind.Timber)==6,"A store takes no more than it has room for");
        b.Add(ResourceKind.Timber,4,6);check(a.Move(b,ResourceKind.Timber,5,6)==2 && a.Count(ResourceKind.Timber)+b.Count(ResourceKind.Timber)==10,"Moving between stores neither loses nor doubles anything");
        check(!b.Take(new ResourceCost(Timber:2,Stone:1)) && b.Count(ResourceKind.Timber)==6,"What cannot be paid whole is not paid at all");
        var book=new ResourceBook();var source=CampSources.At(CampSites.All[0]).First(s=>s.Kind==ResourceKind.Stone);
        int first=book.Pick(source,99,100);check(first==source.Most && book.Left(source,100)==0 && book.Pick(source,1,100)==0,"An emptied source gives nothing");
        check(book.Left(source,100+source.Minutes*60*2+1)==2 && book.Left(source,1e7)==source.Most,"With time it fills up again, and never above its measure");
        int was=book.Left(source,1e7);int held=book.Pick(source,3,1e7);book.Return(source,held,1e7);check(book.Left(source,1e7)==was,"What is dropped on the way lies there again");
        check(GatherRules.Load(Pet(1000),ResourceKind.Stone)>GatherRules.Load(Pet(),ResourceKind.Stone) && ResourceKit.All.All(k=>GatherRules.Load(Pet(energy:1),k)>=1),"Power carries more, and nobody carries nothing");
        check(GatherRules.Pace(Pet(run:1000),ResourceKind.Timber,1)>GatherRules.Pace(Pet(),ResourceKind.Timber,1) && GatherRules.Pace(Pet(),ResourceKind.Stone,1)<GatherRules.Pace(Pet(),ResourceKind.Herbs,1),"Quick legs bring it sooner, a heavy load later");
        check(GatherRules.Trips(Pet(stamina:1000))>GatherRules.Trips(Pet(energy:30)) && GatherRules.Trips(Pet(energy:5))==0,"Stamina goes more often, the exhausted do not go");
        check(GatherRules.Search(Pet(clever:1000))<GatherRules.Search(Pet()),"Clever ones find it sooner");
        foreach(var kind in ResourceKit.All)foreach(var site in CampSites.All)check(CampSources.At(site).Any(s=>s.Kind==kind && GatherRules.Reaches(Pet(),s)),$"{site.Title}: everybody can reach some {kind}");
        var worker=Pet();int load=GatherRules.Load(worker,ResourceKind.Fruit);for(int i=0;i<300;i++)GatherRules.Delivered(worker,ResourceKind.Stone,2);
        check(worker.GatheringLevel==10 && worker.Work!.Loads==300 && GatherRules.Load(worker,ResourceKind.Fruit)>load,"Loads brought home make it better at it");
        var learned=System.Text.Json.JsonSerializer.Deserialize<PetState>(System.Text.Json.JsonSerializer.Serialize(worker))!;check(learned.GatheringLevel==10 && learned.Work!.Loads==300 && learned.BuildingLevel==0,"What was learned is kept in the save");
        learned.GatheringExperience=float.NaN;learned.BuildingExperience=99999;check(learned.GatheringExperience==0 && learned.BuildingExperience==1000,"Nonsense from outside is put right");
        var random=new Random(4);int Goes(PetState p)=>Enumerable.Range(0,400).Count(_=>GatherRules.Wants(p,ResourceKind.Stone,true,.5f,random).Goes);
        var lazy=Pet(energy:30);lazy.Personality=new(){Carefree=90,Energetic=-90};var eager=Pet(energy:95);eager.Personality=new(){Energetic=90,Kindness=90,Carefree=-60};check(Goes(eager)>Goes(lazy) && Goes(Pet(energy:5))==0,$"Whether it goes is its own choice: {Goes(eager)} against {Goes(lazy)}");
        // The plan of the camp.
        var camp=book.Camp("camp/gate");check(camp.Store.Count(ResourceKind.Brushwood)==CampStock.Fresh.Wood && camp.Most==CampStock.Most && camp.Deeds==CampScript.Deeds,"A new camp is what camps always were");
        foreach(var branch in Enum.GetValues<CampBranch>())for(int level=1;level<=3;level++)
        {
            var u=CampTree.Find(branch,level)!;if(level<3)check(camp.Refuses(CampTree.Find(branch,level+1)!)!=null,$"{branch} {level+1} needs the step before");
            foreach(var (kind,count) in camp.CostOf(u).Parts()){camp.Store.Add(kind,count-camp.Store.Count(kind),99);}
            int before=camp.Store.Total;check(camp.Begin(u) && camp.Store.Total==before-camp.CostOf(u).Total && !camp.Begin(u),$"{u.Title}: paid once");int strokes=0;while(!camp.Work("pet",.5f) && ++strokes<99){}check(camp.Level(branch)==level && camp.Building==null,$"{u.Title}: built");
        }
        check(camp.Most==24 && camp.Deeds==CampScript.Deeds+1 && camp.MealFruit==1 && !camp.Burns(2) && camp.Burns(3),"Every way of the plan brings what it promises");
        check(CampTree.All.All(u=>u.Cost.Parts().All(p=>p.Count<=new CampRecord().Most)),"Every step can be paid without a bigger store, so the order is free");
        // The save.
        camp.Helpers["x"]=float.NaN;camp.Levels["Nonsense"]=3;camp.Store.Items["Gold"]=5;camp.Store.Items["Stone"]=900;book.Camps["camp/none"]=new();book.Validate();
        check(camp.Helpers.Count==1 && camp.Levels.Count==3 && camp.Store.Count(ResourceKind.Stone)==24 && !camp.Store.Items.ContainsKey("Gold") && book.Camps.Count==1,"A broken save is put right");
        string json=System.Text.Json.JsonSerializer.Serialize(book);var again=System.Text.Json.JsonSerializer.Deserialize<ResourceBook>(json)!;again.Validate();check(System.Text.Json.JsonSerializer.Serialize(again)==json,"Supplies, camps and sources come back the same");
        check(!System.Text.Json.JsonSerializer.Serialize(new PetState{GardenEggs=new()}).Contains("\"Resources\""),"A save without supplies stays as it was");
    }
}
