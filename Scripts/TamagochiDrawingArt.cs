using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.5: what a Tamagochi draws and how it looks. Pure code (no engine types): the game, the album, the Tamagochi
// Editor's previews and the tests all build the same picture from the same compact record.
//
// A drawing is never a stored image. It is a record (theme, subject, level, seed, algorithm version)
// from which TamagochiDrawingComposer rebuilds the same strokes every time: lines, curves, shapes, crayon
// fills, outlines and small details, in the order a child draws them. The level shapes everything a
// viewer sees (how steady and accurate the lines are, how recognisable and well-proportioned the things
// are, how many details and colours, how the page is composed, how sure the hand moves), but even a
// level 5 drawing stays a child's crayon picture. A record keeps its own level and version, so a
// drawing never changes when its author gets better or the algorithm grows (a new version is a new
// branch, the old one stays as it is).

public readonly record struct DrawPoint(float X,float Y)
{
    public static DrawPoint operator+(DrawPoint a,DrawPoint b)=>new(a.X+b.X,a.Y+b.Y);
    public static DrawPoint operator-(DrawPoint a,DrawPoint b)=>new(a.X-b.X,a.Y-b.Y);
    public static DrawPoint operator*(DrawPoint a,float k)=>new(a.X*k,a.Y*k);
    public float Length=>MathF.Sqrt(X*X+Y*Y);
    public DrawPoint Lerp(DrawPoint b,float k)=>new(X+(b.X-X)*k,Y+(b.Y-Y)*k);
}
public readonly record struct DrawColor(byte R,byte G,byte B)
{
    public static DrawColor Hex(string hex)
    {
        hex=hex.TrimStart('#');
        if(hex.Length<6 || !int.TryParse(hex[..6],System.Globalization.NumberStyles.HexNumber,null,out int v))return new(128,128,128);
        return new((byte)(v>>16),(byte)(v>>8),(byte)v);
    }
    public string ToHex()=>$"{R:x2}{G:x2}{B:x2}";
    public float Hue
    {
        get
        {
            float r=R/255f,g=G/255f,b=B/255f,max=MathF.Max(r,MathF.Max(g,b)),min=MathF.Min(r,MathF.Min(g,b)),d=max-min;
            if(d<1e-4f)return -1;
            float h=max==r ? (g-b)/d%6 : max==g ? (b-r)/d+2 : (r-g)/d+4;
            return (h*60+360)%360;
        }
    }
}

// One crayon stroke: a polyline on the paper (0..1 across, 0..1 down; the sheet is 4:3), drawn from its
// first point to its last between Start and Start+Seconds. Fill strokes are the scribbled colouring
// inside a shape (a child colours with back-and-forth lines, never a flat bucket fill).
public sealed record DrawStroke(DrawPoint[] Points,DrawColor Color,float Width,bool Fill,string Part)
{
    public float Start { get; internal set; }
    public float Seconds { get; internal set; }
    // An eye (version 4): which one it belongs to (two of a face: an even number and the next one, 0: no eye). It is drawn
    // with the same chalk as everything else, but one eye is an exact copy of the other, down to the crumbs.
    internal int Eye { get; init; }
    public bool IsEye=>Eye>0;
    // The middle of that eye on the page, and which of its marks this is: they decide its crumbs, not its place on the paper.
    internal DrawPoint EyeAt { get; init; }
    internal int EyeMark { get; init; }
    // (Measured for these very points: a copy with other points measures itself again.)
    public float Length{get{if(!ReferenceEquals(measured,Points)){length=Measure(Points);measured=Points;}return length;}}
    private float length;private DrawPoint[]? measured;
    internal static float Measure(DrawPoint[] p){float l=0;for(int i=1;i<p.Length;i++)l+=(p[i]-p[i-1]).Length;return l;}
    public DrawPoint At(float k)
    {
        if(Points.Length==1 || Length<=0)return Points[0];
        float want=Math.Clamp(k,0,1)*Length,run=0;
        for(int i=1;i<Points.Length;i++)
        {
            float seg=(Points[i]-Points[i-1]).Length;
            if(run+seg>=want)return Points[i-1].Lerp(Points[i],seg>0 ? (want-run)/seg : 0);
            run+=seg;
        }
        return Points[^1];
    }
}

// Where the crayon is at a moment: on the paper (Down) or lifted between strokes.
public readonly record struct DrawPen(DrawPoint At,bool Down,int Stroke,float Lift);

// A part of the picture (diagnostics and tests: what was drawn where).
public sealed record DrawPart(string Name,float X,float Y,float W,float H);

public sealed class DrawingComposition
{
    public TamagochiDrawingRecord Record { get; }
    public IReadOnlyList<DrawStroke> Strokes { get; }
    public IReadOnlyList<DrawPart> Parts { get; }
    public float Seconds { get; }
    // Version 3: what the hand is seen to draw (a part of the lines, then colouring); the whole picture comes out
    // in steps meanwhile (TamagochiDrawingComposer.RevealAt). Older pictures are drawn line by line: no separate hand.
    public DrawingComposition? Hand { get; internal init; }
    public DrawingComposition Acted=>Hand ?? this;
    public int Colors=>Strokes.Select(s=>s.Color).Distinct().Count();
    internal DrawingComposition(TamagochiDrawingRecord record,List<DrawStroke> strokes,List<DrawPart> parts,float seconds)
    {Record=record;Strokes=strokes.AsReadOnly();Parts=parts.AsReadOnly();Seconds=seconds;}
    // The crayon at time t: on a stroke while it is drawn, lifted and travelling between strokes.
    public DrawPen PenAt(float t)
    {
        if(Strokes.Count==0)return new(new(.5f,.5f),false,-1,1);
        if(t<=Strokes[0].Start)return new(Strokes[0].Points[0],false,0,1);
        for(int i=0;i<Strokes.Count;i++)
        {
            var s=Strokes[i];
            if(t<=s.Start+s.Seconds)
            {
                if(t>=s.Start)return new(s.At(s.Seconds>0 ? (t-s.Start)/s.Seconds : 1),true,i,0);
                var previous=Strokes[i-1];float gapStart=previous.Start+previous.Seconds,gap=s.Start-gapStart;
                float k=gap>0 ? Math.Clamp((t-gapStart)/gap,0,1) : 1;
                return new(previous.Points[^1].Lerp(s.Points[0],k*k*(3-2*k)),false,i,MathF.Sin(k*MathF.PI));
            }
        }
        return new(Strokes[^1].Points[^1],false,Strokes.Count-1,1);
    }
    // How much of the picture exists at t (0..1 of all ink length).
    public float InkAt(float t)
    {
        float total=Strokes.Sum(s=>s.Length),done=0;
        foreach(var s in Strokes)done+=s.Length*Math.Clamp(s.Seconds>0 ? (t-s.Start)/s.Seconds : t>=s.Start ? 1 : 0,0,1);
        return total>0 ? done/total : 1;
    }
}

// The persistent album entry: a few numbers and names, never pixels. Version is the composer's
// algorithm version at creation; the composer keeps every published version's branch unchanged.
public sealed class TamagochiDrawingRecord
{
    public string Id { get; set; }="";
    public string AuthorId { get; set; }="";
    public string AuthorName { get; set; }="";
    public string Theme { get; set; }="flower";
    // What exactly was drawn (a fruit kind, a toy, a friend's id, an animal species, a place).
    public string Subject { get; set; }="";
    public string SubjectName { get; set; }="";
    // The subject's own colour at the time (a friend's body colour), so the drawing never changes later.
    public string Tint { get; set; }="";
    // The author's own colour at the time (version 2 draws the author into its story).
    public string AuthorTint { get; set; }="";
    public int Level { get; set; }=1;
    // The garden's clock (GardenSeconds of the owner's save) and the author's own lived time.
    public double CreatedAt { get; set; }
    public double AuthorSeconds { get; set; }
    public int Seed { get; set; }
    // (A record that does not say is an old one.)
    public int Version { get; set; }=1;
    // The memory it came from (key and its words at the time), when there was one.
    public string? Memory { get; set; }
    public string? MemoryText { get; set; }
    // Version 4: how the author and its subject looked when it was drawn, and which person is in the picture
    // (PersonLooks: the id from the memory or the relationship, and the edition of that look). Older records have none.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PetLook? AuthorLook { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PetLook? SubjectLook { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Person { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int PersonEdition { get; set; }
    // A drawing of a pupil's attempt in class is never kept; garden drawings are.
    [System.Text.Json.Serialization.JsonIgnore]
    public string Title=>TamagochiDrawingThemes.Title(this);
}

// Every theme a Tamagochi can draw (G.5 start catalog). Scene themes come from memories.
public static class TamagochiDrawingThemes
{
    public const string Flower="flower",Tree="tree",Fruit="fruit",Pond="pond",Garden="garden",Toy="toy",Tamagochi="tamagochi",Player="player",
        Animal="animal",Imagination="imagination",Friends="friends",Walk="walk",Outing="outing";
    public static IReadOnlyList<string> All { get; }=Array.AsReadOnly(new[]{Flower,Tree,Fruit,Pond,Garden,Toy,Tamagochi,Player,Animal,Imagination,Friends,Walk,Outing});
    public static IReadOnlyList<string> Neutral { get; }=Array.AsReadOnly(new[]{Flower,Tree,Fruit,Pond,Garden,Imagination});
    public static bool Known(string theme)=>All.Contains(theme);
    public static string Title(TamagochiDrawingRecord r)=>r.Theme switch
    {
        Flower=>"A Flower",Tree=>"A Tree",Pond=>"The Pond",Garden=>"The Garden",Imagination=>Dream(r.Subject),
        Fruit=>string.IsNullOrEmpty(r.SubjectName) ? "A Fruit" : r.SubjectName,
        Toy=>string.IsNullOrEmpty(r.SubjectName) ? "A Toy" : r.SubjectName,
        Tamagochi=>string.IsNullOrEmpty(r.SubjectName) ? "A Friend" : r.SubjectName,
        Player=>"My Gardener",
        Animal=>string.IsNullOrEmpty(r.SubjectName) ? "An Animal" : "A "+r.SubjectName,
        Friends=>string.IsNullOrEmpty(r.SubjectName) ? "Friends" : "Me and "+r.SubjectName,
        Walk=>"Our Walk",
        Outing=>string.IsNullOrEmpty(r.SubjectName) ? "A Trip" : r.SubjectName,
        _=>"A Drawing"
    };
    private static string Dream(string subject)=>subject switch{"rainbow"=>"A Rainbow","sun"=>"A Happy Sun","star"=>"A Star","moon"=>"The Moon and Stars","cloud"=>"A Cloud Friend",_=>"A Dream"};
    public static readonly string[] Dreams={"rainbow","sun","star","moon","cloud"};
    public static string ThemeLabel(string theme)=>theme switch
    {
        Flower=>"Flowers",Tree=>"Trees",Fruit=>"Fruit",Pond=>"Pond",Garden=>"Garden",Toy=>"Toys",Tamagochi=>"A friend",Player=>"The gardener",
        Animal=>"Animals",Imagination=>"Imagination",Friends=>"Friends",Walk=>"A walk",Outing=>"A trip",_=>"Drawing"
    };
    public static string LevelText(int level)=>Math.Clamp(level,0,5) switch
    {
        0=>"Has not learned to draw yet.",
        1=>"Scribbles: circles, lines and blobs of colour.",
        2=>"Recognisable things with funny proportions.",
        3=>"Confident simple pictures.",
        4=>"Pictures with details and careful colours.",
        5=>"Whole little scenes, still a child's drawing.",
        _=>""
    };
}

