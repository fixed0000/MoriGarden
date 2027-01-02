using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mori;

// What can be found on the way and used: for the fire, for the pot, for building, for planting.
public enum ResourceKind { Water,Brushwood,Timber,Stone,Fruit,Berries,Seeds,Fibre,Herbs }
public sealed record ResourceCost(int Timber=0,int Stone=0,int Fibre=0,int Brushwood=0,int Water=0,int Seeds=0,int Fruit=0,int Berries=0,int Herbs=0)
{
    public IEnumerable<(ResourceKind Kind,int Count)> Parts()
    {
        foreach(var part in new[]{(ResourceKind.Timber,Timber),(ResourceKind.Stone,Stone),(ResourceKind.Fibre,Fibre),(ResourceKind.Brushwood,Brushwood),(ResourceKind.Water,Water),(ResourceKind.Seeds,Seeds),(ResourceKind.Fruit,Fruit),(ResourceKind.Berries,Berries),(ResourceKind.Herbs,Herbs)})
            if(part.Item2>0)yield return part;
    }
    public int Total=>Parts().Sum(p=>p.Count);
    public override string ToString()=>string.Join("  ·  ",Parts().Select(p=>$"{ResourceKit.Title(p.Kind)} {p.Count}"));
}

// One heap of things. There are three sorts of them and nothing is ever in two: what is carried along, what lies in a
// camp, what lies in the store of the village.
public sealed class ResourceStore
{
    public Dictionary<string,int> Items { get; set; }=new(StringComparer.Ordinal);
    [JsonIgnore] public int Total=>Items.Values.Sum();
    public int Count(ResourceKind kind)=>Items.TryGetValue(kind.ToString(),out int n) ? n : 0;
    public int Room(ResourceKind kind,int most)=>Math.Max(0,most-Count(kind));
    // How much of it found room.
    public int Add(ResourceKind kind,int count,int most)
    {
        int taken=Math.Clamp(count,0,Room(kind,most));if(taken>0)Items[kind.ToString()]=Count(kind)+taken;return taken;
    }
    public bool Has(ResourceCost cost)=>cost.Parts().All(p=>Count(p.Kind)>=p.Count);
    public bool Take(ResourceCost cost)
    {
        if(!Has(cost))return false;
        foreach(var (kind,count) in cost.Parts())Take(kind,count);return true;
    }
    public int Take(ResourceKind kind,int count)
    {
        int taken=Math.Clamp(count,0,Count(kind));if(taken==0)return 0;
        int left=Count(kind)-taken;if(left==0)Items.Remove(kind.ToString());else Items[kind.ToString()]=left;return taken;
    }
    // From one heap to another: what finds no room stays where it was.
    public int Move(ResourceStore to,ResourceKind kind,int count,int most){int moved=to.Add(kind,Math.Min(Math.Max(0,count),Count(kind)),most);Take(kind,moved);return moved;}
    public void Validate(int most)
    {
        Items=(Items ?? new()).Where(p=>Enum.TryParse<ResourceKind>(p.Key,out var kind) && Enum.IsDefined(kind) && kind.ToString()==p.Key && p.Value>0).ToDictionary(p=>p.Key,p=>Math.Min(p.Value,most),StringComparer.Ordinal);
    }
}

public static class ResourceKit
{
    public const int Carried=12,VillageMost=60;
    public static readonly ResourceKind[] All=Enum.GetValues<ResourceKind>();
    public static string Title(ResourceKind kind)=>kind switch { ResourceKind.Fibre=>"Plant fibre",ResourceKind.Brushwood=>"Firewood",_=>kind.ToString() };
    // How heavy one of it is for a Pet.
    public static float Weight(ResourceKind kind)=>kind switch { ResourceKind.Stone=>3,ResourceKind.Timber=>2.6f,ResourceKind.Water=>2,ResourceKind.Brushwood=>1.4f,ResourceKind.Fibre=>.8f,ResourceKind.Seeds or ResourceKind.Herbs=>.5f,_=>1 };
}

