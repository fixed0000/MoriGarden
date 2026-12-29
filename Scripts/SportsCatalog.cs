using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public enum SportMode { Race,Karate }
public enum RaceSurface { Run,Swim,Fly,Power,Rest,Puzzle,Choice }
// One competition that can be entered. What it gives (Medal, Cup, Toy) is written here and nowhere else: the rewards
// never look at the number of a level.
public sealed record SportsEvent(string Id,string Title,SportMode Mode,string Category,int Level,int Rating,RaceSurface[] Sections,int Bouts=5,string Course="",
    int Levels=1,string Medal="",bool Cup=false,string Toy="");
// A race course as it is entered: its category, what it asks for, one preparation of the rivals per level (so the number
// of levels is the number of ratings) and what its last level gives.
public sealed record RaceCourseInfo(string Id,string Title,string Category,RaceSurface[] Sections,string[] Suggested,int[] Ratings,string Medal,bool Cup,string Toy,string Note);
public static class SportsCatalog
{
    public const string Beginner="Beginner",Jewel="Jewel";
    public static readonly string[] RaceCategories={Beginner,Jewel};
    // Opened by the six Jewel medals; the races themselves do not exist yet.
    public static readonly string[] FutureCategories={"Challenge","Light","Dark"};
    public static readonly string[] KarateRanks={"Beginner","Standard","Expert","Super"};
    private static RaceSurface[] Way(params RaceSurface[] parts)=>parts;
    private static readonly int[] first={70,115,160},jewel={320,400,490,590,700},crown={430,510,590,670,760};
    public static readonly RaceCourseInfo[] Courses={
        new("crab-pool","Crab Pool",Beginner,Way(RaceSurface.Run,RaceSurface.Swim,RaceSurface.Run),new[]{"Swim"},first,"Gold",true,"","A swim across the warm pool."),
        new("stump-valley","Stump Valley",Beginner,Way(RaceSurface.Run,RaceSurface.Fly,RaceSurface.Run),new[]{"Fly"},first,"Gold",true,"","One leap from stump to stump."),
        new("mushroom-forest","Mushroom Forest",Beginner,Way(RaceSurface.Run,RaceSurface.Run,RaceSurface.Run),new[]{"Run"},first,"Gold",true,"champion-rattle","A run between the great mushrooms."),
        new("block-canyon","Block Canyon",Beginner,Way(RaceSurface.Run,RaceSurface.Power,RaceSurface.Run),new[]{"Power"},first,"Gold",true,"canyon-car","Two walls and the way between them."),
        new("aquamarine","Aquamarine",Jewel,Way(RaceSurface.Swim,RaceSurface.Run,RaceSurface.Swim),new[]{"Swim","Stamina"},jewel,"aquamarine",false,"","Drowned ruins. The stream is against you first and with you later; the islands are the only rest."),
        new("topaz","Topaz",Jewel,Way(RaceSurface.Run,RaceSurface.Fly,RaceSurface.Fly),new[]{"Fly","Stamina"},jewel,"topaz",false,"","Terraces with broken bridges. Whoever cannot fly across takes the long road through the valley."),
        new("peridot","Peridot",Jewel,Way(RaceSurface.Run),new[]{"Run","Stamina"},jewel,"peridot",false,"","An old forest road: bends, hills and fallen trees."),
        new("garnet","Garnet",Jewel,Way(RaceSurface.Power,RaceSurface.Run,RaceSurface.Power),new[]{"Power","Stamina"},jewel,"garnet",false,"","A red canyon. Walls to climb, blocks to push out of the way."),
        new("onyx","Onyx",Jewel,Way(RaceSurface.Choice,RaceSurface.Puzzle,RaceSurface.Run),new[]{"Intelligence","Luck"},jewel,"onyx",false,"","A temple of questions: forks, altars, bells — and a floor that does not hold everywhere."),
        new("diamond","Diamond",Jewel,Way(RaceSurface.Run,RaceSurface.Swim,RaceSurface.Power,RaceSurface.Choice,RaceSurface.Fly),new[]{"Stamina","All abilities"},crown,"diamond",false,"","The longest race: forest, lagoon, canyon, temple and sky, one after the other.")};
    public static readonly SportsEvent[] Events=Build();
    // Historical IDs remain readable; they do not masquerade as wins on the new courses.
    private static readonly SportsEvent[] Legacy=BuildLegacy();
    private static SportsEvent[] Build()
    {
        var list=new List<SportsEvent>();
        foreach(var course in Courses)for(int level=1;level<=course.Ratings.Length;level++)
        {
            bool last=level==course.Ratings.Length;
            list.Add(new("race-"+course.Id+"-"+level,course.Title+" · Level "+level,SportMode.Race,course.Category,level,course.Ratings[level-1],course.Sections,Course:course.Id,
                Levels:course.Ratings.Length,Medal:last ? course.Medal : "",Cup:last && course.Cup,Toy:last ? course.Toy : ""));
        }
        for(int rank=0;rank<4;rank++)list.Add(new("karate-"+KarateRanks[rank].ToLowerInvariant(),KarateRanks[rank]+" Karate",SportMode.Karate,KarateRanks[rank],rank+1,new[]{45,220,480,770}[rank],Array.Empty<RaceSurface>(),
            Levels:4,Medal:"Gold",Cup:true,Toy:rank==0 ? "karate-ball" : ""));
        return list.ToArray();
    }
    private static SportsEvent[] BuildLegacy()
    {
        var list=new List<SportsEvent>();
        foreach(string category in new[]{"beginner","swim","fly","run","power","challenge"})for(int level=1;level<=3;level++)
            list.Add(new("race-"+category+"-"+level,"Previous "+category+" race · Level "+level,SportMode.Race,"Legacy",level,70,new[]{RaceSurface.Run},Course:"mushroom-forest"));
        list.Add(new("karate-master","Previous Master Karate",SportMode.Karate,"Legacy",4,770,Array.Empty<RaceSurface>(),3));return list.ToArray();
    }
    public static SportsEvent? Find(string id)=>Events.Concat(Legacy).FirstOrDefault(e=>e.Id==id);
    public static RaceCourseInfo? Course(string id)=>Courses.FirstOrDefault(c=>c.Id==id);
    public static IEnumerable<RaceCourseInfo> In(string category)=>Courses.Where(c=>c.Category==category);
    private static string LastOf(RaceCourseInfo course)=>"race-"+course.Id+"-"+course.Ratings.Length;