// The level's hand: one table of drawing-specific qualities, derived from the shared mastery scale.
public readonly record struct DrawingHand(int Level,float Jitter,float Tremor,float CloseError,float Proportion,int ColorBudget,float Width,
    float Coverage,float Overflow,float Speed,float Pause,int Detail)
{
    public static DrawingHand For(int level)
    {
        var m=TamagochiCreativeSkills.Mastery(Math.Clamp(level,1,TamagochiCreativeSkills.MaxLevel));
        float a=1-m.Accuracy,c=1-m.Confidence;
        return new(m.Level,
            Jitter:.0035f+.040f*a,Tremor:.0008f+.008f*c,CloseError:.012f+.30f*a,Proportion:.05f+.62f*(1-m.Complexity*.5f-m.Accuracy*.5f),
            ColorBudget:new[]{0,2,3,4,5,7}[m.Level],Width:.016f+.016f*c,Coverage:.50f+.48f*m.Accuracy,Overflow:.004f+.07f*a,
            Speed:.17f+.24f*m.Confidence,Pause:.22f+.85f*c,Detail:m.Level);
    }
}

// Deterministic numbers of one drawing (never a shared random stream).
internal sealed class DrawRandom
{
    private ulong state;
    internal DrawRandom(int seed,string salt=""){state=0x9E3779B97F4A7C15UL^(ulong)(uint)seed;foreach(char ch in salt)state=(state^ch)*0x100000001B3UL;Next();}
    internal ulong Next(){state+=0x9E3779B97F4A7C15UL;ulong z=state;z=(z^(z>>30))*0xBF58476D1CE4E5B9UL;z=(z^(z>>27))*0x94D049BB133111EBUL;return z^(z>>31);}
    internal float Float()=>(Next()>>40)/(float)(1UL<<24);
    internal float Range(float a,float b)=>a+(b-a)*Float();
    internal float Signed()=>Float()*2-1;
    internal int Int(int n)=>n<=1 ? 0 : (int)(Next()%(ulong)n);
    internal bool Chance(float p)=>Float()<p;
    internal T Pick<T>(IReadOnlyList<T> items)=>items[Int(items.Count)];
}

public static partial class TamagochiDrawingComposer
{
    // The algorithm new drawings are made with. Published versions never change: 1 = G.5, 2 = G.5A stories,
    // 3 = one subject without a place, like the original games, 4 = G.5B, the same pages with the pets and the hero as
    // they look now.
    public const int Version=4;
    public const float Aspect=4f/3f;

    // The crayon box (a child's set). Semantic names are asked for; the level's colour budget decides
    // whether the child actually reaches for a new crayon or keeps one it already has.
    internal static readonly Dictionary<string,DrawColor> Crayons=new()
    {
        ["red"]=DrawColor.Hex("de4b43"),["orange"]=DrawColor.Hex("f0923a"),["yellow"]=DrawColor.Hex("f2c933"),["green"]=DrawColor.Hex("56ad45"),
        ["dark-green"]=DrawColor.Hex("2f7d3a"),["light-blue"]=DrawColor.Hex("74c4ea"),["blue"]=DrawColor.Hex("3c69cf"),["purple"]=DrawColor.Hex("9560c2"),
        ["pink"]=DrawColor.Hex("ee86b2"),["brown"]=DrawColor.Hex("94643c"),["black"]=DrawColor.Hex("2c292d"),["grey"]=DrawColor.Hex("8b8e93"),
        ["sky"]=DrawColor.Hex("a9dcf4"),["grass"]=DrawColor.Hex("8fcf66"),["skin"]=DrawColor.Hex("f2c39b"),["teal"]=DrawColor.Hex("3fb3a6")
    };

    public static DrawingComposition Compose(TamagochiDrawingRecord record,float? seconds=null)
    {
        // A record is always drawn by its own version's branch: an old album never changes. (An unknown
        // future version is drawn by the newest one known here rather than failing.)
        var b=new Builder(record);
        if(record.Version>=3)b.ComposePortrait();else if(record.Version==2)b.ComposeStory();else b.Compose();
        return b.Finish(seconds);
    }

    // What the player is shown. The Tamagochi have one look in the whole game: a page of an older version with a pet on
    // it is drawn with the pets of today. The record stays as it is, and pages without a pet keep every line.
    public static DrawingComposition Present(TamagochiDrawingRecord record,float? seconds=null)
    {
        if(record.Version>=4)return Compose(record,seconds);
        var b=new Builder(record);
        if(record.Version>=3)b.ComposePortrait();else if(record.Version==2)b.ComposeStory();else b.Compose();
        if(!b.FormerPet)return b.Finish(seconds);
        return Compose(new TamagochiDrawingRecord{Id=record.Id,AuthorId=record.AuthorId,AuthorName=record.AuthorName,Theme=record.Theme,Subject=record.Subject,SubjectName=record.SubjectName,Tint=record.Tint,
            AuthorTint=record.AuthorTint,Level=record.Level,CreatedAt=record.CreatedAt,AuthorSeconds=record.AuthorSeconds,Seed=record.Seed,Version=4,Memory=record.Memory,MemoryText=record.MemoryText,
            AuthorLook=record.AuthorLook,SubjectLook=record.SubjectLook,Person=record.Person,PersonEdition=record.PersonEdition},seconds);
    }

    // The level's hand on one straight line (checks): how far the drawn line strays from the ideal one,
    // on average, in paper widths. The same function draws every line of every picture.
    public static float LineError(int level,int seed)
    {
        var b=new Builder(new TamagochiDrawingRecord{Level=level,Seed=seed,Theme=TamagochiDrawingThemes.Flower});
        var ideal=new[]{new DrawPoint(.2f,.5f),new DrawPoint(.8f,.5f)};
        var drawn=b.Shake(ideal);
        return drawn.Average(p=>MathF.Abs(p.Y-.5f));
    }
    // How long a level draws (seconds of active time), before an optional caller's fit.
    public static (float Min,float Max) Duration(int level)=>Math.Clamp(level,1,5) switch{1=>(8f,12f),2=>(11f,16f),3=>(15f,21f),4=>(19f,27f),_=>(24f,34f)};

    private sealed partial class Builder
    {
        private readonly TamagochiDrawingRecord r;
        private readonly DrawingHand hand;
        private DrawRandom rnd;
        private readonly List<DrawStroke> strokes=new();
        private readonly List<DrawPart> parts=new();
        private readonly List<string> used=new();
        private readonly int level;
        internal bool FormerPet { get; private set; }
        internal Builder(TamagochiDrawingRecord record)
        {
            r=record;level=Math.Clamp(record.Level,1,5);hand=DrawingHand.For(level);
            if(record.Version>=2)hand=hand with{ColorBudget=StoryBudget[level]};
            rnd=Stream();
        }
        private DrawRandom Stream()=>new DrawRandom(r.Seed,(r.Theme==TamagochiDrawingThemes.Tamagochi ? "ch\u0061o" : r.Theme)+"|"+r.Subject); // the former word: pictures already drawn keep every line

        // ---- colours --------------------------------------------------------------------------
        private DrawColor Crayon(string name)
        {
            if(used.Contains(name))return Crayons[name];
            if(used.Count<hand.ColorBudget){used.Add(name);return Crayons[name];}
            // Out of crayons for this level: keep the nearest one already in the hand.
            var want=Crayons[name];
            string best=used.OrderBy(u=>Distance(Crayons[u],want)).First();
            return Crayons[best];
        }
        private DrawColor Tinted(string fallback)
        {
            if(string.IsNullOrEmpty(r.Tint))return Crayon(fallback);
            var tint=DrawColor.Hex(r.Tint);
            string nearest=Crayons.Keys.Where(k=>k is not "sky" and not "grass").OrderBy(k=>Distance(Crayons[k],tint)).First();
            return Crayon(nearest);
        }
        private static float Distance(DrawColor a,DrawColor b)=>(a.R-b.R)*(a.R-b.R)+(a.G-b.G)*(a.G-b.G)+(a.B-b.B)*(a.B-b.B);

        // ---- the hand -------------------------------------------------------------------------
        // A shaky, slightly wandering version of an ideal path (low-frequency drift + tremor).
        internal DrawPoint[] Shake(IReadOnlyList<DrawPoint> ideal)=>Hand(ideal);
        private DrawPoint[] Hand(IReadOnlyList<DrawPoint> ideal,float scale=1)
        {
            var dense=Densify(ideal,.012f);
            float p1=rnd.Range(0,6.28f),p2=rnd.Range(0,6.28f),p3=rnd.Range(0,6.28f),f1=rnd.Range(5,9),f2=rnd.Range(11,17);
            float run=0;var result=new DrawPoint[dense.Count];
            for(int i=0;i<dense.Count;i++)
            {
                if(i>0)run+=(dense[i]-dense[i-1]).Length;
                var dir=i<dense.Count-1 ? dense[i+1]-dense[i] : dense[i]-dense[Math.Max(0,i-1)];
                float len=dir.Length;var normal=len>1e-6f ? new DrawPoint(-dir.Y/len,dir.X/len) : new DrawPoint(0,0);
                float drift=(Models ? MathF.Max(hand.Jitter,.0065f) : hand.Jitter)*scale*(.65f*MathF.Sin(run*f1+p1)+.35f*MathF.Sin(run*f2+p2));
                float tremor=(Models ? MathF.Max(hand.Tremor,.0016f) : hand.Tremor)*MathF.Sin(run*61+p3)*(i%2==0 ? 1 : -.6f);
                result[i]=dense[i]+normal*(drift+tremor);
            }
            return result;
        }
        private static List<DrawPoint> Densify(IReadOnlyList<DrawPoint> p,float step)
        {
            var list=new List<DrawPoint>{p[0]};
            for(int i=1;i<p.Count;i++)
            {
                float len=(p[i]-p[i-1]).Length;int n=Math.Max(1,(int)MathF.Ceiling(len/step));
                for(int k=1;k<=n;k++)list.Add(p[i-1].Lerp(p[i],k/(float)n));
            }
            return list;
        }
        private void Stroke(IReadOnlyList<DrawPoint> ideal,DrawColor color,string part,float width=1,bool shaky=true)
        {
            var pts=shaky ? Hand(ideal) : Densify(ideal,.012f).ToArray();
            strokes.Add(new(pts.Select(Clamp).ToArray(),color,hand.Width*width,false,part));
        }
        private DrawPoint Clamp(DrawPoint p)=>loose ? p : new(Math.Clamp(p.X,.01f,.99f),Math.Clamp(p.Y,.01f,.99f));
        private float Vary(float v)=>v*(1+hand.Proportion*rnd.Signed());
        private DrawPoint Misplace(DrawPoint p,float size)=>p+new DrawPoint(rnd.Signed(),rnd.Signed())*(hand.Proportion*.22f*size);
        private void Part(string name,DrawPoint c,float w,float h)=>parts.Add(new(name,c.X-w/2,c.Y-h/2,w,h));

