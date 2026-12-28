using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.5: what a Chao feels like drawing, and its album. Pure code.
//
// The idea comes from what the Chao already has (Chao Core): its favourite fruit and toy and what it
// learned to like (learned preferences), the Chao it is fond of (the garden's relationships), its bond
// with the gardener, the animals it met and the places it visited (its own memories). Each source only
// raises a theme's weight; neutral themes always stay possible and the last drawings weigh less, so the
// next drawing is never certain. Intelligence leans a little toward scenes and fantasies (the composer
// still draws them only as well as the Drawing level allows). No memory is created for drawing.

public sealed record DrawingPeer(string Id,string Name,string Tint,int Affection,bool Partner);
public sealed record DrawingIdeaContext(PetState Author,string AuthorId,string Area,IReadOnlyList<DrawingPeer> Peers,string AuthorTint="",Func<string,PetLook?>? Look=null,string Gardener=PersonLooks.Boy);
public sealed record DrawingIdeaOption(string Theme,string Subject,string SubjectName,string Tint,float Weight,string Why,string? Memory=null,string? MemoryText=null);
public sealed record DrawingIdea(DrawingIdeaOption Choice,IReadOnlyList<DrawingIdeaOption> Options);

public static class ChaoDrawingIdeas
{
    // Which hero or heroine a drawing is about: whoever the memory names, otherwise the one this pet is closest to.
    // Only people the game can draw count; the gardener is always PetState.CurrentHero here, whatever they look like.
    public static string PersonFor(PetState a,string? memory)
    {
        if(memory!=null && a.History.Events.FirstOrDefault(e=>e.Key==memory)?.Participants.FirstOrDefault(PersonLooks.Known) is {} named)return named;
        return a.CharacterRelationships.Where(p=>PersonLooks.Known(p.Key)).OrderByDescending(p=>p.Value).ThenBy(p=>p.Key,StringComparer.Ordinal).Select(p=>p.Key).FirstOrDefault() ?? PetState.CurrentHero;
    }
    public static IReadOnlyList<DrawingIdeaOption> Options(DrawingIdeaContext c,int level)
    {
        var a=c.Author;var now=a.History.Seconds;
        var t=ChaoPersonalityActivityWeights.Normalize(a.Personality);
        float intelligence=Math.Clamp(a.IntelligenceAbility/990f,0,1);
        var list=new List<DrawingIdeaOption>();
        void Add(string theme,string subject,string name,string tint,float weight,string why,ChaoMemoryEvent? memory=null)
        {if(weight>0.001f)list.Add(new(theme,subject,name,tint,weight,why,memory?.Key,memory?.Description));}
        // Neutral themes: always there.
        Add(ChaoDrawingThemes.Flower,"","","",1.0f,"Flowers are everywhere");
        Add(ChaoDrawingThemes.Tree,"","","",.75f,"The garden's trees");
        Add(ChaoDrawingThemes.Garden,"","","",.55f+.25f*intelligence,"Its home garden");
        Add(ChaoDrawingThemes.Pond,"","","",.45f+(a.History.Events.Any(e=>e.Source.StartsWith("swim") && e.Valence>0) ? .4f : 0),"The pond");
        // Fantasies: curious and clever Chao imagine more.
        var dream=ChaoDrawingThemes.Dreams[(int)(ChaoCreativeSkills.Individual(c.AuthorId,"dream/"+(int)(now/600))*ChaoDrawingThemes.Dreams.Length)%ChaoDrawingThemes.Dreams.Length];
        Add(ChaoDrawingThemes.Imagination,dream,"","",Math.Max(.1f,.35f+.25f*t.Curious+.35f*intelligence+.1f*t.Naive),"Imagination");
        // Food it loves.
        string fruit=a.FavoriteFruit;float fruitBias=0;
        foreach(var id in LearnedPreferenceIds.Fruits)
        {
            float bias=Safe(()=>a.LearnedPreferences.EffectiveBias(LearnedItemGroup.Fruit,id,now));
            if(bias>fruitBias+.05f){fruitBias=bias;fruit=id;}
        }
        Add(ChaoDrawingThemes.Fruit,fruit,fruit,"",.55f+1.6f*Math.Max(0,fruitBias)+.15f*t.BigEater,fruit==a.FavoriteFruit ? "Its favourite fruit" : "A fruit it learned to love");
        // Toys it plays with (what it learned to like weighs most; the favourite toy a little).
        string? toy=LearnedPreferenceIds.FixedToy(a.PreferredToy);float toyBias=0;
        foreach(var id in LearnedPreferenceIds.Toys)
        {
            float bias=Safe(()=>a.LearnedPreferences.EffectiveBias(LearnedItemGroup.Toy,id,now));
            if(bias>toyBias){toyBias=bias;toy=id;}
        }
        if(toy!=null)Add(ChaoDrawingThemes.Toy,toy,ToyTitle(toy),"",.25f+2.4f*Math.Max(0,toyBias)+(string.IsNullOrEmpty(a.FavoriteToy) ? 0 : .2f),toyBias>0 ? "A toy it often plays with" : "Its favourite toy");
        // Friends: fondness and shared good memories.
        foreach(var peer in c.Peers.Where(p=>p.Affection>=20 || p.Partner))
        {
            var shared=a.History.Events.Where(e=>e.Participants.Contains(peer.Id) && e.Valence>0).OrderByDescending(e=>e.Influence(now)).FirstOrDefault();
            float fond=Math.Clamp((peer.Affection-20)/80f,0,1)+(peer.Partner ? .5f : 0);
            Add(ChaoDrawingThemes.Chao,peer.Id,peer.Name,peer.Tint,.2f+.9f*fond,"Fond of "+peer.Name);
            if(shared!=null)Add(ChaoDrawingThemes.Friends,peer.Id,peer.Name,peer.Tint,(.3f+.8f*fond+1.5f*shared.Influence(now))*SceneFactor(level,intelligence),"A good time with "+peer.Name,shared);
        }
        // The gardener.
        float bond=Math.Clamp((a.Bond-25)/75f,0,1);
        Add(ChaoDrawingThemes.Player,"player","","",.15f+.8f*bond,"Attached to the gardener");
        // Places it visited (outings with the gardener) and animals it met.
        var outing=a.History.Events.Where(e=>e.Kind is ChaoMemoryKind.FirstVisit or ChaoMemoryKind.ReturnVisit && e.Valence>0 && e.Area!=LeisureDestinationCatalog.Area && e.Area.Length>0)
            .OrderByDescending(e=>e.Influence(now)).FirstOrDefault();
        if(outing!=null)
        {
            Add(ChaoDrawingThemes.Outing,outing.Area,"A Day at "+ChaoExperience.AreaTitle(outing.Area),"",(.25f+1.6f*outing.Influence(now))*SceneFactor(level,intelligence),"Remembers "+ChaoExperience.AreaTitle(outing.Area),outing);
            Add(ChaoDrawingThemes.Walk,"player","","",(.15f+.6f*bond+.8f*outing.Influence(now))*SceneFactor(level,intelligence),"An outing with the gardener",outing);
        }
        foreach(var seen in a.History.Events.Where(e=>e.Kind==ChaoMemoryKind.AnimalSeen && e.Valence>=0).OrderByDescending(e=>e.Influence(now)).Take(2))
        {
            string species=seen.Source.StartsWith("animal-") ? seen.Source["animal-".Length..] : seen.Source;
            Add(ChaoDrawingThemes.Animal,species,AnimalTitle(species),"",.3f+1.2f*seen.Influence(now)+.15f*t.Curious,"Met a "+AnimalTitle(species),seen);
        }
        // Variety: what it drew lately weighs less (never forbidden).
        var recent=a.Drawings.Where(d=>d.AuthorId==c.AuthorId || d.AuthorId.Length==0).OrderByDescending(d=>d.AuthorSeconds).Take(3).ToArray();
        return list.Select(o=>
        {
            int repeats=recent.Count(d=>d.Theme==o.Theme && (o.Subject.Length==0 || d.Subject==o.Subject));
            return repeats==0 ? o : o with{Weight=o.Weight*MathF.Pow(.45f,repeats),Why=o.Why+" (drawn lately)"};
        }).ToList();
    }
    // Scenes need a sure hand; cleverness makes them a little more likely within the level.
    private static float SceneFactor(int level,float intelligence)=>(level>=4 ? 1 : level==3 ? .45f : .2f)*(1+.5f*intelligence);
    private static float Safe(Func<float> f){try{return f();}catch(ArgumentException){return 0;}}

