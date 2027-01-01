using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.5A: version 2 of the drawing algorithm. Version 1 put one thing somewhere on the page and, at the top
// levels, coloured the sky and the grass behind it. Version 2 tells a small story and fills the picture with
// it: what the Tamagochi thought of (its preference, its friend, its memory: the record's theme, subject and
// memory) decides who is in the picture and what they are doing. There is no flat background at all, so the
// same picture works on paper and straight on the ground.
//   1  scribbles, loops, zigzags and blobs of two crayons all over the drawing;
//   2  one big recognisable thing with a few simple marks around it;
//   3  a simple scene: a Tamagochi and the thing it is about, on a line of ground, under a sun;
//   4  the scene with its surroundings and somebody doing something with something;
//   5  the whole story: several characters, a place with a near and a far side, small things to find.
// The hand (steadiness, closing errors, proportions) is version 1's, so it stays a child's drawing.
// Version 1 is untouched: an old record is always drawn by its own branch.
public static partial class TamagochiDrawingComposer
{
    private enum Doing { Stand,Sit,Swim,Sleep }
    // Longer pictures take longer to draw (version 1 keeps its own times).
    public static (float Min,float Max) Duration(int level,int version)=>version!=2 ? Duration(level) :
        Math.Clamp(level,1,5) switch{1=>(8f,12f),2=>(12f,17f),3=>(17f,25f),4=>(25f,35f),_=>(34f,46f)};
    // The story of a picture in words (the album and the editor); version 1 pictures have none.
    public static string Story(TamagochiDrawingRecord r)
    {
        if(r.Version<2)return "";
        if(r.Version>=3)return PortraitStory(r);
        string friend=string.IsNullOrEmpty(r.SubjectName) ? "a friend" : r.SubjectName,me=string.IsNullOrEmpty(r.AuthorName) ? "The artist" : r.AuthorName;
        if(r.Level<=1)return "Happy scribbles all over.";
        if(r.Level==2)return "One big thing, drawn with love.";
        return r.Theme switch
        {
            TamagochiDrawingThemes.Flower=>$"{me} looks at the flowers.",TamagochiDrawingThemes.Tree=>$"{me} sits under a tree and eats a fruit.",
            TamagochiDrawingThemes.Fruit=>$"{me} and a very big favourite fruit.",TamagochiDrawingThemes.Pond=>$"{me} swims in the pond with the fish.",
            TamagochiDrawingThemes.Garden=>"friends play together in the garden.",TamagochiDrawingThemes.Toy=>$"{me} plays with the {(string.IsNullOrEmpty(r.SubjectName) ? "toy" : r.SubjectName.ToLowerInvariant())}.",
            TamagochiDrawingThemes.Tamagochi=>$"{me} and {friend} go for a walk.",TamagochiDrawingThemes.Player=>$"The gardener spends time with {me}.",
            TamagochiDrawingThemes.Animal=>$"{me} meets a {friend.ToLowerInvariant()}.",TamagochiDrawingThemes.Imagination=>$"{me} dreams.",
            TamagochiDrawingThemes.Friends=>Shared(r) switch{"rest"=>$"{me} and {friend} rest together.","play"=>$"{me} and {friend} play ball.","music"=>$"{me} and {friend} make music.","food"=>$"{me} and {friend} share a fruit.",_=>$"{me} and {friend} are friends."},
            TamagochiDrawingThemes.Walk=>$"{me} walks with the gardener.",TamagochiDrawingThemes.Outing=>$"{me} remembers the trip.",_=>""
        };
    }
    // What the two did together, from the memory the drawing came from.
    private static string Shared(TamagochiDrawingRecord r)
    {
        string m=(r.Memory+" "+r.MemoryText).ToLowerInvariant();
        bool Has(params string[] words)=>words.Any(m.Contains);
        return Has("rest","nap","sleep") ? "rest" : Has("ball","play","toy","game","race","sport") ? "play" : Has("music","song","sang","sing","concert") ? "music" : Has("fruit","food","meal","ate ","eat") ? "food" : "together";
    }

    private sealed partial class Builder
    {
        private static readonly int[] StoryBudget={0,2,5,7,10,12};
        private DrawColor Ink=>Crayon(level>=3 ? "black" : used.Count>0 ? used[0] : "black");
        private DrawColor Me=>string.IsNullOrEmpty(r.AuthorTint) ? Crayon(level==1 ? "blue" : "light-blue") : Near(r.AuthorTint);
        private DrawColor Near(string hex)
        {
            var tint=DrawColor.Hex(hex);
            return Crayon(Crayons.Keys.Where(k=>k is not "sky" and not "grass" and not "black" and not "grey").OrderBy(k=>Distance(Crayons[k],tint)).First());
        }
        private DrawColor FriendColour()
        {
            var c=string.IsNullOrEmpty(r.Tint) ? Crayon("yellow") : Near(r.Tint);
            if(level<3)return c;
            return c==Me ? Crayon(c==Crayons["yellow"] ? "orange" : "yellow") : c;
        }
        private DrawColor Another(params DrawColor[] taken)
        {
            foreach(var name in new[]{"pink","orange","purple","yellow","green"}){var c=Crayon(name);if(!taken.Contains(c))return c;}
            return Crayon("pink");
        }
        private static DrawPoint P(float x,float y)=>new(x,y);

        internal void ComposeStory()
        {
            string theme=TamagochiDrawingThemes.Known(r.Theme) ? r.Theme : TamagochiDrawingThemes.Flower;
            // The crayons it cannot do without are taken out of the box first: outlines, itself, the grass.
            if(level>=3){Crayon("black");_=Me;Crayon("green");Crayon("yellow");}
            if(level==1)Scribbles(theme);
            else if(level==2)OneThing(theme);
            else Scene(theme);
            // The same story the other way round for every other drawing.
            if(rnd.Chance(.5f))
            {
                for(int i=0;i<strokes.Count;i++)strokes[i]=strokes[i] with{Points=strokes[i].Points.Select(p=>P(1-p.X,p.Y)).ToArray()};
                for(int i=0;i<parts.Count;i++)parts[i]=parts[i] with{X=1-parts[i].X-parts[i].W};
            }
        }