// A place in the world where something can be taken. It gives a few pieces, and then it needs time to fill up again.
public sealed record ResourceSource(string Id,string Area,ResourceKind Kind,float X,float Z,int Most,float Minutes=6,bool High=false,bool Deep=false);
public sealed class SourceRecord
{
    public int Left { get; set; }
    // The garden's clock when it was last counted.
    public double At { get; set; }
}

// What a Pet has learned by doing it: only carried home loads and finished pieces of work count.
public sealed class WorkExperience
{
    public float Gathering { get; set; }
    public float Building { get; set; }
    public int Loads { get; set; }
    public int Works { get; set; }
    public static int Level(float points)=>Math.Clamp((int)MathF.Sqrt(Math.Max(0,points)/6),0,10);
    [JsonIgnore] public int GatheringLevel=>Level(Gathering);
    [JsonIgnore] public int BuildingLevel=>Level(Building);
    public void Validate()
    {
        Gathering=float.IsFinite(Gathering) ? Math.Clamp(Gathering,0,1000) : 0;Building=float.IsFinite(Building) ? Math.Clamp(Building,0,1000) : 0;Loads=Math.Clamp(Loads,0,1000000);Works=Math.Clamp(Works,0,1000000);
    }
}
public sealed partial class PetState
{
    // What it has learned by working; in the save and in the Pet editor two plain numbers and two counters.
    [JsonIgnore] public WorkExperience? Work { get; set; }
    public float GatheringExperience { get=>Work?.Gathering ?? 0;set{if(value!=0 || Work!=null)(Work??=new()).Gathering=value;Work?.Validate();} }
    public float BuildingExperience { get=>Work?.Building ?? 0;set{if(value!=0 || Work!=null)(Work??=new()).Building=value;Work?.Validate();} }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int LoadsCarried { get=>Work?.Loads ?? 0;set{if(value!=0 || Work!=null)(Work??=new()).Loads=value;Work?.Validate();} }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int WorksFinished { get=>Work?.Works ?? 0;set{if(value!=0 || Work!=null)(Work??=new()).Works=value;Work?.Validate();} }
    [JsonIgnore] public int GatheringLevel=>Work?.GatheringLevel ?? 0;
    [JsonIgnore] public int BuildingLevel=>Work?.BuildingLevel ?? 0;
}

