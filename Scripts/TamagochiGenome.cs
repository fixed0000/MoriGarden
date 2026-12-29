using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mori;

// One inherited trait: two alleles, one from each parent, and the one that shows. It is decided once, when the egg
// appears, and never drawn again.
public sealed class TamagochiGene<T>
{
    public T First { get; set; }=default!;
    public T Second { get; set; }=default!;
    public T Shown { get; set; }=default!;
    public TamagochiGene(){}
    public TamagochiGene(T first,T second,T shown){First=first;Second=second;Shown=shown;}
    internal T Pick(Random random)=>random.Next(2)==0 ? First : Second;
    [JsonIgnore] public bool Pure=>EqualityComparer<T>.Default.Equals(First,Second);
}

// G.10: the DNA of a Pet. Genotype (both alleles) and phenotype (Shown) are kept apart, so a hidden allele can come out
// in a later generation. The rules follow Sonic Adventure 2: Battle as documented by Chao Island (docs/tamagochi-genetics-g10.md):
// every allele of a parent is passed on with the same chance; Normal colour is recessive, all other colours are equal;
// Mono-tone and Two-tone are equal; Shiny is dominant; of two different ranks the higher shows in three cases of four.
public sealed class TamagochiGenome
{
    public const string Normal="Normal",Mono="Mono-tone",Two="Two-tone";
    public const double HigherRankShare=.75;
    public static readonly string[] Tones={Mono,Two};
    // The names under which colours are saved ("Cyan" and "Gray" are older than the names shown for them).
    public static readonly string[] Colours={Normal,"White","Red","Blue","Yellow","Pink","Purple","Cyan","Orange","Green","Brown","Gray","Lime Green","Black"};
    public static string ColourTitle(string colour)=>colour switch{"Cyan"=>"Sky Blue","Gray"=>"Grey",_=>colour};
    // The paint of a coat (the first word of its colour; the second one belongs to the look of its stage and type).
    public static string Pigment(string colour)=>colour switch
    {
        "Red"=>"d8475a","Orange"=>"f0803f","Yellow"=>"f2b32c","Green"=>"2f9e77","Cyan"=>"78cbd4","Blue"=>"3d62c9","Purple"=>"7d55b8","Pink"=>"eaa6ba",
        "Brown"=>"a37b61","Gray"=>"a9afb0","Black"=>"090a0c","Lime Green"=>"a6cf45",Normal=>"f1d3d3",_=>"eee5d1"
    };
    // What a Pet nobody has named yet is called (a name has at most 18 letters).
    public static string NameFor(string colour)=>colour switch{Normal=>"Little","Cyan"=>"Sky","Gray"=>"Grey","Lime Green"=>"Lime",_=>colour}+" Tamagochi";
    public static bool Known(string? colour)=>colour!=null && Array.IndexOf(Colours,colour)>=0;
    // The painter's name of an unpainted Pet is "Default".
    internal static string Checked(string? colour)=>colour=="Default" ? Normal : Known(colour) ? colour! : "White";

    public TamagochiGene<string> Colour { get; set; }=new(Normal,Normal,Normal);
    public TamagochiGene<string> Tone { get; set; }=new(Two,Two,Two);
    public TamagochiGene<bool> Shiny { get; set; }=new();
    // The ranks of the seven abilities (0…5; Luck and Intelligence 0…255). Shown: the rank it was born with; the rank
    // it has now, after growing up, is in PetState.Statistics.
    public Dictionary<string,TamagochiGene<int>> Ranks { get; set; }=new();
    // The ability whose rank (and gene) its first cocoon raised; empty until then.
    public string Raised { get; set; }="";
    [JsonIgnore] public bool TwoTone=>Tone.Shown==Two;

    // ---- What shows. ----
    public static string ShowColour(string a,string b,Random random)=>a==b ? a : a==Normal ? b : b==Normal ? a : random.Next(2)==0 ? a : b;
    public static string ShowTone(string a,string b,Random random)=>a==b ? a : random.Next(2)==0 ? a : b;
    public static bool ShowShiny(bool a,bool b)=>a || b;
    public static int ShowRank(int a,int b,Random random)=>a==b ? a : random.NextDouble()<HigherRankShare ? Math.Max(a,b) : Math.Min(a,b);

