using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mori;

// G.10: the DNA tab of the Tamagochi Editor. What the snapshot tells about the genes, the one validated way to
// change them, and the pictures of a coat the editor may ask for before anything is changed.
internal static class TamagochiEditorDna
{
    // ---- What the editor reads. ----
    internal static object Capture(PetState state,GardenEggState? egg,IReadOnlyDictionary<string,PetState> roster)
    {
        var genes=TamagochiGenome.Of(state,egg?.Color ?? TamagochiGenome.Normal);
        static object Gene<T>(TamagochiGene<T> gene)=>new{first=gene.First,second=gene.Second,shown=gene.Shown};
        return new{colour=Gene(genes.Colour),tone=Gene(genes.Tone),shiny=Gene(genes.Shiny),
            // "now" is the rank it has today: the inborn one, a step higher in the ability of its first cocoon.
            ranks=TamagochiStatistics.Names.ToDictionary(name=>name,name=>(object)new{first=genes.Ranks[name].First,second=genes.Ranks[name].Second,shown=genes.Ranks[name].Shown,now=state.Stat(name).Grade}),
            raised=genes.Raised,look=TamagochiEditorLook.Of(state,genes).Key,
            parents=(egg?.ParentIds ?? Array.Empty<string>()).Select(id=>new{id,name=roster.TryGetValue(id,out var parent) ? parent.Name : "",here=roster.ContainsKey(id)}).ToArray()};
    }
    // The choices of the tab, so the editor keeps no list of its own.
    internal static object Catalogue()=>new{colours=TamagochiGenome.Colours.Select(id=>new{id,title=TamagochiGenome.ColourTitle(id),paint="#"+TamagochiGenome.Pigment(id)}).ToArray(),
        tones=TamagochiGenome.Tones,stages=PetState.Stages,specializations=PetState.Specializations,alignments=TamagochiEditorLook.Alignments,
        higherRankShare=TamagochiGenome.HigherRankShare,looks=TamagochiEditorLook.Folder,lookRevision=TamagochiEditorLook.Revision};

    // ---- What it may change. ----
    // {"colour":{"first":…,"second":…,"shown":…},"tone":{…},"shiny":{"first":…,"second":…},"ranks":{"Swim":{…}}}: every field
    // may be left out. What shows has to follow from the two alleles, by the same rules as in the garden.
    internal static void Apply(PetState next,string colour,JsonObject changes)
    {
        if(changes.Count==0)return;
        if(changes.Any(p=>p.Key is not ("colour" or "tone" or "shiny" or "ranks")))throw new ArgumentException("Unknown DNA field.");
        var genes=next.Genome??=TamagochiGenome.Founder(next,colour);
        if(changes.ContainsKey("colour"))
        {
            var gene=Read(changes["colour"],genes.Colour,v=>TamagochiGenome.Known(v) ? v! : throw new ArgumentException("Unknown colour: "+v),out bool chosen);
            bool Fits(string shown)=>gene.Pure ? shown==gene.First : shown!=TamagochiGenome.Normal && (shown==gene.First || shown==gene.Second);
            if(!Fits(gene.Shown)){if(chosen)throw new ArgumentException("This colour cannot show with these two alleles (Normal is recessive).");gene.Shown=gene.First==TamagochiGenome.Normal ? gene.Second : gene.First;}
            genes.Colour=gene;
        }
        if(changes.ContainsKey("tone"))
        {
            var gene=Read(changes["tone"],genes.Tone,v=>Array.IndexOf(TamagochiGenome.Tones,v)>=0 ? v! : throw new ArgumentException("Unknown tone: "+v),out bool chosen);
            if(gene.Shown!=gene.First && gene.Shown!=gene.Second){if(chosen)throw new ArgumentException("This tone is in neither allele.");gene.Shown=gene.First;}
            genes.Tone=gene;
        }
        if(changes.ContainsKey("shiny"))
        {
            var gene=Read(changes["shiny"],genes.Shiny,v=>v,out bool chosen);bool shows=TamagochiGenome.ShowShiny(gene.First,gene.Second);
            if(chosen && gene.Shown!=shows)throw new ArgumentException("Shiny is dominant: it shows with one allele.");
            gene.Shown=shows;genes.Shiny=gene;
        }
        if(changes["ranks"] is {} ranks)foreach(var (name,value) in ranks as JsonObject ?? throw new ArgumentException("Invalid DNA ranks."))
        {
            if(!TamagochiStatistics.Names.Contains(name))throw new ArgumentException("Unknown ability: "+name);
            int most=TamagochiStatistics.Hidden(name) ? 255 : 5;var old=genes.Ranks[name];
            var gene=Read(value,old,v=>v>=0 && v<=most ? v : throw new ArgumentException($"{name}: a rank allele must be between 0 and {most}."),out bool chosen);
            if(gene.Shown!=gene.First && gene.Shown!=gene.Second && gene.Shown!=old.Shown)throw new ArgumentException($"{name}: the inborn rank is one of the two alleles.");
            if(!chosen && gene.Shown!=gene.First && gene.Shown!=gene.Second && (gene.First!=old.First || gene.Second!=old.Second))gene.Shown=Math.Max(gene.First,gene.Second);
            genes.Ranks[name]=gene;
        }
    }
    private static TamagochiGene<T> Read<T>(JsonNode? node,TamagochiGene<T> old,Func<T,T> check,out bool shown)
    {
        if(node is not JsonObject change || change.Any(p=>p.Key is not ("first" or "second" or "shown")))throw new ArgumentException("Invalid DNA allele.");
        T Take(string key,T kept)
        {
            if(!change.ContainsKey(key))return kept;
            try{return check(change[key]==null ? throw new ArgumentException("Missing DNA allele.") : change[key]!.GetValue<T>());}
            catch(Exception ex) when(ex is InvalidOperationException or FormatException){throw new ArgumentException("Invalid DNA allele.");}
        }
        shown=change.ContainsKey("shown");return new(Take("first",old.First),Take("second",old.Second),Take("shown",old.Shown));
    }
}

