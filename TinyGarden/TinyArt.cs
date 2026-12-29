using System;
using System.Collections.Generic;
using Godot;
using Canvas=Mori.Tiny.TinyPlaceholders.Canvas;

namespace Mori.Tiny;

// Built-in pictures of the 2D world, drawn in code (original soft shapes, no external art). Every one
// has a file name; a PNG with that name in an art folder replaces it (TinySprites, Art/README.md).
//   shared/terrain/<surface>.png  128 × 128 seamless tiles
//   shared/…, areas/<area id>/…    objects: the base (ground contact) is the bottom centre, 6 px up
//   player/<state>_<dir>_<n>.png   the player; creatures/<kind>_<n>.png; tamagochi/egg.png, tamagochi/cocoon.png
public static class TinyArt
{
    public const int Tile=128,BaseMargin=6;
    private static Color C(string hex)=>new(hex);

    // ---- Seamless noise for tiles (value noise on a lattice that wraps every `period` cells) ----
    private static float Hash(int x,int y,int seed){unchecked{uint h=(uint)(x*374761393+y*668265263+seed*1442695041);h=(h^(h>>13))*1274126177u;return (h^(h>>16))/(float)uint.MaxValue;}}
    private static float Noise(float x,float y,int period,int seed)
    {
        float fx=x*period/Tile,fy=y*period/Tile;int x0=(int)MathF.Floor(fx),y0=(int)MathF.Floor(fy);float tx=fx-x0,ty=fy-y0;
        tx=tx*tx*(3-2*tx);ty=ty*ty*(3-2*ty);
        float H(int a,int b)=>Hash(((a%period)+period)%period,((b%period)+period)%period,seed);
        return Mathf.Lerp(Mathf.Lerp(H(x0,y0),H(x0+1,y0),tx),Mathf.Lerp(H(x0,y0+1),H(x0+1,y0+1),tx),ty);
    }
    private static float Fbm(float x,float y,int seed)=>Noise(x,y,4,seed)*.5f+Noise(x,y,8,seed+1)*.3f+Noise(x,y,16,seed+2)*.2f;