        // ---- primitives -----------------------------------------------------------------------
        // An ellipse outline as a child draws it: starts somewhere, goes round once, and misses or
        // overshoots its own start by the level's closing error.
        private List<DrawPoint> EllipsePath(DrawPoint c,float rx,float ry,float rot=0,float? start=null,float close=-1)
        {
            float a0=start ?? rnd.Range(0,6.28f);
            float err=close>=0 ? close : hand.CloseError*rnd.Range(-.6f,1f),drift=0;
            // Version 4: nobody meets the beginning exactly; the line goes past it, a little further in or out.
            if(Models && close<0){err=MathF.Max(MathF.Abs(err),.02f)+.03f;drift=(a0%1f-.5f)*.16f;}
            int n=Math.Max(14,(int)(40*MathF.Max(rx*Aspect,ry)/.1f));n=Math.Min(n,80);
            var list=new List<DrawPoint>();
            float sweep=MathF.Tau*(1+err);
            for(int i=0;i<=n;i++)
            {
                float a=a0+sweep*i/n;
                float grow=1+drift*(i/(float)n-.5f),x=MathF.Cos(a)*rx*grow,y=MathF.Sin(a)*ry*grow;
                float cr=MathF.Cos(rot),sr=MathF.Sin(rot);
                list.Add(new(c.X+x*cr-y*sr/Aspect,c.Y+x*Aspect*sr+y*cr));
            }
            return list;
        }
        private List<DrawPoint> Ring(DrawPoint c,float rx,float ry,float rot=0)=>EllipsePath(c,rx,ry,rot,null,0);
        private void Ellipse(DrawPoint c,float rx,float ry,DrawColor line,string part,DrawColor? fill=null,float rot=0)
        {
            if(fill is {} f)Fill(Ring(c,rx,ry,rot),f,part);
            Stroke(EllipsePath(c,rx,ry,rot),line,part);
            Part(part,c,rx*2,ry*2);
        }
        private void Polygon(IReadOnlyList<DrawPoint> corners,DrawColor line,string part,DrawColor? fill=null)
        {
            var closed=corners.Append(corners[0]).ToList();
            if(fill is {} f)Fill(closed,f,part);
            // The last side misses or overshoots a little, like the ellipses.
            var outline=closed.ToList();
            var last=outline[^1];var before=outline[^2];
            outline[^1]=before.Lerp(last,1+hand.CloseError*rnd.Range(-.5f,.8f));
            if(Models && outline.Count>3)outline.Add(outline[^1].Lerp(corners[1],.12f)); // on past the first corner
            Stroke(outline,line,part);
            float minX=corners.Min(p=>p.X),maxX=corners.Max(p=>p.X),minY=corners.Min(p=>p.Y),maxY=corners.Max(p=>p.Y);
            Part(part,new((minX+maxX)/2,(minY+maxY)/2),maxX-minX,maxY-minY);
        }
        private void Line(DrawPoint a,DrawPoint b,DrawColor color,string part,float bend=0,float width=1)
        {
            var mid=a.Lerp(b,.5f);var d=b-a;var n=new DrawPoint(-d.Y,d.X);
            var c=mid+n*bend;
            var list=new List<DrawPoint>();
            for(int i=0;i<=8;i++){float t=i/8f;list.Add(a*((1-t)*(1-t))+c*(2*t*(1-t))+b*(t*t));}
            Stroke(list,color,part,width);
            Part(part,mid,MathF.Abs(d.X),MathF.Abs(d.Y));
        }
        private void Dot(DrawPoint c,float size,DrawColor color,string part)
        {
            // A dot is a tiny tight spiral (a child presses and turns the crayon).
            var list=new List<DrawPoint>();
            for(int i=0;i<=10;i++){float a=i*1.4f;float rr=size*(.3f+.7f*i/10f);list.Add(c+new DrawPoint(MathF.Cos(a)*rr/Aspect,MathF.Sin(a)*rr));}
            Stroke(list,color,part,1.1f,false);
            Part(part,c,size*2/Aspect,size*2);
        }
        // Scribbled colouring of a closed shape: back-and-forth lines at the child's angle; low levels
        // leave gaps and go over the edge, high levels colour neatly inside.
        private void Fill(IReadOnlyList<DrawPoint> polygon,DrawColor color,string part)
        {
            if(r.Version>=3){FillEveryPart(polygon,color,part);return;}
            float overflow=hand.Overflow;
            var c=new DrawPoint(polygon.Average(p=>p.X),polygon.Average(p=>p.Y));
            var poly=polygon.Select(p=>c+(p-c)*(1+overflow*6)+new DrawPoint(rnd.Signed(),rnd.Signed())*overflow*.3f).ToArray();
            float angle=rnd.Range(.5f,1.1f)*(rnd.Chance(.5f) ? 1 : -1);
            float ca=MathF.Cos(angle),sa=MathF.Sin(angle);
            DrawPoint Rot(DrawPoint p,float s)=>new(p.X*ca-p.Y*s*sa,p.X*s*sa+p.Y*ca);
            var local=poly.Select(p=>Rot(new DrawPoint((p.X-c.X)*Aspect,p.Y-c.Y),1)).ToArray();
            float minY=local.Min(p=>p.Y),maxY=local.Max(p=>p.Y);
            float spacing=(hand.Width*1.35f)/MathF.Max(.4f,hand.Coverage);
            var path=new List<DrawPoint>();bool forward=true;
            for(float y=minY+spacing*.5f;y<maxY;y+=spacing*rnd.Range(.85f,1.25f))
            {
                // Skips: a beginner leaves stripes uncoloured.
                if(!rnd.Chance(hand.Coverage+.15f))continue;
                var xs=new List<float>();
                for(int i=0;i<local.Length;i++)
                {
                    var a=local[i];var b=local[(i+1)%local.Length];
                    if((a.Y<=y && b.Y>y) || (b.Y<=y && a.Y>y))xs.Add(a.X+(y-a.Y)/(b.Y-a.Y)*(b.X-a.X));
                }
                if(xs.Count<2)continue;
                xs.Sort();
                float x0=xs[0],x1=xs[^1];
                if(x1-x0<spacing*.4f)continue;
                var p0=new DrawPoint(x0,y);var p1=new DrawPoint(x1,y);
                if(!forward)(p0,p1)=(p1,p0);
                path.Add(p0);path.Add(p1);forward=!forward;
            }
            if(path.Count<2)return;
            DrawPoint Back(DrawPoint p){var q=Rot(p,-1);return new(c.X+q.X/Aspect,c.Y+q.Y);}
            var points=path.Select(Back).Select(Clamp).ToArray();
            strokes.Add(new(points,color,hand.Width*1.6f,true,part+" colour"));
        }