        // ---- level 1: scribbles all over ------------------------------------------------------
        private void Scribbles(string theme)
        {
            var (a,b)=theme switch
            {
                TamagochiDrawingThemes.Flower=>("pink","green"),TamagochiDrawingThemes.Tree=>("green","brown"),TamagochiDrawingThemes.Garden=>("green","red"),TamagochiDrawingThemes.Pond=>("blue","light-blue"),
                TamagochiDrawingThemes.Fruit=>(FruitLook(r.Subject).Crayon,"green"),TamagochiDrawingThemes.Toy=>("red","yellow"),TamagochiDrawingThemes.Player=>("teal","orange"),TamagochiDrawingThemes.Animal=>("brown","orange"),
                TamagochiDrawingThemes.Imagination=>("purple","yellow"),TamagochiDrawingThemes.Outing=>("blue","orange"),_=>("light-blue","yellow")
            };
            var one=Crayon(a);var two=Crayon(b);
            // The thing it means, big, somewhere in the middle: a round scribble with a hint of what it is.
            var c=P(rnd.Range(.42f,.58f),rnd.Range(.42f,.58f));float size=rnd.Range(.19f,.25f);
            if(theme is TamagochiDrawingThemes.Pond or TamagochiDrawingThemes.Outing)Loops(c,size*1.5f,size*.7f,one,"scribble water");
            else if(theme==TamagochiDrawingThemes.Tree){Loops(c+P(0,-.08f),size,size*.8f,one,"scribble crown");Line(c+P(0,.08f),c+P(.02f,.34f),two,"scribble trunk",.1f,1.8f);}
            else
            {
                Ellipse(c,size/Aspect*1.1f,size,one,"scribble shape");Zigzag(c,size*.62f/Aspect,size*.55f,one,"scribble colour");
                if(theme is TamagochiDrawingThemes.Flower or TamagochiDrawingThemes.Imagination)
                    for(int i=0;i<5;i++){float t=MathF.Tau*i/5+rnd.Signed()*.4f;var d=P(MathF.Cos(t)/Aspect,MathF.Sin(t));Line(c+d*(size*1.12f),c+d*(size*1.65f),two,"scribble ray",rnd.Signed()*.2f,1.2f);}
                else if(theme is TamagochiDrawingThemes.Tamagochi or TamagochiDrawingThemes.Friends or TamagochiDrawingThemes.Walk or TamagochiDrawingThemes.Player or TamagochiDrawingThemes.Animal)
                {Dot(c+P(-size*.3f,-size*.2f),.022f,two,"scribble eye");Dot(c+P(size*.3f,-size*.2f),.022f,two,"scribble eye");}
                else Line(c+P(0,-size),c+P(.04f,-size*1.5f),two,"scribble stem",.2f,1.4f);
            }
            // Marks in every corner and between: loops, zigzags, waves, blobs, crosses.
            var spots=new List<DrawPoint>{P(.14f,.18f),P(.86f,.17f),P(.15f,.82f),P(.85f,.83f),P(.5f,.10f),P(.5f,.91f),P(.10f,.5f),P(.90f,.5f)};
            int count=6+rnd.Int(2),kind=rnd.Int(5);
            for(int i=0;i<count;i++)
            {
                var at=spots[i]+P(rnd.Signed()*.035f,rnd.Signed()*.04f);var colour=rnd.Chance(.5f) ? one : two;float s=rnd.Range(.10f,.15f);
                switch((kind+i)%5)
                {
                    case 0:Loops(at,s*.95f,s*.75f,colour,"scribble loops");break;
                    case 1:Zigzag(at,s*.85f,s*.8f,colour,"scribble zigzag");break;
                    case 2:Wave(at,s*1.2f,s*.32f,colour,"scribble wave");break;
                    case 3:Ellipse(at,s*.72f,s*.85f,colour,"scribble circle");Dot(at,.03f,colour,"scribble dot");break;
                    default:Line(at+P(-s*.7f,-s*.6f),at+P(s*.7f,s*.6f),colour,"scribble line",.2f,1.3f);Line(at+P(s*.6f,-s*.7f),at+P(-s*.7f,s*.5f),colour,"scribble line",-.2f,1.3f);break;
                }
            }
        }
        private void Loops(DrawPoint c,float rx,float ry,DrawColor colour,string part)
        {
            var pts=new List<DrawPoint>();int turns=3;float a0=rnd.Range(0,6.28f);
            for(int i=0;i<=turns*18;i++){float k=i/(turns*18f),a=a0+k*turns*MathF.Tau;pts.Add(c+P(MathF.Cos(a)*rx*(.35f+.65f*k),MathF.Sin(a)*ry*(.35f+.65f*k)));}
            Stroke(pts,colour,part,1.1f);Part(part,c,rx*2,ry*2);
        }
        private void Zigzag(DrawPoint c,float w,float h,DrawColor colour,string part,int turns=6)
        {
            var pts=new List<DrawPoint>();
            for(int i=0;i<=turns;i++)pts.Add(c+P(w*(-1+2f*i/turns),(i%2==0 ? -1 : 1)*h*rnd.Range(.75f,1)));
            Stroke(pts,colour,part,1.3f);Part(part,c,w*2,h*2);
        }
        private void Wave(DrawPoint c,float w,float h,DrawColor colour,string part,float width=1.2f)
        {
            var pts=new List<DrawPoint>();float phase=rnd.Range(0,6);
            for(int i=0;i<=16;i++)pts.Add(c+P(w*(-1+2f*i/16),MathF.Sin(i*1.15f+phase)*h));
            Stroke(pts,colour,part,width);Part(part,c,w*2,h*2);
        }

        // ---- level 2: one big thing ----------------------------------------------------------
        private void OneThing(string theme)
        {
            float x=rnd.Range(.47f,.53f);bool ground=true;
            switch(theme)
            {
                case TamagochiDrawingThemes.Flower:Flower(P(x,.53f),rnd.Range(.98f,1.08f),new[]{"red","pink","purple","orange"}[rnd.Int(4)]);break;
                case TamagochiDrawingThemes.Tree:case TamagochiDrawingThemes.Garden:Tree(P(x,.47f),rnd.Range(.92f,1),false);for(int i=0;i<3;i++)Dot(P(x+rnd.Signed()*.11f,.26f+rnd.Signed()*.07f),.024f,Crayon("red"),"tree fruit");break;
                case TamagochiDrawingThemes.Fruit:Fruit(P(x,.53f),rnd.Range(1.18f,1.3f),r.Subject);break;
                case TamagochiDrawingThemes.Pond:Pond(P(x,.6f),rnd.Range(1.18f,1.28f));SmallFish(P(x-.12f,.6f),.09f,"orange");SmallFish(P(x+.12f,.65f),.08f,"orange");ground=false;break;
                case TamagochiDrawingThemes.Toy:Toy(P(x,.55f),rnd.Range(1.1f,1.25f)*(r.Subject=="building-blocks" ? 1.55f : 1),r.Subject);break;
                case TamagochiDrawingThemes.Player:PersonFigure(P(x,.56f),rnd.Range(1.02f,1.1f),"gardener",true);break;
                case TamagochiDrawingThemes.Animal:AnimalFigure(P(x-.03f,.62f),rnd.Range(1.12f,1.22f),r.Subject);break;
                case TamagochiDrawingThemes.Imagination:Dream(P(x,.5f),rnd.Range(1.05f,1.15f),r.Subject);ground=false;break;
                case TamagochiDrawingThemes.Outing when r.Subject=="coastal-cove":Palm(P(x,.86f),.72f);Wave(P(.5f,.92f),.44f,.018f,Crayon("blue"),"wave");ground=false;break;
                case TamagochiDrawingThemes.Outing when r.Subject=="mushroom-forest":Mushroom(P(x,.86f),.7f);break;
                case TamagochiDrawingThemes.Outing:Hill(P(x,.86f),.36f,.55f,"green");break;
                default:Buddy(P(x,.88f),rnd.Range(.74f,.8f),theme==TamagochiDrawingThemes.Walk ? Me : FriendColour(),"tamagochi",wave:true);break;
            }
            var points=strokes.SelectMany(k=>k.Points).ToArray();float l=points.Min(p=>p.X),e=points.Max(p=>p.X),t=points.Min(p=>p.Y),b=points.Max(p=>p.Y);
            Part("main thing",P((l+e)/2,(t+b)/2),e-l,b-t);
            // A few simple marks where there is room: ground, sun, a flower, a cloud, a heart.
            if(ground)Stroke(new[]{P(.05f,.89f),P(.3f,.9f),P(.6f,.885f),P(.95f,.9f)},Crayon("green"),"ground line");
            if(theme!=TamagochiDrawingThemes.Imagination || r.Subject is not "sun")Sun(P(.13f,.15f),.72f);
            var small=new Action[]
            {
                ()=>Heart(P(.86f,.2f),.075f,"red"),()=>Flower(P(.86f,.77f),.36f,"red"),()=>Cloud(P(.84f,.15f),.78f),
                ()=>{for(int i=0;i<4;i++)Dot(P(.1f+.05f*i,.62f+(i%2)*.07f),.018f,Crayon("red"),"dots");}
            };
            int first=rnd.Int(small.Length);small[first]();small[(first+(rnd.Chance(.5f) ? 1 : 3))%small.Length](); // neighbours in the list never share a corner
            for(int i=0;i<3;i++){var at=P(.1f+rnd.Range(0,.12f)+(i==2 ? .68f : 0),.9f);Tuft(at,.055f);}
        }

