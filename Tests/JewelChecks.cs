using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Mori;

// The Jewel races: six courses of five levels, one progress for the whole garden, medals that are given once.
internal static class JewelChecks
{
    internal static void Run(Action<bool,string> check)
    {
        Progress(check);Courses(check);Races(check);Tasks(check);
    }
    private static void Progress(Action<bool,string> check)
    {
        SportsEvent E(string id)=>SportsCatalog.Find(id)!;
        var jewels=SportsCatalog.In(SportsCatalog.Jewel).ToArray();
        check(jewels.Length==6 && jewels.All(c=>c.Ratings.Length==5 && c.Ratings.Zip(c.Ratings.Skip(1)).All(p=>p.First<p.Second)) && SportsCatalog.Events.Count(e=>e.Category==SportsCatalog.Jewel)==30,"Six Jewel courses have five levels each, every level better prepared than the one before");
        check(jewels.All(c=>Enumerable.Range(1,5).All(l=>E("race-"+c.Id+"-"+l) is {} e && e.Levels==5 && (e.Medal.Length>0)==(l==5) && !e.Cup)) && E("race-crab-pool-3").Medal=="Gold" && E("race-crab-pool-3").Levels==3,"What the last level gives is written in the configuration of its course");
        var garden=new PetState{IsEgg=false};garden.GardenEggs.Clear();PetState Add(string id){var p=new PetState{Name=id,IsEgg=false,Energy=100};garden.GardenEggs.Add(new(){Id=id,Hatched=true,Tamagochi=p});return p;}
        var fern=Add("fern");var moss=Add("moss");
        SportsPrize? Win(string pet,string race,float seconds=60,int place=1)=>SportsRewards.Apply(garden,new(garden.Stadium.Begin(pet,race),pet,race,place,seconds));
        check(!SportsCatalog.Open(E("race-crab-pool-2"),garden) && !SportsCatalog.CategoryOpen(garden,SportsCatalog.Jewel) && !SportsCatalog.Open(E("race-onyx-1"),garden),"A new garden begins with the first level of the Beginner courses");
        Win("fern","race-crab-pool-1",place:2);check(!SportsCatalog.Open(E("race-crab-pool-2"),garden),"A second place opens nothing");
        Win("fern","race-crab-pool-1");check(SportsCatalog.Open(E("race-crab-pool-2"),garden,moss) && SportsCatalog.Open(E("race-crab-pool-2"),garden,fern) && moss.Athletics.Results.Count==0,"A win of one Pet opens the next level for every Pet, its record stays its own");
        Win("moss","race-crab-pool-2");Win("fern","race-crab-pool-3");
        check(SportsCatalog.Open(E("race-crab-pool-3"),garden) && fern.Athletics.Cups.Contains("race-crab-pool-3") && !moss.Athletics.Cups.Contains("race-crab-pool-3"),"Different Pets win their way up a course together; cups are personal");
        foreach(string course in new[]{"stump-valley","mushroom-forest"})Win("moss","race-"+course+"-3");
        check(!SportsCatalog.CategoryOpen(garden,SportsCatalog.Jewel),"Three third levels are not enough for the Jewel races");Win("fern","race-block-canyon-3");
        check(SportsCatalog.CategoryOpen(garden,SportsCatalog.Jewel) && jewels.All(c=>SportsCatalog.Open(E("race-"+c.Id+"-1"),garden) && !SportsCatalog.Open(E("race-"+c.Id+"-2"),garden)),"The third level of all four Beginner courses opens Jewel at its first levels");
        // An old save: wins only in the records of the Pets, one of them in a cocoon.
        var old=new PetState{IsEgg=false};old.GardenEggs.Clear();var a=new PetState{IsEgg=false};var b=new PetState{IsEgg=false};old.GardenEggs.Add(new(){Id="a",Hatched=true,Tamagochi=a});old.GardenEggs.Add(new(){Id="b",Hatched=true,Tamagochi=b});
        foreach(string id in new[]{"race-crab-pool-3","race-stump-valley-3"})a.Athletics.Results[id]=new(){Entries=3,Wins=1,BestPlace=1};foreach(string id in new[]{"race-mushroom-forest-3","race-block-canyon-3"})b.Athletics.Results[id]=new(){Entries=2,Wins=1,BestPlace=1};
        string folder=Path.Combine(Path.GetTempPath(),"MoriJewel-"+Guid.NewGuid());
        try
        {
            string file=Path.Combine(folder,"pet.json");SaveStore.Save(file,old);string text=File.ReadAllText(file);var node=System.Text.Json.Nodes.JsonNode.Parse(text)!;(node["Stadium"] as System.Text.Json.Nodes.JsonObject)?.Remove("Won");File.WriteAllText(file,node.ToJsonString());
            var read=SaveStore.Load(file,out string warning);check(warning=="" && read.Stadium.Won.Count==4 && SportsCatalog.CategoryOpen(read,SportsCatalog.Jewel),"Wins of an old save open Jewel at once");
            read.GardenEggs.Clear();SaveStore.Save(file,read);var later=SaveStore.Load(file,out warning);check(warning=="" && SportsCatalog.CategoryOpen(later,SportsCatalog.Jewel),"What the garden has opened stays open when a Pet is no longer there");
        }
        finally{try{Directory.Delete(folder,true);}catch{}}
        // Medals.
        for(int l=1;l<=4;l++)check(Win("moss","race-onyx-"+l)!.Medal=="","Level "+l+" of a Jewel course gives no medal");
        var prize=Win("moss","race-onyx-5")!;check(prize.Medal=="Onyx Medal" && moss.Athletics.Medals.Contains("jewel-onyx") && !fern.Athletics.Medals.Contains("jewel-onyx"),"Level 5 gives the medal of the course to the Pet that has won");
        int stars=garden.Stars;string ticket=garden.Stadium.Begin("moss","race-onyx-5");var result=new SportsOutcome(ticket,"moss","race-onyx-5",1,50);var again=SportsRewards.Apply(garden,result)!;
        check(again.Medal=="" && moss.Athletics.Medals.Count(m=>m=="jewel-onyx")==1 && again.Stars<prize.Stars,"A repeated win gives no second medal");stars=garden.Stars;check(SportsRewards.Apply(garden,result)==null && garden.Stars==stars,"One result is paid once");
        check(Win("fern","race-onyx-5")!.Medal=="Onyx Medal","Another Pet can win its own medal");
        check(!JewelMedals.Wear(fern,"jewel-diamond") && JewelMedals.Wear(fern,"jewel-onyx") && fern.Athletics.WornMedal=="jewel-onyx","Only a medal of one's own can be worn");
        var copy=SaveStore.Snapshot(fern);copy.Validate();check(copy.Athletics.WornMedal=="jewel-onyx","The worn medal is saved");copy.Athletics.Medals.Clear();copy.Validate();check(copy.Athletics.WornMedal=="","A medal that is not there is not worn");
        check(JewelMedals.All.Select(m=>m.Shape).Distinct().Count()==6 && JewelMedals.All.All(m=>SportsCatalog.Course(m.Course)?.Category==SportsCatalog.Jewel),"Six medals, six shapes, one for each course");
        check(SportsCatalog.FutureCategories.All(c=>!SportsCatalog.CategoryOpen(garden,c)),"Challenge, Light and Dark wait for all six fifth levels");
        foreach(var c in jewels)Win(c.Id.Length%2==0 ? "fern" : "moss","race-"+c.Id+"-5");
        check(SportsCatalog.FutureCategories.All(c=>SportsCatalog.CategoryOpen(garden,c)) && SportsCatalog.Events.All(e=>!SportsCatalog.FutureCategories.Contains(e.Category)),"The six fifth levels open the coming categories; their races do not exist yet");
        check(SportsCatalog.Events.Where(e=>e.Mode==SportMode.Race).All(e=>SportsCatalog.Requirement(e,new()).Length>0),"Every closed race says what opens it");
    }
    private static readonly PetState strong=JewelBalance.Athlete("All",700,0,700),weak=JewelBalance.Athlete("All",150,0,300);
    private static void Courses(Action<bool,string> check)
    {
        var made=SportsCatalog.In(SportsCatalog.Jewel).Select(c=>new RaceCourse(SportsCatalog.Find("race-"+c.Id+"-1")!)).ToArray();
        check(made.All(c=>c.Shape!=null && c.Length>80) && made.Single(c=>c.Key=="diamond").Length>made.Where(c=>c.Key!="diamond").Max(c=>c.Length),"Every Jewel course has its own ground; Diamond is the longest");
        check(made.Select(c=>string.Join(",",c.Anchors.Select(a=>a.ToString("0.0")))).Distinct().Count()==6 && made.All(c=>Vector3.Distance(c.Anchors[0],c.Anchors[^1])>45),"No two courses share their way, start and finish are far apart");
        bool Has(string key,RaceSurface s,int least)=>made.Single(c=>c.Key==key).Surfaces.Count(x=>x==s)>=least;RaceCourse Of(string key)=>made.Single(c=>c.Key==key);float Share(string key,RaceSurface s){var c=Of(key);return c.Surfaces.Zip(c.Lengths).Where(p=>p.First==s).Sum(p=>p.Second)/c.Length;}
        check(Share("aquamarine",RaceSurface.Swim)>.6f && Of("aquamarine").Shape!.Current.Count>0,"Aquamarine is mostly water, with a current");
        check(Has("topaz",RaceSurface.Fly,3) && Of("topaz").Shape!.Lower.Count>=3,"Topaz has gaps to fly over and a low road under each");
        check(Share("peridot",RaceSurface.Run)>.99f && Of("peridot").Tasks.Count(t=>t.Kind==RaceTaskKind.Hop)>=3,"Peridot is a road with trunks across it");
        check(Has("garnet",RaceSurface.Power,2) && Of("garnet").Tasks.Count(t=>t.Kind==RaceTaskKind.Push)>=2,"Garnet has walls to climb and blocks to push");
        check(new[]{RaceTaskKind.Fork,RaceTaskKind.Pick,RaceTaskKind.Echo,RaceTaskKind.Trap}.All(k=>Of("onyx").Tasks.Any(t=>t.Kind==k)),"Onyx asks at forks, altars and bells and has traps");
        check(new[]{RaceSurface.Run,RaceSurface.Swim,RaceSurface.Fly,RaceSurface.Power}.All(s=>Has("diamond",s,1)) && Of("diamond").Tasks.Select(t=>t.Kind).Distinct().Count()>=4,"Diamond asks for everything");
        foreach(var c in made)
        {
            float widest=0,place=0;for(float d=.05f;d<c.Length;d+=.05f)foreach(float lane in new[]{-1.925f,0,1.925f}){float step=Vector3.Distance(c.Position(d-.05f,lane,strong),c.Position(d,lane,strong));if(step>widest)(widest,place)=(step,d);}
            check(widest<.20f,$"{c.Key}: the lanes run without a gap (longest step {widest:0.00} m at {place:0.0})");
        }
        var topaz=Of("topaz");int gap=Array.IndexOf(topaz.Surfaces,RaceSurface.Fly);float at=topaz.Lengths.Take(gap).Sum()+topaz.Lengths[gap]*.6f;
        check(topaz.Crosses(strong) && !topaz.Crosses(weak) && topaz.Position(at,0,strong).Y>topaz.Position(at,0,weak).Y+1,"Who cannot fly across takes the road below");
        var river=Of("aquamarine");int against=river.Shape!.Current.First(p=>p.Value<0).Key;check(river.Shape.Current.Values.Any(v=>v<0) && river.Shape.Current.Values.Any(v=>v>0),"The current is against the swimmers first and carries them later (section "+against+")");
    }
    private static void Races(Action<bool,string> check)
    {
        var events=SportsCatalog.Events.Where(e=>e.Category==SportsCatalog.Jewel).ToArray();
        var played=events.AsParallel().Select(e=>
        {
            var race=new TamagochiRace(e,new[]{new RaceEntrant("player","White",JewelBalance.Athlete("All",e.Rating,0,e.Rating),e.Level)}.Concat(SportsRivals.Entrants(e,e.Level*31)));
            var last=race.Entrants.Select(r=>r.Traversal.Position).ToArray();float jump=0;string who="";
            while(!race.Finished){race.Step(1/60f);for(int i=0;i<8;i++){var r=race.Entrants[i];float step=Vector3.Distance(last[i],r.Traversal.Position);if(step>jump && race.Time>3.1f && r.FinishedAt<0){jump=step;who=r.Pet.Name+" "+r.Traversal.Phase+$" at {r.Distance:0.0}";}last[i]=r.Traversal.Position;}}
            return(Event:e,Race:race,Jump:jump,Who:who);
        }).ToArray();
        check(played.All(p=>p.Race.Entrants.Count==8 && p.Race.Entrants.All(r=>r.FinishedAt>0) && p.Race.Standings.Select(r=>r.Place).SequenceEqual(Enumerable.Range(1,8))),"All thirty Jewel races bring eight racers home in order");
        var worst=played.MaxBy(p=>p.Jump);check(worst.Jump<.30f,$"Nobody is moved by a jump: the longest step of a sixtieth of a second is {worst.Jump:0.00} m ({worst.Event.Id}, {worst.Who})");
        check(events.All(e=>SportsRivals.Entrants(e,1).Select(r=>r.Pet.Name).Distinct().Count()==7 && SportsRivals.Entrants(e,1).Select(r=>r.Pet.Specialization).Distinct().Count()>=3 && SportsRivals.Entrants(e,1).Select(r=>r.Color).Distinct().Count()>=5 && SportsRivals.Entrants(e,1).All(r=>r.Pet.Stage==PetState.Adult)),"Every field has seven different grown rivals of several specializations and coats");
        // Rivals do not look at the player: against a champion and against a beginner they run the very same race.
        bool same=true;foreach(var e in events.Where(x=>x.Level is 1 or 4)){float[] Times(PetState p){JewelBalance.Race(e,p,77,out var race);return race.Entrants.Skip(1).Select(r=>r.FinishedAt).ToArray();}same&=Times(strong).SequenceEqual(Times(weak));}
        check(same,"No rubber band: the rivals are exactly as fast against a champion as against a beginner");
        // Equal training, spent on one thing: on its own course the right one comes home first.
        foreach(var course in SportsCatalog.In(SportsCatalog.Jewel).Where(c=>c.Id!="diamond"))
        {
            string own=SportsRivals.Special(course.Id);
            foreach(int level in new[]{1,3,5})
            {
                var e=SportsCatalog.Find("race-"+course.Id+"-"+level)!;var times=JewelBalance.Skills.Where(s=>s!="All").AsParallel().Select(skill=>(Skill:skill,Time:Enumerable.Range(0,6).Average(i=>JewelBalance.Race(e,JewelBalance.Athlete(skill,Math.Min(990,(int)(e.Rating*1.25f)),(int)(e.Rating*.8f),e.Rating),i*131+level,out _).FinishedAt))).OrderBy(p=>p.Time).ToArray();
                check(times[0].Skill==own,$"{course.Title} level {level}: {own} is the best training ({string.Join(", ",times.Select(t=>$"{t.Skill} {t.Time:0}"))} s)");
            }
        }
        var most=SportsCatalog.Find("race-diamond-3")!;float Average(PetState p)=>Enumerable.Range(0,6).Average(i=>JewelBalance.Race(most,p,i*17+3,out _).FinishedAt);
        check(Average(JewelBalance.Athlete("All",570,0,570))<Average(JewelBalance.Athlete("All",400,0,570)) && Average(JewelBalance.Athlete("All",570,0,570))<Average(JewelBalance.Athlete("All",570,0,300)),"On Diamond every ability counts, Stamina too");
    }
    private static void Tasks(Action<bool,string> check)
    {
        (float Time,int Mistakes,int Falls) Alone(string course,PetState pet)
        {
            var e=SportsCatalog.Find("race-"+course+"-3")!;float time=0;int mistakes=0,falls=0;
            for(int i=0;i<12;i++){var r=JewelBalance.Race(e,pet,i*97+5,out _);time+=r.FinishedAt;mistakes+=r.Traversal.Tasks.Sum(t=>t.Mistakes);falls+=r.Traversal.Tasks.Count(t=>t.Fell);}
            return(time/12,mistakes,falls);
        }
        var wise=Alone("onyx",JewelBalance.Athlete("Mind",800,300,500));var simple=Alone("onyx",JewelBalance.Athlete("Mind",60,300,500));
        check(wise.Mistakes<simple.Mistakes && wise.Falls<simple.Falls && wise.Time<simple.Time-10,$"Intelligence and Luck save time in the temple: {wise.Mistakes} mistakes and {wise.Falls} falls against {simple.Mistakes} and {simple.Falls}, {wise.Time:0} s against {simple.Time:0} s");
        var mighty=Alone("garnet",JewelBalance.Athlete("Power",800,300,500));var slight=Alone("garnet",JewelBalance.Athlete("Power",60,300,500));check(mighty.Time<slight.Time-10,$"Blocks and walls yield to Power: {mighty.Time:0} s against {slight.Time:0} s");
    }
}
