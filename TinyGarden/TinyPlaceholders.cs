using System;
using System.IO;
using Godot;

namespace Mori.Tiny;

// Temporary pictures drawn in code (no external art), so the prototype runs before any PNG
// exists. They are original soft shapes; every one can be replaced by a PNG of the same name.
public static class TinyPlaceholders
{
    public const int ChaoCanvas=192;
    private sealed class Canvas
    {
        // Pixels are kept in managed memory and handed to Godot once (no per-pixel engine calls).
        public readonly Color[] Pixels;public readonly int W,H;
        public Canvas(int w,int h,Color? fill=null){W=w;H=h;Pixels=new Color[w*h];Array.Fill(Pixels,fill ?? new Color(0,0,0,0));}
        public Image Image
        {
            get
            {
                var bytes=new byte[W*H*4];
                for(int i=0;i<Pixels.Length;i++){var p=Pixels[i];bytes[i*4]=(byte)Mathf.Clamp(p.R*255+.5f,0,255);bytes[i*4+1]=(byte)Mathf.Clamp(p.G*255+.5f,0,255);bytes[i*4+2]=(byte)Mathf.Clamp(p.B*255+.5f,0,255);bytes[i*4+3]=(byte)Mathf.Clamp(p.A*255+.5f,0,255);}
                return Image.CreateFromData(W,H,false,Image.Format.Rgba8,bytes);
            }
        }
        public void Set(int x,int y,Color c)=>Pixels[y*W+x]=c;
        private void Put(int x,int y,Color c,float a)
        {
            if(a<=0 || x<0 || y<0 || x>=W || y>=H)return;
            a=Mathf.Clamp(a*c.A,0,1);var d=Pixels[y*W+x];float outA=a+d.A*(1-a);
            if(outA<=0)return;
            Pixels[y*W+x]=new Color((c.R*a+d.R*d.A*(1-a))/outA,(c.G*a+d.G*d.A*(1-a))/outA,(c.B*a+d.B*d.A*(1-a))/outA,outA);
        }
        // Fills a shape given as a signed distance in pixels (negative inside), anti-aliased.
        public void Fill(Func<float,float,float> sdf,Color c,float x0,float y0,float x1,float y1)
        {
            for(int y=Math.Max(0,(int)y0-1);y<=Math.Min(H-1,(int)y1+1);y++)for(int x=Math.Max(0,(int)x0-1);x<=Math.Min(W-1,(int)x1+1);x++)
                Put(x,y,c,Mathf.Clamp(.5f-sdf(x+.5f,y+.5f),0,1));
        }
        public void Ellipse(float cx,float cy,float rx,float ry,Color c,float angle=0)
        {
            float cos=Mathf.Cos(angle),sin=Mathf.Sin(angle),r=Mathf.Max(rx,ry);
            Fill((x,y)=>{float dx=x-cx,dy=y-cy,u=(dx*cos+dy*sin)/rx,v=(-dx*sin+dy*cos)/ry;return (Mathf.Sqrt(u*u+v*v)-1)*Mathf.Min(rx,ry);},c,cx-r,cy-r,cx+r,cy+r);
        }
        public void Outlined(float cx,float cy,float rx,float ry,Color c,float angle=0,float line=2.2f)
        {Ellipse(cx,cy,rx+line,ry+line,c.Darkened(.42f),angle);Ellipse(cx,cy,rx,ry,c,angle);}
        public void Polygon(Vector2[] p,Color c)
        {
            float x0=float.MaxValue,y0=float.MaxValue,x1=float.MinValue,y1=float.MinValue;foreach(var v in p){x0=Mathf.Min(x0,v.X);y0=Mathf.Min(y0,v.Y);x1=Mathf.Max(x1,v.X);y1=Mathf.Max(y1,v.Y);}
            float area=0;for(int i=0;i<p.Length;i++){var a=p[i];var b=p[(i+1)%p.Length];area+=a.X*b.Y-b.X*a.Y;}float sign=area>0 ? 1 : -1;
            Fill((x,y)=>{float worst=float.MinValue;for(int i=0;i<p.Length;i++){var a=p[i];var b=p[(i+1)%p.Length];var e=b-a;var n=new Vector2(e.Y,-e.X).Normalized()*sign;worst=Mathf.Max(worst,(new Vector2(x,y)-a).Dot(n));}return worst;},c,x0,y0,x1,y1);
        }
    }

    public static int FrameCount(string state)=>state switch{"walk"=>4,"eat"=>2,"happy"=>2,"sleep"=>2,"idle"=>2,"sad"=>2,_=>2};
    private static readonly Color Orb=new("f3d35a"),Cheek=new("f2a3b5"),Ink=new("2c2b3a"),Shine=new(1,1,1,.92f);