        // ---- things ---------------------------------------------------------------------------
        private void Flower(DrawPoint c,float s,string petal)
        {
            var colour=Crayon(petal);var green=Crayon("green");
            float stem=Vary(s*.55f);var head=Misplace(c+new DrawPoint(0,-s*.18f),s);
            if(level==1){Ellipse(head,Vary(s*.16f)/Aspect,Vary(s*.16f),colour,"flower head",colour);Line(head+new DrawPoint(0,s*.1f),head+new DrawPoint(0,stem),green,"stem",.1f);return;}
            Line(head+new DrawPoint(0,s*.08f),head+new DrawPoint(rnd.Signed()*.02f,stem),green,"stem",rnd.Signed()*.15f);
            if(level>=3)
            {
                float y=head.Y+stem*.6f;
                Ellipse(new(head.X+s*.09f/Aspect,y),Vary(s*.09f)/Aspect,Vary(s*.045f),green,"leaf",Coloured ? green : null,-.5f);
                if(level>=4)Ellipse(new(head.X-s*.09f/Aspect,y+s*.07f),Vary(s*.08f)/Aspect,Vary(s*.04f),green,"leaf",green,.5f);
            }
            int petals=level==2 ? 4+rnd.Int(2) : 5+rnd.Int(3);
            float pr=Vary(s*(level==2 ? .11f : .09f));
            for(int i=0;i<petals;i++)
            {
                float a=MathF.Tau*i/petals+rnd.Signed()*hand.Proportion*.6f;
                float dist=s*.13f*(1+hand.Proportion*rnd.Signed()*.5f);
                var at=head+new DrawPoint(MathF.Cos(a)*dist/Aspect,MathF.Sin(a)*dist);
                Ellipse(at,pr*.9f/Aspect,pr*.55f,colour,"petal",Coloured ? colour : null,a);
            }
            var centre=Crayon(level>=3 ? "yellow" : petal=="yellow" ? "orange" : "yellow");
            Ellipse(head,s*.07f/Aspect,s*.07f,centre,"flower centre",level>=3 ? centre : null);
        }
        private void Tree(DrawPoint c,float s,bool fruit=true)
        {
            var brown=Crayon("brown");var green=Crayon(level>=4 ? "green" : "dark-green");
            float h=Vary(s*.5f),w=Vary(s*.11f)/Aspect;
            var baseAt=c+new DrawPoint(0,s*.45f);
            if(level==1){Line(baseAt,baseAt+new DrawPoint(0,-h),brown,"trunk",0,1.6f);Ellipse(baseAt+new DrawPoint(0,-h-s*.1f),Vary(s*.2f)/Aspect,Vary(s*.18f),green,"crown",green);return;}
            var top=baseAt+new DrawPoint(0,-h);
            Polygon(new[]{baseAt+new DrawPoint(-w/2,0),baseAt+new DrawPoint(w/2,0),top+new DrawPoint(w*.35f,0),top+new DrawPoint(-w*.35f,0)},brown,"trunk",Coloured ? brown : null);
            var crown=Misplace(top+new DrawPoint(0,-s*.16f),s);
            if(level==2){Ellipse(crown,Vary(s*.24f)/Aspect,Vary(s*.2f),green,"crown");return;}
            int lobes=level>=4 ? 6 : 4;
            var cloud=new List<DrawPoint>();
            for(int i=0;i<=lobes*6;i++)
            {
                float a=MathF.Tau*i/(lobes*6);float bump=1+.16f*MathF.Abs(MathF.Sin(a*lobes/2));
                cloud.Add(crown+new DrawPoint(MathF.Cos(a)*s*.25f*bump/Aspect,MathF.Sin(a)*s*.2f*bump));
            }
            if(Coloured)Fill(cloud,green,"crown");
            Stroke(cloud,green,"crown");Part("crown",crown,s*.5f/Aspect,s*.4f);
            if(fruit && level>=4)
                for(int i=0;i<(level==5 ? 5 : 3);i++)
                {
                    var at=crown+new DrawPoint(rnd.Signed()*s*.15f/Aspect,rnd.Signed()*s*.11f);
                    Ellipse(at,s*.03f/Aspect,s*.03f,Crayon("red"),"tree fruit",Crayon("red"));
                }
        }
        private void Fruit(DrawPoint c,float s,string kind)
        {
            var (crayon,shape)=FruitLook(kind);var colour=Crayon(crayon);
            float rx=Vary(s*.24f)/Aspect,ry=Vary(s*.24f);
            if(level==1){Ellipse(c,rx,ry,colour,"fruit",colour);return;}
            var body=Misplace(c,s);
            DrawColor? fill=level>=2 ? colour : null;
            switch(shape)
            {
                case "heart":
                {
                    var pts=new List<DrawPoint>();
                    for(int i=0;i<=40;i++){float t=MathF.Tau*i/40;float x=16*MathF.Pow(MathF.Sin(t),3),y=-(13*MathF.Cos(t)-5*MathF.Cos(2*t)-2*MathF.Cos(3*t)-MathF.Cos(4*t));pts.Add(body+new DrawPoint(x/17*rx,y/17*ry));}
                    Polygon(pts.Take(40).ToArray(),colour,"fruit",fill);break;
                }
                case "square":Polygon(new[]{body+new DrawPoint(-rx,-ry),body+new DrawPoint(rx,-ry),body+new DrawPoint(rx,ry),body+new DrawPoint(-rx,ry)},colour,"fruit",fill);break;
                case "triangle":Polygon(new[]{body+new DrawPoint(0,-ry*1.1f),body+new DrawPoint(rx*1.1f,ry),body+new DrawPoint(-rx*1.1f,ry)},colour,"fruit",fill);break;
                case "diamond":Polygon(new[]{body+new DrawPoint(0,-ry*1.15f),body+new DrawPoint(rx,0),body+new DrawPoint(0,ry*1.15f),body+new DrawPoint(-rx,0)},colour,"fruit",fill);break;
                default:Ellipse(body,rx,ry,colour,"fruit",fill);break;
            }
            Line(body+new DrawPoint(0,-ry*.95f),body+new DrawPoint(s*.03f,-ry*1.35f),Crayon("brown"),"fruit stem",.2f);
            if(level>=3)Ellipse(body+new DrawPoint(s*.08f/Aspect,-ry*1.3f),s*.07f/Aspect,s*.035f,Crayon("green"),"fruit leaf",level>=4 ? Crayon("green") : null,-.4f);
            if(level>=5)Line(body+new DrawPoint(-rx*.45f,-ry*.35f),body+new DrawPoint(-rx*.2f,-ry*.55f),Crayon("yellow"),"shine",.2f,.8f);
        }
        internal static (string Crayon,string Shape) FruitLook(string kind)=>kind switch
        {
            FruitKinds.Heart=>("pink","heart"),FruitKinds.Blue=>("blue","square"),FruitKinds.Yellow=>("yellow","triangle"),
            FruitKinds.Red=>("red","round"),FruitKinds.Green=>("green","diamond"),FruitKinds.Moonblossom=>("purple","round"),_=>("orange","round")
        };
        private void Pond(DrawPoint c,float s)
        {
            var blue=Crayon("blue");var water=Crayon(level>=3 ? "light-blue" : "blue");
            float rx=Vary(s*.36f)/Aspect,ry=Vary(s*.17f);
            if(level==1){Ellipse(c,rx,ry,blue,"water",blue);return;}
            Ellipse(c,rx,ry,blue,"water",water);
            if(level>=3)for(int i=0;i<2;i++)Line(c+new DrawPoint(-rx*.4f+i*rx*.3f,-ry*.15f+i*ry*.35f),c+new DrawPoint(-rx*.1f+i*rx*.3f,-ry*.15f+i*ry*.35f),Crayon("blue"),"ripple",-.3f,.8f);
            if(level>=4)
            {
                Ellipse(c+new DrawPoint(rx*.45f,-ry*.2f),s*.06f/Aspect,s*.03f,Crayon("green"),"lily pad",Crayon("green"));
                var fish=c+new DrawPoint(-rx*.35f,ry*.25f);
                Ellipse(fish,s*.06f/Aspect,s*.03f,Crayon("orange"),"fish",Crayon("orange"));
                Polygon(new[]{fish+new DrawPoint(s*.05f/Aspect,0),fish+new DrawPoint(s*.09f/Aspect,-s*.025f),fish+new DrawPoint(s*.09f/Aspect,s*.025f)},Crayon("orange"),"fish tail");
            }
            if(level>=5)for(int i=0;i<3;i++){var at=c+new DrawPoint(rx*(.75f+.08f*i),-ry*.6f);Line(at,at+new DrawPoint(rnd.Signed()*.01f,-s*.18f),Crayon("dark-green"),"reed",.1f);}
        }
        private void Toy(DrawPoint c,float s,string toy)
        {
            switch(toy)
            {
                case "toy-car":
                {
                    var body=Crayon("red");float w=Vary(s*.3f)/Aspect,h=Vary(s*.1f);
                    if(level==1){Polygon(new[]{c+new DrawPoint(-w,-h),c+new DrawPoint(w,-h),c+new DrawPoint(w,h),c+new DrawPoint(-w,h)},body,"car");Ellipse(c+new DrawPoint(-w*.6f,h*1.3f),s*.05f/Aspect,s*.05f,Crayon("black"),"wheel");return;}
                    Polygon(new[]{c+new DrawPoint(-w,0),c+new DrawPoint(w,0),c+new DrawPoint(w,h*1.4f),c+new DrawPoint(-w,h*1.4f)},body,"car body",level>=3 ? body : null);
                    Polygon(new[]{c+new DrawPoint(-w*.5f,0),c+new DrawPoint(-w*.3f,-h*1.3f),c+new DrawPoint(w*.4f,-h*1.3f),c+new DrawPoint(w*.6f,0)},body,"car roof",Coloured ? Crayon("light-blue") : null);
                    foreach(float x in new[]{-.6f,.6f})Ellipse(c+new DrawPoint(w*x,h*1.5f),s*.06f/Aspect,s*.06f,Crayon("black"),"wheel",level>=3 ? Crayon("black") : null);
                    break;
                }
                case "rattle":
                {
                    var colour=Crayon("pink");
                    var head=c+new DrawPoint(0,-s*.15f);
                    Ellipse(head,Vary(s*.16f)/Aspect,Vary(s*.16f),colour,"rattle head",level>=2 ? colour : null);
                    Line(head+new DrawPoint(0,s*.16f),head+new DrawPoint(0,s*.5f),Crayon("yellow"),"rattle handle",0,1.6f);
                    if(level>=3)Ellipse(head+new DrawPoint(0,s*.52f),s*.05f/Aspect,s*.05f,Crayon("yellow"),"rattle end");
                    if(level>=4)for(int i=0;i<3;i++)Dot(head+new DrawPoint(rnd.Signed()*s*.07f/Aspect,rnd.Signed()*s*.07f),.012f,Crayon("yellow"),"dots");
                    break;
                }
                case "flute":
                {
                    var colour=Crayon("light-blue");float w=Vary(s*.38f)/Aspect,h=s*.04f;
                    Polygon(new[]{c+new DrawPoint(-w,-h),c+new DrawPoint(w,-h),c+new DrawPoint(w,h),c+new DrawPoint(-w,h)},colour,"flute",level>=3 ? colour : null);
                    if(level>=2)for(int i=0;i<(level>=4 ? 5 : 3);i++)Dot(c+new DrawPoint(-w*.4f+i*w*.22f,0),.01f,Crayon("black"),"flute hole");
                    break;
                }
                case "drums":
                {
                    var colour=Crayon("red");float w=Vary(s*.22f)/Aspect,h=Vary(s*.2f);
                    Ellipse(c+new DrawPoint(0,-h),w,h*.3f,colour,"drum top",level>=3 ? Crayon("yellow") : null);
                    Line(c+new DrawPoint(-w,-h),c+new DrawPoint(-w,h*.8f),colour,"drum side");Line(c+new DrawPoint(w,-h),c+new DrawPoint(w,h*.8f),colour,"drum side");
                    Line(c+new DrawPoint(-w,h*.8f),c+new DrawPoint(w,h*.8f),colour,"drum base",-.25f);
                    if(level>=4){Line(c+new DrawPoint(w*.3f,-h*1.8f),c+new DrawPoint(w*.1f,-h*1.05f),Crayon("brown"),"drumstick");}
                    break;
                }
                case "building-blocks":
                {
                    string[] colours={"red","blue","yellow"};float b=Vary(s*.13f);
                    for(int i=0;i<(level==1 ? 2 : 3);i++)
                    {
                        var at=c+new DrawPoint((i-1)*b*1.1f/Aspect,i==2 ? -b*1.05f : b*.2f);
                        if(i==2)at=c+new DrawPoint(0,-b*.9f);
                        var col=Crayon(colours[i]);
                        Polygon(new[]{at+new DrawPoint(-b/2/Aspect,-b/2),at+new DrawPoint(b/2/Aspect,-b/2),at+new DrawPoint(b/2/Aspect,b/2),at+new DrawPoint(-b/2/Aspect,b/2)},col,"block",level>=3 ? col : null);
                    }
                    break;
                }
                default:
                {
                    // The beach ball: a circle with curved coloured segments.
                    float rr=Vary(s*.24f);
                    var edge=Crayon("blue");
                    Ellipse(c,rr/Aspect,rr,edge,"ball",level==1 ? Crayon("red") : null);
                    if(level>=2)
                    {
                        Line(c+new DrawPoint(0,-rr),c+new DrawPoint(0,rr),Crayon("red"),"ball stripe",.35f);
                        Line(c+new DrawPoint(0,-rr),c+new DrawPoint(0,rr),Crayon("yellow"),"ball stripe",-.35f);
                    }
                    if(level>=4)Ellipse(c+new DrawPoint(-rr*.3f/Aspect,-rr*.45f),rr*.12f/Aspect,rr*.08f,Crayon("yellow"),"ball shine",Crayon("yellow"));
                    break;
                }
            }
            Part("toy",c,s*.6f/Aspect,s*.6f);
        }
        // A Tamagochi as a child draws it: a round body with the little point on top, the floating ball,
        // eyes, later small wings and feet, a smile, cheeks.
        private void TamagochiFigure(DrawPoint c,float s,DrawColor colour,string part,bool wave=false)
        {
            FormerPet=true;
            // A page of the drawing lesson (never kept) names the look: today's pet on the lesson's simple page.
            if(r.SubjectLook!=null && level>=2){Pet(c+new DrawPoint(0,s*.27f),s*.62f,FriendLook,part,wave:wave);return;}
            float rx=Vary(s*.2f)/Aspect,ry=Vary(s*.22f);
            var body=Misplace(c,s);
            var outline=level>=3 ? Crayon("black") : colour;
            if(level==1){Ellipse(body,rx,ry,colour,part,colour);Dot(body+new DrawPoint(-rx*.3f,-ry*.2f),.012f,Crayon("black"),part+" eye");Dot(body+new DrawPoint(rx*.3f,-ry*.2f),.012f,Crayon("black"),part+" eye");return;}
            // Body with the pointed top.
            var pts=new List<DrawPoint>();
            for(int i=0;i<=36;i++)
            {
                float a=-MathF.PI/2+MathF.Tau*i/36;float k=MathF.Max(0,-MathF.Sin(a));
                float point=1+(level>=3 ? .45f : .3f+.3f*hand.Proportion*rnd.Float())*MathF.Pow(k,8);
                pts.Add(body+new DrawPoint(MathF.Cos(a)*rx*(1-.25f*MathF.Pow(k,8)),MathF.Sin(a)*ry*point));
            }
            Polygon(pts.Take(36).ToArray(),outline,part,colour);
            float eyeY=-ry*.15f;float eye=s*(level>=4 ? .035f : .028f);
            foreach(float side in new[]{-1f,1f})
            {
                var at=body+new DrawPoint(side*rx*.38f,eyeY);
                if(level>=4)Ellipse(at,eye/Aspect,eye*1.2f,Crayon("black"),part+" eye",Crayon("black"));
                else Dot(at,eye*.6f,Crayon("black"),part+" eye");
            }
            if(level>=3)
            {
                // The floating ball over the head.
                var ball=body+new DrawPoint(0,-ry*1.95f);
                Ellipse(ball,s*.045f/Aspect,s*.045f,Crayon("yellow"),part+" ball",level>=4 ? Crayon("yellow") : null);
            }
            // Feet: a beginner already gives the Tamagochi its little feet, of different sizes.
            foreach(float side in new[]{-1f,1f})Line(body+new DrawPoint(side*rx*.35f,ry*.95f),body+new DrawPoint(side*rx*Vary(.55f),ry*Vary(1.15f)),outline,part+" foot",0,1.2f);
            if(level>=4)
            {
                Line(body+new DrawPoint(-rx*.25f,ry*.3f),body+new DrawPoint(rx*.25f,ry*.3f),Crayon("black"),part+" smile",.35f,.8f);
                foreach(float side in new[]{-1f,1f})
                {
                    var arm=body+new DrawPoint(side*rx*.95f,ry*.1f);
                    Line(arm,arm+new DrawPoint(side*rx*.35f,wave && side>0 ? -ry*.55f : ry*.25f),outline,part+" arm",side*.2f);
                }
            }
            if(level>=5)
            {
                foreach(float side in new[]{-1f,1f})Ellipse(body+new DrawPoint(side*rx*.58f,ry*.15f),s*.025f/Aspect,s*.016f,Crayon("pink"),part+" cheek",Crayon("pink"));
                Polygon(new[]{body+new DrawPoint(-rx*.9f,-ry*.5f),body+new DrawPoint(-rx*1.35f,-ry*.85f),body+new DrawPoint(-rx*1.15f,-ry*.3f)},outline,part+" wing");
            }
            Part(part,body,rx*2,ry*2.6f);
        }
        private void PersonFigure(DrawPoint c,float s,string part,bool wave=false)
        {
            if(Models){Person4(c+new DrawPoint(0,s*.36f),s*.80f,Gardener,part,wave:wave);return;}
            var skin=Crayon("skin");var hair=Crayon("teal");var shirt=Crayon(level>=3 ? "orange" : "red");var line=Crayon(level>=3 ? "black" : "brown");
            float head=Vary(s*.1f);var headAt=Misplace(c+new DrawPoint(0,-s*.32f),s);
            if(level<=2)
            {
                // A stick figure.
                Ellipse(headAt,head/Aspect,head,line,part+" head",level==2 ? skin : null);
                var hip=headAt+new DrawPoint(0,Vary(s*.38f));
                Line(headAt+new DrawPoint(0,head),hip,line,part+" body");
                Line(headAt+new DrawPoint(0,head*1.8f),headAt+new DrawPoint(-s*.16f/Aspect,head*2.6f),line,part+" arm");
                Line(headAt+new DrawPoint(0,head*1.8f),headAt+new DrawPoint(s*.16f/Aspect,wave ? -head : head*2.6f),line,part+" arm");
                Line(hip,hip+new DrawPoint(-s*.08f/Aspect,s*.25f),line,part+" leg");Line(hip,hip+new DrawPoint(s*.08f/Aspect,s*.25f),line,part+" leg");
                Part(part,headAt+new DrawPoint(0,s*.3f),s*.35f/Aspect,s*.75f);
                return;
            }
            Ellipse(headAt,head/Aspect,head,line,part+" head",skin);
            // Hair: a scribbled cap of the gardener's blue-green hair.
            var cap=new List<DrawPoint>();for(int i=0;i<=16;i++){float a=MathF.PI+MathF.PI*i/16;cap.Add(headAt+new DrawPoint(MathF.Cos(a)*head*1.1f/Aspect,MathF.Sin(a)*head*1.05f-head*.15f));}
            Polygon(cap.ToArray(),hair,part+" hair",hair);
            var neck=headAt+new DrawPoint(0,head);
            float bw=Vary(s*.11f)/Aspect,bh=Vary(s*.27f);
            Polygon(new[]{neck+new DrawPoint(-bw*.7f,0),neck+new DrawPoint(bw*.7f,0),neck+new DrawPoint(bw,bh),neck+new DrawPoint(-bw,bh)},line,part+" shirt",shirt);
            foreach(float side in new[]{-1f,1f})
            {
                var shoulder=neck+new DrawPoint(side*bw*.75f,bh*.15f);
                Line(shoulder,shoulder+new DrawPoint(side*s*.12f/Aspect,wave && side>0 ? -s*.15f : s*.17f),line,part+" arm",side*.15f);
                var hip=neck+new DrawPoint(side*bw*.5f,bh);
                Line(hip,hip+new DrawPoint(side*s*.03f/Aspect,s*.22f),Crayon("blue"),part+" leg",0,1.3f);
            }
            Dot(headAt+new DrawPoint(-head*.35f/Aspect,0),.008f,Crayon("black"),part+" eye");Dot(headAt+new DrawPoint(head*.35f/Aspect,0),.008f,Crayon("black"),part+" eye");
            if(level>=4)Line(headAt+new DrawPoint(-head*.35f/Aspect,head*.45f),headAt+new DrawPoint(head*.35f/Aspect,head*.45f),Crayon("red"),part+" smile",.4f,.7f);
            Part(part,headAt+new DrawPoint(0,s*.3f),s*.35f/Aspect,s*.75f);
        }
        private void AnimalFigure(DrawPoint c,float s,string species)
        {
            var (body,accent)=species switch{"rabbit"=>("grey","pink"),"songbird"=>("yellow","orange"),"bear-cub"=>("brown","black"),"penguin"=>("black","orange"),"parrot"=>("green","red"),"gorilla"=>("black","grey"),_=>("brown","black")};
            var colour=Crayon(body);var line=level>=3 ? Crayon("black") : colour;
            float rx=Vary(s*.22f)/Aspect,ry=Vary(s*.16f);var at=Misplace(c,s);
            bool bird=species is "songbird" or "parrot";
            if(level==1){Ellipse(at,rx,ry,colour,"animal",colour);Ellipse(at+new DrawPoint(rx*.9f,-ry*.8f),rx*.4f,ry*.5f,colour,"animal head");return;}
            Ellipse(at,rx,ry,line,"animal body",colour);
            var head=at+new DrawPoint(rx*.95f,-ry*.85f);
            Ellipse(head,rx*.45f,ry*.6f,line,"animal head",colour);
            Dot(head+new DrawPoint(rx*.15f,-ry*.1f),.01f,Crayon("black"),"animal eye");
            if(bird)
            {
                Polygon(new[]{head+new DrawPoint(rx*.4f,-ry*.05f),head+new DrawPoint(rx*.75f,ry*.1f),head+new DrawPoint(rx*.4f,ry*.22f)},Crayon(accent),"beak",level>=3 ? Crayon(accent) : null);
                if(level>=3)Ellipse(at+new DrawPoint(-rx*.1f,-ry*.1f),rx*.5f,ry*.45f,line,"wing",level>=4 ? Crayon(accent) : null,-.3f);
            }
            else
            {
                if(species=="rabbit"){foreach(float side in new[]{-.15f,.15f})Ellipse(head+new DrawPoint(rx*side,-ry*1.1f),rx*.1f,ry*.6f,line,"ear",level>=4 ? Crayon(accent) : null);}
                else foreach(float side in new[]{-.25f,.25f})Ellipse(head+new DrawPoint(rx*side,-ry*.55f),rx*.12f,ry*.18f,line,"ear",level>=4 ? colour : null);
                if(level>=3)foreach(float x in new[]{-.55f,-.2f,.25f,.6f})Line(at+new DrawPoint(rx*x,ry*.8f),at+new DrawPoint(rx*x,ry*1.35f),line,"leg",0,1.2f);
                if(species=="penguin" && level>=3)Polygon(new[]{head+new DrawPoint(rx*.4f,0),head+new DrawPoint(rx*.7f,ry*.1f),head+new DrawPoint(rx*.4f,ry*.2f)},Crayon(accent),"beak",Crayon(accent));
            }
            if(level>=4)Line(at+new DrawPoint(-rx*.95f,-ry*.1f),at+new DrawPoint(-rx*1.3f,-ry*.5f),line,"tail",.3f);
            Part("animal",at,rx*2.6f,ry*2.6f);
        }
        private void Sun(DrawPoint c,float s)
        {
            var yellow=Crayon("yellow");
            Ellipse(c,s*.1f/Aspect,s*.1f,yellow,"sun",level>=3 ? yellow : null);
            int rays=level>=4 ? 8 : level>=2 ? 5 : 0;
            for(int i=0;i<rays;i++)
            {
                float a=MathF.Tau*i/rays+rnd.Signed()*.2f;
                var d=new DrawPoint(MathF.Cos(a)/Aspect,MathF.Sin(a));
                Line(c+d*(s*.14f),c+d*(s*.22f),Crayon(level>=4 ? "orange" : "yellow"),"sun ray",0,.9f);
            }
            if(level>=5){Dot(c+new DrawPoint(-s*.035f/Aspect,-s*.02f),.008f,Crayon("orange"),"sun face");Dot(c+new DrawPoint(s*.035f/Aspect,-s*.02f),.008f,Crayon("orange"),"sun face");Line(c+new DrawPoint(-s*.04f/Aspect,s*.035f),c+new DrawPoint(s*.04f/Aspect,s*.035f),Crayon("orange"),"sun face",.4f,.7f);}
        }
        private void Cloud(DrawPoint c,float s)
        {
            var pts=new List<DrawPoint>();
            for(int i=0;i<=30;i++){float a=MathF.Tau*i/30;float bump=1+.22f*MathF.Abs(MathF.Sin(a*2.5f));pts.Add(c+new DrawPoint(MathF.Cos(a)*s*.16f*bump/Aspect,MathF.Sin(a)*s*.07f*bump));}
            Stroke(pts,Crayon("light-blue"),"cloud");Part("cloud",c,s*.35f/Aspect,s*.16f);
        }
        private void Ground(float y,bool fill)
        {
            var green=Crayon(fill && level>=5 ? "grass" : "green");
            var line=new List<DrawPoint>();for(int i=0;i<=10;i++)line.Add(new(.02f+.96f*i/10,y+MathF.Sin(i*.9f+rnd.Range(0,3))*.012f));
            if(fill)Fill(line.Concat(new[]{new DrawPoint(.98f,.98f),new DrawPoint(.02f,.98f)}).ToArray(),green,"ground");
            Stroke(line,Crayon("green"),"ground line");Part("ground",new(.5f,(y+1)/2),1,1-y);
        }
        private void Sky(float bottom,string crayon="sky")
        {
            var band=new[]{new DrawPoint(.02f,.02f),new DrawPoint(.98f,.02f),new DrawPoint(.98f,bottom),new DrawPoint(.02f,bottom)};
            Fill(band,Crayon(crayon),"sky");Part("sky",new(.5f,bottom/2),1,bottom);
        }
        private void Tufts(float y,int count)
        {
            for(int i=0;i<count;i++)
            {
                var at=new DrawPoint(rnd.Range(.06f,.94f),y+rnd.Range(.04f,.14f));
                Stroke(new[]{at+new DrawPoint(-.012f,0),at+new DrawPoint(-.004f,-.03f),at+new DrawPoint(0,0),at+new DrawPoint(.006f,-.034f),at+new DrawPoint(.012f,0)},Crayon("dark-green"),"grass tuft",.8f);
            }
        }
        private void Dream(DrawPoint c,float s,string dream)
        {
            switch(dream)
            {
                case "rainbow":
                {
                    string[] bands={"red","orange","yellow","green","blue","purple"};
                    int n=Math.Min(bands.Length,level+1);
                    for(int i=0;i<n;i++)
                    {
                        float rad=s*(.42f-.05f*i);var arc=new List<DrawPoint>();
                        for(int k=0;k<=24;k++){float a=MathF.PI+MathF.PI*k/24;arc.Add(c+new DrawPoint(MathF.Cos(a)*rad/Aspect,MathF.Sin(a)*rad+s*.15f));}
                        Stroke(arc,Crayon(bands[i]),"rainbow band",1.5f);
                    }
                    Part("rainbow",c,s*.84f/Aspect,s*.45f);
                    if(level>=4){Cloud(c+new DrawPoint(-s*.4f/Aspect,s*.15f),s*.7f);Cloud(c+new DrawPoint(s*.4f/Aspect,s*.15f),s*.7f);}
                    break;
                }
                case "star":
                {
                    var pts=new List<DrawPoint>();var colour=Crayon("yellow");
                    for(int i=0;i<10;i++){float a=-MathF.PI/2+MathF.Tau*i/10;float rad=(i%2==0 ? .3f : .13f)*s*(1+hand.Proportion*rnd.Signed()*.4f);pts.Add(c+new DrawPoint(MathF.Cos(a)*rad/Aspect,MathF.Sin(a)*rad));}
                    Polygon(pts,Crayon(level>=3 ? "orange" : "yellow"),"star",level>=2 ? colour : null);
                    if(level>=4)for(int i=0;i<4;i++)Dot(new(rnd.Range(.1f,.9f),rnd.Range(.08f,.4f)),.012f,colour,"little star");
                    break;
                }
                case "moon":
                {
                    var colour=Crayon("yellow");var pts=new List<DrawPoint>();
                    for(int i=0;i<=20;i++){float a=MathF.PI*.5f+MathF.PI*i/20;pts.Add(c+new DrawPoint(MathF.Cos(a)*s*.25f/Aspect,MathF.Sin(a)*s*.25f));}
                    for(int i=20;i>=0;i--){float a=MathF.PI*.5f+MathF.PI*i/20;pts.Add(c+new DrawPoint(MathF.Cos(a)*s*.13f/Aspect-s*.02f,MathF.Sin(a)*s*.21f));}
                    Polygon(pts,colour,"moon",level>=2 ? colour : null);
                    if(level>=3)for(int i=0;i<level;i++)Dot(new(rnd.Range(.55f,.92f),rnd.Range(.1f,.6f)),.012f,Crayon("orange"),"little star");
                    break;
                }
                case "cloud":
                {
                    Cloud(c,s*1.8f);
                    Dot(c+new DrawPoint(-s*.06f/Aspect,-s*.01f),.012f,Crayon("black"),"cloud face");Dot(c+new DrawPoint(s*.06f/Aspect,-s*.01f),.012f,Crayon("black"),"cloud face");
                    if(level>=3)Line(c+new DrawPoint(-s*.05f/Aspect,s*.04f),c+new DrawPoint(s*.05f/Aspect,s*.04f),Crayon("black"),"cloud face",.4f,.8f);
                    if(level>=4)for(int i=0;i<4;i++){var d=c+new DrawPoint((-.15f+.1f*i)*s/Aspect,s*.2f);Line(d,d+new DrawPoint(-.01f,s*.08f),Crayon("blue"),"rain drop",0,.8f);}
                    break;
                }
                default:Sun(c,s*1.6f);break;
            }
        }