    // ---- Ground tiles ----
    public static string TileFile(TinySurface s)=>"shared/terrain/"+s.ToString().ToLowerInvariant()+".png";
    public static Image Ground(TinySurface surface)
    {
        var c=new Canvas(Tile,Tile);int seed=(int)surface*31+7;
        Color Shade(Color a,Color b,float t)=>a.Lerp(b,Mathf.Clamp(t,0,1));
        for(int y=0;y<Tile;y++)for(int x=0;x<Tile;x++)
        {
            float n=Fbm(x,y,seed);Color col;
            switch(surface)
            {
                case TinySurface.Grass:col=Shade(C("5fae4c"),C("7cc85d"),n*1.3f-.15f);break;
                case TinySurface.Lawn:col=Shade(C("74c05a"),C("8fd56e"),n*1.2f-.1f);break;
                case TinySurface.Meadow:col=Shade(C("86b956"),C("a5cf6a"),n*1.3f-.15f);break;
                case TinySurface.Dirt:col=Shade(C("9b7449"),C("b78e5d"),n*1.4f-.2f);break;
                case TinySurface.Path:col=Shade(C("cdb184"),C("e2cc9f"),n*1.3f-.15f);break;
                case TinySurface.Sand:col=Shade(C("e6cf93"),C("f3e2b0"),n*1.3f-.15f);break;
                case TinySurface.WetSand:col=Shade(C("c3a874"),C("d6bd8a"),n*1.3f-.15f);break;
                case TinySurface.Track:col=Shade(C("b9653f"),C("d07b52"),n*1.3f-.15f);break;
                case TinySurface.Moss:col=Shade(C("5c8a46"),C("7aa75a"),n*1.4f-.2f);break;
                case TinySurface.Cliff:col=Shade(C("7d7768"),C("9a9381"),n*1.3f-.15f);break;
                case TinySurface.Shallow:col=Shade(C("5cc0d5"),C("7fd4e2"),n*1.3f-.15f);break;
                case TinySurface.Deep:col=Shade(C("2a77a8"),C("3a8dbd"),n*1.3f-.15f);break;
                case TinySurface.Wood:col=Shade(C("9b6c40"),C("b5834f"),Noise(x,y*.15f,16,seed)*1.2f-.1f);break;
                case TinySurface.Stone:col=C("aaa392");break;
                case TinySurface.Plaza:col=C("d8cdb6");break;
                default:col=C("a7ae9c");break;
            }
            c.Set(x,y,col);
        }
        var random=new Random(seed);
        switch(surface)
        {
            case TinySurface.Grass:case TinySurface.Lawn:case TinySurface.Meadow:
                // Short blades, wrapped at the tile edge so the tile repeats without seams.
                for(int i=0;i<70;i++)
                {
                    float x=random.Next(Tile),y=random.Next(Tile);var blade=(surface==TinySurface.Meadow ? C("6f9f44") : C("4f9a3f")).Lightened((float)random.NextDouble()*.25f);
                    foreach(var (ox,oy) in Wraps(x,y,6))c.Capsule(x+ox,y+oy,x+ox+random.Next(-2,3),y+oy-5,1.1f,blade);
                }
                if(surface==TinySurface.Meadow)for(int i=0;i<10;i++){float x=random.Next(Tile),y=random.Next(Tile);foreach(var (ox,oy) in Wraps(x,y,3))c.Ellipse(x+ox,y+oy,1.6f,1.6f,i%2==0 ? C("fff2a8") : C("f5c2d8"));}
                break;
            case TinySurface.Dirt:case TinySurface.Path:case TinySurface.Sand:case TinySurface.WetSand:case TinySurface.Track:
                for(int i=0;i<(surface==TinySurface.Dirt ? 26 : 16);i++)
                {
                    float x=random.Next(Tile),y=random.Next(Tile),r=1+(float)random.NextDouble()*(surface==TinySurface.Dirt ? 3 : 1.6f);
                    var pebble=surface is TinySurface.Sand or TinySurface.WetSand ? C("fff7dd") : C("8a6a45").Lightened((float)random.NextDouble()*.4f);
                    foreach(var (ox,oy) in Wraps(x,y,r+2))c.Ellipse(x+ox,y+oy,r*1.3f,r,pebble);
                }
                break;
            case TinySurface.Stone:
                // Cobbles in staggered rows (four per row, wrapped).
                for(int row=0;row<4;row++)for(int k=0;k<4;k++)
                {
                    float x=k*32+(row%2)*16+16,y=row*32+16;var stone=C("bdb6a4").Lightened((float)random.NextDouble()*.12f-.04f);
                    foreach(var (ox,oy) in Wraps(x,y,18)){c.Ellipse(x+ox,y+oy+1,15,13,C("8b8473"));c.Ellipse(x+ox,y+oy,14,12,stone);c.Ellipse(x+ox-4,y+oy-4,5,3,new Color(1,1,1,.18f));}
                }
                break;
            case TinySurface.Plaza:case TinySurface.Floor:
                int size=surface==TinySurface.Plaza ? 32 : 64;var grout=surface==TinySurface.Plaza ? C("b7ab92") : C("7f8a78");
                for(int y=0;y<Tile;y+=size)for(int x=0;x<Tile;x+=size)
                {
                    var tile=(surface==TinySurface.Plaza ? C("ddd2bb") : C("a9b29f")).Lightened(((x/size+y/size)%2)*.05f+(float)random.NextDouble()*.03f);
                    c.Box(x+1.5f,y+1.5f,x+size-1.5f,y+size-1.5f,tile,3);
                }
                for(int i=0;i<Tile;i++)for(int k=0;k<Tile;k+=size){c.Set(i,k,grout);c.Set(k,i,grout);}
                if(surface==TinySurface.Floor)for(int i=0;i<5;i++){float x=random.Next(Tile),y=random.Next(Tile);foreach(var (ox,oy) in Wraps(x,y,10))c.Ellipse(x+ox,y+oy,8,4,new Color(.35f,.55f,.3f,.45f));}
                break;
            case TinySurface.Wood:
                for(int y=0;y<Tile;y+=16)for(int x=0;x<Tile;x++)c.Set(x,y,C("6e4a2a"));
                break;
            case TinySurface.Cliff:
                for(int y=0;y<Tile;y+=21)for(int x=0;x<Tile;x++)c.Set(x,(y+(int)(Noise(x,y,8,seed+5)*6))%Tile,C("6a6457"));
                break;
            case TinySurface.Shallow:case TinySurface.Deep:
                var line=surface==TinySurface.Shallow ? new Color(1,1,1,.35f) : new Color(.75f,.9f,1,.22f);
                for(int i=0;i<12;i++){float x=random.Next(Tile),y=random.Next(Tile),w=6+random.Next(10);foreach(var (ox,oy) in Wraps(x,y,w+2))c.Capsule(x+ox-w,y+oy,x+ox+w,y+oy,1.1f,line);}
                break;
        }
        return c.Image;
    }
    // The positions at which a mark must also be drawn so that it continues across the tile's edges.
    private static IEnumerable<(float,float)> Wraps(float x,float y,float r)
    {
        foreach(int dx in new[]{-Tile,0,Tile})foreach(int dy in new[]{-Tile,0,Tile})
            if(x+dx+r>=0 && x+dx-r<=Tile && y+dy+r>=0 && y+dy-r<=Tile)yield return (dx,dy);
    }