    // One frame of the placeholder Chao, feet at the bottom centre of a 192 × 192 canvas.
    public static Image Chao(string state,string direction,int frame,Color body)
    {
        var c=new Canvas(ChaoCanvas,ChaoCanvas);float cx=96,ground=184;
        bool side=direction=="side",back=direction=="back";
        float bob=state switch{"idle"=>frame==1 ? 2 : 0,"walk"=>frame%2==1 ? -5 : 0,"happy"=>frame==1 ? -16 : -4,"eat"=>frame==1 ? 1 : 0,_=>0};
        float lower=state switch{"sit"=>16,"eat"=>16,"sleep"=>34,"sad"=>6,_=>0};
        float squash=state=="sleep" ? 1.18f : 1;
        var dark=body.Darkened(.18f);var light=body.Lightened(.25f);
        float bodyY=ground-34-lower+bob,headY=bodyY-50+(state=="sleep" ? 18 : 0)+(state=="sad" ? 4 : 0);float headX=cx+(side ? 8 : 0);
        // Feet.
        if(state=="sleep"){c.Outlined(cx-30,ground-8,15,9,dark);c.Outlined(cx+30,ground-8,15,9,dark);}
        else if(state is "sit" or "eat"){c.Outlined(cx-24,ground-9,13,10,dark,-.3f);c.Outlined(cx+24,ground-9,13,10,dark,.3f);}
        else if(side)
        {
            float swing=state=="walk" ? (frame switch{0=>12,1=>0,2=>-12,_=>0}) : 0;float lift=state=="walk" && frame%2==1 ? 6 : 0;
            c.Outlined(cx-4-swing,ground-8,16,9,dark.Darkened(.1f));c.Outlined(cx+6+swing,ground-8-lift,16,9,dark);
        }
        else
        {
            float l=state=="walk" && frame==1 ? 7 : 0,r=state=="walk" && frame==3 ? 7 : 0;
            c.Outlined(cx-20,ground-8-l,14,9,dark);c.Outlined(cx+20,ground-8-r,14,9,dark);
        }
        // Body and arms.
        float armUp=state=="happy" ? 1 : 0;
        if(!side){c.Outlined(cx-40,bodyY-6-armUp*30,10,16,body,armUp>0 ? -.9f : .5f);c.Outlined(cx+40,bodyY-6-armUp*30,10,16,body,armUp>0 ? .9f : -.5f);}
        c.Outlined(cx,bodyY,36*squash,32/squash,body);
        if(!back && !side)c.Ellipse(cx,bodyY+6,20,16,light);
        if(side)c.Outlined(cx-6,bodyY-4-armUp*26,10,16,body,armUp>0 ? -.6f : .4f);
        // Small wings on the back or the sides.
        if(back){c.Outlined(cx-22,bodyY-18,14,9,light,-.5f);c.Outlined(cx+22,bodyY-18,14,9,light,.5f);}
        // Head: a soft drop with a rounded point.
        c.Outlined(headX,headY,48*squash,40/squash,body);
        c.Polygon(new[]{new Vector2(headX-20,headY-28),new Vector2(headX+20,headY-28),new Vector2(headX+(side ? -10 : 0),headY-62)},body);
        c.Ellipse(headX+(side ? -10 : 0),headY-60,6,6,body);
        // Floating orb above the point.
        float orbY=headY-84+(state=="idle" && frame==1 ? 2 : 0)+(state=="happy" ? -4 : 0);
        c.Outlined(headX+(side ? -10 : 0),orbY,10,10,state=="sad" ? new Color("9fb6d8") : Orb,0,1.6f);
        if(back)return c.Image;
        // Face.
        float eyeY=headY+2;var eyes=side ? new[]{headX+22} : new[]{headX-17,headX+17};
        bool closed=state is "sleep" or "blink",smile=state=="happy",droop=state=="sad";
        foreach(float ex in eyes)
        {
            if(closed){c.Ellipse(ex,eyeY+4,9,2.2f,Ink);continue;}
            if(smile){c.Ellipse(ex,eyeY+2,9,7,Ink);c.Ellipse(ex,eyeY+6,10,7,body);continue;}
            c.Ellipse(ex,eyeY,side ? 6 : 8,11,Ink);c.Ellipse(ex+2,eyeY-4,2.6f,3.4f,Shine);
            if(droop)c.Ellipse(ex,eyeY-9,11,7,body);
        }
        if(!side){c.Ellipse(headX-30,headY+14,7,4,Cheek);c.Ellipse(headX+30,headY+14,7,4,Cheek);}
        if(state=="eat" && frame==1)c.Ellipse(headX+(side ? 26 : 0),headY+20,7,6,Ink);
        if(state=="eat" && frame==0)c.Ellipse(headX+(side ? 26 : 0),headY+20,6,2,Ink);
        if(droop)c.Ellipse(eyes[0]-4,eyeY+16,3,5,new Color("8fc7ff"));
        return c.Image;
    }

