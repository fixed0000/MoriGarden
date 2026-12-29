using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// Version 3 of the drawing algorithm, after the drawings Tamagochi make in SA2 and SADX. Those are never scenes:
// one character or one thing fills the whole picture, a little crooked, coloured in strong flat crayon under a
// thick scratchy black outline, with nothing behind or under it. So there is no ground line here, no sky, no
// hills and no grass: what is not the subject stays empty.
//   1  a scribble in the colours of the thing it means;
//   2  the thing itself, wobbly, in its own colour;
//   3  the thing with a dark outline and its main details;
//   4  a confident, coloured one with all its details and a scratchy outline;
//   5  a lively one: thick rough outline, a pose, a companion or a small extra that belongs to it.
// Version 4 keeps these pages and draws the pets and the hero of G.5B on them (TamagochiDrawingModels).
// Versions 1 and 2 are untouched: older records are always drawn by their own branch.
public static partial class TamagochiDrawingComposer
{
    // The parts a version 3 picture may never have (checked by the tests): places, not things.
    public static readonly string[] SceneParts={"ground","ground line","beach line","hill","path","sky","grass tuft","far tree","sea","fence"};
    // How the picture comes out while it is drawn, as in the original: faint at first, stronger every few seconds.
    public const float RevealFirst=.16f, RevealEvery=3f, RevealEase=.7f;
    public static int RevealSteps(float seconds)=>Math.Clamp((int)MathF.Round(seconds/RevealEvery),3,10);
    // Strength (0..1) of the whole picture at time t of a drawing that takes this long.
    public static float RevealAt(float t,float seconds)
    {
        if(t<=0 || seconds<=0)return 0;
        int steps=RevealSteps(seconds);float every=seconds/steps;
        float Level(int i)=>i<=0 ? 0 : i>=steps ? 1 : RevealFirst+(1-RevealFirst)*(i-1)/(steps-1f);
        int step=Math.Min(steps,(int)(t/every));
        float k=Math.Clamp((t-step*every)/RevealEase,0,1);k=k*k*(3-2*k);
        return Level(step-1)+(Level(step)-Level(step-1))*k;
    }
    private static string PortraitStory(TamagochiDrawingRecord r)
    {
        string friend=string.IsNullOrEmpty(r.SubjectName) ? "a friend" : r.SubjectName;
        if(r.Level<=1)return "A happy scribble.";
        return r.Theme switch
        {
            TamagochiDrawingThemes.Flower=>"Flowers, as big as they feel.",TamagochiDrawingThemes.Tree=>"The fruit tree.",TamagochiDrawingThemes.Fruit=>"A favourite fruit, very big.",
            TamagochiDrawingThemes.Pond=>"A fish from the pond.",TamagochiDrawingThemes.Garden=>"Itself with a ball.",TamagochiDrawingThemes.Toy=>"The best toy.",
            TamagochiDrawingThemes.Tamagochi=>$"A portrait of {friend}.",TamagochiDrawingThemes.Player=>r.Version<4 ? "A portrait of the gardener." : GardenerStory(r) switch{"hug"=>"In the gardener's arms.","gift"=>"A fruit from the gardener.",_=>"A portrait of the gardener."},TamagochiDrawingThemes.Animal=>$"A portrait of a {friend.ToLowerInvariant()}.",
            TamagochiDrawingThemes.Imagination=>"Something it dreamed of.",TamagochiDrawingThemes.Friends=>$"Together with {friend}.",TamagochiDrawingThemes.Walk=>"Together with the gardener.",
            TamagochiDrawingThemes.Outing=>"A thing remembered from the trip.",_=>"A drawing."
        };
    }

    // Version 4: the width of every line and of all colouring, whatever is drawn and whoever draws, in page widths.
    public const float OneChalk=.0225f;

    private sealed partial class Builder
    {
        // Where a shape gets its colour: from level 3 in version 3 (a level later in the older ones).
        private bool Coloured=>level>=(r.Version>=3 ? 3 : 4);
        // While a version 3 picture is being put together its lines may leave the page: it is fitted to it at the end.
        private bool loose;
        internal void ComposePortrait()
        {
            loose=true;
            string theme=TamagochiDrawingThemes.Known(r.Theme) ? r.Theme : TamagochiDrawingThemes.Flower;
            if(level>=3){Crayon("black");_=Me;}
            if(level==1)Blob(theme);else Subject(theme);
            if(Models && Zoom() is var zoom && MathF.Abs(zoom-1)>.04f)
            {
                // The page will be fitted to its size afterwards: once more, coloured as closely as one chalk needs it then.
                chalk=OneChalk/zoom;strokes.Clear();parts.Clear();used.Clear();begins.Clear();eyes=0;rnd=Stream();
                if(level>=3){Crayon("black");_=Me;}
                if(level==1)Blob(theme);else Subject(theme);
            }
            if(rnd.Chance(.5f))
            {
                for(int i=0;i<strokes.Count;i++)strokes[i]=strokes[i] with{Points=strokes[i].Points.Select(p=>P(1-p.X,p.Y)).ToArray()};
                for(int i=0;i<parts.Count;i++)parts[i]=parts[i] with{X=1-parts[i].X-parts[i].W};
            }
            FitToPage();loose=false;
            if(Models){ByOneChalk();LivingHand();}
            else if(level>=3){InkOutlines();Scratch();}
        }