// The rules of the work: what a body, a head and a character make of it. Everybody can do something.
public static class GatherRules
{
    private static float Able(int points)=>Math.Clamp(points/1000f,0,1);
    // Power decides how much is carried at once, practice helps a little; never less than one piece.
    public static float Strength(PetState pet)=>(pet.Grown ? 3.0f : 2.0f)+7*Able(pet.Power)+.15f*pet.GatheringLevel;
    public static int Load(PetState pet,ResourceKind kind)=>Math.Clamp((int)(Strength(pet)/ResourceKit.Weight(kind)),1,6);
    // With something heavy for it in its arms a Pet walks slower; quick legs help.
    public static float Pace(PetState pet,ResourceKind kind,int count)
    {
        float heavy=Math.Clamp(count*ResourceKit.Weight(kind)/Math.Max(.1f,Strength(pet)),0,1.3f);return (.80f+.55f*Able(pet.Run))*(1-.30f*heavy);
    }
    // Stamina: how many times it goes before it has enough.
    public static int Trips(PetState pet)=>pet.Energy<15 ? 0 : Math.Clamp(1+(int)(2.6f*Able(pet.Stamina)+pet.Energy/70),1,4);
    public static float Tires(PetState pet,ResourceKind kind,int count)=>(1.2f+.35f*count*ResourceKit.Weight(kind))*(1-.45f*Able(pet.Stamina));
    // Wings reach what grows high, good swimmers what lies under water; the others take what is nearer.
    public static bool Reaches(PetState pet,ResourceSource source)=>(!source.High || pet.Fly>=150) && (!source.Deep || pet.Swim>=120);
    // A clever one looks in the right place at once.
    public static float Search(PetState pet)=>Math.Clamp(4.2f-2.6f*Able(pet.Intelligence)-.14f*pet.GatheringLevel,1,4.2f);
    public static float Worth(PetState pet,ResourceSource source,int left,float way,int crowd,Random random)
    {
        float clever=.35f+.65f*Able(pet.Intelligence);int can=Math.Min(left,Load(pet,source.Kind));
        return can/(float)Load(pet,source.Kind)*clever-way*.045f*clever-crowd*.35f+(float)random.NextDouble()*(1.1f-clever);
    }
    // Whether it feels like it. Nobody is ordered: the decision engine weighs the work against a rest.
    public static (bool Goes,TamagochiDecisionSnapshot Decision) Wants(PetState pet,ResourceKind kind,bool asked,float bond,Random random)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);float tired=Math.Clamp((60-pet.Energy)/60f,0,1),fresh=1-tired,hungry=Math.Clamp((45-pet.Fullness)/45f,0,1);
        bool food=kind is ResourceKind.Fruit or ResourceKind.Berries or ResourceKind.Herbs,can=pet.Energy>=15;
        var work=TamagochiDecisionEngine.Evaluate(new("Gather",kind.ToString(),can ? TamagochiFeasibility.Routine : TamagochiFeasibility.Unavailable,can ? "Strong enough" : "Too tired",26),
            new(.20f+(asked ? .22f : 0),.20f*fresh+(food ? .25f*hungry : 0),.12f*t.Energetic+.10f*t.Kindness+(food ? .08f*t.BigEater : .05f*t.Curious)-.10f*t.Carefree,Preference:(asked ? .20f*bond : 0)+.012f*pet.GatheringLevel));
        var rest=TamagochiDecisionEngine.Evaluate(new("Rest",null,TamagochiFeasibility.Routine,"A mat by the fire",20),new(.10f,.50f*tired,.09f*t.Carefree-.08f*t.Energetic));
        var rows=new[]{work,rest};var picked=can ? TamagochiDecisionEngine.PickWeighted(rows,random) ?? rest : rest;
        return (picked.Option.ActionId=="Gather",new("Gathering",new(picked.Option,picked.Option.AvailabilityReason),rows));
    }
    // Two who carry the mark of a strong friendship with each other work hand in hand.
    public static bool Hand(PetState a,string idA,PetState b,string idB)=>a.SpecialMarks.Any(m=>m.TypeId==SpecialMarkCatalog.CloseFriendship && m.RelatedPetId==idB) || b.SpecialMarks.Any(m=>m.TypeId==SpecialMarkCatalog.CloseFriendship && m.RelatedPetId==idA);
    public const float TogetherPace=1.18f;
    public static void Delivered(PetState pet,ResourceKind kind,int count)
    {
        if(count<=0)return;
        var work=pet.Work??=new();work.Loads++;work.Gathering=Math.Min(1000,work.Gathering+.6f+.25f*count*ResourceKit.Weight(kind));pet.Energy=Math.Max(0,pet.Energy-Tires(pet,kind,count));
    }
}