    // Garden backdrop: grass, mown lawn, hedge ring and a little path. Pond, trees and flowers are separate pictures.
    public static Image Background(TinyGardenLayout layout)
    {
        int w=(int)layout.Size.X,h=(int)layout.Size.Y;var c=new Canvas(w,h,new Color("5f9e58"));
        var lawn=new Color("8ccf6e");
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)
        {
            float dx=(x-layout.LawnCentre.X)/(layout.LawnRadii.X+26),dy=(y-layout.LawnCentre.Y)/(layout.LawnRadii.Y+26);float d=dx*dx+dy*dy;
            float stripe=((x/48+y/48)%2==0) ? .025f : 0;float noise=Mathf.Sin(x*.37f+y*.11f)*Mathf.Sin(y*.29f-x*.07f)*.02f;
            var g=d<1 ? lawn.Lightened(stripe+noise) : new Color("5f9e58").Darkened(Mathf.Clamp((d-1)*.25f,0,.25f)-noise);
            c.Set(x,y,g);
        }
        // Hedge bumps around the lawn.
        for(int i=0;i<64;i++)
        {
            float a=i*Mathf.Tau/64;var p=layout.LawnCentre+new System.Numerics.Vector2(Mathf.Cos(a)*(layout.LawnRadii.X+40),Mathf.Sin(a)*(layout.LawnRadii.Y+34));
            c.Outlined(p.X,p.Y,34,24,new Color("4f8f4c"),0,2);c.Ellipse(p.X-6,p.Y-8,14,8,new Color("63a65c"));
        }
        // Stepping stones from the bottom edge towards the cushion.
        for(int i=0;i<5;i++){float t=i/4f;c.Outlined(Mathf.Lerp(640,780,t),Mathf.Lerp(740,650,t),20,11,new Color("d8d0bd"),.2f,1.6f);}
        return c.Image;
    }
    public static Image Pond(TinyGardenLayout layout)
    {
        int w=(int)(layout.PondRadii.X*2+40),h=(int)(layout.PondRadii.Y*2+40);var c=new Canvas(w,h);float cx=w/2f,cy=h/2f;
        c.Ellipse(cx,cy+4,layout.PondRadii.X+14,layout.PondRadii.Y+12,new Color("b9a98a"));
        c.Ellipse(cx,cy,layout.PondRadii.X+4,layout.PondRadii.Y+3,new Color("3d8fbf"));
        c.Ellipse(cx,cy-6,layout.PondRadii.X-10,layout.PondRadii.Y-12,new Color("5fb4dc"));
        c.Ellipse(cx-50,cy-18,30,6,new Color(1,1,1,.35f),-.1f);c.Ellipse(cx+40,cy+12,18,4,new Color(1,1,1,.25f));
        c.Outlined(cx+70,cy+8,16,9,new Color("6dbb63"),0,1.5f);c.Outlined(cx-80,cy+20,12,7,new Color("6dbb63"),0,1.5f);c.Ellipse(cx+74,cy+5,4,3,new Color("f6b6d0"));
        return c.Image;
    }
    // Tree: trunk base at the bottom centre.
    public static Image Tree(int seed)
    {
        var c=new Canvas(240,280);float cx=120,ground=272;var r=new Random(seed);
        c.Ellipse(cx,ground-6,40,10,new Color(0,0,0,.18f));
        c.Polygon(new[]{new Vector2(cx-18,ground-4),new Vector2(cx+18,ground-4),new Vector2(cx+11,ground-120),new Vector2(cx-11,ground-120)},new Color("8a6343"));
        var leaf=new Color("4f9f4f");
        foreach(var (x,y,s) in new[]{(0f,-170f,62f),(-52f,-140f,48f),(52f,-138f,50f),(-30f,-205f,44f),(34f,-208f,46f),(0f,-120f,44f)})
            c.Outlined(cx+x,ground+y,s,s*.86f,leaf.Lightened((float)r.NextDouble()*.12f),0,2.4f);
        for(int i=0;i<5;i++)c.Outlined(cx-60+(float)r.NextDouble()*120,ground-220+(float)r.NextDouble()*110,8,8,new Color("f08c5a"),0,1.4f);
        return c.Image;
    }
    public static Image Flower(int seed)
    {
        var c=new Canvas(56,56);var colours=new[]{new Color("f7a8c8"),new Color("fff2a0"),new Color("b8c8ff"),new Color("ffffff")};var petal=colours[Math.Abs(seed)%colours.Length];
        c.Ellipse(28,44,4,9,new Color("4f9f4f"));
        for(int i=0;i<5;i++){float a=i*Mathf.Tau/5;c.Outlined(28+Mathf.Cos(a)*9,24+Mathf.Sin(a)*9,7,7,petal,0,1.2f);}
        c.Ellipse(28,24,5,5,new Color("f3c24a"));return c.Image;
    }
    public static Image Cushion()
    {
        var c=new Canvas(150,90);c.Ellipse(75,62,64,18,new Color(0,0,0,.15f));c.Outlined(75,52,62,26,new Color("e7a3b8"),0,2.5f);c.Ellipse(75,46,46,15,new Color("f4c3d1"));
        return c.Image;
    }
    public static Image Fruit(string kind)
    {
        var c=new Canvas(56,56);
        switch(kind)
        {
            case FruitKinds.Blue:c.Polygon(new[]{new Vector2(12,14),new Vector2(44,14),new Vector2(44,46),new Vector2(12,46)},new Color("4f86d8"));break;
            case FruitKinds.Yellow:c.Polygon(new[]{new Vector2(28,8),new Vector2(48,46),new Vector2(8,46)},new Color("f2cf3a"));break;
            case FruitKinds.Red:c.Outlined(28,30,18,17,new Color("e2544e"));break;
            case FruitKinds.Green:c.Polygon(new[]{new Vector2(28,6),new Vector2(48,28),new Vector2(28,50),new Vector2(8,28)},new Color("57b45a"));break;
            case FruitKinds.Moonblossom:for(int i=0;i<5;i++){float a=i*Mathf.Tau/5;c.Outlined(28+Mathf.Cos(a)*10,30+Mathf.Sin(a)*10,8,8,new Color("cdb6f2"),0,1.2f);}c.Ellipse(28,30,6,6,new Color("fff6c8"));break;
            default:c.Outlined(28,31,18,16,new Color("f29a6b"));c.Ellipse(33,13,8,4,new Color("5aa64f"),-.5f);break;
        }
        c.Ellipse(21,22,5,3,new Color(1,1,1,.45f),-.5f);
        return c.Image;
    }
    public static Image Heart()
    {
        var c=new Canvas(44,40);var red=new Color("f2667f");c.Ellipse(14,14,10,10,red);c.Ellipse(30,14,10,10,red);
        c.Polygon(new[]{new Vector2(5,18),new Vector2(39,18),new Vector2(22,37)},red);c.Ellipse(12,11,3,2,new Color(1,1,1,.6f));return c.Image;
    }
    // File name an artist uses to replace a fruit picture.
    public static string FruitFile(string kind)=>"items/fruit_"+kind.ToLowerInvariant().Replace(" fruit","").Replace(' ','_')+".png";

    // Writes every placeholder as a PNG template with its real file name (sizes and pivots to copy).
    public static int ExportTemplates(string directory,TinyGardenLayout layout)
    {
        int written=0;void Save(Image image,string name){string path=Path.Combine(directory,name);Directory.CreateDirectory(Path.GetDirectoryName(path)!);image.SavePng(path);written++;}
        foreach(string state in TinySprites.States)foreach(string dir in new[]{"front","back","side"})
        {
            if(state is not ("idle" or "walk") && dir!="front")continue;
            for(int i=0;i<FrameCount(state);i++)Save(Chao(state,dir,i,new Color("8fc4ef")),$"chao/{state}_{dir}_{i}.png");
        }
        foreach(string dir in new[]{"front","side"})Save(Chao("blink",dir,0,new Color("8fc4ef")),$"chao/blink_{dir}_0.png");
        Save(Background(layout),"garden/background.png");Save(Pond(layout),"garden/pond.png");Save(Tree(1),"garden/tree_0.png");Save(Tree(2),"garden/tree_1.png");
        for(int i=0;i<4;i++)Save(Flower(i),$"garden/flower_{i}.png");
        Save(Cushion(),"garden/rest_spot.png");Save(Heart(),"fx/heart.png");
        foreach(string kind in new[]{FruitKinds.Garden,FruitKinds.Blue,FruitKinds.Yellow,FruitKinds.Red,FruitKinds.Green,FruitKinds.Moonblossom})Save(Fruit(kind),FruitFile(kind));
        return written;
    }
}