    // One weighted choice by a number u in [0,1) (the caller's own random draw).
    public static DrawingIdea Choose(DrawingIdeaContext c,int level,double u)
    {
        var options=Options(c,level);
        float total=options.Sum(o=>o.Weight);double pick=Math.Clamp(u,0,.999999)*total;
        foreach(var o in options){pick-=o.Weight;if(pick<0)return new(o,options);}
        return new(options[^1],options);
    }

    public static ChaoDrawingRecord Record(DrawingIdeaContext c,DrawingIdea idea,int level,double gardenSeconds,int seed,string? id=null)
    {
        string theme=idea.Choice.Theme;
        // Looks are taken now, once: later changes of the author, the friend or the hero never reach this drawing.
        string? person=theme is ChaoDrawingThemes.Player or ChaoDrawingThemes.Walk ? PersonFor(c.Author,idea.Choice.Memory) : null;
        // For the pets the gardener is one person; on the page they look as they do now.
        if(person==PetState.CurrentHero && PersonLooks.Known(c.Gardener))person=c.Gardener;
        return new()
    {
        Id=id ?? Guid.NewGuid().ToString("N"),AuthorId=c.AuthorId,AuthorName=c.Author.Name,Theme=idea.Choice.Theme,Subject=idea.Choice.Subject,
        SubjectName=idea.Choice.SubjectName,Tint=idea.Choice.Theme is ChaoDrawingThemes.Walk or ChaoDrawingThemes.Outing ? c.AuthorTint : idea.Choice.Tint,
        Level=Math.Clamp(level,1,ChaoCreativeSkills.MaxLevel),CreatedAt=gardenSeconds,AuthorSeconds=c.Author.History.Seconds,Seed=seed,
        Version=ChaoDrawingComposer.Version,AuthorTint=c.AuthorTint,Memory=idea.Choice.Memory,MemoryText=idea.Choice.MemoryText,
        AuthorLook=c.Look?.Invoke(c.AuthorId),SubjectLook=theme is ChaoDrawingThemes.Chao or ChaoDrawingThemes.Friends ? c.Look?.Invoke(idea.Choice.Subject) : null,
        Person=person,PersonEdition=person==null ? 0 : PersonLooks.Edition(person)
    };
    }

