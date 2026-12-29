using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// Version 4 of the drawing algorithm (G.5B): the pages and the hand of version 3, with the pets and the hero as they
// look in the game now. The compositions are shared (TamagochiDrawingPortraits.Subject); only the two figures below are
// new, and both draw a description (PetLook, PersonLook), so another pet, colour, age or person needs no new code.
public static partial class TamagochiDrawingComposer
{
    // The crayon somebody would take for a colour of the model. A pale one is chosen stronger (on grass a pale pink
    // would look grey), stronger ones as they are; black is a little lighter than the outline, or eyes and paws would be lost in it.
    internal static DrawColor CrayonFor(string hex)
    {
        var c=DrawColor.Hex(hex);float light=(.3f*c.R+.59f*c.G+.11f*c.B)/255;
        if(light<.2f)return new((byte)(c.R+34),(byte)(c.G+32),(byte)(c.B+36));
        float most=Math.Max(c.R,Math.Max(c.G,c.B)),least=Math.Min(c.R,Math.Min(c.G,c.B)),pale=(most-least)/most;
        if(most<170 || pale is <.15f or >.32f)return c;
        const float stronger=1.6f;byte More(byte v)=>(byte)Math.Clamp(most-(most-v)*stronger,0,255);
        return new(More(c.R),More(c.G),More(c.B));
    }
    private sealed partial class Builder
    {
        private bool Models=>r.Version>=4;
        private PersonLook? person;
        private PersonLook Gardener=>person??=PersonLooks.Of(r.Person,r.PersonEdition);
        private PetLook MyLook=>(r.AuthorLook ?? PetLook.Plain(r.AuthorTint)).Checked();
        private PetLook FriendLook=>(r.SubjectLook ?? PetLook.Plain(r.Tint)).Checked();
        // A crayon in the subject's own colour. A beginner uses few: only what the caller asks for at its level.
        private static DrawColor Own(string hex)=>CrayonFor(hex);
        private static DrawColor Shade(DrawColor c,float k)=>new((byte)Math.Clamp(c.R*k,0,255),(byte)Math.Clamp(c.G*k,0,255),(byte)Math.Clamp(c.B*k,0,255));

        // What is nearer hides what is behind it: earlier lines end where the new shape begins, as when somebody plans
        // the picture. A beginner (levels 1 and 2) simply draws over.
        // Where the figure being drawn begins in the list of lines: kept right while earlier lines are cut into pieces.
        private readonly List<int> begins=new();
        private void Cover(IReadOnlyList<DrawPoint> shape,int from=0)
        {
            if(level<3)return;
            float l=shape.Min(p=>p.X),e=shape.Max(p=>p.X),t=shape.Min(p=>p.Y),b=shape.Max(p=>p.Y);
            bool Inside(DrawPoint p)
            {
                if(p.X<l || p.X>e || p.Y<t || p.Y>b)return false;
                bool inside=false;
                for(int i=0,j=shape.Count-1;i<shape.Count;j=i++)
                    if(shape[i].Y>p.Y!=shape[j].Y>p.Y && p.X<(shape[j].X-shape[i].X)*(p.Y-shape[i].Y)/(shape[j].Y-shape[i].Y)+shape[i].X)inside=!inside;
                return inside;
            }
            var kept=new List<DrawStroke>(strokes.Take(from));
            var hiddenEyes=new Dictionary<int,bool>();int at=from;var moved=begins.ToArray();
            foreach(var s in strokes.Skip(from))
            {
                for(int i=0;i<moved.Length;i++)if(begins[i]==at)moved[i]=kept.Count;
                at++;
                if(s.Points.Max(p=>p.X)<l || s.Points.Min(p=>p.X)>e || s.Points.Max(p=>p.Y)<t || s.Points.Min(p=>p.Y)>b){kept.Add(s);continue;}
                // An eye is hidden as a whole, or left as it is.
                if(s.IsEye){if(!hiddenEyes.TryGetValue(s.Eye,out bool gone))hiddenEyes[s.Eye]=gone=Inside(s.Points[0]);if(!gone)kept.Add(s);continue;}
                var dense=Densify(s.Points,.012f);var run=new List<DrawPoint>();bool cut=false;var pieces=new List<DrawPoint[]>();
                foreach(var p in dense){if(!Inside(p)){run.Add(p);continue;}cut=true;if(run.Count>1)pieces.Add(run.ToArray());run.Clear();}
                if(!cut){kept.Add(s);continue;}
                if(run.Count>1)pieces.Add(run.ToArray());
                foreach(var piece in pieces)if(DrawStroke.Measure(piece)>.012f)kept.Add(new(piece,s.Color,s.Width,s.Fill,s.Part));
            }
            for(int i=0;i<moved.Length;i++)begins[i]=begins[i]>=at ? kept.Count : moved[i];
            strokes.Clear();strokes.AddRange(kept);
        }