        // ---- composition ----------------------------------------------------------------------
        // Where the main subject goes: beginners put it anywhere at any size; later levels centre it
        // on the ground; a composer's eye (higher levels) leaves room for the scene around it.
        private (DrawPoint At,float Size) Placement(float groundY)
        {
            if(level==1)return (new(rnd.Range(.3f,.7f),rnd.Range(.35f,.65f)),rnd.Range(.45f,.8f));
            if(level==2)return (new(rnd.Range(.38f,.62f),rnd.Range(.42f,.58f)),rnd.Range(.6f,.85f));
            float x=level>=4 ? (rnd.Chance(.5f) ? rnd.Range(.36f,.44f) : rnd.Range(.56f,.64f)) : rnd.Range(.44f,.56f);
            float size=level==3 ? rnd.Range(.6f,.75f) : rnd.Range(.52f,.66f);
            return (new(x,groundY-size*.42f),size);
        }

        internal void Compose()
        {
            string theme=TamagochiDrawingThemes.Known(r.Theme) ? r.Theme : TamagochiDrawingThemes.Flower;
            // Scenes from memories need a sure hand: below level 3 the child draws only who was there.
            if(level<3 && theme is TamagochiDrawingThemes.Friends or TamagochiDrawingThemes.Walk)theme=TamagochiDrawingThemes.Tamagochi;
            if(level<3 && theme==TamagochiDrawingThemes.Outing)theme=TamagochiDrawingThemes.Garden;
            float groundY=level>=3 ? rnd.Range(.72f,.8f) : .8f;
            bool scene=level>=4;
            // Background first at the top level (a child colours the sky and the grass first).
            if(level==5 && theme!=TamagochiDrawingThemes.Imagination)Sky(groundY-.02f);
            else if(level==5)Sky(.98f,r.Subject is "moon" or "star" ? "blue" : "sky");
            if(level>=4 && theme!=TamagochiDrawingThemes.Imagination)Ground(groundY,true);
            else if(level==3 || level==2 && rnd.Chance(.5f) && theme is not TamagochiDrawingThemes.Imagination and not TamagochiDrawingThemes.Fruit and not TamagochiDrawingThemes.Toy)Ground(groundY,false);
            var (at,size)=Placement(groundY);
            switch(theme)
            {
                case TamagochiDrawingThemes.Flower:
                    Flower(at,size,new[]{"red","pink","purple","orange","blue"}[rnd.Int(5)]);
                    if(level>=4)Flower(at+new DrawPoint(at.X>.5f ? -.26f : .26f,size*.12f),size*.7f,new[]{"yellow","pink","purple"}[rnd.Int(3)]);
                    break;
                case TamagochiDrawingThemes.Tree:Tree(at,size*1.15f);break;
                case TamagochiDrawingThemes.Fruit:
                    if(level>=3)at=new(at.X,level>=4 ? groundY-size*.3f : .5f);
                    Fruit(at,size,r.Subject);
                    if(level>=5)Fruit(at+new DrawPoint(at.X>.5f ? -.25f : .25f,size*.15f),size*.6f,r.Subject);
                    break;
                case TamagochiDrawingThemes.Pond:
                    at=new(at.X,level>=3 ? groundY+.02f : at.Y);
                    if(level>=4){at=new(.5f+rnd.Signed()*.06f,Math.Min(.86f,groundY+.08f));}
                    Pond(at,size*1.1f);
                    if(level>=4)Flower(new(at.X>.5f ? .18f : .82f,groundY-.12f),size*.45f,"pink");
                    break;
                case TamagochiDrawingThemes.Garden:
                    if(level<=2){Tree(new(.35f,.48f),size*.9f,false);Flower(new(.68f,.6f),size*.55f,"red");break;}
                    Tree(new(rnd.Range(.22f,.32f),groundY-.33f),.62f);
                    for(int i=0;i<(level>=4 ? 3 : 2);i++)Flower(new(rnd.Range(.5f,.88f),groundY-.1f-rnd.Range(0,.04f)),rnd.Range(.3f,.4f),new[]{"red","pink","purple","orange"}[rnd.Int(4)]);
                    if(level>=5)Pond(new(.66f,Math.Min(.9f,groundY+.1f)),.42f);
                    break;
                case TamagochiDrawingThemes.Toy:
                    if(level>=3)at=new(at.X,groundY-size*.28f);
                    Toy(at,size,r.Subject);
                    break;
                case TamagochiDrawingThemes.Tamagochi:
                    TamagochiFigure(at+new DrawPoint(0,level>=3 ? size*.08f : 0),size,Tinted("yellow"),"tamagochi",level>=4 && rnd.Chance(.5f));
                    break;
                case TamagochiDrawingThemes.Player:
                    PersonFigure(at+new DrawPoint(0,level>=3 ? size*.02f : 0),size*1.05f,"gardener",level>=4);
                    break;
                case TamagochiDrawingThemes.Animal:
                    if(level>=3)at=new(at.X,groundY-size*.25f);
                    AnimalFigure(at,size,r.Subject);
                    break;
                case TamagochiDrawingThemes.Imagination:
                    Dream(new(.5f+rnd.Signed()*.06f*(6-level),level>=3 ? .5f : at.Y),Math.Max(size,.7f),r.Subject);
                    break;
                case TamagochiDrawingThemes.Friends:
                {
                    float s=level==3 ? .55f : .5f;
                    TamagochiFigure(new(.33f,groundY-s*.3f),s,Crayon("yellow"),"me",level>=4);
                    TamagochiFigure(new(.67f,groundY-s*.3f),s,Tinted("blue"),"friend");
                    if(level>=5)Polygon(new[]{new DrawPoint(.47f,groundY-s*.62f),new DrawPoint(.5f,groundY-s*.68f),new DrawPoint(.53f,groundY-s*.62f),new DrawPoint(.5f,groundY-s*.52f)},Crayon("red"),"heart",Crayon("red"));
                    break;
                }
                case TamagochiDrawingThemes.Walk:
                {
                    if(level>=4)
                    {
                        var path=new[]{new DrawPoint(.1f,.97f),new DrawPoint(.35f,groundY+.06f),new DrawPoint(.62f,groundY+.02f),new DrawPoint(.92f,groundY+.03f)};
                        Stroke(path,Crayon("brown"),"path",1.4f);Part("path",new(.5f,groundY+.05f),.8f,.15f);
                    }
                    PersonFigure(new(.36f,groundY-.27f),.62f,"gardener",false);
                    TamagochiFigure(new(.62f,groundY-.12f),.38f,Tinted("yellow"),"me",true);
                    break;
                }
                case TamagochiDrawingThemes.Outing:
                {
                    switch(r.Subject)
                    {
                        case "coastal-cove":
                            for(int i=0;i<(level>=4 ? 3 : 2);i++){float y=groundY+.03f+i*.05f;var wave=new List<DrawPoint>();for(int k=0;k<=12;k++)wave.Add(new(.05f+.9f*k/12,y+MathF.Sin(k*1.6f)*.012f));Stroke(wave,Crayon("blue"),"wave");}
                            Part("sea",new(.5f,groundY+.08f),.9f,.15f);break;
                        default:
                            for(int i=0;i<2;i++){float x=.3f+.35f*i;Polygon(new[]{new DrawPoint(x-.22f,groundY),new DrawPoint(x,groundY-.32f-.06f*i),new DrawPoint(x+.22f,groundY)},Crayon(level>=4 ? "dark-green" : "green"),"hill",level>=4 ? Crayon("green") : null);}
                            break;
                    }
                    TamagochiFigure(new(.5f,groundY-(r.Subject=="coastal-cove" ? .2f : .12f)),.36f,Tinted("yellow"),"me",level>=4);
                    break;
                }
            }
            if(scene && theme is not TamagochiDrawingThemes.Imagination)
            {
                var sunAt=new DrawPoint(at.X>.5f ? rnd.Range(.12f,.2f) : rnd.Range(.8f,.88f),rnd.Range(.12f,.18f));
                Sun(sunAt,.5f);
                if(level>=5)Cloud(new(sunAt.X>.5f ? rnd.Range(.25f,.4f) : rnd.Range(.6f,.75f),rnd.Range(.1f,.16f)),.55f);
                if(level>=5)Tufts(groundY,5);
            }
            else if(level==3 && theme is not TamagochiDrawingThemes.Imagination && rnd.Chance(.7f))Sun(new(rnd.Chance(.5f) ? .15f : .85f,.14f),.42f);
            else if(level==1 && rnd.Chance(.5f))
            {
                // A beginner's extra mark somewhere on the page.
                var a=new DrawPoint(rnd.Range(.1f,.9f),rnd.Range(.1f,.9f));
                Line(a,a+new DrawPoint(rnd.Signed()*.2f,rnd.Signed()*.15f),Crayon(used.Count>0 ? used[^1] : "black"),"scribble",rnd.Signed()*.4f);
            }
        }