// Everything the look of a Pet depends on. Its key is the name of the picture as well, so the same look is drawn once.
internal sealed record TamagochiEditorLook(string Colour,bool TwoTone,bool Shiny,string Stage,string Specialization,string Alignment)
{
    internal const string Folder="tamagochi-editor-looks",RequestFile="tamagochi-editor-looks-request.json";
    // Raised when the models or the coats change: older pictures are then not used again.
    internal const int Revision=2;
    internal static readonly string[] Alignments={"Neutral","Light","Dark"};
    internal string Key=>$"{Colour.Replace(' ','-')}_{(TwoTone ? "two" : "mono")}_{(Shiny ? "shiny" : "plain")}_{Stage}_{(Stage is "Adult" or "Chaos" ? Specialization : "Normal")}_{(Stage=="Egg" ? "Neutral" : Alignment)}";
    internal static TamagochiEditorLook Of(PetState state,TamagochiGenome genes)=>new(genes.Colour.Shown,genes.TwoTone,genes.Shiny.Shown,state.Stage,state.Grown ? state.Specialization : "Normal",state.Alignment);
    internal static TamagochiEditorLook? Parse(string key)
    {
        var p=key.Split('_');if(p.Length!=6)return null;string colour=p[0].Replace('-',' ');
        if(!TamagochiGenome.Known(colour) || p[1] is not ("two" or "mono") || p[2] is not ("shiny" or "plain") || !PetState.Stages.Contains(p[3]) || !PetState.Specializations.Contains(p[4]) || !Alignments.Contains(p[5]))return null;
        return new(colour,p[1]=="two",p[2]=="shiny",p[3],p[4],p[5]);
    }
    internal string FileIn(string directory)=>Path.Combine(directory,Folder,$"{Key}-r{Revision}.png");
    // A Pet of this look, for the picture only.
    internal PetState Sitter()
    {
        var state=new PetState{Name="Look",Energy=100};state.EnsureStatistics();state.EnsurePersonality();
        if(Stage!="Egg")state.MoveToStage(Stage);
        if(Stage is "Adult" or "Chaos")state.Specialization=Specialization;
        state.AlignmentValue=Alignment switch{"Light"=>80,"Dark"=>-80,_=>0};state.SettleLook();state.IsEgg=Stage=="Egg";
        state.Genome=TamagochiGenome.Founder(state,Colour);string tone=TwoTone ? TamagochiGenome.Two : TamagochiGenome.Mono;
        state.Genome.Tone=new(tone,tone,tone);state.Genome.Shiny=new(Shiny,Shiny,Shiny);return state;
    }
}

internal sealed partial class TamagochiEditorBridge
{
    // The looks the editor wants to see and that have no picture yet. A request of its own: it changes nothing and never
    // stands in the way of an edit.
    internal List<TamagochiEditorLook> TakeLooks()
    {
        var wanted=new List<TamagochiEditorLook>();string path=Path.Combine(directory,TamagochiEditorLook.RequestFile);
        if(Duplicate || !File.Exists(path))return wanted;
        try
        {
            var request=JsonNode.Parse(File.ReadAllText(path)) as JsonObject;File.Delete(path);
            if(request?["session"]?.GetValue<string>()!=session || request["looks"] is not JsonArray keys)return wanted;
            foreach(var key in keys.Take(24))if(TamagochiEditorLook.Parse(key?.GetValue<string>() ?? "") is {} look && !File.Exists(look.FileIn(directory)))wanted.Add(look);
        }
        catch(Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or FormatException){}
        return wanted;
    }
    // The same picture in several sizes (by the ending of its name); the large one comes last and tells that all are there.
    internal void KeepLook(TamagochiEditorLook look,IEnumerable<(string Size,byte[] Png)> pictures)
    {
        try
        {
            string file=look.FileIn(directory);Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            foreach(var (size,png) in pictures.OrderBy(p=>p.Size.Length==0)){string path=file[..^4]+size+".png";File.WriteAllBytes(path+".tmp",png);File.Move(path+".tmp",path,true);}
        }
        catch(Exception ex) when (ex is IOException or UnauthorizedAccessException){}
    }
}