        // ---- a pet --------------------------------------------------------------------------------
        // The new model from the front: a big soft head, wide below and with a dimple on top, a small round body, long
        // loose paws, flat feet, upright oval eyes, the drop of light over the head. feet: where it stands; h: its height.
        private void Pet(DrawPoint feet,float h,PetLook look,string part,Doing doing=Doing.Stand,float turn=0,DrawPoint? right=null,DrawPoint? left=null,bool wave=false,bool joy=false,string holds="",bool lamp=true)
        {
            float u=h*(1+hand.Proportion*.22f*rnd.Signed())*(look.Child ? .95f : 1.04f);
            float wide=look.Wide,tall=look.Tall,big=look.Child ? 1.05f : .97f; // a young one is nearly all head
            var body=Own(look.Body);var paws=Own(look.Paws);var ink=level>=3 ? Crayons["black"] : Shade(body,.86f);
            DrawPoint Q(DrawPoint o,float x,float y)=>o+P(x*u*wide/Aspect,-y*u*tall);
            float sink=doing switch{Doing.Sit=>.07f,Doing.Sleep=>.09f,_=>0};
            var trunk=Q(feet,0,.27f-sink*.6f);var head=Q(feet,turn*.015f+(doing==Doing.Sleep ? .03f : 0),.70f-sink);
            // Feet: flat below, round above; stretched out in front when it sits.
            foreach(float side in new[]{-1f,1f})
            {
                var at=Q(feet,side*(doing==Doing.Stand ? .125f : .19f),0);float w=doing==Doing.Stand ? .115f : .125f,t=doing==Doing.Stand ? .115f : .14f;
                var foot=new List<DrawPoint>{Q(at,-w,.012f),Q(at,-w*.8f,0),Q(at,w*.8f,0),Q(at,w,.012f)};
                for(int i=1;i<8;i++){float a=MathF.PI*i/8;foot.Add(Q(at,MathF.Cos(a)*w,.012f+MathF.Sin(a)*t));}
                Polygon(foot,ink,part+" foot",paws);
            }
            Cover(Ring(trunk,.215f*u*wide/Aspect,.165f*u*tall));Ellipse(trunk,.215f*u*wide/Aspect,.165f*u*tall,ink,part+" body",body);
            // Paws: long and loose, widest at the end; they point at what the pet is busy with.
            void Paw(float side,DrawPoint? aim)
            {
                var shoulder=Q(trunk,side*.155f,.105f);
                var end=aim ?? (wave && side>0 ? Q(shoulder,.27f,.11f) : Q(shoulder,side*.13f,-.21f));
                var way=P((end.X-shoulder.X)*Aspect,end.Y-shoulder.Y);float reach=way.Length,most=.30f*u,least=.20f*u,length0=0;
                if(reach<1e-4f){way=P(side,.5f);reach=way.Length;}
                if(Raised(aim,side) && MathF.Abs(way.X)<reach*.86f){way=P(side*.86f,-.51f);reach=way.Length;length0=.29f*u;}
                float length=length0>0 ? length0 : Math.Clamp(reach,least,most);var d=way*(1/reach);var n=P(-d.Y,d.X);
                var shape=new List<DrawPoint>();
                DrawPoint At(float along,float across)=>shoulder+P((d.X*along+n.X*across)/Aspect,d.Y*along+n.Y*across);
                shape.Add(At(0,-.040f*u));shape.Add(At(length*.45f,-.066f*u));
                for(int i=0;i<=6;i++){float a=-MathF.PI/2+MathF.PI*i/6;shape.Add(At(length-.07f*u+MathF.Cos(a)*.075f*u,MathF.Sin(a)*.078f*u));}
                shape.Add(At(length*.45f,.066f*u));shape.Add(At(0,.040f*u));
                Cover(shape);Polygon(shape,ink,part+" paw",paws);
                if(holds.Length>0 && side>0){var tip=At(length,0);if(holds=="fruit")SmallFruit(tip,.10f*u);else Dot(tip+P(0,-.06f*u),.022f,Crayon("red"),part+" flower");}
            }
            bool Raised(DrawPoint? aim,float side)=>aim is {} a ? a.Y<trunk.Y-.10f*u : wave && side>0;
            foreach(var (side,aim) in new[]{(-1f,left),(1f,right)})if(!Raised(aim,side))Paw(side,aim);
            // The head.
            float rx=.385f*big,ry=.295f*big;var shape=new List<DrawPoint>();
            for(int i=0;i<44;i++)
            {
                float a=-MathF.PI/2+MathF.Tau*i/44,cx=MathF.Cos(a),sy=-MathF.Sin(a);
                float x=MathF.Sign(cx)*MathF.Pow(MathF.Abs(cx),.86f),y=MathF.Sign(sy)*MathF.Pow(MathF.Abs(sy),.90f);
                x*=1-.10f*y;                                                  // wider below the middle
                if(y>0)y-=.17f*MathF.Exp(-x*x/.030f)*(level==2 ? 1.25f : 1);   // the dimple
                shape.Add(Q(head,x*rx,y*ry));
            }
            // The crest of a grown one stands behind the head: what grows on both sides, then what grows on top.
            foreach(var (both,points) in Crests(look.Crest,look.Mood))foreach(float side in both ? new[]{-1f,1f} : new[]{1f})
            {
                var lock1=points.Select(p=>Q(head,p.X*side*big/.97f,p.Y*big/.97f)).ToList();
                // Somebody already stands there: the crest goes behind that one and is not seen.
                if(parts.Any(o=>o.Name.EndsWith(" figure") && !o.Name.StartsWith(part) && lock1.Any(p=>p.X>o.X+o.W*.08f && p.X<o.X+o.W*.92f && p.Y>o.Y && p.Y<o.Y+o.H)))continue;
                Cover(lock1);Polygon(lock1,ink,part+" crest",Own(look.CrestColour));
            }
            Cover(shape);Polygon(shape,ink,part,body);
            foreach(var (side,aim) in new[]{(-1f,left),(1f,right)})if(Raised(aim,side))Paw(side,aim);
            Look();
            // The light over the head: a small drop, point up.
            var drop=Q(head,0,ry+.20f);var light=Crayons["yellow"];var bead=new List<DrawPoint>();
            if(look.Mood=="Light")for(int i=0;i<10;i++){float a=-MathF.PI/2+MathF.Tau*i/10,r=(i%2==0 ? .085f : .040f)*u;bead.Add(drop+P(MathF.Cos(a)*r/Aspect,MathF.Sin(a)*r));}
            else if(look.Mood=="Dark")
            {
                for(int i=0;i<=10;i++){float a=-1.05f-MathF.PI*1.33f*i/10;bead.Add(drop+P(MathF.Cos(a)*.075f*u/Aspect,MathF.Sin(a)*.075f*u));}
                for(int i=0;i<=7;i++){float a=2.09f+(MathF.PI*2-2.09f*2+0)*i/7;bead.Add(drop+P((.040f+MathF.Cos(a)*.060f)*u/Aspect,MathF.Sin(a)*.060f*u));}
            }
            else for(int i=0;i<18;i++){float a=-MathF.PI/2+MathF.Tau*i/18,k=MathF.Max(0,-MathF.Sin(a));bead.Add(drop+P(MathF.Cos(a)*.060f*u*(1-.45f*MathF.Pow(k,3))/Aspect,MathF.Sin(a)*.060f*u*(1+.75f*MathF.Pow(k,5))));}
            if(lamp)Polygon(bead,level>=3 ? Crayons["orange"] : light,part+" light",light);
            Part(part+" figure",Q(feet,0,.58f),.80f*u*wide/Aspect,1.16f*u*tall);

            void Look()
            {
                var iris=DrawColor.Hex(look.Iris);bool dark=Shade(body,1) is var b && .3f*b.R+.59f*b.G+.11f*b.B<90;var line=dark ? DrawColor.Hex("efe3cd") : Crayons["black"];
                float dx=turn*.030f,ey=-.085f;
                foreach(float side in new[]{-1f,1f})
                {
                    var eye=Q(head,side*.150f+dx,ey);using var _=OneEye(side);
                    if(doing==Doing.Sleep){Line(Q(eye,-.055f,0),Q(eye,.055f,0),line,part+" closed eye",.35f);continue;}
                    if(level<=2){Dot(eye,MathF.Max(.014f,.040f*u),dark ? DrawColor.Hex("fdfdfa") : level==2 ? Shade(iris,.8f) : line,part+" eye");continue;}
                    // White, the iris in its own colour in the middle, a dark pupil if the iris is a bright one, one highlight.
                    bool bright=.3f*iris.R+.59f*iris.G+.11f*iris.B>80;
                    Spot(eye,.062f,.098f,DrawColor.Hex("fdfdfa"),part+" eye white");
                    Spot(eye,.048f,.082f,iris,part+" eye");
                    if(level>=4 && bright)Spot(eye,.026f,.050f,Shade(iris,.38f),part+" eye pupil");
                    Spot(Q(eye,-.016f,.034f),.018f,.024f,DrawColor.Hex("ffffff"),part+" eye light");
                }
                if(level>=3 && look.Mouth>0)
                {
                    // Its own mouth, as it was born with; a happy one opens it a little.
                    var m=Q(head,dx,-.195f);float s=look.Mouth==1 ? 1 : -1,w=joy && level>=5 ? .070f : .062f;
                    Stroke(new[]{Q(m,-w,.024f*s),Q(m,0,-.024f*s),Q(m,w,.024f*s)},line,part+" mouth",.75f);Part(part+" mouth",m,w*2*u/Aspect,.05f*u);
                }
                if(level>=4)foreach(float side in new[]{-1f,1f})Spot(Q(head,side*.275f+dx,-.175f),.036f,.022f,dark ? DrawColor.Hex("8a4a5c") : DrawColor.Hex("ee7f9a"),part+" cheek");
            }
            void Spot(DrawPoint at,float w,float t,DrawColor c,string name)
            {
                Press(at,w*u*wide,t*u*tall,c,name);
                Part(name,at,w*2*u*wide/Aspect,t*2*u*tall);
            }
        }