        // ---- levels 3–5: scenes ----------------------------------------------------------------
        private float g;              // the ground line
        private float Foot(float depth=.5f)=>g+(.96f-g)*(level==3 ? .28f : .62f)*depth*2*.5f+.02f;
        private float Tall=>level switch{3=>.60f,4=>.47f,_=>.41f};
        private void Scene(string theme)
        {
            g=level switch{3=>.80f,4=>.73f,_=>.67f}+rnd.Signed()*.012f;
            bool sea=theme==TamagochiDrawingThemes.Outing && r.Subject=="coastal-cove";
            bool sky=theme!=TamagochiDrawingThemes.Imagination;
            Backdrop(theme,sky,sea);
            switch(theme)
            {
                case TamagochiDrawingThemes.Flower:Flowers();break;
                case TamagochiDrawingThemes.Tree:UnderTree();break;
                case TamagochiDrawingThemes.Fruit:BigFruit();break;
                case TamagochiDrawingThemes.Pond:Swim();break;
                case TamagochiDrawingThemes.Garden:GardenGames();break;
                case TamagochiDrawingThemes.Toy:PlayWith(r.Subject,FriendColour());break;
                case TamagochiDrawingThemes.Tamagochi:Stroll();break;
                case TamagochiDrawingThemes.Player:WithGardener();break;
                case TamagochiDrawingThemes.Animal:MeetAnimal();break;
                case TamagochiDrawingThemes.Imagination:Dreaming();break;
                case TamagochiDrawingThemes.Friends:Together();break;
                case TamagochiDrawingThemes.Walk:WalkWithGardener();break;
                default:Trip();break;
            }
            Foreground(theme,sea);
        }
        // The far side: hills, distant trees, the sun and clouds. Lines and small things, never a coloured band.
        private void Backdrop(string theme,bool sky,bool sea)
        {
            if(!sea)
            {
                if(level>=5)Hill(P(.27f,g),.25f,.17f,"dark-green",false);
                Hill(P(level==3 ? .66f : .74f,g),level==3 ? .33f : .27f,.13f,"dark-green",false);
                var line=new List<DrawPoint>();float phase=rnd.Range(0,3);
                for(int i=0;i<=12;i++)line.Add(P(.02f+.96f*i/12,g+MathF.Sin(i*.8f+phase)*.010f));
                Stroke(line,Crayon("green"),"ground line",level>=4 ? 1.5f : 1.2f);Part("ground",P(.5f,(g+1)/2),1,1-g);
            }
            if(!sky)return;
            bool night=theme==TamagochiDrawingThemes.Friends && Shared(r)=="rest";
            if(night){Moon(P(.12f,.16f),.36f);for(int i=0;i<(level>=5 ? 7 : 4);i++)Star(P(.26f+i*.1f,.07f+rnd.Float()*.1f),.026f);}
            else{Sun(P(.11f,.14f),level==3 ? .62f : .54f);Cloud(P(.43f+rnd.Signed()*.04f,.10f),level==3 ? .72f : .62f);if(level>=4)Cloud(P(.80f+rnd.Signed()*.03f,.12f),.7f);}
            if(level>=5){Bird(P(.27f,.17f),.05f);Bird(P(.62f,.14f),.045f);Bird(P(.66f,.2f),.035f);}
        }
        // The near side: grass, stones and flowers along the lower edge, in front of everything.
        private void Foreground(string theme,bool sea)
        {
            if(sea)return;
            int tufts=level switch{3=>5,4=>8,_=>11};
            for(int i=0;i<tufts;i++)
            {
                float x=.05f+.9f*(i+.5f*rnd.Float())/tufts;
                if(theme==TamagochiDrawingThemes.Pond && x is >.16f and <.86f)continue; // no grass on the water
                Tuft(P(x,level==3 ? rnd.Range(.89f,.95f) : rnd.Range(.91f,.97f)),level==3 ? .055f : .05f);
            }
            if(level==3){Flower(P(.95f,.80f),.38f,"red");return;}
            Flower(P(.055f,.845f),.33f,"red");
            if(level>=5)
            {
                Flower(P(.945f,.83f),.36f,"pink");Flower(P(.875f,.88f),.24f,"yellow");Mushroom(P(.14f,.965f),.10f);
                Stone(P(.74f,.955f),.035f);Stone(P(.79f,.965f),.024f);
                if(theme is not (TamagochiDrawingThemes.Pond or TamagochiDrawingThemes.Imagination))Butterfly(P(rnd.Range(.46f,.54f),rnd.Range(.27f,.32f)),.05f,"purple");
            }
            else Stone(P(.93f,.93f),.03f);
        }