    // ---- What is open. Races belong to the whole garden: a win of any Pet opens the next one for all. The ranks of
    // Karate stay the way of one Pet. ----
    public static bool Won(PetState owner,string id)=>owner.Stadium.Won.Contains(id) || StadiumProgress.Everybody(owner).Any(p=>p.Athletics.Results.TryGetValue(id,out var r) && r.Wins>0);
    public static bool CategoryOpen(PetState owner,string category)=>category==Beginner || category==Jewel && In(Beginner).All(c=>Won(owner,LastOf(c))) || FutureCategories.Contains(category) && In(Jewel).All(c=>Won(owner,LastOf(c)));
    public static bool Open(SportsEvent e,PetState owner,PetState? athlete=null)
    {
        if(e.Category=="Legacy")return false;
        if(e.Mode==SportMode.Karate)return e.Level<4 || KarateRanks.Take(3).All(rank=>(athlete ?? owner).Athletics.Results.TryGetValue("karate-"+rank.ToLowerInvariant(),out var result) && result.Wins>0);
        return CategoryOpen(owner,e.Category) && (e.Level==1 || Won(owner,"race-"+e.Course+"-"+(e.Level-1)));
    }
    public static string Requirement(SportsEvent e,PetState owner)=>e.Mode==SportMode.Karate ? "Clear Beginner, Standard and Expert with this Pet to unlock Super." :
        !CategoryOpen(owner,e.Category) ? CategoryRequirement(e.Category) : "Win level "+(e.Level-1)+" of this course with any Pet of the garden.";
    public static string CategoryRequirement(string category)=>category==Jewel ? "Win level 3 on all four Beginner courses, with any Pets of the garden." :
        FutureCategories.Contains(category) ? "Win level 5 on all six Jewel courses, with any Pets of the garden." : "";
}
public sealed record SportsRival(string Id,string Name,string Color,string Style,float Run,float Swim,float Fly,float Power,float Stamina,int Initiative,int Intelligence,int Aggression,KarateStyle Karate=KarateStyle.Balanced)
{
    public PetState Create(int rating)=>new(){Name=Name,Form=rating>=550 ? Power>1.2f ? "stone" : Fly>1.2f ? "comet" : "swift" : "seed",
        Run=(int)Math.Clamp(rating*Run,0,990),Swim=(int)Math.Clamp(rating*Swim,0,990),Fly=(int)Math.Clamp(rating*Fly,0,990),Power=(int)Math.Clamp(rating*Power,0,990),
        Stamina=(int)Math.Clamp(rating*Stamina,0,990),Luck=Math.Clamp(rating/3,0,330),Intelligence=Intelligence,Initiative=Initiative,Aggressiveness=Aggression,
        Energy=95,Joy=80,Sociability=50,Bond=0};
}
// A racer of the Jewel courses: a grown Pet with a coat, a specialization and an Alignment of its own.
public sealed record JewelRival(string Name,string Coat,bool TwoTone,bool Shiny,string Skill,float Alignment,int Initiative,int Aggression)
{
    public string Id=>Name.ToLowerInvariant();
    // Trained for its own speciality first; the rating of the level says how far. The points are plain points of the
    // same abilities the player's Pets have, and nothing else sets a rival apart.
    public PetState Create(int rating,int seed)
    {
        var random=new Random(seed);
        int Points(string name)
        {
            float share=name=="Stamina" ? 1.0f : Skill=="All" ? .92f : Skill=="Mind" ? name is "Intelligence" or "Luck" ? 1.05f : .84f : name==Skill ? 1.16f : name is "Intelligence" or "Luck" ? .76f : .80f;
            return (int)Math.Clamp(rating*share*(.95f+(float)random.NextDouble()*.10f),0,990);
        }
        var pet=new PetState{Name=Name,Run=Points("Run"),Swim=Points("Swim"),Fly=Points("Fly"),Power=Points("Power"),Stamina=Points("Stamina"),Luck=Points("Luck"),Intelligence=Points("Intelligence"),
            Initiative=Initiative,Aggressiveness=Aggression,Energy=95,Joy=80,Sociability=50,Bond=0};
        // Points given before the statistics exist are read on the 0…990 scale of abilities.
        pet.EnsureStatistics();pet.Stage=PetState.Adult;pet.Specialization=Skill is "All" or "Mind" ? PetState.Normal : Skill;pet.AlignmentValue=Alignment;
        pet.Genome=TamagochiGenome.Fresh(pet.Statistics!,Coat,Shiny,random);string tone=TwoTone ? TamagochiGenome.Two : TamagochiGenome.Mono;pet.Genome.Tone=new(tone,tone,tone);
        return pet;
    }
}
public static class SportsRivals
{
    public static readonly SportsRival[] All={
        new("kite","Kite","Blue","Runner",1.35f,.7f,.9f,.8f,.95f,780,300,10,KarateStyle.Swift),
        new("ripple","Ripple","Cyan","Swimmer",.85f,1.4f,.65f,.9f,1.1f,430,520,-30,KarateStyle.Defensive),
        new("zephyr","Zephyr","White","Glider",1,.7f,1.4f,.65f,.9f,700,480,0,KarateStyle.Counter),
        new("ember","Ember","Red","Striker",.85f,.7f,.75f,1.4f,1,850,250,75,KarateStyle.Aggressive),
        new("moss","Moss","Green","Defender",.8f,.95f,.8f,1.1f,1.3f,270,850,-65,KarateStyle.Defensive),
        new("luma","Luma","Yellow","Balanced",1,1,.95f,1,1.1f,480,450,-15,KarateStyle.Cautious),
        new("pebble","Pebble","Black","Climber",.9f,.8f,.8f,1.3f,1.15f,580,440,25,KarateStyle.Power),
        new("pipkin","Pipkin","Purple","Agile",1.25f,.8f,1.15f,.7f,1.05f,650,670,-10,KarateStyle.Swift)};
    public static readonly JewelRival[] Jewel={
        new("Lagoon","Cyan",true,false,"Swim",60,500,-20),new("Brine","Blue",false,true,"Swim",0,610,10),new("Coral","Pink",true,true,"Swim",70,430,-30),new("Marsh","Green",true,false,"Swim",-55,560,35),
        new("Swallow","White",true,false,"Fly",65,720,-10),new("Sirocco","Orange",false,false,"Fly",0,680,20),new("Vesper","Purple",true,true,"Fly",-60,640,30),new("Thistle","Lime Green",false,false,"Fly",20,590,-15),
        new("Bracken","Brown",true,false,"Run",10,760,15),new("Comfrey","Green",false,true,"Run",55,690,-25),new("Cinder","Black",true,false,"Run",-70,820,55),new("Sprint","Yellow",true,false,"Run",0,840,5),
        new("Basalt","Gray",false,false,"Power",0,520,40),new("Rowan","Red",true,false,"Power",45,480,20),new("Flint","Black",false,true,"Power",-65,570,70),new("Sorrel","Orange",true,true,"Power",0,540,10),
        new("Quill","White",false,true,"Mind",60,450,-40),new("Riddle","Purple",false,false,"Mind",-50,520,15),new("Clover","Lime Green",true,true,"Mind",40,470,-20),new("Abacus","Gray",true,false,"Mind",0,430,-10),
        new("Mosaic","Normal",true,false,"All",0,600,0),new("Heather","Pink",false,false,"All",50,560,-15),new("Copper","Brown",false,true,"All",-45,640,25),new("Meridian","Blue",true,false,"All",65,620,-5)};
    // Who a course is made for.
    public static string Special(string course)=>course switch{"aquamarine"=>"Swim","topaz"=>"Fly","peridot"=>"Run","garnet"=>"Power","onyx"=>"Mind",_=>"All"};
    // Seven rivals of a level: the higher it is, the more of them have trained for exactly this course.
    public static JewelRival[] Field(SportsEvent e)
    {
        string special=Special(e.Course);int course=Array.FindIndex(SportsCatalog.Courses,c=>c.Id==e.Course),own=Math.Min(4,e.Level);
        var masters=Jewel.Where(r=>r.Skill==special).ToArray();var field=Enumerable.Range(0,own).Select(i=>masters[(i+e.Level+course)%masters.Length]).ToList();
        var others=Jewel.Where(r=>r.Skill!=special).ToArray();
        for(int i=0;field.Count<7;i++){var next=others[(i*7+course*5+e.Level*3)%others.Length];if(!field.Contains(next))field.Add(next);}
        return field.ToArray();
    }
    // The whole field of a race as the stadium sends it to the start.
    public static IEnumerable<RaceEntrant> Entrants(SportsEvent e,int seed)=>e.Category==SportsCatalog.Jewel
        ? Field(e).Select((r,i)=>new RaceEntrant("npc-"+r.Id,r.Coat,r.Create(e.Rating,e.Level*100+i),seed+i+1))
        : Enumerable.Range(0,7).Select(i=>(Rival:All[(i+e.Level)%All.Length],Index:i)).Select(p=>new RaceEntrant("npc-"+p.Rival.Id,p.Rival.Color,p.Rival.Create(e.Rating),seed+p.Index+1));
}