        // ---- level 1: one scribble --------------------------------------------------------------
        private void Blob(string theme)
        {
            var (a,b)=theme switch
            {
                TamagochiDrawingThemes.Flower=>("pink","green"),TamagochiDrawingThemes.Tree=>("green","brown"),TamagochiDrawingThemes.Garden=>("light-blue","red"),TamagochiDrawingThemes.Pond=>("orange","blue"),
                TamagochiDrawingThemes.Fruit=>(FruitLook(r.Subject).Crayon,"green"),TamagochiDrawingThemes.Toy=>("red","yellow"),TamagochiDrawingThemes.Player=>("teal","orange"),TamagochiDrawingThemes.Animal=>("brown","orange"),
                TamagochiDrawingThemes.Imagination=>("purple","yellow"),TamagochiDrawingThemes.Outing=>("blue","orange"),_=>("light-blue","yellow")
            };
            var one=Crayon(a);var two=Crayon(b);
            // Whoever is meant is already there in its colours.
            if(Models)(one,two)=theme switch
            {
                TamagochiDrawingThemes.Tamagochi or TamagochiDrawingThemes.Friends=>(Own(FriendLook.Body),Own(FriendLook.Iris)),TamagochiDrawingThemes.Garden=>(Own(MyLook.Body),Crayons["red"]),
                TamagochiDrawingThemes.Player or TamagochiDrawingThemes.Walk=>(Own(Gardener.Hair),Own(Gardener.Trim ?? Gardener.Jacket)),_=>(one,two)
            };
            var c=P(.5f,.5f);float s=rnd.Range(.24f,.30f);
            Loops(c,s*rnd.Range(.85f,1.1f),s*rnd.Range(.9f,1.15f),one,"scribble loops");
            Zigzag(c+P(rnd.Signed()*.03f,rnd.Signed()*.03f),s*.6f,s*.55f,one,"scribble colour",7);
            switch(rnd.Int(3))
            {
                case 0:Dot(c+P(-s*.32f,-s*.2f),.028f,two,"scribble dot");Dot(c+P(s*.32f,-s*.2f),.028f,two,"scribble dot");break;
                case 1:Wave(c+P(0,s*rnd.Range(.9f,1.2f)),s*.8f,s*.16f,two,"scribble wave",1.4f);break;
                default:for(int i=0;i<4;i++){float t=MathF.Tau*(i+.5f*rnd.Float())/4;var d=P(MathF.Cos(t)/Aspect,MathF.Sin(t));Line(c+d*(s*1.15f),c+d*(s*1.6f),two,"scribble line",rnd.Signed()*.2f,1.4f);}break;
            }
            Line(c+P(-s*.2f,-s*1.05f),c+P(s*.1f,-s*1.5f),two,"scribble line",.25f,1.4f);
        }