        // ---- Two eyes of one face are the same drawing twice. ----
        private int eyes,openEye;
        private readonly struct EyeEnd(Builder owner,int from) : IDisposable
        {
            public void Dispose()
            {
                for(int i=from;i<owner.strokes.Count;i++)owner.strokes[i]=owner.strokes[i] with{Eye=owner.openEye,EyeMark=i-from+1};
            }
        }
        // Whatever is drawn until it is disposed is the left (-1) or the right eye.
        private EyeEnd OneEye(float side){if(side<0)eyes+=2;openEye=side<0 ? eyes : eyes+1;return new(this,strokes.Count);}
        private static DrawPoint MiddleOf(DrawStroke s)=>P((s.Points.Min(p=>p.X)+s.Points.Max(p=>p.X))/2,(s.Points.Min(p=>p.Y)+s.Points.Max(p=>p.Y))/2);
        // At the end, when everything stands where it stays: both eyes at one height, the second an exact copy of the first.
        private void MatchEyes()
        {
            foreach(var pair in Enumerable.Range(0,strokes.Count).Where(i=>strokes[i].IsEye).GroupBy(i=>strokes[i].Eye/2).ToArray())
            {
                var one=pair.Where(i=>strokes[i].Eye%2==0).ToArray();var two=pair.Where(i=>strokes[i].Eye%2==1).ToArray();
                if(one.Length==0)one=two;
                var a=MiddleOf(strokes[one[0]]);var b=MiddleOf(strokes[two.Length>0 ? two[0] : one[0]]);float level=(a.Y+b.Y)/2;
                var model=one.Select(i=>strokes[i]).ToArray();var to=P(a.X,level);
                for(int i=0;i<one.Length;i++)strokes[one[i]]=model[i] with{Points=model[i].Points.Select(p=>p+to-a).ToArray(),EyeAt=to};
                if(two.Length!=model.Length || two==one)continue;
                to=P(b.X,level);
                for(int i=0;i<two.Length;i++)strokes[two[i]]=model[i] with{Points=model[i].Points.Select(p=>p+to-a).ToArray(),EyeAt=to,Eye=strokes[two[i]].Eye};
            }
        }