        // The stories. The main ones stand big in the middle; what they do joins them.
        private void Flowers()
        {
            float f=Foot(.5f),h=Tall;
            float s=level==3 ? .78f : .62f;var at=P(.60f,f-.36f*s);
            Flower(at,s,"pink");Flower(P(.75f,f-.32f*s*.85f),s*.85f,level>=4 ? "yellow" : "red");
            if(level>=4)Flower(P(.86f,f-.3f*s*.62f),s*.62f,"red");
            Buddy(P(.32f,f),h*1.05f,Me,"me",look:1,right:P(.49f,f-h*.45f),joy:level>=5);
            if(level>=4)Butterfly(P(.68f,at.Y-.33f*s),.055f,"orange");
            if(level>=5)Buddy(P(.155f,f-.05f),h*.72f,FriendColour(),"friend",look:1,right:P(.225f,f-h*.42f),holds:"flower");
        }
        private void UnderTree()
        {
            float f=Foot(.5f),h=Tall;
            float s=level==3 ? .94f : .90f;Tree(P(.70f,f-.03f-.45f*s),s);
            if(level==3)for(int i=0;i<3;i++)Dot(P(.63f+.07f*i,f-.03f-.78f*s+(i%2)*.06f),.02f,Crayon("red"),"tree fruit");
            Buddy(P(.42f,f+.02f),h,Me,"me",Doing.Sit,look:1,right:P(.475f,f-h*.40f),left:P(.44f,f-h*.40f),joy:true,holds:"fruit");
            SmallFruit(P(.57f,f+.02f),.035f);SmallFruit(P(.84f,f+.01f),.03f);
            if(level>=4){Basket(P(.27f,f+.03f),.085f);}
            if(level>=5)Buddy(P(.885f,f+.02f),h*.78f,FriendColour(),"friend",look:-1,left:P(.82f,f-h*.72f),right:P(.94f,f-h*.5f));
        }
        private void BigFruit()
        {
            float f=Foot(.5f),h=Tall;float s=level==3 ? .86f : .72f;
            Fruit(P(.62f,f-.235f*s),s,r.Subject);
            Buddy(P(.32f,f),h,Me,"me",look:1,right:P(.47f,f-h*.42f),left:P(.44f,f-h*.28f),joy:true);
            if(level>=4){Fruit(P(.83f,f-.06f),.24f,r.Subject);Heart(P(.42f,f-h*1.12f),.045f,"red");Feeder(P(.90f,g+.02f),.42f);}
            if(level>=5){Buddy(P(.81f,f+.03f),h*.82f,FriendColour(),"friend",look:-1,left:P(.72f,f-h*.35f),joy:true);Basket(P(.16f,f+.02f),.08f);}
        }
        private void Swim()
        {
            float cy=level==3 ? .74f : .78f,rx=level==3 ? .42f : .40f,ry=level==3 ? .19f : .17f;var c=P(.52f,cy);var water=Crayon("light-blue");var blue=Crayon("blue");
            Ellipse(c,rx,ry,blue,"water",water);
            for(int i=0;i<(level>=4 ? 5 : 3);i++)Wave(P(c.X+rnd.Range(-.26f,.26f),c.Y+rnd.Range(-.09f,.12f)),.05f,.008f,blue,"ripple",.8f);
            Buddy(P(.44f,cy+.015f),Tall*1.08f,Me,"me",Doing.Swim,look:1,right:P(.57f,cy-.06f),left:P(.31f,cy-.07f),joy:true);
            SmallFish(P(.70f,cy+.03f),.075f,"orange");SmallFish(P(.27f,cy+.07f),.06f,"red");
            if(level>=4)
            {
                SmallFish(P(.60f,cy+.10f),.055f,"orange");Ellipse(P(.80f,cy-.05f),.045f,.022f,Crayon("green"),"lily pad",Crayon("green"));Dot(P(.80f,cy-.075f),.02f,Crayon("pink"),"lily");
                for(int i=0;i<4;i++){var at=P(.915f+.018f*i,cy+.02f);Line(at,at+P(rnd.Signed()*.012f,-.2f-.04f*(i%2)),Crayon("dark-green"),"reed",.08f,1.2f);}
                Tree(P(.17f,g-.225f),.52f);
            }
            if(level>=5)
            {
                Buddy(P(.735f,cy-ry*.72f),Tall*.86f,FriendColour(),"friend",look:-1,wave:true,joy:true);
                Line(P(.7f,cy-.02f),P(.64f,cy-.07f),blue,"splash",.3f);Line(P(.33f,cy-.12f),P(.29f,cy-.17f),blue,"splash",.3f);
                Person(P(.935f,g+.05f),.42f,"gardener",false);
            }
        }
        private void GardenGames()
        {
            float f=Foot(.5f),h=Tall;var friend=FriendColour();
            if(level>=4)Tree(P(.86f,g+.01f-.45f*.62f),.62f);
            Ball(P(.5f,f-h*.62f),level==3 ? .11f : .085f);Motion(P(.5f,f-h*.30f),.05f);
            Buddy(P(.27f,f),h,Me,"me",look:1,right:P(.40f,f-h*.62f),left:P(.17f,f-h*.55f),joy:true);
            Buddy(P(.72f,f+(level>=4 ? .02f : 0)),h*.96f,friend,"friend",look:-1,left:P(.60f,f-h*.60f),right:P(.82f,f-h*.55f),joy:true);
            if(level>=4)Buddy(P(.13f,f-.06f),h*.66f,Another(Me,friend),"another",Doing.Sit,look:1,holds:"flower",right:P(.19f,f-.06f-h*.28f));
            if(level>=5){Ellipse(P(.5f,.90f),.17f,.045f,Crayon("blue"),"water",Crayon("light-blue"));SmallFish(P(.5f,.90f),.045f,"orange");Notes(P(.10f,f-h*.98f),2);}
        }
        private void PlayWith(string toy,DrawColor friend)
        {
            if(level>=5)Tree(P(.90f,g-.02f-.45f*.44f),.44f);
            float f=Foot(.5f),h=Tall;bool music=toy is "flute" or "drums" or "electric-guitar" or "synthesizer" or "rattle";
            switch(toy)
            {
                case "toy-car":
                {
                    float s=level==3 ? .72f : .62f;Toy(P(.64f,f-.17f*s),s,toy);
                    Buddy(P(.32f,f),h,Me,"me",look:1,right:P(.47f,f-h*.30f),left:P(.42f,f-h*.22f),joy:true);
                    for(int i=0;i<3;i++)Line(P(.86f,f-.03f-.045f*i),P(.95f-.02f*i,f-.03f-.045f*i),Ink,"motion",0,.8f);
                    break;
                }
                case "building-blocks":
                {
                    float s=level==3 ? 1.12f : .95f;Toy(P(.62f,f-.10f*s),s,toy);if(level>=4)Toy(P(.62f,f-.36f*s),s*.62f,toy);
                    Buddy(P(.31f,f),h,Me,"me",look:1,right:P(.48f,f-h*.52f),joy:true);break;
                }
                case "flute" or "rattle" or "electric-guitar" or "synthesizer" or "drums":
                {
                    float s=level==3 ? .62f : .52f;
                    Buddy(P(.40f,f),h,Me,"me",look:1,right:P(.53f,f-h*.40f),left:P(.50f,f-h*.28f),joy:true);
                    Toy(P(.60f,f-(toy=="drums" ? .17f*s : h*.42f)),s,toy);Notes(P(.62f,f-h*1.02f),level>=4 ? 4 : 3);break;
                }
                default:
                {
                    float rr=level==3 ? .135f : .11f;Ball(P(.60f,f-h*.72f),rr);Motion(P(.485f,f-h*.30f),.06f);
                    Buddy(P(.32f,f),h,Me,"me",look:1,right:P(.47f,f-h*.60f),left:P(.20f,f-h*.55f),joy:true);break;
                }
            }
            if(level==3)Heart(P(.17f,f-h*.98f),.05f,"red");
            if(level>=4)Buddy(P(.86f,f+.01f),h*.84f,friend,"friend",look:-1,left:P(.765f,f-h*.56f),right:P(.94f,f-h*.50f),joy:true);
            if(level>=5)
            {
                Buddy(P(.145f,f-.05f),h*.66f,Another(Me,friend),"another",Doing.Sit,look:1,joy:true);
                if(!music)Heart(P(.20f,f-h*.95f),.04f,"red");
            }
        }
        private void Stroll()
        {
            float f=Foot(.5f),h=Tall*1.06f;var friend=FriendColour();
            if(level>=4)Path();
            if(level>=4)Tree(P(.85f,g+.01f-.45f*.66f),.66f);
            if(level>=5)Fence(P(.49f,g-.005f),.10f);
            var hold=P(.49f,f-h*.30f);
            Buddy(P(.34f,f),h,Me,"me",look:1,right:hold,left:P(.22f,f-h*.52f),joy:level>=4);
            Buddy(P(.64f,f),h*.97f,friend,"friend",look:-1,left:hold,right:P(.755f,f-h*.52f),joy:level>=5);
            Heart(P(.49f,f-h*.88f),level==3 ? .06f : .05f,"red");
            if(level>=5){Buddy(P(.115f,f-.07f),h*.55f,Another(Me,friend),"another",look:1,wave:true);}
        }
        private void WithGardener()
        {
            float f=Foot(.5f),h=Tall;float person=level==3 ? .70f : level==4 ? .60f : .54f;
            if(level>=4)Tree(P(.86f,g+.01f-.45f*.66f),.66f);
            Person(P(.35f,f),person,"gardener",level>=4);
            Buddy(P(.60f,f),h*.92f,Me,"me",look:-1,left:P(.49f,f-h*.52f),right:P(.71f,f-h*.55f),joy:true);
            if(level==3)Heart(P(.49f,f-person*.88f),.055f,"red");
            else{Fruit(P(.485f,f-h*.60f),.20f,string.IsNullOrEmpty(r.Subject) || r.Subject=="player" ? "" : r.Subject);Heart(P(.56f,f-h*1.10f),.05f,"red");}
            if(level>=5){Buddy(P(.155f,f-.02f),h*.72f,FriendColour(),"friend",look:1,right:P(.235f,f-h*.42f),joy:true);Basket(P(.75f,f+.03f),.075f);}
        }
        private void MeetAnimal()
        {
            float f=Foot(.5f),h=Tall;float s=level==3 ? .74f : .62f;
            if(level>=4)Tree(P(.87f,g+.01f-.45f*.64f),.64f,true);
            AnimalFigure(P(.655f,f-.20f*s),s,r.Subject);
            Buddy(P(.30f,f),h,Me,"me",look:1,right:P(.43f,f-h*.44f),joy:level>=4,holds:level>=4 ? "fruit" : "");
            Heart(P(.46f,f-h*.92f),.05f,"red");
            if(level>=5){AnimalFigure(P(.80f,f-.02f),s*.42f,r.Subject);Buddy(P(.125f,f-.05f),h*.68f,FriendColour(),"friend",look:1,wave:true);}
        }
        private void Dreaming()
        {
            float f=Foot(.5f),h=Tall;
            switch(r.Subject)
            {
                case "rainbow":
                    Dream(P(.5f,f-.40f),level==3 ? 1.32f : 1.42f,"rainbow");
                    Buddy(P(level==3 ? .5f : .40f,f+.01f),h*.88f,Me,"me",look:1,wave:true,joy:true);
                    if(level>=4)Buddy(P(.62f,f+.01f),h*.80f,FriendColour(),"friend",look:-1,joy:true);
                    Sun(P(.10f,.13f),.5f);if(level>=5){Bird(P(.86f,.12f),.05f);Bird(P(.9f,.2f),.04f);Butterfly(P(.5f,f-h*1.02f),.05f,"pink");}
                    break;
                case "moon":
                    // Sitting on the moon among the stars.
                    Stars(level*3+2,.05f,g-.10f);Moon(P(.55f,.40f),level==3 ? .80f : .78f);Buddy(P(.60f,.52f),h*.78f,Me,"me",Doing.Sit,look:1,joy:true);
                    if(level>=4)Buddy(P(.22f,f),h*.82f,FriendColour(),"friend",look:1,wave:true);
                    if(level>=5){Buddy(P(.86f,f+.01f),h*.62f,Another(Me,FriendColour()),"another",look:-1,wave:true);Rocket(P(.85f,.30f),.20f);}
                    break;
                case "star":
                    Stars(level*2+2,.05f,g-.12f);Dream(P(.56f,.33f),level==3 ? .98f : .86f,"star");Face(P(.56f,.33f),.05f);Buddy(P(.32f,f),h,Me,"me",look:1,right:P(.44f,f-h*.66f),joy:true);
                    if(level>=4)Buddy(P(.74f,f),h*.86f,FriendColour(),"friend",look:-1,left:P(.66f,f-h*.60f),joy:true);
                    if(level>=5)Moon(P(.9f,.15f),.3f);
                    break;
                case "cloud":
                    // Riding a cloud over the garden.
                    Buddy(P(.52f,.46f),h*.86f,Me,"me",Doing.Sit,look:1,wave:true,joy:true);
                    Cloud(P(.52f,.50f),level==3 ? 2.0f : 1.8f);Face(P(.52f,.51f),.045f);
                    Sun(P(.12f,.15f),.6f);Bird(P(.80f,.18f),.06f);Bird(P(.87f,.27f),.05f);
                    if(level>=4){Buddy(P(.24f,f+.01f),h*.74f,FriendColour(),"friend",look:1,wave:true);Tree(P(.84f,g+.02f-.45f*.5f),.5f);}
                    if(level>=5)Cloud(P(.30f,.22f),.6f);
                    break;
                default:
                    Sun(P(.60f,.32f),level==3 ? 1.35f : 1.2f);if(level<5)Face(P(.60f,.32f),.05f);
                    Buddy(P(.32f,f),h,Me,"me",look:1,wave:true,joy:true);Cloud(P(.18f,.13f),.7f);
                    if(level>=4){Flower(P(.62f,f-.11f),.34f,"pink");Buddy(P(.80f,f),h*.82f,FriendColour(),"friend",look:-1,wave:true);}
                    if(level>=5){Bird(P(.87f,.14f),.05f);Bird(P(.92f,.23f),.04f);}
                    break;
            }
        }
        private void Together()
        {
            float f=Foot(.5f),h=Tall;var friend=FriendColour();
            switch(Shared(r))
            {
                case "rest":
                {
                    float s=level==3 ? .86f : .84f;Tree(P(.74f,f-.04f-.45f*s),s);
                    Buddy(P(.32f,f+.01f),h,Me,"me",Doing.Sleep);Buddy(P(.53f,f+.02f),h*.95f,friend,"friend",Doing.Sleep);
                    for(int i=0;i<3;i++)Letter(P(.40f+.05f*i,f-h*.96f-.06f*i),.03f+.008f*i);
                    if(level>=4)Basket(P(.17f,f+.03f),.08f);
                    if(level>=5)Buddy(P(.905f,f+.01f),h*.62f,Another(Me,friend),"another",look:-1,left:P(.85f,f-h*.40f));
                    break;
                }
                case "play":PlayWith("beach-ball",friend);if(level==3)Buddy(P(.82f,f),h*.86f,friend,"friend",look:-1,left:P(.73f,f-h*.55f),joy:true);break;
                case "music":
                    if(level>=5)Tree(P(.89f,g-.45f*.52f),.52f);
                    Buddy(P(.33f,f),h,Me,"me",look:1,wave:true,joy:true);Buddy(P(.67f,f),h*.96f,friend,"friend",look:-1,wave:true,joy:true);Notes(P(.5f,f-h*.95f),4);
                    if(level>=4)Toy(P(.5f,f-.05f),.36f,"drums");if(level>=5)Buddy(P(.12f,f-.05f),h*.62f,Another(Me,friend),"another",Doing.Sit,look:1,joy:true);
                    break;
                case "food":
                    if(level>=4)Tree(P(.89f,g-.45f*.56f),.56f);
                    Fruit(P(.5f,f-h*.30f),level==3 ? .46f : .40f,r.Memory?.Contains("heart",StringComparison.OrdinalIgnoreCase)==true ? FruitKinds.Heart : "");
                    Buddy(P(.28f,f),h,Me,"me",look:1,right:P(.41f,f-h*.36f),joy:true);Buddy(P(.72f,f),h*.96f,friend,"friend",look:-1,left:P(.59f,f-h*.36f),joy:true);
                    Heart(P(.5f,f-h*.85f),.05f,"red");if(level>=4)Basket(P(.17f,f+.04f),.07f);
                    if(level>=5)Buddy(P(.115f,f-.05f),h*.6f,Another(Me,friend),"another",look:1,wave:true);
                    break;
                default:Stroll();break;
            }
        }
        private void WalkWithGardener()
        {
            float f=Foot(.5f),h=Tall;float person=level==3 ? .72f : level==4 ? .62f : .56f;
            if(level>=4){Path();Tree(P(.87f,g+.01f-.45f*.62f),.62f);}
            Person(P(.38f,f),person,"gardener",false);
            Buddy(P(.60f,f),h*.86f,Me,"me",look:1,left:P(.475f,f-person*.38f),right:P(.70f,f-h*.50f),joy:true);
            if(level==3)Butterfly(P(.72f,f-h*1.05f),.07f,"orange");
            if(level>=4){Signpost(P(.17f,f-.01f),.24f);Butterfly(P(.60f,f-h*1.08f),.055f,"orange");}
            if(level>=5){Buddy(P(.77f,f-.01f),h*.62f,FriendColour(),"friend",look:-1,wave:true);AnimalFigure(P(.24f,f-.01f),.25f,"rabbit");}
        }
        private void Trip()
        {
            float f=Foot(.5f),h=Tall;
            switch(r.Subject)
            {
                case "coastal-cove":
                {
                    // Sea behind, sand in front.
                    float top=level==3 ? .56f : .46f;int rows=level==3 ? 3 : 4;
                    for(int i=0;i<rows;i++)Wave(P(.5f,top+i*.052f),.47f,.011f,Crayon(i%2==0 ? "blue" : "light-blue"),"wave",1.3f);Part("sea",P(.5f,top+.08f),.95f,.2f);
                    Boat(P(.36f,top-.005f),level==3 ? .17f : .15f);
                    Stroke(new[]{P(.03f,.76f),P(.3f,.735f),P(.6f,.75f),P(.97f,.73f)},Crayon("orange"),"beach line",1.3f);
                    Palm(P(.86f,.86f),level==3 ? .58f : .56f);
                    Buddy(P(.38f,.91f),h*.95f,Me,"me",look:1,right:P(.50f,.91f-h*.36f),joy:true);Castle(P(.60f,.925f),.13f);
                    for(int i=0;i<5+level;i++)Dot(P(.06f+.88f*rnd.Float(),rnd.Range(.93f,.97f)),.009f,Crayon("orange"),"sand");
                    if(level>=4){Shell(P(.74f,.93f),.035f);Person(P(.185f,.90f),.46f,"gardener",true);}
                    if(level>=5){Buddy(P(.735f,.87f),h*.66f,FriendColour(),"friend",look:-1,left:P(.67f,.87f-h*.24f),joy:true);SmallFish(P(.62f,top+.075f),.05f,"red");Shell(P(.10f,.95f),.03f);Shell(P(.93f,.95f),.03f);}
                    return;
                }
                case "mushroom-forest":
                    Mushroom(P(.70f,f),level==3 ? .56f : .54f);Mushroom(P(.89f,f-.01f),level==3 ? .34f : .36f);if(level>=4)Mushroom(P(.13f,f-.03f),.32f);break;
                case "block-canyon":
                    Cliff(P(.72f,f-.01f),.25f,level==3 ? .46f : .44f);if(level>=4)Cliff(P(.13f,g+.01f),.16f,.28f);break;
                default:
                    if(level>=4)Tree(P(.87f,g+.01f-.45f*.7f),.7f);Stump(P(.68f,f+.01f),level==3 ? .17f : .15f);SmallFruit(P(.68f,f-(level==3 ? .21f : .185f)),.045f);break;
            }
            Buddy(P(.40f,f),h,Me,"me",look:1,wave:true,joy:level>=4);
            if(level==3)Flower(P(.14f,f-.13f),.36f,"yellow");
            if(level>=4){Person(P(.23f,f),level==4 ? .54f : .5f,"gardener",false);Signpost(P(.545f,f-.01f),.2f);}
            if(level>=5){Buddy(P(.79f,f+.02f),h*.66f,FriendColour(),"friend",look:-1,wave:true);AnimalFigure(P(.55f,f+.03f),.2f,"rabbit");}
        }