        internal DrawingComposition Finish(float? seconds)
        {
            // Timing: each stroke at the hand's speed (colouring is quicker), with pauses between
            // strokes: hesitant at low levels, short and sure at high ones.
            MatchEyes();
            float t=.35f;
            var r2=new DrawRandom(r.Seed,"timing");
            foreach(var s in strokes)
            {
                float speed=hand.Speed*(s.Fill ? 1.9f : 1)*(1+.25f*r2.Signed()*(1-TamagochiCreativeSkills.Mastery(level).Confidence));
                s.Seconds=MathF.Max(.08f,s.Length/speed);
                s.Start=t;
                t+=s.Seconds+hand.Pause*r2.Range(.45f,1.3f)+(s.Fill ? .1f : 0);
            }
            float natural=t;
            var (min,max)=Duration(level,r.Version);
            float target=seconds ?? Math.Clamp(natural,min,max);
            float k=target/MathF.Max(.01f,natural);
            foreach(var s in strokes){s.Start*=k;s.Seconds*=k;}
            return new(r,strokes,parts,target){Hand=r.Version>=3 ? new(r,Act(target),new(),target) : null};
        }
    }
}

// The chalk picture on paper: RGBA pixels drawn stroke by stroke. A line is pressed harder and softer on its way, so it
// is never evenly thick; the chalk catches on the grain of the paper, crumbles at the edge and leaves some dust. Every
// pixel takes each stroke once, as strong as its strongest touch (no darker spots where a stroke's segments meet), so
// drawing the strokes bit by bit frame after frame gives exactly the same picture as drawing it at once. All of it comes
// from fixed numbers: the same drawing always gives the same pixels.
public sealed class DrawingCanvas
{
    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; }
    private readonly int[] stamp;
    // The stroke being drawn: how strongly it covers each pixel so far, and what was there before it.
    private readonly float[] cover;
    private readonly byte[] under;
    private readonly float[] tooth;
    private float[] done=Array.Empty<float>();
    private DrawingComposition? composition;
    public static readonly DrawColor Paper=DrawColor.Hex("fbf7ec");
    // Transparent: a drawing with nothing under it (on the ground). The same strokes and the same chalk; what is
    // not drawn has no colour of its own (its hidden colour is taken from the nearest crayon, so soft edges
    // never show a pale or dark rim).
    public bool Transparent { get; }
    public DrawingCanvas(int width=192,int height=144,bool transparent=false)
    {
        Transparent=transparent;Width=width;Height=height;Pixels=new byte[width*height*4];stamp=new int[width*height];cover=new float[width*height];under=new byte[width*height*4];tooth=Tooth(width,height);Clear();
    }
    public void Clear()
    {
        for(int y=0;y<Height;y++)for(int x=0;x<Width;x++)
        {
            int i=(y*Width+x)*4;float grain=.985f+.015f*Noise(x,y,7);
            Pixels[i]=(byte)(Paper.R*grain);Pixels[i+1]=(byte)(Paper.G*grain);Pixels[i+2]=(byte)(Paper.B*grain);Pixels[i+3]=(byte)(Transparent ? 0 : 255);
        }
        Array.Clear(stamp);done=composition==null ? Array.Empty<float>() : new float[composition.Strokes.Count];
    }
    public void Begin(DrawingComposition c){composition=c;Clear();}
    public bool Changed { get; private set; }
    // Draws everything the hand has drawn up to time t (only what is new since the last call).
    public void AdvanceTo(float t)
    {
        Changed=false;
        if(composition==null)return;
        for(int i=0;i<composition.Strokes.Count;i++)
        {
            var s=composition.Strokes[i];
            if(t<s.Start)break;
            float want=s.Seconds>0 ? Math.Clamp((t-s.Start)/s.Seconds,0,1) : 1;
            if(want<=done[i])continue;
            Paint(s,i,done[i],want);done[i]=want;Changed=true;
        }
    }
    public void Complete(){if(composition!=null)AdvanceTo(composition.Seconds+1);}
    // Fraction of the paper covered by crayon (tests: how full a page is).
    public float Inked=>stamp.Count(v=>v!=0)/(float)stamp.Length;
    private void Paint(DrawStroke s,int index,float from,float to)
    {
        float radius=MathF.Max(.7f,s.Width*Width*.5f);
        float step=MathF.Max(.35f,radius*.36f);
        int hand=(composition?.Record.Seed ?? 0)*31+(s.IsEye ? s.EyeMark : index)*7919;
        // Both eyes of a face lie on whole pixels and take the grain of the same piece of paper.
        var move=new DrawPoint();
        if(s.IsEye)
        {
            int ex=(int)MathF.Round(s.EyeAt.X*Width),ey=(int)MathF.Round(s.EyeAt.Y*Height);
            move=new(ex/(float)Width-s.EyeAt.X,ey/(float)Height-s.EyeAt.Y);grainX=(int)(Width*.62f)-ex;grainY=(int)(Height*.30f)-ey;grainShare=1.02f;
        }
        else{grainX=grainY=0;grainShare=1;}
        if(s.Length<=0){if(from<=0)Disc(s.Points[0]+move,radius,1,s.Color,index,s.Fill);return;}
        // Dabs on one fixed grid along the stroke (in pixels), so any split of the stroke into frames
        // puts down exactly the same dabs; the last dab sits on the stroke's end.
        float pixels=s.Length*Width;int total=Math.Max(1,(int)MathF.Ceiling(pixels/step));
        int first=from<=0 ? 0 : (int)MathF.Floor(from*total)+1,last=(int)MathF.Floor(to*total);
        for(int k=first;k<=last;k++)
        {
            float press=Pressure(s,k/(float)total,hand);if(s.IsEye)press=1+(press-1)*.22f; // small: a steady hand
            Disc(s.At(k/(float)total)+move,MathF.Max(.62f,radius*press),press,s.Color,index,s.Fill,k%3==0 || k==total);
        }
    }
    // How hard the chalk is pressed at a place of the stroke (1 = the stroke's own width). It is one piece of chalk: harder
    // and softer places, a soft start and end, but never a thin line in one place and a fat one in another.
    // Small marks (a mouth, a lash) stay calmer, so a face can be read.
    private static float Pressure(DrawStroke s,float k,int hand)
    {
        float at=k*s.Length,own=1+.07f*(Noise(hand,11,3)*2-1);
        float slow=Wave(at/.100f,hand),quick=Wave(at/.032f,hand+5);
        if(s.Fill)return own*(1+.16f*slow+.10f*quick);
        float room=MathF.Min(1,s.Length/.16f);
        float start=1-.22f*room*(1-Smooth(at/.018f)),tail=1-.34f*room*(1-Smooth((s.Length-at)/.030f));
        return MathF.Max(.55f,own*(1+(.24f*slow+.12f*quick)*(.45f+.55f*room))*start*tail);
    }
    private static float Smooth(float t){t=Math.Clamp(t,0,1);return t*t*(3-2*t);}
    // Smooth random numbers -1..1 along a line.
    private static float Wave(float x,int salt)
    {
        int i=(int)MathF.Floor(x);float a=Noise(i,salt,1),b=Noise(i+1,salt,1);
        return (a+(b-a)*Smooth(x-i))*2-1;
    }
    // The grain of the paper, 0 (chalk always catches) .. 1 (a hollow it misses): fine crumbs on larger patches. It belongs
    // to the page, not to the pixels, so a small and a large copy of a drawing have the same one.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(int,int),float[]> teeth=new();
    private static float[] Tooth(int width,int height)=>teeth.GetOrAdd((width,height),static size=>
    {
        var grain=new float[size.Item1*size.Item2];float scale=384f/size.Item1;
        for(int y=0;y<size.Item2;y++)for(int x=0;x<size.Item1;x++)
            grain[y*size.Item1+x]=.20f*Noise(x,y,2)+.50f*Patch(x*scale/1.9f,y*scale/1.9f,3)+.30f*Patch(x*scale/5.5f,y*scale/5.5f,4);
        return grain;
    });
    private static float Patch(float x,float y,int salt)
    {
        int i=(int)MathF.Floor(x),j=(int)MathF.Floor(y);float u=Smooth(x-i),v=Smooth(y-j);
        float a=Noise(i,j,salt),b=Noise(i+1,j,salt),c=Noise(i,j+1,salt),d=Noise(i+1,j+1,salt);
        return a+(b-a)*u+(c-a)*v+(a-b-c+d)*u*v;
    }
    private int grainX,grainY;
    private float grainShare=1; // an eye is small and pressed a little harder
    private float Grain(int x,int y)=>tooth[Math.Clamp(y+grainY,0,Height-1)*Width+Math.Clamp(x+grainX,0,Width-1)]*grainShare;
    private void Disc(DrawPoint p,float radius,float press,DrawColor color,int index,bool fill,bool bleed=true)
    {
        float cx=p.X*Width,cy=p.Y*Height,dust=radius*1.45f+.4f;
        int y0=(int)MathF.Floor(cy-dust),y1=(int)MathF.Ceiling(cy+dust);byte[] pixels=Pixels;int width=Width;
        if(Transparent && bleed)Bleed(cx,cy,radius+3f,color);
        // Pressed harder, the chalk reaches deeper into the grain; colouring is lighter than a line.
        float most=fill ? .88f : .95f,reach=(fill ? .70f : .84f)+.14f*(press-1);
        for(int y=Math.Max(0,y0);y<=Math.Min(Height-1,y1);y++)
        {
            float dy=y+.5f-cy,room=dust*dust-dy*dy;
            if(room<0)continue;
            room=MathF.Sqrt(room);int x0=Math.Max(0,(int)MathF.Ceiling(cx-room-.5f)),x1=Math.Min(width-1,(int)MathF.Floor(cx+room-.5f));
            for(int x=x0;x<=x1;x++)
            {
                int j=y*width+x;
                if(stamp[j]==index+1 && cover[j]>=most)continue;
                float dx=x+.5f-cx,d=MathF.Sqrt(dx*dx+dy*dy),hollow=Grain(x,y),alpha;
                if(d<=radius)
                {
                    // Full in the middle, crumbling toward the edge.
                    float edge=d/radius;edge*=edge*edge;
                    alpha=Math.Clamp((reach-.42f*edge-hollow)*(fill ? 4.2f : 5f)+.18f,0,1)*most;
                    // On the ground a thin film of chalk dust covers the hollows too: grass must not colour the picture.
                    if(Transparent)alpha=MathF.Max(alpha,(fill ? .78f : .62f)*(1-edge)*(1.15f-.5f*hollow));
                }
                else alpha=hollow<.17f && !fill ? .42f*(1-(d-radius)/(dust-radius)) : 0;
                if(alpha<.03f)continue;
                int i=j*4;
                if(stamp[j]!=index+1)
                {
                    stamp[j]=index+1;cover[j]=0;
                    under[i]=pixels[i];under[i+1]=pixels[i+1];under[i+2]=pixels[i+2];under[i+3]=pixels[i+3];
                }
                if(alpha<=cover[j])continue;
                cover[j]=alpha;
                float share=alpha;
                if(Transparent)
                {
                    float below=under[i+3]/255f,all=alpha+below*(1-alpha);share=alpha/all;
                    pixels[i+3]=(byte)MathF.Round(all*255);
                }
                // Chalk is matt and a little powdery: paler where it lies thin.
                float powder=.05f+.10f*hollow;
                pixels[i]=Mix(under[i],color.R,powder,share);pixels[i+1]=Mix(under[i+1],color.G,powder,share);pixels[i+2]=Mix(under[i+2],color.B,powder,share);
            }
        }
    }
    private static byte Mix(byte under,byte color,float powder,float share)=>(byte)(under+(color+(255-color)*powder-under)*share);
    private void Bleed(float cx,float cy,float radius,DrawColor color)
    {
        for(int y=Math.Max(0,(int)(cy-radius));y<=Math.Min(Height-1,(int)(cy+radius));y++)
            for(int x=Math.Max(0,(int)(cx-radius));x<=Math.Min(Width-1,(int)(cx+radius));x++)
            {
                int i=(y*Width+x)*4;
                if(Pixels[i+3]==0){Pixels[i]=color.R;Pixels[i+1]=color.G;Pixels[i+2]=color.B;}
            }
    }
    private static float Noise(int x,int y,int salt)
    {
        uint h=(uint)(x*374761393+y*668265263+salt*2246822519u);h=(h^(h>>13))*1274126177u;h^=h>>16;
        return (h&1023)/1023f;
    }
    public static DrawingCanvas Render(DrawingComposition c,int width=192,int height=144)
    {
        var canvas=new DrawingCanvas(width,height);canvas.Begin(c);canvas.Complete();return canvas;
    }
    // The picture as a PNG file (album previews for the Tamagochi Editor, comparison sheets in the tests).
    public byte[] Png()=>EncodePng(Pixels,Width,Height);
    public static byte[] EncodePng(byte[] rgba,int width,int height)
    {
        using var raw=new System.IO.MemoryStream();
        using(var z=new System.IO.Compression.ZLibStream(raw,System.IO.Compression.CompressionLevel.Optimal,true))
            for(int y=0;y<height;y++){z.WriteByte(0);z.Write(rgba,y*width*4,width*4);}
        using var png=new System.IO.MemoryStream();
        png.Write(new byte[]{137,80,78,71,13,10,26,10});
        void Chunk(string type,byte[] data)
        {
            var head=System.Text.Encoding.ASCII.GetBytes(type);
            png.Write(BigEndian(data.Length));png.Write(head);png.Write(data);
            png.Write(BigEndian((int)Crc(head.Concat(data).ToArray())));
        }
        var ihdr=new byte[13];BigEndian(width).CopyTo(ihdr,0);BigEndian(height).CopyTo(ihdr,4);ihdr[8]=8;ihdr[9]=6;
        Chunk("IHDR",ihdr);Chunk("IDAT",raw.ToArray());Chunk("IEND",Array.Empty<byte>());
        return png.ToArray();
    }
    private static byte[] BigEndian(int v)=>new[]{(byte)(v>>24),(byte)(v>>16),(byte)(v>>8),(byte)v};
    private static uint[]? crcTable;
    private static uint Crc(byte[] data)
    {
        crcTable??=Enumerable.Range(0,256).Select(n=>{uint c=(uint)n;for(int k=0;k<8;k++)c=(c&1)!=0 ? 0xEDB88320u^(c>>1) : c>>1;return c;}).ToArray();
        uint crc=0xFFFFFFFFu;foreach(byte b in data)crc=crcTable[(crc^b)&0xFF]^(crc>>8);return crc^0xFFFFFFFFu;
    }
    // Several pictures side by side on one sheet (tests and reports).
    public static byte[] Sheet(IReadOnlyList<DrawingCanvas> pictures,int columns,int margin=8)
    {
        int w=pictures[0].Width,h=pictures[0].Height,rows=(pictures.Count+columns-1)/columns;
        int W=columns*w+(columns+1)*margin,H=rows*h+(rows+1)*margin;var all=new byte[W*H*4];
        for(int i=0;i<all.Length;i+=4){all[i]=226;all[i+1]=219;all[i+2]=204;all[i+3]=255;}
        for(int n=0;n<pictures.Count;n++)
        {
            int ox=margin+(n%columns)*(w+margin),oy=margin+(n/columns)*(h+margin);
            for(int y=0;y<h;y++)Array.Copy(pictures[n].Pixels,y*w*4,all,((oy+y)*W+ox)*4,w*4);
        }
        return EncodePng(all,W,H);
    }
}