        // ---- levels 2–5: one subject -------------------------------------------------------------
        private void Subject(string theme)
        {
            bool rich=level>=4,lively=level>=5;
            switch(theme)
            {
                case TamagochiDrawingThemes.Flower:
                    if(level<=3){Flower(P(.5f,.5f),1.05f,"red");if(level==3)Flower(P(.74f,.62f),.7f,"pink");break;}
                    // A bunch: every flower leans its own way out of the same place.
                    Leaning(-.38f,P(.44f,.86f),()=>Flower(P(.36f,.56f),.74f,"yellow"));Leaning(.40f,P(.56f,.86f),()=>Flower(P(.64f,.56f),.74f,"pink"));Flower(P(.5f,.50f),1.0f,"red");
                    if(lively){Butterfly(P(.84f,.20f),.085f,"orange");Heart(P(.17f,.22f),.055f,"red");}
                    break;
                case TamagochiDrawingThemes.Tree:
                    Tree(P(.5f,.5f),1.08f,rich);
                    if(level<=3)for(int i=0;i<3;i++)Dot(P(.5f+rnd.Signed()*.1f,.27f+rnd.Signed()*.07f),.028f,Crayon("red"),"tree fruit");
                    if(lively){Bird(P(.82f,.17f),.07f);SmallFruit(P(.68f,.86f),.045f);Face(P(.5f,.29f),.06f);}
                    break;
                case TamagochiDrawingThemes.Fruit:
                    Tilted(rnd.Signed()*.16f,()=>Fruit(P(.5f,.52f),1.5f,r.Subject));
                    if(lively){Face(P(.5f,.54f),.075f);SmallFruit(P(.82f,.72f),.06f);}
                    break;
                case TamagochiDrawingThemes.Pond:
                    Tilted(-.10f+rnd.Signed()*.12f,()=>BigFish(P(.5f,.5f)));
                    for(int i=0;i<(rich ? 4 : level==3 ? 2 : 0);i++){float q=.018f+.009f*i;Ellipse(P(.86f+.025f*(i%2),.36f-.09f*i),q/Aspect,q,Crayon("light-blue"),"bubble");}
                    if(lively)Leaning(.2f,P(.2f,.8f),()=>SmallFish(P(.2f,.80f),.075f,"red"));
                    break;
                case TamagochiDrawingThemes.Garden:
                    // Itself, with the ball it plays with.
                    Tilted(-.10f,()=>Buddy(P(.42f,.90f),.90f,Me,"me",look:1,right:P(.62f,.62f),left:P(.24f,.52f),joy:lively));
                    Ball(P(.72f,.66f),level==2 ? .13f : .15f);
                    if(lively)Heart(P(.80f,.26f),.06f,"red");
                    break;
                case TamagochiDrawingThemes.Toy:
                    Tilted(r.Subject=="toy-car" ? -.14f : rnd.Signed()*.14f,()=>
                    {
                        if(r.Subject is "building-blocks")Toy(P(.5f,.56f),2.1f,r.Subject);
                        else if(r.Subject is "" or "beach-ball")Ball(P(.5f,.5f),.33f);
                        else if(r.Subject=="drums")Drum(P(.5f,.58f),1.1f);
                        else Toy(P(.5f,.55f),1.5f,r.Subject);
                    });
                    if(rich && r.Subject is "flute" or "drums" or "electric-guitar" or "synthesizer" or "rattle")Notes(P(.78f,.20f),2);
                    if(lively)Heart(P(.17f,.20f),.06f,"red");
                    break;
                case TamagochiDrawingThemes.Tamagochi:
                    Portrait(FriendColour(),"friend");
                    if(Models && rich)
                    {
                        Flower(P(.02f,.64f),.84f,"pink");
                        if(lively){Heart(P(.97f,.10f),.13f,"red");Star(P(.03f,.08f),.12f);Notes(P(.97f,.36f),2);Flower(P(.98f,.70f),.78f,"yellow");}
                        break;
                    }
                    if(rich)Flower(P(.16f,.70f),.46f,"pink");
                    if(lively){Heart(P(.84f,.20f),.07f,"red");Star(P(.17f,.20f),.05f);Notes(P(.86f,.62f),2);}
                    break;
                case TamagochiDrawingThemes.Player:
                    if(Models){GardenerAndMe();break;}
                    Tilted(rnd.Signed()*.07f,()=>PersonFigure(P(.5f,.54f),1.18f,"gardener",true));
                    if(lively)Flower(P(.24f,.66f),.42f,"red");
                    break;
                case TamagochiDrawingThemes.Animal:
                    Tilted(rnd.Signed()*.10f,()=>AnimalFigure(P(.46f,.60f),1.5f,r.Subject));
                    if(lively)Heart(P(.20f,.24f),.06f,"red");
                    break;
                case TamagochiDrawingThemes.Imagination:
                    switch(r.Subject)
                    {
                        case "rainbow":Dream(P(.5f,.5f),1.05f,"rainbow");if(lively)Heart(P(.5f,.72f),.07f,"red");break;
                        case "moon":Moon(P(.5f,.5f),1.35f);if(level>=3)for(int i=0;i<level-1;i++)Star(P(.70f+.09f*(i%2),.24f+.15f*i),.045f);break;
                        case "star":Dream(P(.5f,.5f),1.3f,"star");if(level>=3)Face(P(.5f,.5f),.07f);break;
                        case "cloud":PuffyCloud(P(.5f,.46f),.34f);Face(P(.5f,.5f),.075f);if(rich)for(int i=0;i<3;i++)Line(P(.38f+.12f*i,.72f),P(.36f+.12f*i,.82f),Crayon("blue"),"rain drop",0,1.2f);break;
                        default:Sun(P(.5f,.5f),2.0f);if(level is 3 or 4)Face(P(.5f,.5f),.07f);break;
                    }
                    break;
                case TamagochiDrawingThemes.Friends:Pair();break;
                case TamagochiDrawingThemes.Walk:
                    if(Models && level>=3){GardenerAndMe();break;}
                    if(level==2){PersonFigure(P(.5f,.54f),1.1f,"gardener",true);break;}
                    // Hand in hand with the gardener.
                    PersonFigure(P(.36f,.52f),1.12f,"gardener");
                    Buddy(P(.66f,.86f),.60f,Me,"me",look:-1,left:P(.50f,.62f),wave:true,joy:rich);
                    if(lively)Heart(P(.60f,.15f),.055f,"red");
                    break;
                default:
                    switch(r.Subject)
                    {
                        case "coastal-cove":
                            if(level==2)Shell(P(.5f,.55f),.30f);
                            else{Boat(P(.5f,.70f),.36f);if(lively)SmallFish(P(.22f,.90f),.06f,"orange");}
                            break;
                        case "mushroom-forest":Leaning(-.08f,P(.46f,.92f),()=>Mushroom(P(.46f,.92f),.80f));if(rich)Leaning(.16f,P(.76f,.92f),()=>Mushroom(P(.76f,.92f),.42f));if(lively)Butterfly(P(.80f,.22f),.08f,"purple");break;
                        case "block-canyon":Mesa(P(.5f,.52f));if(lively)Bird(P(.84f,.18f),.07f);break;
                        default:Stump(P(.5f,.84f),.40f);SmallFruit(P(.5f,.30f),.10f);if(lively)Butterfly(P(.80f,.24f),.08f,"orange");break;
                    }
                    break;
            }
        }
        // One Tamagochi over the whole picture, in one of a few poses.
        private void Portrait(DrawColor colour,string part)
        {
            int pose=rnd.Int(3);float tilt=pose switch{0=>-.16f,1=>.13f,_=>0}+rnd.Signed()*.05f;
            Tilted(level==2 ? tilt*.5f : tilt,()=>
            {
                switch(pose)
                {
                    case 0:Buddy(P(.5f,.92f),.92f,colour,part,look:1,right:P(.72f,.46f),left:P(.28f,.50f),joy:level>=4);break; // both arms up
                    case 1:Buddy(P(.5f,.90f),.92f,colour,part,look:-1,wave:true);break;
                    default:Buddy(P(.5f,.90f),.96f,colour,part,Doing.Sit,look:1,right:P(.60f,.72f),left:P(.40f,.72f),joy:level>=4);break;
                }
            });
        }
        // Two Tamagochi close together; what they hold or do comes from the memory.
        private void Pair()
        {
            var friend=FriendColour();string shared=Shared(r);
            if(level==2){Buddy(P(.5f,.90f),.9f,friend,"friend",wave:true);return;}
            var doing=shared=="rest" ? Doing.Sleep : Doing.Stand;float h=.72f;
            DrawPoint? right=shared is "play" or "food" ? P(.5f,.60f) : null;
            Tilted(-.08f,()=>Buddy(P(.30f,.88f),h,Me,"me",doing,look:1,right:right ?? P(.50f,.66f),joy:true),.30f);
            Tilted(.08f,()=>Buddy(P(.70f,.88f),h*.97f,friend,"friend",doing,look:-1,left:right ?? P(.50f,.66f),joy:true),.70f);
            switch(shared)
            {
                case "rest":for(int i=0;i<3;i++)Letter(P(.47f+.05f*i,.24f-.07f*i),.035f+.008f*i);break;
                case "play":Ball(P(.5f,.70f),.11f);break;
                case "food":Fruit(P(.5f,.70f),.44f,"");break;
                case "music":Notes(P(.5f,.14f),level>=4 ? 3 : 2);break;
                default:Heart(P(.5f,.17f),.075f,"red");break;
            }
        }
        private void BigFish(DrawPoint c)
        {
            var colour=Crayon("orange");var line=level>=3 ? Crayon("black") : colour;float rx=.27f,ry=.25f;
            Polygon(new[]{c+P(-rx*.85f,0),c+P(-rx*1.5f,-ry*.75f),c+P(-rx*1.3f,0),c+P(-rx*1.5f,ry*.75f)},line,"fish tail",level>=3 ? colour : null);
            if(level>=3)Polygon(new[]{c+P(-rx*.35f,-ry*.85f),c+P(rx*.05f,-ry*1.45f),c+P(rx*.40f,-ry*.80f)},line,"fish fin",Crayon("red"));
            Ellipse(c,rx,ry,line,"fish",colour);
            if(level>=4)for(int i=0;i<3;i++)Line(c+P(-rx*(.55f-.3f*i),-ry*.38f),c+P(-rx*(.55f-.3f*i),ry*.38f),Crayon("red"),"fish stripe",.30f,1.5f);
            var eye=c+P(rx*.55f,-ry*.22f);
            if(level>=4){Ellipse(eye,.045f/Aspect,.055f,line,"fish eye",Crayon("yellow"));Dot(eye,.020f,Crayon("black"),"fish eye");}else Dot(eye,.026f,Crayon("black"),"fish eye");
            if(level>=3)Line(c+P(rx*.62f,ry*.28f),c+P(rx*.92f,ry*.16f),line,"fish smile",.25f);
        }