    // ---- Objects ----
    private static readonly Color Leaf=C("4f9f4f"),Bark=C("86603f"),Rock=C("9c9583"),Outline=C("2f3a33");
    private static void Shadow(Canvas c,float cx,float gy,float rx,float ry=0)=>c.Ellipse(cx,gy,rx,ry>0 ? ry : rx*.3f,new Color(0,0,0,.2f));
    private static Image TreeRound(int seed,Color leaf,bool fruit,float trunkH=110,float crown=1)
    {
        var c=new Canvas(250,300);float cx=125,g=300-BaseMargin;var r=new Random(seed);
        Shadow(c,cx,g-2,64,16);
        c.Polygon(new[]{new Vector2(cx-17,g),new Vector2(cx+17,g),new Vector2(cx+10,g-trunkH),new Vector2(cx-10,g-trunkH)},Bark);
        c.Capsule(cx-4,g-6,cx-6,g-trunkH+10,3,Bark.Lightened(.18f));
        foreach(var (x,y,s) in new[]{(0f,-170f,64f),(-54f,-138f,50f),(54f,-136f,52f),(-30f,-208f,46f),(34f,-212f,48f),(0f,-124f,46f)})
            c.Outlined(cx+x*crown,g+y*crown+(1-crown)*60,s*crown,s*.86f*crown,leaf.Lightened((float)r.NextDouble()*.12f),0,2.4f);
        c.Ellipse(cx-26,g-210*crown+(1-crown)*60,26*crown,12*crown,new Color(1,1,1,.13f));
        if(fruit)for(int i=0;i<6;i++)c.Outlined(cx-62+(float)r.NextDouble()*124,g-222+(float)r.NextDouble()*110,8,8,C("f08c5a"),0,1.4f);
        return c.Image;
    }
    private static Image Pine(int seed)
    {
        var c=new Canvas(180,300);float cx=90,g=300-BaseMargin;Shadow(c,cx,g-2,46,12);
        c.Box(cx-9,g-60,cx+9,g,Bark);
        for(int i=0;i<4;i++){float y=g-50-i*52,w=78-i*14;c.Polygon(new[]{new Vector2(cx-w-3,y+3),new Vector2(cx+w+3,y+3),new Vector2(cx,y-92)},Outline);c.Polygon(new[]{new Vector2(cx-w,y),new Vector2(cx+w,y),new Vector2(cx,y-88)},C("3f8550").Lightened(i*.04f));c.Polygon(new[]{new Vector2(cx-w*.5f,y-8),new Vector2(cx,y-8),new Vector2(cx-8,y-70)},new Color(1,1,1,.08f));}
        return c.Image;
    }
    private static Image Palm(int seed)
    {
        var c=new Canvas(260,320);float cx=130,g=320-BaseMargin;Shadow(c,cx+10,g-2,50,12);
        for(int i=0;i<9;i++){float t=i/8f;float x=cx+MathF.Sin(t*1.4f)*30,y=g-t*210;c.Outlined(x,y,13-t*3,10,C("a8814f").Darkened(i%2*.08f),0,1.6f);}
        float tx=cx+MathF.Sin(1.4f)*30,ty=g-218;
        for(int k=0;k<7;k++){float a=-MathF.PI/2+(k-3)*.5f;var tip=new Vector2(tx+MathF.Cos(a)*110,ty+MathF.Sin(a)*60+40);c.Capsule(tx,ty,tip.X,tip.Y,10,Outline);c.Capsule(tx,ty,tip.X,tip.Y,8,C("55a64c").Lightened(k%2*.08f));}
        c.Outlined(tx-6,ty+10,8,8,C("7a5a32"));c.Outlined(tx+8,ty+12,8,8,C("7a5a32"));
        return c.Image;
    }
    private static Image Bush(bool flowers)
    {
        var c=new Canvas(130,90);float cx=65,g=90-BaseMargin;Shadow(c,cx,g-2,50,10);
        foreach(var (x,y,s) in new[]{(-28f,-24f,26f),(26f,-24f,26f),(0f,-36f,32f),(0f,-20f,30f)})c.Outlined(cx+x,g+y,s,s*.8f,C("4c944a"),0,2);
        c.Ellipse(cx-10,g-50,14,6,new Color(1,1,1,.12f));
        if(flowers){var r=new Random(3);for(int i=0;i<7;i++)c.Ellipse(cx-40+(float)r.NextDouble()*80,g-55+(float)r.NextDouble()*35,4,4,i%2==0 ? C("f7a8c8") : C("fff2a0"));}
        return c.Image;
    }
    private static Image RockImage(float w,float h,Color colour,int seed)
    {
        var c=new Canvas((int)(w*2+20),(int)(h*3+20));float cx=w+10,g=h*3+20-BaseMargin;Shadow(c,cx,g-2,w,h*.4f);var r=new Random(seed);
        var pts=new List<Vector2>();for(int i=0;i<9;i++){float a=MathF.PI+i*MathF.PI/8;float k=.8f+(float)r.NextDouble()*.25f;pts.Add(new(cx+MathF.Cos(a)*w*k,g-4+MathF.Sin(a)*h*2.2f*k));}
        pts.Add(new(cx+w*.95f,g-2));pts.Add(new(cx-w*.95f,g-2));
        var outline=pts.ConvertAll(p=>p+(p-new Vector2(cx,g-h)).Normalized()*2.5f).ToArray();c.Polygon(outline,Outline);c.Polygon(pts.ToArray(),colour);
        c.Ellipse(cx-w*.3f,g-h*1.6f,w*.35f,h*.35f,new Color(1,1,1,.18f));c.Ellipse(cx+w*.25f,g-h*.5f,w*.45f,h*.3f,new Color(0,0,0,.12f));
        return c.Image;
    }
    private static Image Arch(bool stone)
    {
        var c=new Canvas(170,190);float cx=85,g=190-BaseMargin;var colour=stone ? C("a49d8b") : C("a5784b");
        foreach(int s in new[]{-1,1}){c.Box(cx+s*58-12,g-140,cx+s*58+12,g,Outline,4);c.Box(cx+s*58-10,g-138,cx+s*58+10,g,colour,4);Shadow(c,cx+s*58,g,16,5);}
        c.Box(cx-80,g-170,cx+80,g-128,Outline,8);c.Box(cx-78,g-168,cx+78,g-130,colour.Lightened(.08f),8);
        if(stone)for(int i=-2;i<=2;i++)c.Box(cx+i*30-12,g-162,cx+i*30+12,g-136,colour.Darkened(.06f),3);
        else{c.Capsule(cx-70,g-150,cx+70,g-150,2,C("6e4a2a"));foreach(int s in new[]{-1,1})c.Ellipse(cx+s*70,g-176,10,8,C("57a24e"));}
        return c.Image;
    }
    private static Image Image(int w,int h,Action<Canvas,float,float> draw){var c=new Canvas(w,h);draw(c,w/2f,h-BaseMargin);return c.Image;}
    // Every built-in object picture by name.
    public static Image? Prop(string key)
    {
        string name=key[(key.LastIndexOf('/')+1)..];
        switch(name)
        {
            case "tree_round":return TreeRound(1,Leaf,false);
            case "tree_fruit_0":return TreeRound(2,C("5aa64f"),true);
            case "tree_fruit_1":return TreeRound(3,C("4c9a57"),true,100,.95f);
            case "tree_oak":return TreeRound(4,C("4a8a45"),false,96,1.05f);
            case "oak_big":return TreeRound(5,C("4f9349"),false,120,1.25f);
            case "tree_pine":return Pine(6);
            case "palm":return Palm(7);
            case "bush":return Bush(false);
            case "bush_flower":return Bush(true);
            case "flower_0":case "flower_1":case "flower_2":case "flower_3":return TinyPlaceholders.Flower(name[^1]-'0');
            case "grass_tuft":return Image(48,40,(c,x,g)=>{for(int i=-3;i<=3;i++)c.Capsule(x+i*3,g,x+i*6,g-14-Math.Abs(i)%2*6,1.6f,C("4f9a3f").Lightened(i%2*.1f));});
            case "beach_grass":return Image(56,50,(c,x,g)=>{for(int i=-3;i<=3;i++)c.Capsule(x+i*3,g,x+i*7,g-22+Math.Abs(i)*3,1.5f,C("9cae5c").Lightened(i%2*.12f));});
            case "reeds":return Image(70,110,(c,x,g)=>{for(int i=-3;i<=3;i++){c.Capsule(x+i*6,g,x+i*8,g-60-Math.Abs(i)*6,2,C("5b8f3e"));if(i%2==0)c.Capsule(x+i*8,g-58-Math.Abs(i)*6,x+i*8,g-76-Math.Abs(i)*6,3.5f,C("7a5435"));}});
            case "lily_pad":return Image(70,46,(c,x,g)=>{c.Ellipse(x,g-18,28,13,C("4f9e4b"));c.Polygon(new[]{new Vector2(x,g-18),new Vector2(x+30,g-24),new Vector2(x+30,g-14)},C("5cc0d5"));c.Ellipse(x-8,g-22,6,4,C("f6b6d0"));});
            case "stump":return Image(80,70,(c,x,g)=>{Shadow(c,x,g-2,30,8);c.Box(x-24,g-36,x+24,g-4,Bark,6);c.Outlined(x,g-36,24,10,C("c9a477"),0,2);c.Ellipse(x,g-36,12,5,C("a7825a"));});
            case "log":return Image(170,70,(c,x,g)=>{Shadow(c,x,g-2,72,10);c.Capsule(x-62,g-20,x+62,g-20,18,Outline);c.Capsule(x-62,g-20,x+62,g-20,16,Bark);c.Outlined(x+62,g-20,10,16,C("c9a477"),0,2);c.Capsule(x-50,g-28,x+40,g-28,3,Bark.Lightened(.15f));});
            case "rock_big":return RockImage(70,30,Rock,1);
            case "rock_small":return RockImage(40,18,Rock.Lightened(.05f),2);
            case "rock_flat":return RockImage(46,14,C("a9a08a"),3);
            case "outcrop":return RockImage(110,46,C("8f8a7a"),4);
            case "reef_rock":return RockImage(44,16,C("6d7a78"),5);
            case "arch_stone":return Arch(true);
            case "arch_wood":return Arch(false);
            case "post_hidden":return null;
            case "stepping_stone":return Image(60,40,(c,x,g)=>{c.Outlined(x,g-14,22,11,C("d8d0bd"),.2f,1.6f);});
            case "lamp":return Image(60,170,(c,x,g)=>{Shadow(c,x,g-2,16,5);c.Box(x-4,g-130,x+4,g,C("4b5752"));c.Outlined(x,g-140,14,14,C("fff1b8"),0,2);c.Ellipse(x,g-140,30,30,new Color(1,.95f,.7f,.15f));});
            case "bench":return Image(140,80,(c,x,g)=>{Shadow(c,x,g-2,60,9);c.Box(x-56,g-44,x+56,g-30,Outline,3);c.Box(x-54,g-42,x+54,g-32,C("b0804f"),3);c.Box(x-56,g-60,x+56,g-48,C("9b6e43"),3);foreach(int s in new[]{-1,1})c.Box(x+s*44-3,g-32,x+s*44+3,g,C("4b5752"));});
            case "planter":return Image(110,90,(c,x,g)=>{Shadow(c,x,g-2,44,9);c.Box(x-40,g-30,x+40,g-2,C("8f7a5f"),6);c.Box(x-44,g-34,x+44,g-26,C("a68f6f"),4);foreach(var (a,b) in new[]{(-22f,-44f),(0f,-52f),(22f,-44f)})c.Outlined(x+a,g+b,16,13,C("57a24e"),0,1.6f);c.Ellipse(x-8,g-56,4,4,C("f7a8c8"));c.Ellipse(x+14,g-48,4,4,C("fff2a0"));});
            case "cliff_face":return Image(320,230,(c,x,g)=>{var rock=C("8d8676");c.Polygon(new[]{new Vector2(x-160,g-200),new Vector2(x+160,g-210),new Vector2(x+150,g),new Vector2(x-150,g)},Outline);c.Polygon(new[]{new Vector2(x-156,g-196),new Vector2(x+156,g-206),new Vector2(x+146,g-3),new Vector2(x-146,g-3)},rock);var r=new Random(9);for(int i=0;i<9;i++){float px=x-130+(float)r.NextDouble()*260,py=g-180+(float)r.NextDouble()*160;c.Box(px-22,py-10,px+22,py+10,rock.Darkened(.08f+(float)r.NextDouble()*.06f),5);c.Capsule(px-18,py-9,px+16,py-9,1.4f,new Color(1,1,1,.12f));}c.Capsule(x-150,g-202,x+150,g-212,12,C("5fae4c"));Shadow(c,x,g,150,10);});
            case "waterfall":return Image(110,260,(c,x,g)=>{c.Box(x-34,g-250,x+34,g-30,C("7fd4e2"),6);for(int i=0;i<9;i++)c.Capsule(x-26+i*6.5f,g-246,x-26+i*6.5f,g-40,1.4f,new Color(1,1,1,.35f+(i%2)*.15f));foreach(var (a,b,s) in new[]{(-28f,-30f,18f),(0f,-24f,22f),(28f,-30f,18f),(-12f,-14f,16f),(14f,-12f,16f)})c.Ellipse(x+a,g+b,s,s*.6f,new Color(1,1,1,.85f));});
            case "rest_spot":return TinyPlaceholders.Cushion();
            case "pillar":return Image(70,180,(c,x,g)=>{Shadow(c,x,g-2,26,7);c.Box(x-22,g-150,x+22,g,Outline,4);c.Box(x-20,g-148,x+20,g,C("8a9ab3"),4);c.Box(x-26,g-160,x+26,g-144,C("a3b1c6"),3);c.Box(x-24,g-10,x+24,g,C("7a8aa3"),3);c.Box(x-12,g-140,x-6,g-14,new Color(1,1,1,.14f));});
            case "monument":return Image(200,200,(c,x,g)=>{Shadow(c,x,g-2,80,16);c.Box(x-70,g-40,x+70,g,C("8d8676"),8);c.Box(x-60,g-150,x+60,g-36,Outline,10);c.Box(x-57,g-147,x+57,g-38,C("e9dfc5"),10);c.Outlined(x,g-150,20,20,C("f3d35a"),0,2);});
            case "shop_stall":return Image(220,180,(c,x,g)=>{Shadow(c,x,g-2,96,14);c.Box(x-90,g-70,x+90,g,C("a28c6e"),6);for(int i=0;i<6;i++)c.Box(x-96+i*32,g-130,x-64+i*32,g-96,i%2==0 ? C("f2a3b5") : C("fff2cc"),3);foreach(int s in new[]{-1,1})c.Box(x+s*84-4,g-100,x+s*84+4,g-66,C("6e4a2a"));foreach(var (a,col) in new[]{(-40f,"f6e7c1"),(0f,"cfe6f7"),(40f,"f7d7e4")})c.Outlined(x+a,g-84,13,16,C(col),0,1.6f);});
            case "stadium_pad":return Image(160,90,(c,x,g)=>{c.Ellipse(x,g-40,74,36,C("5f7d72"));c.Ellipse(x,g-42,66,31,C("7d9b8f"));c.Ellipse(x,g-42,44,20,C("efce78"));c.Ellipse(x,g-42,34,15,C("7d9b8f"));});
            case "entrance":return Image(760,320,(c,x,g)=>{Shadow(c,x,g,360,18);c.Box(x-360,g-250,x+360,g,Outline,14);c.Box(x-356,g-246,x+356,g,C("7f968f"),12);c.Box(x-356,g-246,x+356,g-200,C("a5b9b2"),12);for(int i=-3;i<=3;i++)c.Box(x+i*90-16,g-196,x+i*90+16,g,C("6c827b"));c.Box(x-90,g-150,x+90,g,C("3e4f4c"),40);c.Box(x-74,g-136,x+74,g,C("2b3735"),34);foreach(int s in new[]{-1,1})c.Polygon(new[]{new Vector2(x+s*300,g-250),new Vector2(x+s*300,g-310),new Vector2(x+s*340,g-290),new Vector2(x+s*300,g-275)},C("f4d36b"));});
            case "notice_board":return Image(120,140,(c,x,g)=>{Shadow(c,x,g-2,44,8);foreach(int s in new[]{-1,1})c.Box(x+s*38-4,g-60,x+s*38+4,g,C("6e4a2a"));c.Box(x-50,g-120,x+50,g-56,Outline,6);c.Box(x-47,g-117,x+47,g-59,C("f4e9bd"),5);});
            case "stands":return Image(250,1000,(c,x,g)=>{c.Box(x-120,g-980,x+120,g,Outline,8);c.Box(x-116,g-976,x+116,g,C("7a8e88"),8);for(int y=40;y<960;y+=36){c.Box(x-110,g-y-18,x+110,g-y,C(y/36%2==0 ? "879990" : "b5bca4"),3);c.Box(x-110,g-y-18,x+110,g-y-14,new Color(1,1,1,.15f));}});
            case "light_pole":return Image(80,260,(c,x,g)=>{Shadow(c,x,g-2,18,6);c.Box(x-5,g-230,x+5,g,C("576c66"));c.Box(x-30,g-250,x+30,g-224,Outline,4);c.Box(x-28,g-248,x+28,g-226,C("f4e9bd"),4);});
            case "flag":return Image(90,200,(c,x,g)=>{Shadow(c,x,g-2,12,4);c.Box(x-3,g-180,x+3,g,C("ded7c3"));c.Polygon(new[]{new Vector2(x+3,g-180),new Vector2(x+60,g-165),new Vector2(x+3,g-148)},C("e2544e"));});
            case "shell":return Image(40,30,(c,x,g)=>{c.Ellipse(x,g-9,12,9,C("f7d7c4"));for(int i=-2;i<=2;i++)c.Capsule(x,g-2,x+i*5,g-15,1,C("d7a98f"));});
            case "driftwood":return Image(170,60,(c,x,g)=>{Shadow(c,x,g-2,70,8);c.Capsule(x-64,g-14,x+60,g-20,9,Outline);c.Capsule(x-64,g-14,x+60,g-20,7,C("c2aa88"));c.Capsule(x+10,g-18,x+40,g-38,4,C("c2aa88"));});
            case "glass_wall":return Image(160,270,(c,x,g)=>{var frame=C("526b60");c.Box(x-70,g-246,x+70,g-4,new Color(.80f,.94f,.92f,.32f),2);foreach(float fx in new[]{-74f,-3f,70f})c.Box(x+fx,g-250,x+fx+5,g,frame);foreach(float fy in new[]{-250f,-128f,-6f})c.Box(x-74,g+fy,x+75,g+fy+6,frame);c.Capsule(x-56,g-230,x-20,g-150,3,new Color(1,1,1,.4f));c.Capsule(x+30,g-60,x+60,g-20,2,C("57a24e"));});
            case "glass_side":return Image(70,190,(c,x,g)=>{c.Box(x-6,g-164,x+6,g-6,new Color(.80f,.94f,.92f,.4f),2);c.Box(x-10,g-170,x-6,g,C("526b60"));c.Box(x+6,g-170,x+10,g,C("526b60"));});
            case "doorway":return Image(160,280,(c,x,g)=>{foreach(int s in new[]{-1,1})c.Box(x+s*70-6,g-260,x+s*70+6,g,C("526b60"));c.Box(x-76,g-270,x+76,g-250,C("526b60"),4);c.Capsule(x-70,g-250,x+70,g-250,3,C("57a24e"));});
            case "bridge":return Image(110,86,(c,x,g)=>{c.Box(x-50,g-76,x+50,g-4,C("6e4a2a"),4);for(int i=0;i<6;i++)c.Box(x-48,g-74+i*12,x+48,g-64+i*12,C("a87a4c").Lightened(i%2*.06f),2);});
            case "planter_big":return Image(150,170,(c,x,g)=>{Shadow(c,x,g-2,60,10);c.Box(x-56,g-50,x+56,g-2,C("827d69"),8);foreach(var (a,b,s) in new[]{(-30f,-80f,30f),(24f,-92f,34f),(0f,-120f,30f)})c.Outlined(x+a,g+b,s,s*.85f,C("4f8f45"),0,2);c.Capsule(x+40,g-50,x+64,g-10,3,C("57a24e"));});
            case "urn":return Image(90,130,(c,x,g)=>{Shadow(c,x,g-2,30,7);c.Outlined(x,g-48,26,36,C("b2a58b"),0,2);c.Box(x-22,g-96,x+22,g-84,C("9f927a"),3);c.Capsule(x-10,g-96,x-30,g-60,3,C("57a24e"));});
            case "sundial":return Image(110,110,(c,x,g)=>{Shadow(c,x,g-2,40,8);c.Box(x-14,g-50,x+14,g,C("9f927a"),3);c.Ellipse(x,g-56,40,16,C("b8ad94"));c.Polygon(new[]{new Vector2(x,g-60),new Vector2(x+24,g-58),new Vector2(x,g-84)},C("6d6656"));});
            case "fountain":return Image(180,140,(c,x,g)=>{Shadow(c,x,g-2,76,14);c.Ellipse(x,g-26,74,28,C("827d69"));c.Ellipse(x,g-30,64,22,C("5cc0d5"));c.Box(x-8,g-90,x+8,g-30,C("9f927a"),3);c.Ellipse(x,g-92,22,9,C("b8ad94"));c.Ellipse(x,g-96,12,6,C("7fd4e2"));});
            case "pot_plant":return Image(80,110,(c,x,g)=>{Shadow(c,x,g-2,24,6);c.Polygon(new[]{new Vector2(x-20,g-34),new Vector2(x+20,g-34),new Vector2(x+15,g-2),new Vector2(x-15,g-2)},C("b56f4b"));foreach(var (a,b) in new[]{(-14f,-50f),(14f,-52f),(0f,-66f)})c.Outlined(x+a,g+b,14,11,C("5aa64f"),0,1.4f);});
            case "vine":return Image(60,60,(c,x,g)=>{c.Capsule(x-20,g-4,x+18,g-10,2,C("4f8f45"));foreach(int i in new[]{-14,-2,10})c.Ellipse(x+i,g-10,6,4,C("5aa64f"));});
            default:return null;
        }
    }