    public static string ToyTitle(string id)=>id switch{"toy-car"=>"Toy Car","rattle"=>"Rattle","beach-ball"=>"Beach Ball","flute"=>"Flute","drums"=>"Drums",
        "electric-guitar"=>"Guitar","synthesizer"=>"Synthesizer","building-blocks"=>"Building Blocks",_=>"Toy"};
    public static string AnimalTitle(string species)=>species switch{"rabbit"=>"Rabbit","songbird"=>"Songbird","bear-cub"=>"Bear Cub","penguin"=>"Penguin",
        "parrot"=>"Parrot","gorilla"=>"Gorilla",_=>"Animal"};
}

// Every Chao's own album of finished drawings (PetState.Drawings). Compact records only; the
// pictures are rebuilt on demand. Nothing is ever removed automatically: when the album is full a new
// drawing is not kept and the caller tells the player.
public sealed record DrawingProgress(string Title,string Theme,string Phase,float Progress,int Level);
public static class ChaoAlbum
{
    public const int Capacity=120;
    // What a Chao is drawing right now (the running garden supplies it; unset without a world).
    public static Func<string,DrawingProgress?>? InProgress;
    public static bool Full(PetState chao)=>chao.Drawings.Count>=Capacity;
    public static bool Add(PetState chao,ChaoDrawingRecord record)
    {
        if(Full(chao) || string.IsNullOrEmpty(record.Id) || chao.Drawings.Any(d=>d.Id==record.Id))return false;
        chao.Drawings.Add(record);return true;
    }
    // Loading: an old save has no album (empty); broken entries are repaired, duplicates dropped,
    // nothing valid is lost and no picture is ever changed.
    public static void Validate(PetState chao)
    {
        chao.Drawings ??=new();
        var seen=new HashSet<string>();
        chao.Drawings=chao.Drawings.Where(d=>d!=null && !string.IsNullOrEmpty(d.Id) && seen.Add(d.Id)).ToList();
        foreach(var d in chao.Drawings)
        {
            d.Level=Math.Clamp(d.Level,1,ChaoCreativeSkills.MaxLevel);
            d.Theme=ChaoDrawingThemes.Known(d.Theme) ? d.Theme : ChaoDrawingThemes.Flower;
            d.Version=d.Version<=0 ? 1 : d.Version;
            d.Subject??="";d.SubjectName??="";d.Tint??="";d.AuthorTint??="";d.AuthorId??="";d.AuthorName??="";
            if(!double.IsFinite(d.CreatedAt))d.CreatedAt=0;
            if(!double.IsFinite(d.AuthorSeconds))d.AuthorSeconds=0;
        }
    }
}