        // A small solid oval (half width and half height in shares of the page's height): a tight spiral from the middle out
        // that ends with a whole turn along the edge, so that it is an oval on every side.
        private void Press(DrawPoint at,float w,float t,DrawColor c,string name)
        {
            float pen=MathF.Min(hand.Width,MathF.Max(.004f,MathF.Min(w,t)*.95f)),ax=MathF.Max(.0004f,w-pen*.5f),ay=MathF.Max(.0004f,t-pen*.5f);
            var list=new List<DrawPoint>();const int inner=36,edge=26;
            for(int i=0;i<=inner+edge;i++)
            {
                float a=MathF.Tau*(i<=inner ? 2f*i/inner : 2+1.04f*(i-inner)/edge),k=MathF.Min(1,i/(float)inner);
                list.Add(at+P(MathF.Cos(a)*ax*k/Aspect,MathF.Sin(a)*ay*k));
            }
            strokes.Add(new(list.Select(Clamp).ToArray(),c,pen,false,name));
        }

        // The crests from the front, from the middle of the head in shares of the pet's height (the head reaches .37 to the
        // side and .29 up); Both: the same on the other side.
        private static IEnumerable<(bool Both,DrawPoint[] Points)> Crests(string kind,string mood)
        {
            static DrawPoint[] At(params float[] v)=>Enumerable.Range(0,v.Length/2).Select(i=>new DrawPoint(v[2*i],v[2*i+1])).ToArray();
            switch(kind)
            {
                case "Normal":
                    yield return (false,At(-.06f,.20f,-.05f,.31f,.00f,.39f,.09f,.38f,.05f,.32f,.07f,.20f));
                    if(mood is "Light" or "Dark")yield return (true,At(.14f,.20f,.28f,.38f,.32f,.12f));
                    break;
                case "Swim":yield return (true,At(.26f,.12f,.44f,.11f,.56f,-.03f,.55f,-.18f,.44f,-.11f,.30f,-.10f));break;
                case "Fly":
                    yield return (true,At(.30f,.02f,.54f,.04f,.36f,-.10f));
                    yield return (true,At(.14f,.20f,.40f,.35f,.70f,.36f,.50f,.21f,.33f,.05f));
                    break;
                case "Run":
                    yield return (true,At(.28f,.12f,.56f,.18f,.36f,-.06f));
                    yield return (true,At(.12f,.21f,.38f,.42f,.32f,.10f));
                    yield return (false,At(-.09f,.20f,.03f,.41f,.11f,.20f));
                    break;
                case "Power":yield return (true,At(.10f,.20f,.24f,.42f,.36f,.48f,.41f,.36f,.35f,.06f));break;
                case PetState.Chaos when mood=="Light":
                    yield return (true,At(.30f,.04f,.50f,.00f,.52f,-.20f,.42f,-.12f,.32f,-.10f));
                    yield return (false,At(-.10f,.20f,-.11f,.38f,.00f,.58f,.11f,.38f,.10f,.20f));
                    yield return (true,At(.12f,.20f,.24f,.42f,.46f,.56f,.48f,.32f,.34f,.06f));
                    break;
                case PetState.Chaos when mood=="Dark":yield return (true,At(.14f,.21f,.38f,.27f,.44f,.42f,.36f,.55f,.20f,.62f,.42f,.62f,.56f,.42f,.48f,.18f,.34f,.05f));break;
                case PetState.Chaos:
                    yield return (true,At(.30f,.06f,.48f,-.06f,.62f,-.30f,.46f,-.22f,.31f,-.11f));
                    yield return (false,At(-.11f,.20f,-.08f,.40f,.02f,.50f,.12f,.42f,.11f,.20f));
                    break;
            }
        }