// Camps can be made better along three ways, each of three steps. Every step fits into the smallest store, so the
// ways can be taken in any order.
public enum CampBranch { Comfort,Cooking,Supplies }
public sealed record CampUpgrade(CampBranch Branch,int Level,string Title,string Effect,ResourceCost Cost);
public static class CampTree
{
    public static readonly IReadOnlyList<CampUpgrade> All=new CampUpgrade[]
    {
        new(CampBranch.Comfort,1,"Soft mats","Everybody sleeps better: more strength in the morning.",new(Fibre:5,Herbs:1)),
        new(CampBranch.Comfort,2,"Strong canopy","Rain and snow stay outside, and a cold night is less cold.",new(Timber:5,Fibre:4)),
        new(CampBranch.Comfort,3,"Big common tent","One more thing to do each evening, and the deepest sleep.",new(Timber:6,Fibre:6,Stone:3)),
        new(CampBranch.Cooking,1,"Stone hearth","The fire burns longer: it needs firewood less often.",new(Stone:5)),
        new(CampBranch.Cooking,2,"Grill and more dishes","Berries and herbs go into the pot, a meal needs one fruit less.",new(Stone:4,Timber:4)),
        new(CampBranch.Cooking,3,"Field kitchen","A meal gives new strength and much more joy.",new(Stone:6,Timber:6,Fibre:3)),
        new(CampBranch.Supplies,1,"Shelf","Room for 10 of everything.",new(Timber:4)),
        new(CampBranch.Supplies,2,"Water barrel and covered store","Room for 16 of everything, and the barrel gathers 2 water each night.",new(Timber:6,Stone:3,Fibre:2)),
        new(CampBranch.Supplies,3,"Supply and repair point","Room for 24, and every building work needs one piece less.",new(Timber:6,Stone:6,Fibre:4))
    };
    public static CampUpgrade? Find(CampBranch branch,int level)=>All.FirstOrDefault(u=>u.Branch==branch && u.Level==level);
}
public sealed class CampRecord
{
    public ResourceStore Store { get; set; }=new();
    public Dictionary<string,int> Levels { get; set; }=new(StringComparer.Ordinal);
    // What is being built: paid at the beginning, finished by the work of everybody.
    public string? Building { get; set; }
    public float Progress { get; set; }
    public Dictionary<string,float> Helpers { get; set; }=new(StringComparer.Ordinal);
    public int Level(CampBranch branch)=>Levels.TryGetValue(branch.ToString(),out int n) ? n : 0;
    [JsonIgnore] public int Most=>Level(CampBranch.Supplies) switch { 0=>6,1=>10,2=>16,_=>24 };
    [JsonIgnore] public int Deeds=>CampScript.Deeds+(Level(CampBranch.Comfort)>=3 ? 1 : 0);
    [JsonIgnore] public int MealFruit=>Level(CampBranch.Cooking)>=2 ? 1 : 2;
    // Every second deed wants a log, on a stone hearth every third.
    public bool Burns(int used)=>used%(Level(CampBranch.Cooking)>=1 ? 3 : 2)==0;
    public CampUpgrade? Next(CampBranch branch)=>CampTree.Find(branch,Level(branch)+1);
    public ResourceCost CostOf(CampUpgrade u)
    {
        if(Level(CampBranch.Supplies)<3)return u.Cost;
        static int Less(int n)=>n>1 ? n-1 : n;var c=u.Cost;return c with { Timber=Less(c.Timber),Stone=Less(c.Stone),Fibre=Less(c.Fibre),Herbs=Less(c.Herbs) };
    }
    // Null: it can be begun. Otherwise why not.
    public string? Refuses(CampUpgrade u)=>Building!=null ? "Something is being built already." : Level(u.Branch)>=u.Level ? "It is there already." : Level(u.Branch)<u.Level-1 ? $"First: {CampTree.Find(u.Branch,u.Level-1)!.Title}." : !Store.Has(CostOf(u)) ? "More materials are needed." : null;
    public bool Begin(CampUpgrade u){if(Refuses(u)!=null || !Store.Take(CostOf(u)))return false;Building=u.Branch.ToString();Progress=0;Helpers.Clear();return true;}
    [JsonIgnore] public CampUpgrade? Under=>Enum.TryParse<CampBranch>(Building,out var b) ? Next(b) : null;
    public float Needed=>Under is {} u ? 6+4*u.Level : 1;
    // True: this piece of work has finished it.
    public bool Work(string who,float amount)
    {
        if(Under is not {} u || !float.IsFinite(amount) || amount<=0)return false;
        amount=Math.Min(amount,Needed-Progress);Progress+=amount;Helpers[who]=(Helpers.TryGetValue(who,out float was) ? was : 0)+amount;
        if(Progress<Needed-.001f)return false;
        Levels[u.Branch.ToString()]=u.Level;Building=null;Progress=0;return true;
    }
    public void Validate()
    {
        Levels=(Levels ?? new()).Where(p=>Enum.TryParse<CampBranch>(p.Key,out var b) && b.ToString()==p.Key && p.Value>0).ToDictionary(p=>p.Key,p=>Math.Min(3,p.Value),StringComparer.Ordinal);
        (Store??=new()).Validate(Most);if(Under==null)Building=null;Progress=Building==null || !float.IsFinite(Progress) ? 0 : Math.Clamp(Progress,0,Needed-.01f);
        Helpers=(Helpers ?? new()).Where(p=>p.Key.Length is >0 and <80 && float.IsFinite(p.Value) && p.Value>0).Take(12).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
    }
}