        // ---- the page and the crayon ----------------------------------------------------------------
        private void Tilted(float angle,Action draw,float x=.5f)=>Leaning(angle,P(x,.55f),draw);
        // Everything drawn by this step, turned about a point (radians, clockwise on the page).
        private void Leaning(float angle,DrawPoint about,Action draw)
        {
            begins.Add(strokes.Count);int fromPart=parts.Count;draw();int from=begins[^1];begins.RemoveAt(begins.Count-1);
            float c=MathF.Cos(angle),s=MathF.Sin(angle);
            DrawPoint Turn(DrawPoint p){float x=(p.X-about.X)*Aspect,y=p.Y-about.Y;return P(about.X+(x*c-y*s)/Aspect,about.Y+x*s+y*c);}
            var eyeMoves=new Dictionary<int,DrawPoint>(); // eyes go along with the head and stay upright
            for(int i=from;i<strokes.Count;i++)
            {
                var line=strokes[i];
                if(line.IsEye){if(!eyeMoves.TryGetValue(line.Eye,out var move)){var m=MiddleOf(line);eyeMoves[line.Eye]=move=Turn(m)-m;}strokes[i]=line with{Points=line.Points.Select(p=>p+move).ToArray()};}
                else strokes[i]=line with{Points=line.Points.Select(Turn).ToArray()};
            }
            for(int i=fromPart;i<parts.Count;i++){var q=parts[i];var m=Turn(P(q.X+q.W/2,q.Y+q.H/2));parts[i]=q with{X=m.X-q.W/2,Y=m.Y-q.H/2};}
        }
        // ---- one piece of chalk, one hand (version 4) ------------------------------------------------
        private float chalk=OneChalk;
        // Too fine for it: a child leaves these out.
        private static readonly string[] TooFine={" thumb"," nose"," visor button"," sole"," horn turn"," trim"," shoe strap"," fringe"," lash"," strap"};
        private void ByOneChalk()
        {
            float thick=OneChalk*Aspect;var black=Crayons["black"];var done=new List<DrawStroke>();
            DrawStroke? colour=null;bool inked=false;
            for(int i=0;i<strokes.Count;i++)
            {
                var s=strokes[i];
                if(s.IsEye){done.Add(s);continue;}
                if(s.Fill)
                {
                    // What has been coloured in gets a dark outline if there is room for one, or if its colour could hardly be
                    // told from the paper; anything smaller is all colour. (What stands in front may have cut the outline.)
                    if(!ReferenceEquals(colour,s) && colour?.Part!=s.Part || i==0 || !strokes[i-1].Fill)
                    {
                        colour=s;string of=s.Part[..^" colour".Length];
                        var line=strokes.Skip(i).SkipWhile(k=>k.Fill && k.Part==s.Part).TakeWhile(k=>!k.Fill && k.Part==of).SelectMany(k=>k.Points).Concat(s.Points).ToArray();
                        float across=MathF.Min((line.Max(p=>p.X)-line.Min(p=>p.X))*Aspect,line.Max(p=>p.Y)-line.Min(p=>p.Y));
                        bool pale=.3f*s.Color.R+.59f*s.Color.G+.11f*s.Color.B>222,person=of.StartsWith("gardener");
                        inked=level>=3 && across>thick*1.5f && (pale || of is not ("petal" or "leaf" or "flower centre" or "heart" or "little star" or "butterfly wing") && !of.EndsWith(" light")
                            && across>thick*(person ? 4.5f : of.EndsWith(" foot") || of.EndsWith(" paw") || of.EndsWith(" crest") ? 2.5f : 3.4f) && !(person && (of.EndsWith(" hair") || of.EndsWith(" head") || of.EndsWith(" arm") || of.EndsWith(" sleeve"))));
                    }
                    done.Add(s with{Width=OneChalk});continue;
                }
                if(TooFine.Any(name=>s.Part.EndsWith(name)))continue;
                float w=(s.Points.Max(p=>p.X)-s.Points.Min(p=>p.X))*Aspect,h=s.Points.Max(p=>p.Y)-s.Points.Min(p=>p.Y);
                bool shape=colour!=null && s.Part==colour.Part[..^" colour".Length];var color=s.Color;
                if(shape && level>=3)color=!inked ? colour!.Color : s.Part is "gardener arm" or "gardener sleeve" ? Shade(colour!.Color,.70f) : black;
                else if(MathF.Max(w,h)<thick*.6f && s.Part is not ("happy face" or "note") && !s.Part.Contains("dot") && !s.Part.Contains("eye"))continue; // a crumb
                done.Add(s with{Color=color,Width=s.Part.EndsWith(" cheek") ? s.Width : OneChalk});
                // A lively hand goes over a stretch of a long outline once more, beside the first line.
                if(shape && level>=4 && color==black && s.Length>.45f)
                {
                    float from=rnd.Range(0,.6f),to=from+rnd.Range(.22f,.38f);int n=Math.Max(4,(int)(s.Length*(to-from)/.02f));
                    var way=P(rnd.Signed(),rnd.Signed())*.006f;
                    done.Add(s with{Points=Hand(Enumerable.Range(0,n+1).Select(k=>s.At(from+(to-from)*k/n)+way).ToArray()).Select(Clamp).ToArray(),Color=black,Width=OneChalk,Part=s.Part+" again"});
                }
            }
            strokes.Clear();strokes.AddRange(done);
        }
        // Nothing drawn by hand is a circle or a straight edge: the whole page is pulled a little this way and that, in long
        // waves and in short ones. Colour, outline and what stands beside them go together.
        private void LivingHand()
        {
            var own=new DrawRandom(r.Seed,"living hand");float Phase()=>own.Range(0,6.28f);
            float strong=level switch{1=>.010f,2=>.019f,3=>.017f,4=>.014f,_=>.012f};
            var waves=Enumerable.Range(0,2).Select(_=>new[]{(own.Range(9,13),Phase(),.60f),(own.Range(17,23),Phase(),.36f),(own.Range(31,41),Phase(),.17f)}.Select(k=>(k,Turn:own.Range(-1.1f,1.1f))).ToArray()).ToArray();
            float Pull(int axis,DrawPoint p){float sum=0;foreach(var ((f,phase,share),turn) in waves[axis])sum+=share*MathF.Sin(((axis==0 ? p.Y : p.X*Aspect)+(axis==0 ? p.X*Aspect : p.Y)*turn)*f+phase);return sum*strong;}
            DrawPoint Move(DrawPoint p)=>p+P(Pull(0,p)/Aspect,Pull(1,p));
            var eyeMoves=new Dictionary<int,DrawPoint>();
            for(int i=0;i<strokes.Count;i++)
            {
                var s=strokes[i];
                if(s.IsEye){if(!eyeMoves.TryGetValue(s.Eye,out var move)){var m=MiddleOf(s);eyeMoves[s.Eye]=move=Move(m)-m;}strokes[i]=s with{Points=s.Points.Select(p=>p+move).ToArray()};continue;}
                strokes[i]=s with{Points=Densify(s.Points,.015f).Select(p=>Clamp(Move(p))).ToArray()};
            }
        }
        // The subject fills the page at every level: scaled as a whole (never stretched) and centred.
        private (float Zoom,DrawPoint Middle) Fitting()
        {
            var all=strokes.SelectMany(k=>k.Points).ToArray();if(all.Length==0)return (1,P(.5f,.5f));
            float l=all.Min(p=>p.X),e=all.Max(p=>p.X),t=all.Min(p=>p.Y),b=all.Max(p=>p.Y);
            float margin=.055f+hand.Width*.6f,k=MathF.Min((1-2*margin)/MathF.Max(.05f,e-l),(1-2*margin)/MathF.Max(.05f,b-t));
            return (Math.Clamp(k,.5f,1.6f),P((l+e)/2,(t+b)/2));
        }
        private float Zoom()=>Fitting().Zoom;
        private void FitToPage()
        {
            if(strokes.Count==0)return;
            var (k,middle)=Fitting();
            DrawPoint Fit(DrawPoint p)=>P(.5f+(p.X-middle.X)*k,.5f+(p.Y-middle.Y)*k);
            for(int i=0;i<strokes.Count;i++)strokes[i]=strokes[i] with{Points=strokes[i].Points.Select(Fit).ToArray(),Width=strokes[i].Width*(strokes[i].Fill ? MathF.Max(1,k)*1.12f : 1)};
            for(int i=0;i<parts.Count;i++){var q=parts[i];var at=Fit(P(q.X,q.Y));parts[i]=q with{X=at.X,Y=at.Y,W=q.W*k,H=q.H*k};}
        }
        // The original's look: whatever has been coloured in gets a dark outline (small things keep their own colour).
        private void InkOutlines()
        {
            var black=Crayons["black"];
            for(int i=1;i<strokes.Count;i++)
            {
                var s=strokes[i];
                if(s.Fill || s.IsEye || !strokes[i-1].Fill || strokes[i-1].Part!=s.Part+" colour")continue;
                // A flower's petals and leaves and a heart go together: all of them inked, a little finer, or none.
                if(s.Part is "petal" or "leaf" or "flower centre" or "heart"){if(level>=4)strokes[i]=s with{Color=black,Width=s.Width*.62f};}
                else if(s.Length>(level==3 ? .75f : .34f))strokes[i]=s with{Color=black};
            }
        }
        // Colouring of any shape, also one with hollows (a crescent, a star): every part between two edges by itself.
        private void FillEveryPart(IReadOnlyList<DrawPoint> polygon,DrawColor color,string part)
        {
            float overflow=hand.Overflow*.55f;var c=P(polygon.Average(p=>p.X),polygon.Average(p=>p.Y));
            var poly=polygon.Select(p=>c+(p-c)*(1+overflow*3)).ToArray();
            float angle=rnd.Range(.5f,1.1f)*(rnd.Chance(.5f) ? 1 : -1),ca=MathF.Cos(angle),sa=MathF.Sin(angle);
            var local=poly.Select(p=>{float x=(p.X-c.X)*Aspect,y=p.Y-c.Y;return P(x*ca-y*sa,x*sa+y*ca);}).ToArray();
            DrawPoint Back(DrawPoint p)=>Clamp(P(c.X+(p.X*ca+p.Y*sa)/Aspect,c.Y-p.X*sa+p.Y*ca));
            float top=local.Min(p=>p.Y),bottom=local.Max(p=>p.Y);
            foreach(var path in Rows(hand.Width*1.3f/MathF.Max(.55f,hand.Coverage),rnd))if(!Models)strokes.Add(new(path.Select(Back).ToArray(),color,hand.Width*1.6f,true,part+" colour"));
            // With the one chalk there is: rows as close as it is wide, with a gap here and there.
            if(Models)foreach(var path in Rows(chalk*Aspect*.95f/MathF.Max(.72f,hand.Coverage),new DrawRandom(r.Seed*31+strokes.Count,part)))strokes.Add(new(path.Select(Back).ToArray(),color,hand.Width*1.6f,true,part+" colour"));
            List<List<DrawPoint>> Rows(float spacing,DrawRandom rnd)
            {
            var open=new List<List<DrawPoint>>();var ready=new List<List<DrawPoint>>();
            void Close(){ready.AddRange(open.Where(k=>k.Count>1));open.Clear();}
            for(float y=top+spacing*.4f;y<bottom;y+=spacing*rnd.Range(.88f,1.15f))
            {
                if(!rnd.Chance(hand.Coverage+.25f))continue; // a beginner leaves stripes uncoloured
                var xs=new List<float>();
                for(int i=0;i<local.Length;i++)
                {
                    var a=local[i];var b=local[(i+1)%local.Length];
                    if(a.Y<=y && b.Y>y || b.Y<=y && a.Y>y)xs.Add(a.X+(y-a.Y)/(b.Y-a.Y)*(b.X-a.X));
                }
                xs.Sort();
                if(xs.Count/2!=open.Count){Close();for(int i=0;i+1<xs.Count;i+=2)open.Add(new());}
                for(int i=0;i+1<xs.Count;i+=2)
                {
                    if(xs[i+1]-xs[i]<spacing*.25f)continue;
                    var path=open[i/2];bool right=path.Count%4==0;
                    path.Add(P(right ? xs[i] : xs[i+1],y));path.Add(P(right ? xs[i+1] : xs[i],y));
                }
            }
            Close();return ready;
            }
        }
        private void Drum(DrawPoint c,float s)
        {
            var red=Crayon("red");float w=s*.30f/Aspect,h=s*.24f;var line=level>=3 ? Crayon("black") : red;
            var side=new List<DrawPoint>{c+P(-w,-h),c+P(-w,h)};for(int i=1;i<8;i++){float a=MathF.PI-MathF.PI*i/8;side.Add(c+P(MathF.Cos(a)*w,h+MathF.Sin(a)*h*.30f));}side.Add(c+P(w,h));side.Add(c+P(w,-h));
            Polygon(side,line,"drum",red);
            if(level>=4)for(int i=0;i<4;i++)Line(c+P(w*(-.95f+.5f*i),-h*.6f+(i%2)*h*1.35f),c+P(w*(-.45f+.5f*i),h*.75f-(i%2)*h*1.35f),Crayon("yellow"),"drum cord",0,1.2f);
            Ellipse(c+P(0,-h),w,h*.36f,line,"drum top",Crayon("yellow"));
            foreach(float x in new[]{-1f,1f}){Line(c+P(x*w*.25f,-h*1.05f),c+P(x*w*.85f,-h*2.0f),Crayon("brown"),"drumstick",0,1.5f);Dot(c+P(x*w*.25f,-h*1.05f),.018f,Crayon("brown"),"drumstick");}
        }
        private void PuffyCloud(DrawPoint c,float s)
        {
            var pts=new List<DrawPoint>();for(int i=0;i<48;i++){float a=MathF.Tau*i/48,bump=1+.20f*MathF.Abs(MathF.Sin(a*3));pts.Add(c+P(MathF.Cos(a)*s*bump/Aspect,MathF.Sin(a)*s*.58f*bump));}
            Polygon(pts,Crayon(level>=3 ? "black" : "blue"),"cloud",level>=3 ? Crayon("light-blue") : null);
        }
        private void Mesa(DrawPoint c)
        {
            Polygon(new[]{c+P(-.34f,.36f),c+P(-.31f,-.04f),c+P(-.14f,-.06f),c+P(-.12f,-.36f),c+P(.19f,-.34f),c+P(.20f,.06f),c+P(.33f,.08f),c+P(.35f,.36f)},Crayon(level>=3 ? "black" : "brown"),"cliff",Crayon("orange"));
            if(level>=3)for(int i=0;i<3;i++)Line(c+P(-.09f,-.20f+.17f*i),c+P(.16f,-.19f+.17f*i),Crayon("brown"),"cliff layer",.08f,1.4f);
        }
        // The scratchy outline: the hand goes over the long dark lines once more, not quite in the same place, and
        // flicks out of them here and there.
        private void Scratch()
        {
            var black=Crayons["black"];var done=new List<DrawStroke>();
            foreach(var s in strokes)
            {
                bool outline=!s.Fill && !s.IsEye && s.Color==black && s.Length>.22f && s.Part is not ("petal" or "leaf" or "flower centre" or "heart");
                done.Add(outline ? s with{Width=s.Width*(level>=5 ? 1.35f : 1.2f)} : s);
                if(!outline || level<4)continue;
                var way=P(rnd.Signed(),rnd.Signed())*(level>=5 ? .009f : .006f);
                done.Add(s with{Points=Hand(s.Points.Select(p=>p+way).ToArray(),1.6f).Select(Clamp).ToArray(),Width=s.Width*.8f,Part=s.Part+" again"});
                int flicks=(int)(s.Length*(level>=5 ? 9 : 5));
                for(int i=0;i<flicks;i++)
                {
                    float k=(i+rnd.Float())/flicks;var a=s.At(k);var d=s.At(Math.Min(1,k+.02f))-a;float n=d.Length;if(n<1e-4f)continue;
                    var along=d*(1/n);var side=P(-along.Y,along.X)*(rnd.Chance(.75f) ? 1 : -1);
                    float reach=rnd.Range(.014f,.034f);
                    done.Add(new(new[]{Clamp(a),Clamp(a+(along*.75f+side*.65f)*reach)},s.Color,s.Width*.6f,false,s.Part+" flick"));
                }
            }
            strokes.Clear();strokes.AddRange(done);
        }
        // What the hand is seen to do: the main lines at an unhurried pace first, then colouring to and fro until
        // the time is up. The picture itself comes out by the steps of RevealAt, so not every line is acted.
        private List<DrawStroke> Act(float seconds)
        {
            var lines=strokes.Where(s=>!s.Fill && !s.IsEye && s.Length>.12f && !s.Part.EndsWith(" again")).ToList();
            var keep=lines.OrderByDescending(s=>s.Length).ToList();
            var chosen=new HashSet<DrawStroke>(ReferenceEqualityComparer.Instance);float room=seconds*.6f,used=.35f;
            float pace=.13f+.02f*level,pause=.32f;
            foreach(var s in keep){float need=s.Length/pace+pause;if(chosen.Count>0 && used+need>room)continue;chosen.Add(s);used+=need;}
            var acted=lines.Where(chosen.Contains).Select(s=>s with{Points=s.Points}).ToList();
            var rubs=strokes.Where(s=>s.Fill && s.Length>.15f).OrderByDescending(s=>s.Length).ToList();
            if(rubs.Count==0)rubs=keep.Take(2).ToList();
            float t=.35f;
            foreach(var s in acted){s.Seconds=MathF.Min(s.Length/pace,seconds*.9f);s.Start=t;t+=s.Seconds+pause;}
            float last=seconds-.25f;
            for(int i=0;t<last-.4f && i<200;i++)
            {
                var s=rubs[i%rubs.Count];s=s with{Points=s.Points,Fill=true};
                float need=MathF.Min(s.Length/(pace*2.2f),MathF.Min(2.6f,last-t));
                // Only as much of the colouring as fits: cut, so the hand never races.
                float fit=need*pace*2.2f/MathF.Max(.01f,s.Length);
                if(fit<.999f){int n=Math.Max(2,(int)(s.Points.Length*fit));s=s with{Points=s.Points.Take(n).ToArray()};s=new(s.Points,s.Color,s.Width,true,s.Part);need=MathF.Min(need,MathF.Max(.3f,s.Length/(pace*2.2f)));}
                s.Start=t;need=MathF.Max(need,s.Length/.7f);if(t+need>seconds)break;
                s.Seconds=need;acted.Add(s);t+=need+pause;
            }
            return acted;
        }
    }
}