        // ---- the hero or heroine ---------------------------------------------------------------------
        // From the front: the hair with its points and the visor, a face, the scarf, a short open jacket, shorts, dark
        // legs, big gloves and shoes; whatever the look does not have is left out. feet: the ground; h: the whole height.
        private void Person4(DrawPoint feet,float h,PersonLook look,string part,DrawPoint? right=null,DrawPoint? left=null,bool wave=false,bool joy=false,float turn=0)
        {
            float u=h*(1+hand.Proportion*.16f*rnd.Signed());bool full=level>=3;begins.Add(strokes.Count);
            // Many small things lie close together here: a finer, softer line than the big shapes have.
            var ink=DrawColor.Hex("352f38");var hair=Own(look.Hair);var skin=Own(look.Skin);
            DrawColor Edge(DrawColor c)=>full ? ink : Shade(c,.86f);
            DrawPoint Q(DrawPoint o,float x,float y)=>o+P(x*u/Aspect,-y*u);
            float head=look.Head+.05f,top=1-head,legs=look.Legs,hem=legs,waist=hem+(top-hem)*.42f,shoulder=top-.015f;
            // Legs and shoes.
            foreach(float side in new[]{-1f,1f})
            {
                var leg=Own(look.Stockings ?? look.Skin);float w=.030f,x=side*.070f;
                Polygon(new[]{Q(feet,x-w,hem+.02f),Q(feet,x+w,hem+.02f),Q(feet,x+w*.9f,.08f),Q(feet,x-w*.9f,.08f)},Edge(leg),part+" leg",leg);
                if(look.Rings is {} rings)for(int i=0;i<2;i++){float y=.135f+i*.058f;Line(Q(feet,x-w*.92f,y),Q(feet,x+w*.92f,y),Own(rings),part+" stocking ring",0,1.1f);}
                var shoe=Own(look.Shoes);var at=Q(feet,x+side*.018f,0);var up=new List<DrawPoint>{Q(at,-.078f,0),Q(at,.078f,0)};
                for(int i=1;i<8;i++){float a=MathF.PI*i/8;up.Add(Q(at,MathF.Cos(a)*.080f,.012f+MathF.Sin(a)*.105f));}
                Polygon(up,Edge(shoe),part+" shoe",shoe);
                if(full && look.ShoeStrap is {} strap){Line(Q(at,-.066f,.055f),Q(at,.066f,.055f),Own(strap),part+" shoe strap",-.25f,1.1f);if(level>=4)Line(Q(at,-.074f,.010f),Q(at,.074f,.010f),Own(look.Gloves ?? "f4f0e6"),part+" sole",0,1.0f);}
            }
            // Shorts: two short wide legs.
            var shorts=Own(look.Shorts);
            Polygon(new[]{Q(feet,-.090f,waist),Q(feet,.090f,waist),Q(feet,.125f,hem),Q(feet,.018f,hem),Q(feet,0,hem+.055f),Q(feet,-.018f,hem),Q(feet,-.125f,hem)},Edge(shorts),part+" shorts",shorts);
            if(full && look.Trim is {} trim)foreach(float side in new[]{-1f,1f})Line(Q(feet,side*.022f,hem+.010f),Q(feet,side*.120f,hem+.010f),Own(trim),part+" trim",0,1.2f);
            // The jacket, open over the shirt.
            var jacket=Own(look.Jacket);
            if(look.Straps is {} straps)
            {
                // A closed shirt, a star on it, the straps of a backpack over it.
                Polygon(new[]{Q(feet,-.100f,shoulder),Q(feet,.100f,shoulder),Q(feet,.120f,waist-.010f),Q(feet,-.120f,waist-.010f)},Edge(jacket),part+" jacket",jacket);
                if(look.Star is {} star)
                {
                    var middle=Q(feet,0,(shoulder+waist)*.5f);var spikes=new List<DrawPoint>();
                    for(int i=0;i<10;i++){float a=MathF.PI*(i*.2f+.5f),r=i%2==0 ? .052f : .022f;spikes.Add(Q(middle,MathF.Cos(a)*r,MathF.Sin(a)*r));}
                    Polygon(spikes,Own(star),part+" star",Own(star));
                }
                if(full)foreach(float side in new[]{-1f,1f})Line(Q(feet,side*.070f,shoulder),Q(feet,side*.086f,waist+.030f),Own(straps),part+" strap",side*.10f,1.1f);
            }
            else if(full)
            {
                var shirt=Own(look.Shirt);
                Polygon(new[]{Q(feet,-.060f,shoulder),Q(feet,.060f,shoulder),Q(feet,.082f,waist-.005f),Q(feet,-.082f,waist-.005f)},Edge(shirt),part+" shirt",shirt);
                foreach(float side in new[]{-1f,1f})
                    Polygon(new[]{Q(feet,side*.034f,shoulder),Q(feet,side*.120f,shoulder-.012f),Q(feet,side*.128f,waist+.03f),Q(feet,side*.042f,waist+.03f)},Edge(jacket),part+" jacket",jacket);
                if(look.Trim is {} band)foreach(float side in new[]{-1f,1f})Line(Q(feet,side*.044f,waist+.034f),Q(feet,side*.126f,waist+.034f),Own(band),part+" trim",0,1.2f);
            }
            else Polygon(new[]{Q(feet,-.095f,shoulder),Q(feet,.095f,shoulder),Q(feet,.110f,waist),Q(feet,-.110f,waist)},Edge(jacket),part+" jacket",jacket);
            // Arms: a short sleeve, a dark one under it, a big glove. They reach for what the person is busy with.
            void Arm(float side,DrawPoint? aim)
            {
                var root=Q(feet,side*.112f,shoulder-.040f);var end=aim ?? (wave && side>0 ? Q(root,.150f,.190f) : Q(root,side*.075f,-.225f));
                var way=P((end.X-root.X)*Aspect,end.Y-root.Y);float reach=way.Length,most=.30f*u;if(reach<1e-4f)return;
                if(reach>most){end=root+P(way.X/Aspect,way.Y)*(most/reach);reach=most;}
                var elbow=root.Lerp(end,.55f);var under=Own(look.Sleeves ?? look.Skin);var glove=Own(look.Gloves ?? look.Skin);
                void Limb(DrawPoint a,DrawPoint b,float w0,float w1,DrawColor c,string name)
                {
                    var d=P((b.X-a.X)*Aspect,b.Y-a.Y);float l=d.Length;if(l<1e-4f)return;var n=P(-d.Y/l/Aspect,d.X/l);
                    var limb=new[]{a+n*(w0*u),b+n*(w1*u),b-n*(w1*u),a-n*(w0*u)};Cover(limb);Polygon(limb,Edge(c),part+" "+name,c);
                }
                Limb(elbow.Lerp(root,.35f),end,.024f,.022f,under,"sleeve");Limb(root,elbow,.034f,.044f,jacket,"arm");
                if(full && look.Trim is {} cuff){var d=P((elbow.X-root.X)*Aspect,elbow.Y-root.Y);float l=MathF.Max(1e-4f,d.Length);var n=P(-d.Y/l/Aspect,d.X/l)*(.044f*u);Line(elbow+n,elbow-n,Own(cuff),part+" trim",0,1.2f);}
                Cover(Ring(end,.046f*u/Aspect,.050f*u));Ellipse(end,.046f*u/Aspect,.050f*u,Edge(glove),part+" hand",glove);
                if(level>=4){float s=way.X>=0 ? 1 : -1;Ellipse(end+P(-s*.040f*u/Aspect,-.030f*u),.017f*u/Aspect,.024f*u,ink,part+" thumb",glove);}
            }
            foreach(var (side,aim) in new[]{(-1f,left),(1f,right)})Arm(side,aim);
            // The scarf, with one tail over the shoulder.
            if(look.Scarf is {} scarf)
            {
                var c=Own(scarf);
                if(level>=4)Polygon(new[]{Q(feet,-.060f,top-.010f),Q(feet,-.150f,top-.075f),Q(feet,-.185f,top-.045f),Q(feet,-.085f,top+.020f)},Edge(c),part+" scarf",c);
                Ellipse(Q(feet,0,top+.004f),.092f*u/Aspect,.034f*u,Edge(c),part+" scarf",c);
            }
            // The head: hair behind, a face with a narrow chin, the fringe, the visor above it, points on top.
            float hh=head/2.62f,hw=hh*1.02f;var face=Q(feet,turn*.006f,top+hh*1.02f);
            var back=new List<DrawPoint>();
            for(int i=0;i<=12;i++){float a=MathF.PI*i/12;back.Add(Q(face,MathF.Cos(a)*hw*1.27f,hh*.10f+MathF.Sin(a)*hh*1.05f));}
            float fall=.62f+look.HairFall;
            foreach(var (x,y) in new[]{(-1.30f,-fall*.55f),(-1.12f,-fall*.45f),(-1.08f,-fall),(-.80f,-fall*.75f),(.80f,-fall*.75f),(1.08f,-fall),(1.12f,-fall*.45f),(1.30f,-fall*.55f)})back.Add(Q(face,x*hw,y*hh));
            Polygon(back,Edge(hair),part+" hair",hair);
            var jaw=new List<DrawPoint>();
            for(int i=0;i<36;i++){float a=MathF.Tau*i/36,x=MathF.Cos(a),y=MathF.Sin(a);if(y<0)x*=1-.40f*y*y;jaw.Add(Q(face,x*hw,y*hh*(y<0 ? 1.02f : .80f)));}
            Cover(jaw);Polygon(jaw,Edge(skin),part+" head",skin);
            // Hair that stands up over the visor, in big points; every point leans outward.
            int points=Math.Max(3,level==2 ? look.HairPoints-2 : look.HairPoints);float rise=look.HairRise*3.4f;
            var crown=new List<DrawPoint>{Q(face,-hw*1.24f,hh*.40f)};
            for(int i=0;i<points;i++)
            {
                float k=(i+.5f)/points*2-1,edge=(i+1f)/points*2-1;
                crown.Add(Q(face,k*1.34f*hw,hh*(.84f+rise*(1-.38f*k*k))));
                if(i<points-1)crown.Add(Q(face,edge*1.04f*hw,hh*(.84f+rise*.42f*(1-.5f*edge*edge))));
            }
            crown.Add(Q(face,hw*1.24f,hh*.40f));
            Cover(crown);Polygon(crown,Edge(hair),part+" hair",hair);
            if(look.Horns is {} ties)foreach(float side in new[]{-1f,1f})
            {
                // Two locks wound into horns, leaning outward.
                var foot=Q(face,side*hw*.74f,hh*.86f);var horn=new[]{Q(foot,-.050f,-.010f),Q(foot,side*.012f-.030f,.055f),Q(foot,side*.062f,.118f),Q(foot,side*.012f+.038f,.045f),Q(foot,.050f,-.010f)};
                Cover(horn);Polygon(horn,Edge(hair),part+" horn",hair);
                if(full){Line(Q(foot,-.034f,.030f),Q(foot,.040f,.018f),ink,part+" horn turn",.2f,.7f);Line(Q(foot,side*.030f-.020f,.066f),Q(foot,side*.030f+.022f,.056f),ink,part+" horn turn",.2f,.7f);}
                Line(Q(foot,-.050f,-.004f),Q(foot,.050f,-.004f),Own(ties),part+" tie",0,1.6f);
            }
            if(full)
            {
                // The fringe: loose points under the visor, over the forehead.
                var fringe=new List<DrawPoint>{Q(face,-hw*1.12f,hh*.52f),Q(face,-hw*1.10f,-hh*.10f)};
                foreach(var (x,y) in new[]{(-.80f,.30f),(-.62f,.06f),(-.42f,.34f),(-.14f,.10f),(.06f,.34f),(.34f,.08f),(.50f,.34f),(.74f,.08f),(.84f,.30f)})fringe.Add(Q(face,x*hw,y*hh));
                fringe.Add(Q(face,hw*1.10f,-hh*.10f));fringe.Add(Q(face,hw*1.12f,hh*.52f));
                Cover(fringe);Fill(fringe.Append(fringe[0]).ToList(),hair,part+" hair");Stroke(fringe,ink,part+" fringe",.5f);
            }
            if(look.Visor is {} visor)
            {
                var glass=Own(visor);var frame=Own(look.VisorFrame ?? visor);var band=new List<DrawPoint>();
                for(int i=0;i<=8;i++){float k=i/4f-1;band.Add(Q(face,k*hw*1.26f,hh*(.92f-.10f*k*k)));}
                for(int i=8;i>=0;i--){float k=i/4f-1;band.Add(Q(face,k*hw*1.26f,hh*(.48f-.06f*k*k)));}
                Cover(band);Polygon(band,full ? frame : Shade(glass,.86f),part+" visor",glass);
                if(level>=4)foreach(float side in new[]{-1f,1f})Ellipse(Q(face,side*hw*1.28f,hh*.66f),.018f*u/Aspect,.026f*u,frame,part+" visor button",glass);
            }
            // The face: big upright eyes under a dark lash, a small calm mouth; a smile only when it is happy.
            var eyes=Own(look.Eyes);
            foreach(float side in new[]{-1f,1f})
            {
                var eye=Q(face,(side*.45f+turn*.05f)*hw,-.22f*hh);float w=.21f*hw,t=.27f*hh;
                using(OneEye(side))
                {
                if(!full){Dot(eye,MathF.Max(.012f,.018f*u),ink,part+" eye");continue;}
                Solid(eye,w,t,DrawColor.Hex("fdfdfa"),part+" eye white");
                Solid(eye,w*.72f,t*.88f,eyes,part+" eye");
                Solid(Q(eye,0,t*.08f),w*.34f,t*.46f,ink,part+" pupil");
                if(level>=4)Solid(Q(eye,-w*.30f,t*.42f),w*.22f,t*.22f,DrawColor.Hex("ffffff"),part+" eye light");
                }
                Line(Q(eye,-w*1.12f,t*(side<0 ? .55f : .85f)),Q(eye,w*1.12f,t*(side<0 ? .85f : .55f)),ink,part+" lash",-.22f,.75f);
            }
            if(full)
            {
                var m=Q(face,turn*.05f*hw,-.70f*hh);float w=(joy ? .30f : .24f)*hw;Line(Q(m,-w,0),Q(m,w,0),Shade(skin,.50f),part+" mouth",joy ? .45f : .04f,.6f);
                if(level>=4)Line(Q(face,0,-.44f*hh),Q(face,.05f*hw,-.50f*hh),Shade(skin,.72f),part+" nose",0,.5f);
            }
            void Solid(DrawPoint at,float w,float t,DrawColor c,string name)
            {
                w*=u;t*=u;Press(at,w,t,c,name);Part(name,at,w*2/Aspect,t*2);
            }
            // The figure's own lines are finer than those of a big simple shape.
            int from=begins[^1];begins.RemoveAt(begins.Count-1);
            if(full)for(int i=from;i<strokes.Count;i++)if(!strokes[i].Fill && strokes[i].Color==ink && strokes[i].Length>.03f)strokes[i]=strokes[i] with{Width=strokes[i].Width*.62f};
            Part(part+" figure",Q(feet,0,.5f),.34f*u/Aspect,u);
        }
        // A pet held up in both hands, or handed a fruit, or walked by the hand: the two kinds of figures together.
        private void GardenerAndMe()
        {
            bool rich=level>=4,lively=level>=5;
            switch(r.Theme==TamagochiDrawingThemes.Walk ? "walk" : GardenerStory(r))
            {
                case "walk": // hand in hand
                    Person4(P(.34f,.90f),.90f,Gardener,"gardener",right:P(.535f,.62f),joy:rich);
                    Pet(P(.70f,.90f),.50f,MyLook,"me",turn:-1,left:P(.545f,.63f),wave:true,joy:rich);
                    if(lively)Heart(P(.62f,.16f),.055f,"red");
                    break;
                case "hug": // carried in both arms
                {
                    Person4(P(.5f,.96f),.96f,Gardener,"gardener",right:P(.60f,.66f),left:P(.40f,.66f),joy:true);
                    Pet(P(.5f,.80f),.36f,MyLook,"me",Doing.Sit,wave:true,joy:true,lamp:false);
                    var glove=Own(Gardener.Gloves ?? Gardener.Skin);
                    foreach(float side in new[]{-1f,1f}){var hold=P(.5f+side*.085f,.76f);Cover(Ring(hold,.034f,.042f));Ellipse(hold,.034f,.042f,DrawColor.Hex("352f38"),"gardener hand",glove);}
                    if(rich)Flower(P(.13f,.72f),.60f,"pink");
                    if(lively){Heart(P(.17f,.22f),.085f,"red");Star(P(.86f,.24f),.075f);Flower(P(.87f,.74f),.56f,"yellow");}
                    break;
                }
                    break;
                case "gift": // a fruit from hand to paw
                    Person4(P(.30f,.92f),.92f,Gardener,"gardener",right:P(.485f,.60f),joy:rich);
                    Pet(P(.72f,.92f),.52f,MyLook,"me",turn:-1,left:P(.585f,.66f),joy:true);
                    Fruit(P(.535f,.58f),.30f,r.Memory is {} m && m.Contains("food-") ? "" : FruitKinds.Heart);
                    if(lively)Heart(P(.70f,.14f),.055f,"red");
                    break;
                default: // the gardener alone, waving
                    Tilted(rnd.Signed()*.07f,()=>Person4(P(.5f,.94f),.94f,Gardener,"gardener",wave:true,joy:rich));
                    if(rich)Flower(P(.16f,.70f),.62f,"red");
                    if(lively){Butterfly(P(.17f,.20f),.10f,"orange");Flower(P(.85f,.76f),.50f,"yellow");}
                    break;
            }
        }
    }
    // What the gardener does in the picture: from the memory if there is one, otherwise each picture its own.
    internal static string GardenerStory(TamagochiDrawingRecord r)
    {
        if(r.Level<=2)return "wave";
        if(r.Memory is {} memory && memory.Contains("food-"))return "gift";
        return (((r.Seed%3)+3)%3) switch{0=>"wave",1=>"hug",_=>"gift"};
    }
}