// What the village builds. People do the heavy work, Pets help as they like.
public sealed record VillageProject(string Id,string Title,string Place,ResourceCost Cost,float Work,float X,float Z,float Yaw=0);
public sealed class ProjectRecord
{
    public bool Begun { get; set; }
    public bool Done { get; set; }
    public float Progress { get; set; }
    public ResourceStore Delivered { get; set; }=new();
    public Dictionary<string,float> Helpers { get; set; }=new(StringComparer.Ordinal);
    public void Help(string who,float amount){if(float.IsFinite(amount) && amount>0 && (Helpers.Count<24 || Helpers.ContainsKey(who)))Helpers[who]=(Helpers.TryGetValue(who,out float was) ? was : 0)+amount;}
    public void Validate()
    {
        Progress=float.IsFinite(Progress) ? Math.Clamp(Progress,0,1) : 0;(Delivered??=new()).Validate(99);if(Done){Begun=true;Progress=1;}
        Helpers=(Helpers ?? new()).Where(p=>p.Key.Length is >0 and <80 && float.IsFinite(p.Value) && p.Value>0).Take(24).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
    }
}

// Everything of it that is kept in the save.
public sealed class ResourceBook
{
    public ResourceStore Carried { get; set; }=new();
    public ResourceStore Village { get; set; }=new();
    public Dictionary<string,CampRecord> Camps { get; set; }=new(StringComparer.Ordinal);
    public Dictionary<string,SourceRecord> Sources { get; set; }=new(StringComparer.Ordinal);
    public Dictionary<string,ProjectRecord> Projects { get; set; }=new(StringComparer.Ordinal);
    // A camp nobody has been in yet: the two logs and the water that were always there.
    public CampRecord Camp(string id)
    {
        if(Camps.TryGetValue(id,out var camp))return camp;
        Camps[id]=camp=new();camp.Store.Add(ResourceKind.Brushwood,CampStock.Fresh.Wood,camp.Most);camp.Store.Add(ResourceKind.Water,CampStock.Fresh.Water,camp.Most);return camp;
    }
    public ProjectRecord Project(string id)=>Projects.TryGetValue(id,out var p) ? p : Projects[id]=new();
    public int Left(ResourceSource source,double clock)
    {
        if(!Sources.TryGetValue(source.Id,out var kept))return source.Most;
        if(clock<kept.At)kept.At=clock;int grown=(int)((clock-kept.At)/(source.Minutes*60));if(grown>0){kept.Left=Math.Min(source.Most,kept.Left+grown);kept.At+=grown*source.Minutes*60;}
        if(kept.Left>=source.Most){Sources.Remove(source.Id);return source.Most;}
        return Math.Max(0,kept.Left);
    }
    // Taken out of the world; it counts for somebody only when it has been carried home.
    public int Pick(ResourceSource source,int count,double clock)
    {
        int left=Left(source,clock),taken=Math.Clamp(count,0,left);if(taken==0)return 0;
        if(!Sources.TryGetValue(source.Id,out var kept))Sources[source.Id]=kept=new(){At=clock};kept.Left=left-taken;return taken;
    }
    // Dropped on the way: it lies where it came from.
    public void Return(ResourceSource source,int count,double clock){int left=Left(source,clock);if(count<=0 || !Sources.TryGetValue(source.Id,out var kept))return;kept.Left=Math.Min(source.Most,left+count);}
    public void Validate()
    {
        (Carried??=new()).Validate(ResourceKit.Carried);(Village??=new()).Validate(ResourceKit.VillageMost);
        Camps=(Camps ?? new()).Where(p=>CampSites.Find(p.Key)!=null && p.Value!=null).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);foreach(var camp in Camps.Values)camp.Validate();
        Sources=(Sources ?? new()).Where(p=>p.Key.Length is >0 and <80 && p.Value!=null && double.IsFinite(p.Value.At) && p.Value.At>=0).Take(200).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);foreach(var s in Sources.Values)s.Left=Math.Clamp(s.Left,0,99);
        Projects=(Projects ?? new()).Where(p=>p.Key.Length is >0 and <80 && p.Value!=null).Take(40).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);foreach(var p in Projects.Values)p.Validate();
    }
}