        // ---- who is in the picture ---------------------------------------------------------------
        // A Tamagochi that does something: a big drop-shaped head, a small body, feet, paws that reach for things,
        // the ball over its head; from level 4 wings and real eyes, at level 5 cheeks. feet: where it stands.
        private void Buddy(DrawPoint feet,float h,DrawColor colour,string part,Doing doing=Doing.Stand,float look=0,DrawPoint? right=null,DrawPoint? left=null,bool wave=false,bool joy=false,string holds="")
        {
            // Two together: as different in size as they really are.
            if(Models && part=="friend" && r.Theme==TamagochiDrawingThemes.Friends && level>=3)h*=Math.Clamp(FriendLook.Size/MyLook.Size,.82f,1.18f);
            if(Models){Pet(feet,h,part=="me" ? MyLook : FriendLook,part,doing,look,right,left,wave,joy,holds);return;}
            FormerPet=true;
            float u=h*(1+hand.Proportion*.22f*rnd.Signed());var ink=level>=3 ? Crayon("black") : colour;
            float drop=doing switch{Doing.Sit=>.07f*u,Doing.Sleep=>.10f*u,Doing.Swim=>.30f*u,_=>0};
            var body=feet+P(0,-.22f*u+drop*.6f);var head=feet+P((doing==Doing.Sleep ? .05f*u : 0)+look*.012f,-.53f*u+drop);
            float rx=.265f*u/Aspect,ry=.215f*u;
            if(doing!=Doing.Swim)
            {
                // Feet: standing, or stretched out in front when it sits.
                foreach(float side in new[]{-1f,1f})
                    Ellipse(feet+P(side*(doing==Doing.Stand ? .075f : .13f)*u/Aspect,doing==Doing.Stand ? -.025f*u : -.035f*u),.062f*u/Aspect,.034f*u,ink,part+" foot",level>=3 ? colour : null);
                Ellipse(body,.135f*u/Aspect,.15f*u,ink,part+" body",colour);
            }
            if(level>=4)
                foreach(float side in new[]{-1f,1f})
                {
                    var root=body+P(side*.12f*u/Aspect,-.06f*u);
                    Polygon(new[]{root,root+P(side*.15f*u/Aspect,-.09f*u),root+P(side*.12f*u/Aspect,.04f*u)},Crayon("pink"),part+" wing");
                }
            // Paws: short and round; they point at what the Tamagochi is busy with.
            foreach(float side in new[]{-1f,1f})
            {
                var shoulder=doing==Doing.Swim ? head+P(side*.2f*u/Aspect,.19f*u) : body+P(side*.11f*u/Aspect,-.07f*u);
                var aim=side>0 ? right : left;
                var end=aim ?? (wave && side>0 ? shoulder+P(.19f*u/Aspect,-.13f*u) : shoulder+P(side*.13f*u/Aspect,.10f*u));
                var way=end-shoulder;float reach=P(way.X*Aspect,way.Y).Length,most=.30f*u;if(reach>most)end=shoulder+way*(most/reach);
                Line(shoulder,end,ink,part+" arm",side*.12f,2.1f);Line(shoulder,end,colour,part+" arm",side*.12f,1.15f);
                if(holds.Length>0 && side>0)
                {
                    if(holds=="fruit")SmallFruit(end,.10f*u);
                    else{Line(end+P(0,.03f),end+P(.004f,-.05f),Crayon("green"),part+" flower",.1f);Dot(end+P(.004f,-.065f),.022f,Crayon("red"),part+" flower");}
                }
            }
            // The head: a drop with its point up.
            var pts=new List<DrawPoint>();
            for(int i=0;i<36;i++)
            {
                float a=-MathF.PI/2+MathF.Tau*i/36,k=MathF.Max(0,-MathF.Sin(a));float tip=MathF.Pow(k,8);
                pts.Add(head+P(MathF.Cos(a)*rx*(1-.25f*tip),MathF.Sin(a)*ry*(1+.42f*tip)));
            }
            Polygon(pts,ink,part,colour);
            float ey=head.Y+.02f*u,ex=.095f*u/Aspect,dx=look*.02f*u;
            foreach(float side in new[]{-1f,1f})
            {
                var eye=P(head.X+side*ex+dx,ey);
                if(doing==Doing.Sleep)Line(eye+P(-.04f*u/Aspect,0),eye+P(.04f*u/Aspect,0),Ink,part+" closed eye",-.35f);
                else if(level>=4 && joy && side*look<=0 && level>=5){Line(eye+P(-.04f*u/Aspect,.012f*u),eye+P(0,-.03f*u),Ink,part+" eye");Line(eye+P(0,-.03f*u),eye+P(.04f*u/Aspect,.012f*u),Ink,part+" eye");}
                else if(level>=4)Ellipse(eye,.030f*u/Aspect,.050f*u,Crayon("black"),part+" eye",Crayon("black"));
                else Dot(eye,MathF.Max(.012f,.032f*u),Crayon(level==2 && used.Count>=hand.ColorBudget ? used[0] : "black"),part+" eye");
            }
            if(level>=3)
            {
                var mouth=P(head.X+dx,head.Y+.115f*u);
                Line(mouth+P(-.05f*u/Aspect,0),mouth+P(.05f*u/Aspect,0),Ink,part+" smile",doing==Doing.Sleep ? .15f : joy ? .6f : .35f,.85f);
            }
            if(level>=5)foreach(float side in new[]{-1f,1f})Ellipse(P(head.X+side*.165f*u/Aspect+dx,head.Y+.085f*u),.022f*u/Aspect,.014f*u,Crayon("pink"),part+" cheek",Crayon("pink"));
            var ball=head+P(0,-.385f*u);
            Ellipse(ball,.045f*u/Aspect,.045f*u,Crayon(colour==Crayons["yellow"] ? "orange" : "yellow"),part+" ball",level>=3 ? Crayon(colour==Crayons["yellow"] ? "orange" : "yellow") : null);
            Part(part+" figure",feet+P(0,-.47f*u),.56f*u/Aspect,.94f*u);
        }
        private void Person(DrawPoint feet,float h,string part,bool wave){float s=h/.70f;PersonFigure(feet+P(0,-.27f*s),s,part,wave);}