    // ---- Creatures (existing 3D animals; never PetState) ----
    public static Image Creature(string kind,int frame)
    {
        var c=new Canvas(96,96);float x=48,g=96-BaseMargin;float bob=frame==1 ? -3 : 0;
        switch(kind)
        {
            case "rabbit":Shadow(c,x,g-2,20,5);c.Outlined(x,g-16+bob,20,14,C("c9b08f"));c.Outlined(x+14,g-30+bob,12,11,C("c9b08f"));c.Outlined(x+10,g-50+bob,4,12,C("c9b08f"),-.2f);c.Outlined(x+18,g-50+bob,4,12,C("c9b08f"),.2f);c.Ellipse(x+19,g-32+bob,2,2,Outline);c.Ellipse(x-20,g-16+bob,6,6,C("fff7ea"));break;
            case "songbird":Shadow(c,x,g-2,10,3);c.Outlined(x,g-40+bob,14,11,C("7c8caf"));c.Outlined(x+10,g-48+bob,8,8,C("7c8caf"));c.Polygon(new[]{new Vector2(x+16,g-48+bob),new Vector2(x+24,g-46+bob),new Vector2(x+16,g-44+bob)},C("e2a43c"));c.Outlined(x-6,g-42+bob-(frame==1 ? 8 : 0),12,6,C("94a3c4"),-.4f);c.Ellipse(x+12,g-50+bob,1.6f,1.6f,Outline);break;
            case "parrot":Shadow(c,x,g-2,10,3);c.Outlined(x,g-40+bob,13,15,C("e2544e"));c.Outlined(x+8,g-56+bob,9,9,C("e2544e"));c.Outlined(x-6,g-38+bob-(frame==1 ? 8 : 0),10,6,C("4f86d8"),-.5f);c.Polygon(new[]{new Vector2(x+15,g-57+bob),new Vector2(x+21,g-52+bob),new Vector2(x+14,g-50+bob)},C("f2cf3a"));c.Ellipse(x+10,g-58+bob,1.6f,1.6f,Outline);break;
            case "bear-cub":Shadow(c,x,g-2,24,6);c.Outlined(x,g-20+bob,24,18,C("8a6343"));c.Outlined(x+16,g-38+bob,15,13,C("8a6343"));c.Outlined(x+8,g-50+bob,5,5,C("8a6343"));c.Outlined(x+24,g-50+bob,5,5,C("8a6343"));c.Ellipse(x+22,g-34+bob,6,4,C("c9a477"));c.Ellipse(x+20,g-40+bob,1.8f,1.8f,Outline);break;
            case "gorilla":Shadow(c,x,g-2,26,6);c.Outlined(x,g-26+bob,24,22,C("3b4145"));c.Outlined(x+8,g-50+bob,14,12,C("3b4145"));c.Ellipse(x+12,g-48+bob,8,6,C("8a7c70"));c.Outlined(x-22,g-14+bob,8,12,C("3b4145"));c.Outlined(x+24,g-14+bob,8,12,C("3b4145"));c.Ellipse(x+12,g-52+bob,1.8f,1.8f,Outline);break;
            case "penguin":Shadow(c,x,g-2,16,5);c.Outlined(x,g-26+bob,16,22,C("354959"));c.Ellipse(x+3,g-24+bob,10,16,C("f4f1ea"));c.Ellipse(x+6,g-40+bob,2,2,Outline);c.Polygon(new[]{new Vector2(x+12,g-38+bob),new Vector2(x+20,g-36+bob),new Vector2(x+12,g-34+bob)},C("e2a43c"));break;
            case "fish":c.Outlined(x,g-24,14,7,C("f29a6b"),0,1.4f);c.Polygon(new[]{new Vector2(x-12,g-24),new Vector2(x-22,g-31+frame*3),new Vector2(x-22,g-17-frame*3)},C("f29a6b"));c.Ellipse(x+7,g-25,1.6f,1.6f,Outline);break;
            case "dragonfly":c.Capsule(x-14,g-40,x+12,g-40,2.5f,C("4f86d8"));foreach(int s in new[]{-1,1})c.Ellipse(x-2,g-40+s*(frame==1 ? 5 : 9),10,3.5f,new Color(.85f,.95f,1,.75f));c.Ellipse(x+13,g-40,3,3,C("3a5b9a"));break;
        }
        return c.Image;
    }
    public static readonly string[] CreatureKinds={"rabbit","songbird","parrot","bear-cub","gorilla","penguin","fish","dragonfly"};