    // ---- Where a genome comes from. ----
    // A child: one allele of each parent for every trait, each trait by itself.
    public static TamagochiGenome Child(TamagochiGenome a,TamagochiGenome b,Random random)
    {
        string c1=a.Colour.Pick(random),c2=b.Colour.Pick(random),t1=a.Tone.Pick(random),t2=b.Tone.Pick(random);bool s1=a.Shiny.Pick(random),s2=b.Shiny.Pick(random);
        var child=new TamagochiGenome{Colour=new(c1,c2,ShowColour(c1,c2,random)),Tone=new(t1,t2,ShowTone(t1,t2,random)),Shiny=new(s1,s2,ShowShiny(s1,s2))};
        foreach(string name in TamagochiStatistics.Names)
        {int x=a.Ranks[name].Pick(random),y=b.Ranks[name].Pick(random);child.Ranks[name]=new(x,y,ShowRank(x,y,random));}
        return child;
    }
    // An egg nobody laid (the shop, a new garden, the editor): pure in its coat, with the ranks it has got and other
    // ranks hidden behind them.
    public static TamagochiGenome Fresh(TamagochiStatistics ranks,string colour,bool shiny,Random random)
    {
        var genome=Pure(ranks,colour,shiny);
        foreach(string name in TamagochiStatistics.Names)if(!TamagochiStatistics.Hidden(name))genome.Ranks[name].Second=random.Next(0,6);
        return genome;
    }
    // A Pet from before the genes: everything it shows, twice, so nothing about it changes.
    public static TamagochiGenome Founder(PetState state,string colour)
    {
        var genome=Pure(state.Statistics ?? TamagochiStatistics.Legacy(state.Swim,state.Fly,state.Run,state.Power,state.Stamina,state.Luck,state.Intelligence),colour,false);
        if(state.Grown)genome.Raised=PetState.RankGift(state.Specialization); // its first cocoon is behind it
        return genome;
    }
    private static TamagochiGenome Pure(TamagochiStatistics ranks,string colour,bool shiny)
    {
        colour=Checked(colour);string tone=colour==Normal ? Two : Mono;
        var genome=new TamagochiGenome{Colour=new(colour,colour,colour),Tone=new(tone,tone,tone),Shiny=new(shiny,shiny,shiny)};
        foreach(string name in TamagochiStatistics.Names){int rank=ranks.Get(name).Grade;genome.Ranks[name]=new(rank,rank,rank);}
        return genome;
    }
    // The genes of a Pet, also of one that has none written down yet (which is then left as it is).
    internal static TamagochiGenome Of(PetState state,string colour)=>state.Genome ?? Founder(state,colour);

    // ---- Later life. ----
    // The first cocoon raises one rank by a step: the allele that shows is raised with it, so children can inherit it.
    internal void Raise(string ability)
    {
        if(Raised.Length>0 || TamagochiStatistics.Hidden(ability) || !Ranks.TryGetValue(ability,out var gene))return;
        Raised=ability;
        if(gene.First==gene.Shown)gene.First=Math.Min(5,gene.First+1);else gene.Second=Math.Min(5,gene.Second+1);
    }
    // The coat is what is seen: a colour given from outside (an older editor, a changed file) becomes the shown one.
    internal void Follow(string colour)
    {
        if(!Known(colour) || Colour.Shown==colour)return;
        bool can=(Colour.First==colour || Colour.Second==colour) && (colour!=Normal || Colour.Pure);
        if(can)Colour.Shown=colour;else Colour=new(colour,colour,colour);
    }
    // Puts right what a damaged or half-written file left; the shown value is always one the two alleles allow.
    internal void Check(TamagochiStatistics ranks)
    {
        Colour??=new(Normal,Normal,Normal);Tone??=new(Two,Two,Two);Shiny??=new();Ranks??=new();Raised??="";
        if(!Known(Colour.First))Colour.First=Known(Colour.Shown) ? Colour.Shown : Normal;
        if(!Known(Colour.Second))Colour.Second=Colour.First;
        if(Colour.Shown!=Colour.First && Colour.Shown!=Colour.Second || Colour.Shown==Normal && !Colour.Pure)Colour.Shown=Colour.First==Normal ? Colour.Second : Colour.First;
        if(Array.IndexOf(Tones,Tone.First)<0)Tone.First=Two;
        if(Array.IndexOf(Tones,Tone.Second)<0)Tone.Second=Tone.First;
        if(Tone.Shown!=Tone.First && Tone.Shown!=Tone.Second)Tone.Shown=Tone.First;
        Shiny.Shown=ShowShiny(Shiny.First,Shiny.Second);
        foreach(string name in Ranks.Keys.Where(k=>!TamagochiStatistics.Names.Contains(k)).ToArray())Ranks.Remove(name);
        foreach(string name in TamagochiStatistics.Names)
        {
            int most=TamagochiStatistics.Hidden(name) ? 255 : 5;
            if(!Ranks.TryGetValue(name,out var gene) || gene==null){int rank=ranks.Get(name).Grade;Ranks[name]=new(rank,rank,rank);continue;}
            gene.First=Math.Clamp(gene.First,0,most);gene.Second=Math.Clamp(gene.Second,0,most);gene.Shown=Math.Clamp(gene.Shown,0,most);
        }
        if(!TamagochiStatistics.Names.Contains(Raised) || TamagochiStatistics.Hidden(Raised))Raised="";
    }
    // For a whole garden: every Pet has genes, and the colour kept beside a resident is the one its genes show.
    internal static void Settle(PetState garden)
    {
        garden.EnsureStatistics();garden.Genome??=Founder(garden,Normal);garden.Genome.Check(garden.Statistics!);
        foreach(var egg in garden.GardenEggs)
        {
            if(egg.Tamagochi is not {} state)continue;
            state.EnsureStatistics();state.Genome??=Founder(state,egg.Color);state.Genome.Check(state.Statistics!);
            if(Known(egg.Color))state.Genome.Follow(egg.Color);
        }
    }
}

public sealed partial class PetState
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public TamagochiGenome? Genome { get; set; }
    // The first Pet of a new garden: pink with cream paws, with genes of its own from the start.
    internal static PetState FirstEgg(){var pet=NewEgg();pet.EnsureStatistics();pet.Genome=TamagochiGenome.Fresh(pet.Statistics!,TamagochiGenome.Normal,false,Random.Shared);return pet;}
}