        // ---- small things --------------------------------------------------------------------------
        private void Tuft(DrawPoint at,float s)=>Stroke(new[]{at+P(-s*.36f,0),at+P(-s*.2f,-s*.85f),at+P(0,-s*.05f),at+P(s*.1f,-s),at+P(s*.2f,-s*.05f),at+P(s*.42f,-s*.7f)},Crayon(level>=4 ? "dark-green" : "green"),"grass tuft",.9f);
        private void Heart(DrawPoint c,float s,string crayon)
        {
            var pts=new List<DrawPoint>();
            for(int i=0;i<28;i++){float t=MathF.Tau*i/28;pts.Add(c+P(16*MathF.Pow(MathF.Sin(t),3)/17*s/Aspect,-(13*MathF.Cos(t)-5*MathF.Cos(2*t)-2*MathF.Cos(3*t)-MathF.Cos(4*t))/17*s));}
            Polygon(pts,Crayon(crayon),"heart",Crayon(crayon));
        }
        private void SmallFish(DrawPoint c,float s,string crayon)
        {
            var colour=Crayon(crayon);
            Ellipse(c,s/Aspect,s*.52f,colour,"fish",level>=3 ? colour : null);
            Polygon(new[]{c+P(-s*.9f/Aspect,0),c+P(-s*1.55f/Aspect,-s*.45f),c+P(-s*1.55f/Aspect,s*.45f)},colour,"fish tail",level>=4 ? colour : null);
            Dot(c+P(s*.5f/Aspect,-s*.12f),.008f,Crayon("black"),"fish eye");
        }
        private void SmallFruit(DrawPoint c,float s)
        {
            var red=Crayon("red");Ellipse(c,s/Aspect,s,red,"small fruit",red);Line(c+P(0,-s),c+P(s*.25f,-s*1.5f),Crayon("brown"),"small fruit stem",.2f,.8f);
        }
        private void Ball(DrawPoint c,float rr)
        {
            var edge=Crayon("blue");
            Ellipse(c,rr/Aspect,rr,edge,"ball",Coloured ? Crayon("yellow") : null);
            Line(c+P(0,-rr),c+P(0,rr),Crayon("red"),"ball stripe",.35f,1.4f);Line(c+P(0,-rr),c+P(0,rr),Crayon("red"),"ball stripe",-.35f,1.4f);
            if(level>=4)Line(c+P(-rr/Aspect,0),c+P(rr/Aspect,0),edge,"ball stripe",.12f);
            Part("toy",c,rr*2/Aspect,rr*2);
        }
        private void Motion(DrawPoint c,float s){for(int i=0;i<3;i++)Line(c+P((i-1)*s*.7f,0),c+P((i-1)*s*.55f,-s*1.1f),Ink,"motion",0,.8f);}
        private void Notes(DrawPoint c,int count)
        {
            if(Models) // big enough for the one chalk
            {
                for(int i=0;i<count;i++){var at=c+P((i-(count-1)/2f)*.115f,(i%2)*.06f);Dot(at,.024f,Ink,"note");Line(at+P(.020f,0),at+P(.022f,-.115f),Ink,"note");Line(at+P(.022f,-.115f),at+P(.062f,-.080f),Ink,"note",.2f);}
                return;
            }
            for(int i=0;i<count;i++)
            {
                var at=c+P((i-(count-1)/2f)*.085f,(i%2)*.05f);var ink=Ink;
                Dot(at,.018f,ink,"note");Line(at+P(.012f,0),at+P(.012f,-.075f),ink,"note");Line(at+P(.012f,-.075f),at+P(.035f,-.055f),ink,"note",.2f);
            }
        }
        private void Letter(DrawPoint c,float s)=>Stroke(new[]{c+P(-s*.6f,-s),c+P(s*.6f,-s),c+P(-s*.6f,s),c+P(s*.6f,s)},Ink,"sleepy z",.9f);
        private void Bird(DrawPoint c,float s){Line(c+P(-s,-s*.3f),c,Ink,"bird",-.4f,.85f);Line(c,c+P(s,-s*.3f),Ink,"bird",-.4f,.85f);}
        private void Butterfly(DrawPoint c,float s,string crayon)
        {
            var colour=Crayon(crayon);
            foreach(float side in new[]{-1f,1f}){Ellipse(c+P(side*s*.55f/Aspect,-s*.3f),s*.5f/Aspect,s*.48f,colour,"butterfly wing",colour);Ellipse(c+P(side*s*.45f/Aspect,s*.38f),s*.34f/Aspect,s*.32f,colour,"butterfly wing",colour);}
            Line(c+P(0,-s*.6f),c+P(0,s*.65f),Ink,"butterfly",0,1.1f);
        }
        private void Star(DrawPoint c,float s)
        {
            if(level==3){Dot(c,s*.7f,Crayon("yellow"),"little star");return;}
            var pts=new List<DrawPoint>();for(int i=0;i<10;i++){float a=-MathF.PI/2+MathF.Tau*i/10;pts.Add(c+P(MathF.Cos(a)*(i%2==0 ? s : s*.45f)/Aspect,MathF.Sin(a)*(i%2==0 ? s : s*.45f)));}
            Polygon(pts,Crayon("yellow"),"little star",Crayon("yellow"));
        }
        private void Stars(int count,float top,float bottom)
        {
            // Spread over the sky in a shuffled grid (evenly, not in a heap).
            int columns=(int)MathF.Ceiling(MathF.Sqrt(count*1.8f)),rows=(count+columns-1)/columns;
            for(int i=0;i<count;i++)Star(P(.05f+.9f*(i%columns+.5f+rnd.Signed()*.3f)/columns,top+(bottom-top)*(i/columns+.5f+rnd.Signed()*.3f)/rows),rnd.Range(.022f,.036f));
        }
        private void Face(DrawPoint c,float s)
        {
            Dot(c+P(-s*.6f,-s*.2f),.012f,Ink,"happy face");Dot(c+P(s*.6f,-s*.2f),.012f,Ink,"happy face");Line(c+P(-s*.45f,s*.5f),c+P(s*.45f,s*.5f),Ink,"happy face",.45f);
        }
        private void Moon(DrawPoint c,float s)
        {
            var pts=new List<DrawPoint>();
            for(int i=0;i<=20;i++){float a=MathF.PI*.35f+MathF.PI*1.3f*i/20;pts.Add(c+P(MathF.Cos(a)*s*.32f/Aspect,MathF.Sin(a)*s*.34f));}
            for(int i=20;i>=0;i--){float a=MathF.PI*.35f+MathF.PI*1.3f*i/20;pts.Add(c+P((MathF.Cos(a)*.20f+.06f)*s/Aspect,MathF.Sin(a)*s*.27f));}
            Polygon(pts,Crayon(level>=4 ? "orange" : "yellow"),"moon",Crayon("yellow"));
        }
        private void Hill(DrawPoint c,float w,float h,string crayon,bool near=true)
        {
            var pts=new List<DrawPoint>();for(int i=0;i<=16;i++){float k=-1+2f*i/16;pts.Add(c+P(k*w,-h*(1-k*k)*(1+.06f*MathF.Sin(i*1.7f))));}
            Stroke(pts,Crayon(crayon),"hill",near ? 1.3f : 1);Part("hill",c+P(0,-h/2),w*2,h);
            if(near)for(int i=0;i<4;i++)Tuft(c+P(rnd.Signed()*w*.6f,-h*rnd.Range(.1f,.5f)),.05f);
            else if(level>=5)for(int i=0;i<2;i++){var at=c+P((i-.5f)*w*.8f,-h*.86f);Line(at,at+P(0,-.05f),Crayon("brown"),"far tree");Ellipse(at+P(0,-.075f),.022f,.035f,Crayon("dark-green"),"far tree",Crayon("dark-green"));}
        }
        private void Path()
        {
            var brown=Crayon("brown");
            Stroke(new[]{P(.02f,.90f),P(.25f,g+.20f),P(.5f,g+.13f),P(.68f,g+.05f),P(.74f,g+.01f)},brown,"path",1.1f);
            Stroke(new[]{P(.22f,.985f),P(.5f,g+.27f),P(.74f,g+.17f),P(.82f,g+.08f),P(.80f,g+.01f)},brown,"path",1.1f);Part("path",P(.45f,g+.15f),.8f,.28f);
            for(int i=0;i<5;i++)Dot(P(.16f+.13f*i,.90f-.045f*i+rnd.Signed()*.01f),.010f,brown,"path stone");
        }
        private void Stone(DrawPoint c,float s)=>Ellipse(c,s/Aspect*1.3f,s*.75f,Crayon("grey"),"stone",Crayon("grey"));
        private void Mushroom(DrawPoint foot,float h)
        {
            var red=Crayon("red");float w=h*.42f/Aspect;
            Polygon(new[]{foot+P(-w*.32f,0),foot+P(w*.32f,0),foot+P(w*.25f,-h*.55f),foot+P(-w*.25f,-h*.55f)},Crayon(level>=3 ? "black" : "brown"),"mushroom stem",Coloured ? Crayon("skin") : null);
            var cap=new List<DrawPoint>();for(int i=0;i<=14;i++){float a=MathF.PI+MathF.PI*i/14;cap.Add(foot+P(MathF.Cos(a)*w,-h*.52f+MathF.Sin(a)*h*.46f));}
            Polygon(cap,red,"mushroom",red);
            if(h>.2f)foreach(var (x,y,q) in new[]{(-.5f,-.66f,.05f),(.05f,-.82f,.06f),(.5f,-.64f,.045f)})Ellipse(foot+P(w*x,h*y),h*q/Aspect,h*q,Crayon("yellow"),"mushroom dot",Crayon("yellow"));
        }
        private void Basket(DrawPoint c,float s)
        {
            var brown=Crayon("brown");
            for(int i=0;i<3;i++)SmallFruit(c+P((i-1)*s*.5f/Aspect,-s*.55f),s*.27f);
            Polygon(new[]{c+P(-s/Aspect,-s*.4f),c+P(s/Aspect,-s*.4f),c+P(s*.7f/Aspect,s*.4f),c+P(-s*.7f/Aspect,s*.4f)},brown,"basket",brown);
            Line(c+P(-s*.9f/Aspect,-s*.4f),c+P(s*.9f/Aspect,-s*.4f),brown,"basket",-.75f);
        }
        // A small fruit tree behind the scene, with the fruit the picture is about.
        private void Feeder(DrawPoint foot,float h)
        {
            float s=h/.86f;Tree(foot+P(0,-.45f*s),s,false);var colour=Crayon(FruitLook(r.Subject).Crayon);
            for(int i=0;i<4;i++)Dot(foot+P((i-1.5f)*.05f,-h*.82f+(i%2)*.05f),.017f,colour,"tree fruit");
        }
        private void Signpost(DrawPoint foot,float h)
        {
            var brown=Crayon("brown");Line(foot,foot+P(0,-h),brown,"signpost",0,1.5f);
            Polygon(new[]{foot+P(-.045f,-h),foot+P(.045f,-h),foot+P(.07f,-h*.84f),foot+P(.045f,-h*.68f),foot+P(-.045f,-h*.68f)},brown,"signpost",Crayon("yellow"));
        }
        private void Fence(DrawPoint c,float w)
        {
            var brown=Crayon("brown");for(int i=0;i<4;i++){var at=c+P((i-1.5f)*w*.5f,0);Line(at,at+P(0,-.075f),brown,"fence",0,1.2f);}
            Line(c+P(-w*.9f,-.05f),c+P(w*.9f,-.05f),brown,"fence");
        }
        private void Palm(DrawPoint foot,float h)
        {
            Line(foot,foot+P(-.045f,-h*.82f),Crayon("brown"),"trunk",.12f,2f);var top=foot+P(-.045f,-h*.82f);
            for(int i=0;i<6;i++){float a=MathF.PI*(1.12f+.76f*i/5f);var end=top+P(MathF.Cos(a)*h*.36f/Aspect*1.1f,MathF.Sin(a)*h*.16f+h*.10f*MathF.Abs(MathF.Cos(a)));Line(top,end,Crayon("green"),"crown",(i<3 ? 1 : -1)*.35f,2.2f);}
            for(int i=0;i<2;i++)Dot(top+P(-.014f+.03f*i,.03f),.018f,Crayon("brown"),"coconut");
        }
        private void Boat(DrawPoint c,float s)
        {
            var red=Crayon("red");Polygon(new[]{c+P(-s/Aspect,-s*.25f),c+P(s/Aspect,-s*.25f),c+P(s*.6f/Aspect,s*.18f),c+P(-s*.6f/Aspect,s*.18f)},red,"boat",red);
            Line(c+P(0,-s*.25f),c+P(0,-s*1.5f),Crayon("brown"),"boat mast");Polygon(new[]{c+P(.008f,-s*1.45f),c+P(.008f,-s*.4f),c+P(s*.8f/Aspect,-s*.45f)},Crayon("orange"),"boat sail",Coloured ? Crayon("yellow") : null);
        }
        private void Castle(DrawPoint c,float s)
        {
            var sand=Crayon("orange");
            Polygon(new[]{c+P(-s/Aspect,0),c+P(-s*.9f/Aspect,-s*.7f),c+P(s*.9f/Aspect,-s*.7f),c+P(s/Aspect,0)},sand,"sand castle",level>=4 ? Crayon("yellow") : null);
            foreach(float x in new[]{-.55f,.55f})Polygon(new[]{c+P((x-.25f)*s/Aspect,-s*.7f),c+P(x*s/Aspect,-s*1.25f),c+P((x+.25f)*s/Aspect,-s*.7f)},sand,"sand castle");
            Line(c+P(0,-s*.7f),c+P(0,-s*1.5f),Crayon("brown"),"castle flag");Polygon(new[]{c+P(0,-s*1.5f),c+P(s*.45f/Aspect,-s*1.35f),c+P(0,-s*1.2f)},Crayon("red"),"castle flag",Crayon("red"));
        }
        private void Shell(DrawPoint c,float s){var pink=Crayon("pink");var pts=new List<DrawPoint>();for(int i=0;i<=8;i++){float a=MathF.PI+MathF.PI*i/8;pts.Add(c+P(MathF.Cos(a)*s/Aspect,MathF.Sin(a)*s));}pts.Add(c+P(0,s*.35f));Polygon(pts,pink,"shell",pink);}
        private void Stump(DrawPoint foot,float s)
        {
            var brown=Crayon("brown");Polygon(new[]{foot+P(-s*.95f/Aspect,0),foot+P(s*.95f/Aspect,0),foot+P(s*.75f/Aspect,-s),foot+P(-s*.75f/Aspect,-s)},brown,"stump",brown);
            Ellipse(foot+P(0,-s),s*.76f/Aspect,s*.22f,brown,"stump top",Coloured ? Crayon("yellow") : null);Ellipse(foot+P(0,-s),s*.35f/Aspect,s*.1f,brown,"stump ring");
        }
        private void Cliff(DrawPoint foot,float w,float h)
        {
            var orange=Crayon("orange");var brown=Crayon("brown");
            Stroke(new[]{foot+P(-w/2,0),foot+P(-w*.46f,-h*.55f),foot+P(-w*.22f,-h*.55f),foot+P(-w*.2f,-h),foot+P(w*.3f,-h),foot+P(w*.32f,-h*.4f),foot+P(w/2,-h*.4f),foot+P(w/2,0)},brown,"cliff",1.3f);Part("cliff",foot+P(0,-h/2),w,h);
            for(int i=1;i<4;i++)Line(foot+P(-w*.18f,-h*.24f*i),foot+P(w*.28f,-h*.24f*i),orange,"cliff layer",.06f,1.4f);
        }
        private void Rocket(DrawPoint c,float s)
        {
            Ellipse(c,s*.22f/Aspect,s*.55f,Ink,"rocket",Crayon("red"));Ellipse(c+P(0,-s*.12f),s*.09f/Aspect,s*.09f,Ink,"rocket window",Crayon("light-blue"));
            for(int i=0;i<3;i++)Line(c+P((i-1)*s*.12f/Aspect,s*.6f),c+P((i-1)*s*.2f/Aspect,s*.85f),Crayon("orange"),"rocket fire",0,1.3f);
        }
    }
}