    // ---- The player: an original small gardener in a sun hat ----
    public static readonly string[] PlayerStates={"idle","walk"};
    public static int PlayerFrames(string state)=>state=="walk" ? 4 : 2;
    public static Image Player(string state,string dir,int frame)
    {
        var c=new Canvas(128,192);float x=64,g=192-BaseMargin;bool side=dir=="side",back=dir=="back";
        float step=state=="walk" ? (frame switch{0=>1,2=>-1,_=>0}) : 0;float bob=state=="walk" && frame%2==1 ? -3 : state=="idle" && frame==1 ? 1 : 0;
        var skin=C("f2c9a5");var shirt=C("5b8fd6");var pants=C("4b5a6e");var hat=C("f1d28a");var hair=C("6b4a33");
        Shadow(c,x,g-2,26,7);
        // Legs and shoes.
        if(side){c.Capsule(x-4+step*8,g-36,x-4+step*12,g-8,7,pants);c.Capsule(x+4-step*8,g-36,x+4-step*12,g-8,7,pants.Darkened(.1f));c.Ellipse(x-1+step*12,g-6,10,5,C("5a3b2a"));c.Ellipse(x+7-step*12,g-6,10,5,C("4a3020"));}
        else{c.Capsule(x-9,g-36,x-9,g-8-Math.Max(0,step)*5,7,pants);c.Capsule(x+9,g-36,x+9,g-8-Math.Max(0,-step)*5,7,pants);c.Ellipse(x-9,g-6-Math.Max(0,step)*5,9,5,C("5a3b2a"));c.Ellipse(x+9,g-6-Math.Max(0,-step)*5,9,5,C("5a3b2a"));}
        // Body and arms.
        float by=g-62+bob;
        c.Box(x-22,by-30,x+22,by+30,Outline,14);c.Box(x-20,by-28,x+20,by+28,shirt,13);
        if(!back && !side)c.Box(x-8,by-6,x+8,by+20,C("f4e9bd"),4);
        if(side)c.Capsule(x+2,by-20,x+2-step*10,by+16,6,shirt.Darkened(.1f));
        else{c.Capsule(x-22,by-20,x-26,by+12-step*4,6,shirt.Darkened(.08f));c.Capsule(x+22,by-20,x+26,by+12+step*4,6,shirt.Darkened(.08f));c.Ellipse(x-26,by+14-step*4,5,5,skin);c.Ellipse(x+26,by+14+step*4,5,5,skin);}
        // Head with a sun hat.
        float hy=by-52;
        c.Outlined(x+(side ? 4 : 0),hy,22,22,back ? hair : skin);
        if(!back)
        {
            c.Ellipse(x+(side ? 4 : 0),hy-12,22,10,hair);
            float[] eyes=side ? new[]{x+14} : new[]{x-8,x+8};foreach(float ex in eyes)c.Ellipse(ex,hy+2,2.6f,3.6f,Outline);
            if(!side){c.Ellipse(x-14,hy+9,4,2.4f,C("f2a3b5"));c.Ellipse(x+14,hy+9,4,2.4f,C("f2a3b5"));}
        }
        c.Ellipse(x+(side ? 4 : 0),hy-16,36,10,Outline);c.Ellipse(x+(side ? 4 : 0),hy-17,34,8.5f,hat);c.Outlined(x+(side ? 4 : 0),hy-26,17,12,hat,0,2);c.Box(x-16+(side ? 4 : 0),hy-22,x+16+(side ? 4 : 0),hy-18,C("e2544e"));
        return c.Image;
    }
    public static Image Egg(Color colour,bool cocoon)
    {
        var c=new Canvas(110,130);float x=55,g=130-BaseMargin;Shadow(c,x,g-2,32,8);
        if(cocoon){c.Outlined(x,g-50,34,46,colour.Lightened(.35f));for(int i=0;i<5;i++)c.Capsule(x-30,g-80+i*14,x+30,g-74+i*14,2,colour.Lightened(.1f));}
        else{c.Outlined(x,g-46,30,40,colour.Lightened(.2f));c.Ellipse(x-10,g-62,8,12,new Color(1,1,1,.35f));c.Ellipse(x+8,g-30,6,5,colour.Darkened(.1f));c.Ellipse(x-12,g-24,5,4,colour.Darkened(.1f));}
        return c.Image;
    }

    // Every built-in picture of the world with its file name (for the template export and checks).
    public static IEnumerable<(string Name,Func<Image> Draw)> Catalog(IEnumerable<string> propKeys)
    {
        foreach(TinySurface s in Enum.GetValues<TinySurface>()){var k=s;yield return (TileFile(k),()=>Ground(k));}
        foreach(string key in propKeys){var k=key;if(Prop(k)!=null)yield return (k+".png",()=>Prop(k)!);}
        foreach(string kind in CreatureKinds)for(int f=0;f<2;f++){var k=kind;int n=f;yield return ($"creatures/{k}_{n}.png",()=>Creature(k,n));}
        foreach(string state in PlayerStates)foreach(string dir in TinySprites.Directions)for(int f=0;f<PlayerFrames(state);f++){var (s,d,n)=(state,dir,f);yield return ($"player/{s}_{d}_{n}.png",()=>Player(s,d,n));}
        yield return ("tamagochi/egg.png",()=>Egg(C("f0ead8"),false));yield return ("tamagochi/cocoon.png",()=>Egg(C("f0ead8"),true));
    }
}
