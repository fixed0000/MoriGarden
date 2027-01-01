using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Mori.VillageBuilder;

namespace Mori;

// The dwellings. The first ones the Pets found and lined with grass themselves; the big ones were mended much later by
// people, who kept the old doors high for themselves and opened low ones for the small.
internal static class VillageHomes
{
    internal static readonly List<(OmniLight3D Light,StandardMaterial3D Glow)> Lamps=new();
    private static readonly string[] Themes={"flower","tree","fruit","pond","garden","imagination"};
    private static void Pictures(VillageBuilder b,int seed,params (Vector3 At,float Yaw,float Tilt)[] places)
    {for(int i=0;i<places.Length;i++)b.Drawing(places[i].At,places[i].Yaw,Themes[(seed+i)%Themes.Length],2+(seed+i)%3,seed*7+i,.30f+.05f*(i%3),places[i].Tilt,"sun");}

    // ---- The long hall: mended from end to end, home for everybody who likes company ----
    internal static void Hall(Node3D root)
    {
        var b=new VillageBuilder(root,"LongHall",VillagePlan.Hall,4101);const float p=VillagePlan.Plinth,h=3.9f;
        // The plinth is as old as the plaza: large worn slabs, steps too high for small legs in front of it.
        foreach(var (x0,z0,x1,z1) in new[]{(-7.6f,6.0f,7.6f,6.0f),(-7.6f,-5.3f,7.6f,-5.3f),(-7.6f,-5.3f,-7.6f,6.0f),(7.6f,-5.3f,7.6f,6.0f)})
        {
            bool along=z0==z1;float from=along ? x0 : z0,to=along ? x1 : z1;
            for(float u=from;u<to-.1f;){float w=MathF.Min(b.R(.8f,1.5f),to-u);b.Stone.Block(along ? T(u+w*.5f,-p*.5f-.03f,z0) : T(x0,-p*.5f-.03f,u+w*.5f),along ? new(w-.02f,p+.06f,.5f) : new(.5f,p+.06f,w-.02f),b.StoneShade(),.05f);u+=w;}
        }
        b.Paving(b.Stone,-7.5f,7.5f,4.75f,5.95f,size:1.1f,thick:.12f);b.Paving(b.Stone,-7.5f,-6.75f,-5.2f,4.75f,size:.9f);b.Paving(b.Stone,6.75f,7.5f,-5.2f,4.75f,size:.9f);b.Paving(b.Stone,-7.5f,7.5f,-5.25f,-4.95f,size:1.0f);
        b.SolidBox(new(0,-p*.5f-.2f,.36f),new(15.4f,p+.4f,11.4f));
        b.Dark.Block(T(0,-.11f,.36f),new(15.1f,.10f,11.1f),new("5f584c"),.01f);
        // What is left of the great steps; on the two worn places the people laid ramps.
        for(int step=0;step<2;step++)for(float x=-.95f;x<3.3f;){float w=MathF.Min(b.R(.7f,1.2f),3.35f-x);if(!(step==1 && x>1.9f && b.Maybe(.5f)))b.Stone.Block(T(x+w*.5f,-p+.08f*(2-step)-.02f+.0f,6.25f+step*.42f,b.R(-.02f,.02f),0,b.R(-.02f,.02f)),new(w-.02f,.16f*(2-step)+.04f,.44f),b.StoneShade(),.045f);x+=w;}
        b.SolidBox(new(1.2f,-p+.08f,6.47f),new(4.3f,.16f,.9f));b.SolidBox(new(1.2f,-p+.16f,6.25f),new(4.3f,.30f,.42f));
        foreach(var r in VillagePlan.Ramps)
        {
            float x=r.X-VillagePlan.Hall.Origin.X,top=VillagePlan.RampTop-VillagePlan.Hall.Origin.Z,foot=r.Foot-VillagePlan.Hall.Origin.Z,long_=foot-top;float slope=MathF.Atan2(p,long_);
            var body=new ConvexPolygonShape3D{Points=new[]{new Vector3(x-r.Wide/2,0,top-.25f),new(x+r.Wide/2,0,top-.25f),new(x-r.Wide/2,0,top),new(x+r.Wide/2,0,top),new(x-r.Wide/2,-p,foot),new(x+r.Wide/2,-p,foot),new(x-r.Wide/2,-p-.3f,top-.25f),new(x+r.Wide/2,-p-.3f,top-.25f),new(x-r.Wide/2,-p-.3f,foot),new(x+r.Wide/2,-p-.3f,foot)}};b.Solid(body,Transform3D.Identity);
            if(r.Wide>2){b.Paving(b.Floor,-r.Wide/2,r.Wide/2,0,1,keep:_=>false);for(float z=top;z<foot-.02f;){float d=MathF.Min(b.R(.32f,.5f),foot-z);for(float u=-r.Wide/2;u<r.Wide/2-.05f;){float w=MathF.Min(b.R(.4f,.85f),r.Wide/2-u);float mid=z+d*.5f;b.Stone.Block(T(x+u+w*.5f,-p*(mid-top)/long_-.035f,mid,0,slope),new(w-.015f,.08f,d-.014f),b.StoneShade(),.022f);u+=w;}z+=d;}
                foreach(int s in new[]{-1,1})b.Stone.Block(T(x+s*(r.Wide/2+.13f),-p*.5f-.02f,(top+foot)*.5f,0,slope),new(.24f,.20f,long_+.1f),b.StoneShade(),.05f);}
            else for(int i=0;i<11;i++){float z=top+(i+.5f)*long_/11;b.Wood.Block(T(x,-p*(z-top)/long_-.022f,z,b.R(-.02f,.02f),slope),new(r.Wide+b.R(-.05f,.06f),.045f,long_/11-.018f),b.NewWood(),.010f);}
        }
        // Walls. The stones near the ground never moved; over them the people set new ones.
        const float door=.6f,left=-3.6f,right=4.2f;
        float Top(float u)=>h;
        b.Wall(b.Stone,Line(new(-6.7f,0,4.35f),new(6.7f,0,4.35f)),13.4f,.70f,Top,new Gap[]{new(door+6.7f,2.7f,0,3.05f,true),new(left+6.7f,1.0f,0,.95f,true),new(right+6.7f,1.0f,0,.95f,true),new(left+6.7f,1.7f,1.5f,3.05f,true),new(right+6.7f,1.7f,1.5f,3.05f,true)});
        foreach(int s in new[]{-1,1})b.Wall(b.Stone,Line(new(s*6.35f,0,-4.0f),new(s*6.35f,0,4.0f)),8,.70f,Top,new Gap[]{new(5.0f,2.5f,.34f,2.95f,true),new(1.7f,1.2f,1.5f,2.8f,true)});
        var high=new Gap[]{new(1.9f,1.2f,1.9f,3.15f,true),new(6.7f,1.5f,1.8f,3.25f,true),new(11.5f,1.2f,1.9f,3.15f,true)};
        b.Wall(b.Stone,Line(new(-6.7f,0,-4.34f),new(6.7f,0,-4.34f)),13.4f,.66f,Top,high.Concat(VillagePlan.HallNiches.Select(n=>new Gap(n.X+6.7f,n.Wide,0,.92f,true))).ToArray());
        b.Wall(b.Dark,Line(new(-6.7f,0,-4.86f),new(6.7f,0,-4.86f)),13.4f,.36f,Top,high.Select(g=>g with{Frame=false}).ToArray());
        // The floor inside: planed boards over the slabs.
        for(float z=-4.0f;z<4.0f;){float w=b.R(.24f,.34f);if(z+w>4.0f)w=4.0f-z;float x=-6;while(x<6){float l=MathF.Min(b.R(2.2f,3.6f),6-x);b.Wood.Block(T(x+l*.5f,-.022f,z+w*.5f),new(l-.008f,.044f,w-.008f),b.Shade("b08a5d",.10f),.006f);x+=l;}z+=w;}
        foreach(var (x,w) in new[]{(door,2.7f),(left,1.0f),(right,1.0f)})b.Paving(b.Stone,x-w/2,x+w/2,4.0f,4.75f,size:.7f,thick:.08f);
        foreach(var n in VillagePlan.HallNiches){b.Paving(b.Stone,n.X-n.Wide/2,n.X+n.Wide/2,-4.68f,-4.0f,size:.6f,thick:.08f);}
        // Timber: posts, tie beams, king posts, rafters. New wood on old corbels.
        const float ridge=6.55f,half=5.5f;float slopeLength=MathF.Sqrt(half*half+(ridge-3.55f)*(ridge-3.55f)),lean=MathF.Atan2(ridge-3.55f,half);
        foreach(float x in new[]{-5.7f,-2.85f,0f,2.85f,5.7f})
        {
            b.Wood.Beam(new(x,4.02f,-4.9f),new(x,4.02f,4.9f),.22f,.27f,b.NewWood(),.02f);b.Wood.Beam(new(x,4.1f,0),new(x,ridge-.15f,0),.19f,.19f,b.NewWood());
            foreach(int s in new[]{-1,1}){b.Wood.Beam(new(x,4.15f,s*.1f),new(x,5.35f,s*2.1f),.13f,.15f,b.NewWood());b.Wood.Beam(new(x,ridge-.1f,0),new(x,3.55f-.10f,s*half),.17f,.20f,b.NewWood());b.Stone.Block(T(x,3.72f,s*3.9f),new(.34f,.30f,.36f),b.StoneShade(),.05f);}
        }
        b.Wood.Beam(new(-7.3f,ridge-.05f,0),new(7.3f,ridge-.05f,0),.18f,.24f,b.NewWood());
        foreach(int s in new[]{-1,1})
        {
            for(float x=-7.1f;x<7.2f;x+=.79f)b.Wood.Beam(new(x,ridge+.02f,0),new(x,3.47f,s*(half+.02f)),.085f,.11f,b.NewWood(),.01f);
            for(int i=1;i<9;i++){float t=i/9f;b.Wood.Beam(new(-7.35f,Mathf.Lerp(ridge+.10f,3.60f,t),s*half*t),new(7.35f,Mathf.Lerp(ridge+.10f,3.60f,t),s*half*t),.075f,.035f,b.NewWood(),.006f);}
            var slope=new Transform3D(new Basis(Vector3.Up,s>0 ? 0 : MathF.PI)*new Basis(Vector3.Right,lean),new(s>0 ? -7.45f : 7.45f,3.60f,s*half));b.Shingles(slope,14.9f,slopeLength+.05f);
            b.Solid(new BoxShape3D{Size=new(14.8f,.16f,slopeLength)},new(new Basis(Vector3.Right,s*lean),new(0,(ridge+3.6f)*.5f+.05f,s*half*.5f)));
            // The gable: boards, a round hole for the swallows.
            for(float z=-4.4f;z<4.4f;z+=.27f){float top=Mathf.Lerp(ridge,3.55f,MathF.Abs(z+.13f)/half)-.05f;if(top<4)continue;b.Wood.Beam(new(s*6.5f,3.88f,z+.13f),new(s*6.5f,top,z+.13f),.255f,.05f,b.Maybe(.25f) ? b.OldWood() : b.NewWood(),.008f);}
            b.Wood.Turned(new(new Basis(Vector3.Back,-s*MathF.PI/2),new(s*6.54f,5.15f,0)),new[]{(.30f,-.02f),(.40f,-.02f),(.40f,.06f),(.30f,.06f)},b.NewWood(),20);b.Dark.Turned(new(new Basis(Vector3.Back,-s*MathF.PI/2),new(s*6.545f,5.15f,0)),new[]{(0f,0f),(.31f,0f)},new("2c2a26"),20);
        }
        for(float x=-7.4f;x<7.4f;x+=.42f)foreach(int s in new[]{-1,1})b.Wood.Block(T(x+.2f,ridge+.13f,s*.12f,0,s*.50f),new(.40f,.035f,.32f),b.Shade("7c7466",.12f),.008f);
        // A light roof on posts in front keeps the rain off the doors.
        foreach(float x in new[]{-5.2f,-1.1f,2.3f,6.0f}){b.Wood.Beam(new(x,0,5.72f),new(x,2.75f,5.72f),.15f,.15f,b.NewWood());b.Stone.Block(T(x,.07f,5.72f,b.R(-.1f,.1f)),new(.32f,.16f,.32f),b.StoneShade(),.04f);b.SolidBox(new(x,1.4f,5.72f),new(.17f,2.8f,.17f));foreach(int s in new[]{-1,1})b.Wood.Beam(new(x,2.15f,5.72f),new(x+s*.55f,2.72f,5.72f),.08f,.09f,b.NewWood(),.012f);}
        b.Wood.Beam(new(-6.3f,2.82f,5.72f),new(7.0f,2.82f,5.72f),.16f,.17f,b.NewWood());
        b.Shingles(new(new Basis(Vector3.Right,.25f),new(-6.5f,2.76f,6.35f)),13.7f,1.75f,tint:"a07a50");
        for(float x=-6.3f;x<7;x+=.9f)b.Wood.Beam(new(x,2.80f,6.3f),new(x,3.22f,4.65f),.07f,.09f,b.NewWood(),.01f);

        Inside(b);b.Finish();
    }
    private static void Inside(VillageBuilder b)
    {
        string[] soft={"c9785a","6f8f86","d8b25f","8f7aa3","7f9a5a","c98a8f"};
        for(int i=0;i<VillagePlan.HallNiches.Length;i++)
        {
            var n=VillagePlan.HallNiches[i];if(i%3==1)b.Nest(new(n.X,0,-4.25f),n.Wide*.40f,oval:.72f);else b.Cushion(new(n.X,-.015f,-4.26f),n.Wide*.40f,soft[i],0,.62f);
            if(i%2==0)b.Treasure(new(n.X+n.Wide*.28f,0,-4.52f),.07f,3);
            // A short curtain, drawn aside.
            string cloth=soft[(i+2)%6];float half=n.Wide*.5f+.06f;b.Cloth.Sheet((u,v)=>new(n.X-half+u*.22f+.02f*MathF.Sin(v*3),.98f-v*.86f,-3.90f+.018f*MathF.Sin(u*19+v)),12,8,(u,v)=>new Color(cloth).Darkened(v>.9f ? .18f : 0));b.Wood.Stick(new(n.X-half,.99f,-3.90f),new(n.X+half,.99f,-3.90f),.011f,.011f,b.NewWood(),6);
        }
        // The common nest, a few single beds, the window seats.
        b.Nest(new(-4.5f,0,-.6f),.98f,oval:.9f);b.Bed(new(-4.7f,0,2.0f),.46f,"8f6a4f","e3cfa6");b.Bed(new(-3.0f,0,1.35f),.42f,"5f7f88","dfe0cf");b.Bed(new(2.9f,0,-2.5f),.44f,"a5654a","ead2a4");
        foreach(int s in new[]{-1,1}){b.Cushion(new(s*5.45f,0,.75f),.34f,s>0 ? "d8b25f" : "7f9a5a",.3f);b.Cushion(new(s*5.5f,0,1.5f),.30f,s>0 ? "6f8f86" : "c9785a",-.2f);}
        b.Rug(new(.5f,0,-.2f),new(3.7f,2.5f),.04f,"c4694c","e6cf9e","59787c","e0a956","84543f");
        b.Cushion(new(-.9f,.012f,.5f),.30f,"8f7aa3",.5f);b.Cushion(new(1.6f,.012f,-.9f),.33f,"d8b25f",-.4f);b.Cushion(new(.3f,.012f,-1.1f),.28f,"6f8f86",1.1f);
        // The play corner, a folded pile of blankets, strips of cloth under the beams.
        b.Rug(new(3.7f,0,1.35f),new(2.5f,1.9f),-.10f,"6f8f86","ead9b2","d8b25f","6f8f86");b.Cushion(new(4.7f,.012f,2.3f),.27f,"c98a8f",.9f);b.Toy(new(2.75f,.012f,1.9f),3,.7f);
        for(int i=0;i<4;i++)b.Cloth.Lump(T(-1.35f,.515f+i*.062f,3.55f,b.R(-.08f,.08f)),new(.27f-i*.008f,.034f,.17f),new(soft[i+1]),14,6,.5f);
        for(int k=0;k<4;k++)for(int i=0;i<11;i++)
        {
            float x0=-5.7f+k*2.85f,x=x0+.2f+i*.245f,sag=.34f*(1-MathF.Pow((x-x0-1.425f)/1.425f,2)),z=k%2==0 ? .55f : -.55f;var c=new Color(soft[(i+k)%6]);
            b.Straw.Blade(new(x-.08f,3.86f-sag,z),new(x,3.84f-sag,z),new(x+.08f,3.86f-sag,z),.02f,new("e4d6b0"));b.Cloth.Sheet((u,v)=>new(x+(u-.5f)*.17f*(1-v),3.85f-sag-v*.21f,z+.012f*MathF.Sin(u*6+v*4)),3,3,(_,_)=>c);
        }
        // A chest the people left here, always open.
        b.Wood.Block(T(5.5f,.20f,2.55f),new(.56f,.36f,.95f),b.NewWood(),.02f);b.Wood.Block(T(5.72f,.55f,2.55f,0,0,-.25f),new(.05f,.42f,.97f),b.NewWood(),.015f);b.Cloth.Lump(T(5.45f,.40f,2.4f),new(.20f,.07f,.28f),new("c9785a"),12,6,.7f);b.Cloth.Lump(T(5.5f,.41f,2.8f),new(.18f,.07f,.16f),new("8f7aa3"),12,6,.7f);b.Furniture(new(5.5f,0,2.55f),new(.56f,.95f));
        // Toys in low baskets and on a low board; whatever somebody left lying about.
        b.Basket(new(-5.55f,0,-2.55f),.30f,.20f);for(int i=0;i<4;i++)b.Toy(b.On(new(-5.55f,.05f,-2.55f),i*1.6f,.10f,.03f,.06f),i,i);
        b.LowShelf(new(-5.72f,0,-1.72f),1.1f,MathF.PI/2);for(int i=0;i<3;i++)b.Toy(b.On(new(-5.72f,0,-1.72f),MathF.PI/2,-.34f+i*.34f,.307f,.02f),i+1,i*1.3f);b.Treasure(b.On(new(-5.72f,0,-1.72f),MathF.PI/2,0,.078f,.06f),.10f,4);
        b.Toy(new(-1.9f,0,1.9f),0);b.Toy(new(3.4f,0,2.2f),1,2.1f);b.Toy(new(-2.1f,0,-2.4f),2);
        // Fruit: a flat step of stone by the east wall and a basket beside it.
        b.Stone.Block(T(5.55f,.035f,-1.9f),new(.72f,.07f,1.9f),b.StoneShade(),.025f);b.Basket(new(5.55f,0,-.5f),.27f,.17f);for(int i=0;i<7;i++){float a=i*2.4f;b.Fruit(new(5.55f+MathF.Cos(a)*.13f,.10f+(i>4 ? .07f : 0),-.5f+MathF.Sin(a)*.13f),.062f,i%3==0 ? "e0a53c" : i%3==1 ? "cf5b45" : "9fb64a");}
        // What they painted, at the height of their own paws.
        Pictures(b,1,(new(-5.96f,.62f,-2.9f),MathF.PI/2,0),(new(5.96f,.62f,-.55f),-MathF.PI/2,0),(new(5.96f,1.05f,-1.35f),-MathF.PI/2,0),(new(5.96f,.66f,-2.25f),-MathF.PI/2,0),(new(-2.4f,1.22f,-3.98f),0,0),(new(2.25f,1.18f,-3.98f),0,0),(new(-1.35f,.55f,3.96f),MathF.PI,0),(new(2.55f,.60f,3.96f),MathF.PI,0));
        b.Treasure(new(-5.5f,0,3.4f),.24f,11);b.Treasure(new(5.55f,0,3.35f),.20f,8);
        // The upper half stays a room for people: a long bench, a shelf with jars, herbs under the beams.
        b.Wood.Block(T(-1.7f,.44f,3.55f),new(1.7f,.07f,.42f),b.NewWood(),.015f);foreach(int s in new[]{-1,1})b.Wood.Block(T(-1.7f+s*.68f,.21f,3.55f),new(.08f,.42f,.36f),b.NewWood(),.012f);b.Furniture(new(-1.7f,0,3.55f),new(1.7f,.42f));
        b.Wood.Block(T(-5.82f,1.62f,-3.1f),new(.34f,.05f,1.5f),b.NewWood(),.010f);for(int i=0;i<4;i++)b.Clay.Turned(T(-5.80f,1.645f,-3.65f+i*.36f),new[]{(0f,0f),(.07f,0),(.10f,.07f),(.095f,.16f),(.055f,.21f),(.062f,.235f),(0,.235f)},b.Shade(new[]{"a4593c","c9b184","6f8582","8a6548"}[i],.05f),14);
        foreach(float x in new[]{-2.85f,0f,2.85f})for(int i=0;i<3;i++){float z=-2.6f+i*.5f+x*.1f;for(int k=0;k<9;k++){float a=k*2.4f;b.Straw.Blade(new(x,3.86f,z),new(x+MathF.Cos(a)*.03f,3.70f,z+MathF.Sin(a)*.03f),new(x+MathF.Cos(a)*.09f,3.46f+b.R(-.05f,.05f),z+MathF.Sin(a)*.09f),.03f,b.Shade(i==1 ? "a88fb5" : "8b9a5a",.14f));}}
        Lamps.Add(b.Lamp(new(-3.1f,2.75f,0),1.0f,7));Lamps.Add(b.Lamp(new(3.3f,2.75f,0),1.0f,7));Lamps.Add(b.Lamp(new(.5f,2.25f,5.35f),.45f,5));
    }

    // ---- The stump of a round tower under a new pointed roof ----
    internal static void Tower(Node3D root)
    {
        var b=new VillageBuilder(root,"RoundHouse",new(Basis.Identity,VillagePlan.Tower),4203);const float r=VillagePlan.TowerWall,start=VillagePlan.TowerDoor-MathF.PI;float length=MathF.Tau*r;float U(float turn)=>(turn+MathF.PI)*r;
        var gaps=new Gap[]{new(U(0),1.75f,0,2.65f,true),new(U(-1.25f),1.0f,0,.95f,true),new(U(1.25f),1.0f,0,.95f,true),new(U(-.66f),1.15f,.85f,2.35f,true),new(U(.66f),1.15f,.85f,2.35f,true),new(U(-1.9f),1.5f,.40f,2.35f,true),new(U(1.9f),1.5f,.40f,2.35f,true),new(U(2.72f),.9f,1.35f,2.5f,true)};
        b.Wall(b.Stone,Ring(Vector3.Zero,r,start),length,.74f,u=>3.35f+.12f*MathF.Sin(u*1.7f),gaps,block:.60f);
        // The foot of the tower is wider; old ribs still stand against it.
        for(int i=0;i<40;i++){float a=i*MathF.Tau/40,turn=Mathf.Wrap(a-VillagePlan.TowerDoor,-MathF.PI,MathF.PI);if(MathF.Abs(turn)<.28f || MathF.Abs(MathF.Abs(turn)-1.25f)<.17f)continue;b.Dark.Block(T(MathF.Sin(a)*4.52f,.13f,MathF.Cos(a)*4.52f,a),new(.70f,b.R(.26f,.36f),.30f),b.StoneShade(),.06f);}
        foreach(float turn in new[]{-2.35f,-1.58f,1.58f,2.35f,3.14f}){float a=VillagePlan.TowerDoor+turn,tall=b.R(1.7f,2.9f);for(float y=0;y<tall;y+=.36f){float back=.16f*y/tall;b.Dark.Block(T(MathF.Sin(a)*(4.62f-back),y+.18f,MathF.Cos(a)*(4.62f-back),a+b.R(-.03f,.03f)),new(.62f,.35f,.55f-back),b.StoneShade(),.05f);}b.Solid(new BoxShape3D{Size=new(.62f,tall,.55f)},T(MathF.Sin(a)*4.6f,tall*.5f,MathF.Cos(a)*4.6f,a));}
        b.Dark.Turned(T(0,-.075f,0),new[]{(4.2f,0f),(0f,0f)},new("6f675a"),40);
        // Round floor: rings of flat stones, a dark star in the middle that nobody can read any more.
        for(int ring=0;ring<7;ring++)
        {
            float inner=ring*.53f,outer=inner+.53f;int n=ring==0 ? 6 : (int)(MathF.Tau*(inner+.26f)/.62f);
            for(int i=0;i<n;i++){float a=(i+.5f*(ring%2))*MathF.Tau/n,mid=ring==0 ? .28f : (inner+outer)*.5f;bool dark=ring is 2 && i%2==0 || ring==4 && i%4==0;(dark ? b.Dark : b.Floor).Block(T(MathF.Sin(a)*mid,-.05f+b.R(-.004f,.003f),MathF.Cos(a)*mid,a),new(MathF.Tau*mid/n-.02f,.10f,(ring==0 ? .5f : .53f)-.02f),b.StoneShade(),.02f);}
        }
        foreach(float turn in new[]{0f,-1.25f,1.25f}){float a=VillagePlan.TowerDoor+turn;for(int i=0;i<2;i++)b.Stone.Block(T(MathF.Sin(a)*(3.9f+i*.45f),-.045f,MathF.Cos(a)*(3.9f+i*.45f),a),new(turn==0 ? 1.7f : .98f,.09f,.43f),b.StoneShade(),.02f);}
        // The roof hangs on one old post and twelve rafters.
        var top=new Vector3(.15f,6.9f,.05f);const int around=16;const float eave=5.05f,low=3.20f;
        for(int i=0;i<around;i++){float a=i*MathF.Tau/around;b.Wood.Beam(top-Vector3.Up*.12f,new(MathF.Sin(a)*eave,low,MathF.Cos(a)*eave),.10f,.13f,b.NewWood(),.012f);}
        for(int i=0;i<8;i++){float a=(i+.5f)*MathF.Tau/8,c=(i+1.5f)*MathF.Tau/8;b.Wood.Beam(new(MathF.Sin(a)*3.9f,3.52f,MathF.Cos(a)*3.9f),new(MathF.Sin(c)*3.9f,3.52f,MathF.Cos(c)*3.9f),.16f,.16f,b.NewWood());}
        foreach(float a in new[]{.5f,.5f+MathF.PI/2})b.Wood.Beam(new(MathF.Sin(a)*-3.9f,3.55f,MathF.Cos(a)*-3.9f),new(MathF.Sin(a)*3.9f,3.55f,MathF.Cos(a)*3.9f),.18f,.20f,b.NewWood());
        b.Wood.Beam(new(0,3.6f,0),top,.17f,.17f,b.OldWood());
        b.Wood.Turned(new(Basis.Identity,Vector3.Zero),new[]{(eave+.02f,low+.055f),(.02f,top.Y-.01f)},b.Shade("8a6a4a",.04f),40);b.Wood.Turned(new(Basis.Identity,Vector3.Zero),new[]{(.02f,top.Y-.03f),(eave+.02f,low+.035f)},b.Shade("8a6a4a",.04f),40);
        int rows=17;for(int j=0;j<rows;j++)
        {
            float t=j/(float)rows,far=Mathf.Lerp(eave+.10f,.12f,t),y=Mathf.Lerp(low-.05f,top.Y-.05f,t)+.10f;float lean=MathF.Atan2(top.Y-low,eave);int n=Math.Max(7,(int)(MathF.Tau*far/.30f));
            for(int i=0;i<n;i++){float a=(i+b.R(-.12f,.12f)+.5f*(j%2))*MathF.Tau/n;var at=new Vector3(MathF.Sin(a)*far+top.X*t,y,MathF.Cos(a)*far+top.Z*t);b.Wood.Block(new(Basis.FromEuler(new(lean-.07f,a,0))*Basis.FromEuler(new(0,b.R(-.03f,.03f),0)),at),new(MathF.Tau*(far+.1f)/n*b.R(.86f,1.02f),.032f,.66f),b.Maybe(.15f) ? b.Shade("7d8265",.12f) : b.Shade(b.Maybe(.3f) ? "7c7466" : "8a6a4a",.16f),.008f);}
        }
        b.Wood.Turned(new(Basis.Identity,top-Vector3.Up*.1f),new[]{(.30f,-.18f),(.24f,.06f),(.10f,.16f),(.07f,.42f),(.11f,.50f),(.05f,.62f),(0,.64f)},b.OldWood(),12);
        b.Solid(new ConvexPolygonShape3D{Points=Enumerable.Range(0,12).Select(i=>new Vector3(MathF.Sin(i*MathF.Tau/12)*eave,low+.1f,MathF.Cos(i*MathF.Tau/12)*eave)).Append(top).Append(new Vector3(0,low+.5f,0)).ToArray()},Transform3D.Identity);
        // Inside: beds along the quiet half, a soft middle, the sill of the low windows to look out.
        Vector3 At(float turn,float far)=>VillagePlan.Round(turn,far)-VillagePlan.Tower;
        b.Bed(At(MathF.PI-.75f,2.75f),.58f,"7d5a6b","ead9bf");b.Nest(At(MathF.PI,2.85f),.56f,mossy:true);b.Bed(At(MathF.PI+.75f,2.75f),.58f,"66815c","ecdcb6");
        b.Rug(new(0,0,0),new(2.3f,1.7f),VillagePlan.TowerDoor+.3f,"5d7c83","e7d3a6","c4694c","e7d3a6");b.Cushion(new(.5f,.012f,.2f),.29f,"d8b25f",.7f);b.Cushion(new(-.45f,.012f,-.35f),.31f,"c98a8f",2.1f);
        b.Cushion(At(-1.9f,3.2f),.31f,"8f7aa3",VillagePlan.TowerDoor-1.9f);b.Cushion(At(1.9f,3.2f),.31f,"c9785a",VillagePlan.TowerDoor+1.9f);
        b.Basket(At(2.55f,3.15f)+new Vector3(.1f,0,0),.25f,.18f);b.Toy(At(2.55f,3.15f)+new Vector3(.1f,.06f,0),0);b.Toy(At(2.55f,3.15f)+new Vector3(.02f,.06f,.1f),3);
        b.LowShelf(At(-.92f,3.28f),.8f,VillagePlan.TowerDoor-.92f+MathF.PI,1);b.Treasure(At(-.92f,3.24f)+Vector3.Up*.08f,.12f,6);b.Toy(At(.45f,1.7f),1,1.2f);
        b.Stone.Block(new(new Basis(Vector3.Up,VillagePlan.TowerDoor+.95f),At(.95f,3.0f)+Vector3.Up*.035f),new(.95f,.07f,.55f),b.StoneShade(),.025f);
        foreach(var (turn,y) in new[]{(2.38f,.66f),(2.98f,.72f),(-2.72f,.70f),(-2.38f,1.15f),(3.0f,1.25f)}){float a=VillagePlan.TowerDoor+turn;var at=At(turn,3.65f);Pictures(b,(int)(turn*3+12),(at+Vector3.Up*y,a+MathF.PI,0));}
        b.Treasure(At(-2.35f,3.2f),.16f,7);
        Lamps.Add(b.Lamp(new(0,2.55f,0),.85f,7));b.Finish();
    }

    // ---- Only half of it has a roof again; the other half still belongs to the grass ----
    internal static void Half(Node3D root)
    {
        var b=new VillageBuilder(root,"HalfMendedHouse",VillagePlan.Half,4307);const float h=3.05f;
        // The left half stands; towards the right every stone that fell still lies where it fell.
        float Broken(float x)=>x<.55f ? h : MathF.Max(.34f,h-.35f-(x-.55f)*1.05f+.34f*MathF.Sin(x*3.1f));
        b.Wall(b.Stone,Line(new(-4.55f,0,3.3f),new(4.5f,0,3.3f)),9.05f,.62f,u=>Broken(u-4.55f),new Gap[]{new(2.95f,1.75f,0,2.5f,true),new(1.0f,.95f,0,.92f,true),new(7.15f,2.1f,0,4)});
        b.Wall(b.Stone,Line(new(-4.55f,0,-3.3f),new(4.5f,0,-3.3f)),9.05f,.62f,u=>Broken(u-4.55f)+(u>5.5f ? .55f : 0),new Gap[]{new(2.7f,1.7f,.75f,2.3f,true)});
        b.Wall(b.Stone,Line(new(-4.5f,0,-3.0f),new(-4.5f,0,3.0f)),6,.62f,_=>h,new Gap[]{new(3.1f,2.1f,.36f,2.35f,true)});
        b.Wall(b.Dark,Line(new(4.5f,0,-3.0f),new(4.5f,0,3.0f)),6,.62f,u=>.9f+.75f*MathF.Sin(u*.9f+.4f),new Gap[]{});
        b.Dark.Block(T(-1.95f,-.10f,0),new(5.0f,.06f,6.4f),new("6f675a"),.01f);b.Paving(b.Floor,-4.2f,.4f,-3.0f,3.0f,size:.66f);b.Paving(b.Dark,.4f,4.2f,-3.0f,3.0f,keep:p=>MathF.Sin(p.X*5.1f+p.Y*3.7f)>-.35f,size:.66f,y:-.005f);
        foreach(var (x,w) in new[]{(-1.6f,1.75f),(-3.55f,.95f),(2.6f,2.1f)})b.Paving(b.Stone,x-w/2,x+w/2,3.0f,3.65f,size:.6f,thick:.08f);
        for(int i=0;i<26;i++){float x=b.R(1.2f,6.0f),z=b.R(-4.4f,4.5f);if(MathF.Abs(x-2.6f)<1.3f && z>-.5f || MathF.Abs(z)<2.7f && x<4.0f)continue;b.Dark.Block(T(x,b.R(.06f,.16f),z,b.R(0,6),b.R(-.3f,.3f),b.R(-.3f,.3f)),new(b.R(.25f,.6f),b.R(.2f,.33f),b.R(.25f,.45f)),b.StoneShade(),.06f);}
        // New beams run a little farther than the new roof does.
        const float ridge=5.05f,half=3.95f;float lean=MathF.Atan2(ridge-2.95f,half),slopeLength=MathF.Sqrt(half*half+(ridge-2.95f)*(ridge-2.95f));
        foreach(float x in new[]{-4.3f,-2.1f,.1f,2.2f}){b.Wood.Beam(new(x,3.13f,-3.6f),new(x,3.13f,3.6f),.19f,.22f,b.NewWood());b.Wood.Beam(new(x,3.2f,0),new(x,ridge-.1f,0),.15f,.15f,b.NewWood());}
        foreach(int s in new[]{-1,1}){b.Wood.Beam(new(2.2f,0,s*3.3f),new(2.2f,3.05f,s*3.3f),.16f,.16f,b.NewWood());b.SolidBox(new(2.2f,1.5f,s*3.3f),new(.18f,3,.18f));}
        b.Wood.Beam(new(-4.9f,ridge,0),new(3.0f,ridge,0),.16f,.21f,b.NewWood());
        foreach(int s in new[]{-1,1})
        {
            for(float x=-4.8f;x<2.9f;x+=.72f)b.Wood.Beam(new(x,ridge+.04f,0),new(x,2.92f,s*half),.085f,.11f,b.NewWood(),.01f);
            for(int i=1;i<8;i++){float t=i/8f;b.Wood.Beam(new(-4.95f,Mathf.Lerp(ridge+.11f,3.04f,t),s*half*t),new(i<4 ? .8f : 2.0f-i*.1f,Mathf.Lerp(ridge+.11f,3.04f,t),s*half*t),.07f,.035f,b.NewWood(),.006f);}
            var slope=new Transform3D(new Basis(Vector3.Up,s>0 ? 0 : MathF.PI)*new Basis(Vector3.Right,lean),new(s>0 ? -5.0f : 5.0f,3.02f,s*half));
            b.Shingles(slope,10,slopeLength,(u,v)=>{float x=s>0 ? u-5.0f : 5.0f-u;return x<.55f+.9f*(1-v/slopeLength)+.22f*MathF.Sin(v*9);},tint:"b08657");
            b.Solid(new BoxShape3D{Size=new(5.9f,.16f,slopeLength)},new(new Basis(Vector3.Right,s*lean),new(-2.05f,(ridge+3.0f)*.5f+.05f,s*half*.5f)));
        }
        for(float z=-3.5f;z<3.5f;z+=.26f){float top=Mathf.Lerp(ridge,2.95f,MathF.Abs(z+.13f)/half)-.05f;if(top>3.1f)b.Wood.Beam(new(-4.6f,3.0f,z+.13f),new(-4.6f,top,z+.13f),.245f,.045f,b.NewWood(),.008f);}
        // Scaffolding, a ladder, boards waiting to be used.
        foreach(float x in new[]{2.9f,5.3f})foreach(float z in new[]{-4.3f,-5.4f}){b.Wood.Stick(new(x,0,z),new(x+.03f,3.1f,z),.05f,.042f,b.Shade("a58a62",.08f),8);b.SolidBox(new(x,1.5f,z),new(.10f,3,.10f));}
        foreach(float y in new[]{1.55f,2.9f}){foreach(float z in new[]{-4.3f,-5.4f})b.Wood.Stick(new(2.6f,y,z),new(5.6f,y+.02f,z),.036f,.036f,b.Shade("a58a62",.08f),7);}
        for(int i=0;i<4;i++)b.Wood.Block(T(4.1f,1.62f+b.R(0,.01f),-4.42f-i*.27f,b.R(-.02f,.02f)),new(3.1f,.035f,.25f),b.NewWood(),.006f);
        foreach(int s in new[]{-1,1})b.Wood.Beam(new(5.9f+s*.19f,0,-3.9f),new(5.72f+s*.16f,2.5f,-4.6f),.05f,.06f,b.NewWood());for(int i=0;i<8;i++){float t=(i+.6f)/8.4f;b.Wood.Stick(new Vector3(5.71f,0,-3.9f).Lerp(new(5.55f,2.5f,-4.6f),t),new Vector3(6.1f,0,-3.9f).Lerp(new(5.9f,2.5f,-4.6f),t),.018f,.018f,b.NewWood(),6);}
        for(int i=0;i<14;i++)b.Wood.Block(T(-6.1f+(i%4)*.24f,.05f+(i/4)*.065f,-.4f+b.R(-.06f,.06f),b.R(-.02f,.02f)),new(.215f,.055f,2.7f),b.NewWood(),.007f);b.SolidBox(new(-5.75f,.17f,-.4f),new(1.0f,.34f,2.7f));
        // A cloth stretched over the open edge until the shingles are ready.
        b.Cloth.Sheet((u,v)=>{float x=Mathf.Lerp(.7f,2.3f,u),z=Mathf.Lerp(.15f,3.6f,v);float sag=.16f*MathF.Sin(u*MathF.PI)*(.4f+.6f*MathF.Sin(v*MathF.PI));return new(x,Mathf.Lerp(ridge,2.95f,z/half)+.13f-sag,z);},14,18,(u,v)=>new Color("d9c8a0").Darkened(.05f*MathF.Sin(u*20)*MathF.Sin(v*16)));
        // The dry half is lived in already.
        b.Nest(new(-3.2f,0,-1.9f),.72f);b.Bed(new(-1.1f,0,-2.0f),.60f,"a5654a","e9d6ad");b.Cushion(new(-3.55f,0,.15f),.33f,"6f8f86",1.57f);b.Cushion(new(-2.35f,0,.1f),.28f,"d8b25f",.4f);b.Toy(new(-.55f,0,.4f),0);b.Toy(new(-1.15f,0,-.55f),3,.4f);b.Treasure(new(-3.9f,0,-2.75f),.18f,8);
        b.Basket(new(-.15f,0,-2.65f),.25f,.16f);for(int i=0;i<5;i++)b.Fruit(new(-.15f+MathF.Cos(i*2.4f)*.11f,.09f+(i==4 ? .07f : 0),-2.65f+MathF.Sin(i*2.4f)*.11f),.06f,i%2==0 ? "cf5b45" : "e0a53c");
        Pictures(b,3,(new(-3.95f,.60f,-2.98f),0,0),(new(-.55f,.66f,-2.98f),0,0),(new(-4.18f,.60f,2.3f),MathF.PI/2,0));
        for(int i=0;i<60;i++)b.Leaf(new(b.R(.9f,4.0f),b.R(.01f,.03f),b.R(-2.8f,2.8f)),b.R(.05f,.09f),b.Maybe(.5f) ? "a98a45" : "7f8f48");
        Lamps.Add(b.Lamp(new(-2.2f,2.35f,-.3f),.65f,5.5f));b.Finish();
    }

    // ---- The first shelters: nobody built anything here, they only moved in ----
    internal static void OldWall(Node3D root)
    {
        var b=new VillageBuilder(root,"OldWallNiches",VillagePlan.OldWall,4409);
        // A great wall, broken at both ends, as thick as a room is deep.
        float Top(float u){float x=u-6.7f;return MathF.Max(.45f,(3.7f+.55f*MathF.Sin(x*1.15f+.6f)+.35f*MathF.Sin(x*2.9f))*MathF.Min(1,(6.95f-MathF.Abs(x))/1.5f));}
        b.Wall(b.Dark,Line(new(-6.7f,0,.28f),new(6.7f,0,.28f)),13.4f,1.34f,Top,VillagePlan.Niches.Select(n=>new Gap(n.X+6.7f,n.Wide,0,n.High,true,false)).ToArray(),course:.46f,block:.95f);
        b.Wall(b.Dark,Line(new(-6.7f,0,-.72f),new(6.7f,0,-.72f)),13.4f,.66f,u=>Top(u)-.15f,Array.Empty<Gap>(),course:.5f,block:1.05f);
        foreach(var n in VillagePlan.Niches)
        {
            // One heavy stone over each mouth, worn hollow thresholds.
            b.Dark.Block(T(n.X,n.High+.14f,.99f,0,0,b.R(-.03f,.03f)),new(n.Wide+.55f,.34f,.26f),b.StoneShade(),.07f);foreach(int s in new[]{-1,1})b.Dark.Block(T(n.X+s*(n.Wide*.5f+.14f),n.High*.45f,.97f,b.R(-.05f,.05f)),new(.28f,n.High*.95f,.20f),b.StoneShade(),.06f);
            b.Dark.Block(T(n.X,n.High+.16f,.28f),new(n.Wide+.34f,.26f,1.30f),b.StoneShade(),.05f);
            b.Nest(new(n.X,0,.30f),n.Wide*.43f,mossy:n.X is >0 and <2 or < -4,oval:1.0f);
            for(int i=0;i<9;i++)b.Leaf(new(n.X+b.R(-.7f,.7f),.02f,b.R(.9f,1.9f)),b.R(.05f,.10f),b.Maybe(.5f) ? "a87a3c" : "8b9a4a");
        }
        // Carvings nobody remembers: a ring with a drop in it.
        for(int k=0;k<3;k++){float x=-3.0f+k*3.0f;for(int i=0;i<14;i++){float a=i*MathF.Tau/14;b.Stone.Block(new(new Basis(Vector3.Back,a),new(x+MathF.Cos(a)*.36f,2.05f+MathF.Sin(a)*.36f,.955f)),new(.09f,.155f,.07f),b.StoneShade(),.02f);}b.Stone.Lump(T(x,2.02f,.95f),new(.11f,.15f,.06f),b.StoneShade(),10,6);}
        // Their little riches, gathered in front.
        b.Treasure(new(-3.0f,0,1.35f),.26f,12);b.Treasure(new(3.05f,0,1.3f),.20f,9);b.Toy(new(.0f,0,1.9f),0);
        int f=0;foreach(var p in new[]{new Vector3(-3.05f,0,1.95f),new(-2.9f,0,2.12f),new(-3.2f,0,2.1f),new(-3.06f,.10f,2.06f),new(5.6f,0,1.4f),new(5.75f,0,1.55f)})b.Fruit(p,.062f,f++%2==0 ? "cf5b45" : "e0a53c");
        for(int i=0;i<5;i++)b.Wood.Stick(new(5.35f+b.R(-.2f,.2f),.03f+i*.02f,1.9f+b.R(-.3f,.3f)),new(5.35f+b.R(-.2f,.2f),.05f+i*.02f,2.4f+b.R(-.2f,.3f)),.018f,.008f,b.OldWood(),5);
        // Scratched and painted straight on the stone.
        foreach(var (x,y,seed) in new[]{(-3.02f,.62f,11),(.02f,.66f,12),(3.05f,.70f,14)})Chalk(b,new(x,y,.965f),0,seed);
        for(int i=0;i<16;i++){float x=(i%2==0 ? -1 : 1)*b.R(5.4f,8.6f);b.Dark.Block(T(x,b.R(.1f,.28f),b.R(-1.6f,1.7f),b.R(0,6),b.R(-.3f,.3f),b.R(-.3f,.3f)),new(b.R(.4f,1.0f),b.R(.35f,.6f),b.R(.4f,.75f)),b.StoneShade(),.09f);}
        b.SolidBox(new(-7.4f,.3f,0),new(1.6f,.6f,2));b.SolidBox(new(7.4f,.3f,0),new(1.6f,.6f,2));b.Finish();
    }
    // The picture itself, without paper: straight on an old wall.
    private static void Chalk(VillageBuilder b,Vector3 at,float yaw,int seed)
    {
        var record=new TamagochiDrawingRecord{Id="village-wall-"+seed,Theme=Themes[seed%Themes.Length],Level=2,Seed=seed,Version=TamagochiDrawingComposer.Version,Subject="sun"};var canvas=new DrawingCanvas(256,192,transparent:true);canvas.Begin(TamagochiDrawingComposer.Compose(record));canvas.Complete();
        var picture=ImageTexture.CreateFromImage(Image.CreateFromData(canvas.Width,canvas.Height,false,Image.Format.Rgba8,canvas.Pixels));
        b.Root.AddChild(new MeshInstance3D{Name="ChalkOnStone",Mesh=new QuadMesh{Size=new(.62f,.465f)},Transform=T(at.X,at.Y,at.Z+.055f,yaw),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,MaterialOverride=new StandardMaterial3D{AlbedoTexture=picture,AlbedoColor=new(1,.98f,.92f,.78f),Transparency=BaseMaterial3D.TransparencyEnum.Alpha,Roughness=1}});
    }
    internal static void Ruin(Node3D root)
    {
        var b=new VillageBuilder(root,"RoomWithoutFront",VillagePlan.Ruin,4511);
        float Side(float u)=>2.55f-MathF.Max(0,u-2.3f)*.62f+.18f*MathF.Sin(u*3);
        b.Wall(b.Dark,Line(new(-3.0f,0,-2.6f),new(-3.0f,0,2.5f)),5.1f,.66f,Side,new Gap[]{new(1.55f,.8f,1.1f,1.9f)},course:.42f,block:.85f);
        b.Wall(b.Dark,Line(new(-3.3f,0,-2.6f),new(3.3f,0,-2.6f)),6.6f,.66f,u=>2.55f-MathF.Max(0,u-3.0f)*.42f+.16f*MathF.Sin(u*2.7f),new Gap[]{},course:.42f,block:.85f);
        b.Wall(b.Dark,Line(new(3.0f,0,-2.6f),new(3.0f,0,2.5f)),5.1f,.66f,u=>1.2f-.22f*u+.2f*MathF.Sin(u*2.2f),new Gap[]{},course:.42f,block:.85f);
        b.Wall(b.Dark,Line(new(-3.3f,0,2.6f),new(3.3f,0,2.6f)),6.6f,.66f,u=>u<2 ? 1.15f-.3f*u : .62f+.2f*MathF.Sin(u*3),new Gap[]{new(3.3f,2.2f,0,4)},course:.42f,block:.85f);
        // Three great slabs still lie over the corner.
        b.Dark.Block(T(-2.35f,2.72f,-1.15f,.02f,.02f,.01f),new(1.25f,.30f,3.4f),b.StoneShade(),.07f);b.Dark.Block(T(-1.12f,2.70f,-1.25f,-.02f,.03f,-.02f),new(1.15f,.28f,3.1f),b.StoneShade(),.07f);b.Dark.Block(T(-.02f,2.66f,-1.6f,.03f,.05f,-.05f),new(1.0f,.27f,2.3f),b.StoneShade(),.07f);b.SolidBox(new(-1.3f,2.7f,-1.35f),new(3.5f,.3f,3.0f));
        b.Stone.Turned(T(.25f,0,-.35f),new[]{(.34f,0f),(.34f,.12f),(.25f,.16f),(.235f,1.2f),(.225f,2.4f),(.30f,2.46f),(.34f,2.56f),(0,2.56f)},b.StoneShade(),18,(a,y)=>y is >.2f and <2.4f ? .035f*MathF.Cos(a*12) : 0);b.Solid(new CylinderShape3D{Radius=.27f,Height=2.5f},T(.25f,1.25f,-.35f));
        b.Paving(b.Dark,-2.7f,2.7f,-2.3f,2.9f,keep:p=>MathF.Sin(p.X*4.3f+p.Y*6.1f)>-.45f,size:.7f);
        b.Nest(new(-1.5f,0,-1.2f),.80f,mossy:true);b.Nest(new(-2.3f,0,.25f),.42f);b.Treasure(new(-.45f,0,-1.95f),.22f,10);b.Toy(new(-.2f,0,.45f),3,.3f);Chalk(b,new(-.9f,.85f,-2.30f),0,15);Chalk(b,new(-1.9f,1.25f,-2.30f),0,10);
        foreach(var p in new[]{new Vector3(-2.35f,0,-2.05f),new(-2.2f,0,-1.95f),new(-2.3f,0,-1.86f)})b.Fruit(p,.06f,"9fb64a");
        for(int i=0;i<40;i++)b.Leaf(new(b.R(-2.5f,2.5f),.02f,b.R(-2.2f,2.9f)),b.R(.05f,.10f),b.Maybe(.5f) ? "a87a3c" : "7f9048");
        for(int i=0;i<9;i++)b.Dark.Block(T(b.R(.9f,2.5f),b.R(.08f,.2f),b.R(-2.1f,1.6f),b.R(0,6),b.R(-.3f,.3f),b.R(-.3f,.3f)),new(b.R(.3f,.6f),b.R(.25f,.4f),b.R(.3f,.5f)),b.StoneShade(),.07f);b.Furniture(new(1.9f,0,-.6f),new(1.3f,2.2f));b.Finish();
    }
    internal static void Slab(Node3D root)
    {
        var b=new VillageBuilder(root,"FallenSlab",VillagePlan.Slab,4613);
        // A roof stone slid off its column and stopped against the drum: dry underneath.
        var lean=new Transform3D(Basis.FromEuler(new(-.03f,0,-.17f)),new(0,1.06f,0));b.Dark.Block(lean,new(3.9f,.36f,2.6f),new("d5cfbf"),.10f);b.Dark.Block(lean*T(.1f,.20f,0),new(3.3f,.08f,2.1f),b.StoneShade(),.04f);b.Solid(new BoxShape3D{Size=new(3.9f,.36f,2.6f)},lean);
        foreach(var (x,z,high,r) in new[]{(-1.45f,-.75f,1.10f,.42f),(-1.45f,.72f,1.08f,.38f)}){b.Stone.Turned(T(x,0,z,b.R(0,6)),new[]{(r,0f),(r*1.03f,.03f),(r,high*.5f-.02f),(r*.96f,high*.5f),(r,high*.5f+.02f),(r*.98f,high),(0,high)},b.StoneShade(),18,(a,_)=>.03f*MathF.Cos(a*12));b.Solid(new CylinderShape3D{Radius=r,Height=high},T(x,high*.5f,z));}
        b.Dark.Block(T(1.72f,.26f,-.5f,.3f),new(.7f,.58f,1.0f),b.StoneShade(),.09f);b.Dark.Block(T(1.65f,.24f,.75f,-.2f),new(.62f,.52f,.9f),b.StoneShade(),.09f);b.SolidBox(new(1.72f,.27f,.1f),new(.66f,.54f,2.3f));
        b.Nest(new(0,0,.1f),.70f);b.Treasure(new(.72f,0,1.02f),.16f,6);b.Toy(new(-.6f,0,1.5f),2);for(int i=0;i<14;i++)b.Leaf(new(b.R(-1.6f,1.6f),.02f,b.R(-1.6f,2.0f)),b.R(.05f,.1f),b.Maybe(.5f) ? "b0813f" : "8b9a4a");b.Finish();
    }
    // The hollow under the oldest tree: roots, a boulder, moss.
    internal static void Roots(Node3D root)
    {
        var b=new VillageBuilder(root,"RootHollow",new(Basis.Identity,VillagePlan.GreatTree),4717);var spot=new Vector3(2.1f,0,-.7f);var bark=new PieceMesh();
        void Root_(params Vector3[] line){float r=.34f;for(int i=0;i+1<line.Length;i++){float q=r*.72f;bark.Stick(line[i],line[i+1],r,q,b.Shade("7a6247",.08f),10);bark.Lump(new(Basis.Identity,line[i+1]),Vector3.One*q*1.02f,b.Shade("7a6247",.08f),10,6);r=q;}}
        bark.Stick(new(0,-.3f,0),new(.1f,1.7f,.1f),1.25f,.92f,b.Shade("7a6247",.05f),18);bark.Stick(new(.1f,1.7f,.1f),new(-.2f,5.4f,.3f),.92f,.62f,b.Shade("7a6247",.05f),16);bark.Stick(new(-.2f,5.4f,.3f),new(.5f,8.4f,-.3f),.62f,.30f,b.Shade("7a6247",.05f),12);
        b.Solid(new CylinderShape3D{Radius=1.15f,Height=6},T(0,3,0));
        // Two arms of root hold the roof of the hollow.
        Root_(new(.6f,1.5f,.5f),new(1.5f,1.45f,.55f),new(2.5f,1.25f,.35f),new(3.2f,.7f,.45f),new(3.5f,-.15f,.65f));Root_(new(.5f,1.45f,-.7f),new(1.4f,1.5f,-1.45f),new(2.3f,1.25f,-1.9f),new(2.9f,.6f,-2.2f),new(3.1f,-.2f,-2.5f));Root_(new(.7f,1.35f,-.1f),new(1.6f,1.42f,-.55f),new(2.4f,1.30f,-.75f),new(3.0f,1.15f,-.6f));
        Root_(new(-.7f,.9f,.6f),new(-1.8f,.5f,1.3f),new(-2.9f,-.1f,2.0f));Root_(new(0,.9f,1.0f),new(.3f,.45f,2.2f),new(.9f,-.15f,3.1f));Root_(new(-.8f,.9f,-.6f),new(-1.7f,.4f,-1.5f),new(-2.4f,-.2f,-2.3f));
        // Earth and moss fill the roof between them.
        bark.Sheet((u,v)=>{float x=Mathf.Lerp(.75f,2.95f,u),z=Mathf.Lerp(-1.95f,.75f,v);return new(x,1.56f-.12f*u-.45f*MathF.Pow(MathF.Abs(v*2-1),2.5f)+.05f*MathF.Sin(x*5+z*4),z);},14,14,(u,v)=>new Color("5f7238").Lightened(.10f*MathF.Abs(MathF.Sin(u*17+v*23))));
        for(int i=0;i<260;i++){float u=b.R(.05f,.98f),v=b.R(.03f,.97f);float x=Mathf.Lerp(.75f,2.95f,u),z=Mathf.Lerp(-1.95f,.75f,v),y=1.56f-.12f*u-.45f*MathF.Pow(MathF.Abs(v*2-1),2.5f);float a=b.R(0,6);b.Straw.Blade(new(x,y-.01f,z),new(x+.03f*MathF.Cos(a),y+.10f,z+.03f*MathF.Sin(a)),new(x+.10f*MathF.Cos(a),y+.17f,z+.10f*MathF.Sin(a)),.022f,b.Shade("7d9a45",.16f));}
        b.Solid(new BoxShape3D{Size=new(2.2f,.25f,2.5f)},T(1.85f,1.42f,-.6f));b.Solid(new BoxShape3D{Size=new(2.9f,1.1f,.45f)},T(2.0f,.6f,.72f,-.05f));b.Solid(new BoxShape3D{Size=new(2.7f,1.1f,.45f)},T(1.9f,.6f,-2.05f,.25f));
        b.Nest(spot,.74f,mossy:true);b.Treasure(new(2.95f,0,-1.25f),.16f,7);b.Fruit(new(2.75f,0,-.02f),.06f,"cf5b45");b.Fruit(new(2.9f,0,.06f),.06f,"e0a53c");
        bark.Put(b.Root,"Bark",Bark());
        var (_,crown)=NatureModels.Tree(0,881,true);foreach(var (at,size) in new[]{(new Vector3(-.2f,1.2f,.3f),1.18f),(new Vector3(.5f,2.4f,-.3f),.92f)})b.Root.AddChild(new MeshInstance3D{Name="Crown",Mesh=crown,MaterialOverride=NatureModels.Foliage(new("5f8442")),Transform=new(new Basis(Vector3.Up,size*3).Scaled(Vector3.One*size),at)});
        b.Finish();
    }
    private static ShaderMaterial Bark()=>new(){Shader=new Shader{Code="""
        shader_type spatial;
        varying vec3 world;
        float hash(vec3 p) { p=fract(p*.3183+vec3(.1,.17,.13)); p*=17.0; return fract(p.x*p.y*p.z*(p.x+p.y+p.z)); }
        float noise(vec3 x) { vec3 i=floor(x),f=fract(x); f=f*f*(3.0-2.0*f);
            return mix(mix(mix(hash(i),hash(i+vec3(1,0,0)),f.x),mix(hash(i+vec3(0,1,0)),hash(i+vec3(1,1,0)),f.x),f.y),mix(mix(hash(i+vec3(0,0,1)),hash(i+vec3(1,0,1)),f.x),mix(hash(i+vec3(0,1,1)),hash(i+vec3(1,1,1)),f.x),f.y),f.z); }
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; }
        void fragment() {
            float furrow=noise(world*vec3(9.0,2.2,9.0)),fine=noise(world*vec3(26.0,6.0,26.0)),moss=smoothstep(.45,.75,noise(world*1.7+4.0)*.7+.3*smoothstep(2.4,.0,world.y));
            vec3 wood=COLOR.rgb*mix(.70,1.12,smoothstep(.25,.68,furrow))*(.86+.28*fine);
            ALBEDO=mix(wood,vec3(.30,.37,.15)*(.8+.4*fine),moss*.62); ROUGHNESS=.95; SPECULAR=.1;
        }
        """}};

    // ---- Where the people keep their timber; one day a real workshop ----
    internal static void Workshop(Node3D root)
    {
        var b=new VillageBuilder(root,"TimberYard",VillagePlan.Workshop,4819);
        b.Paving(b.Dark,-2.6f,2.6f,-1.9f,2.0f,keep:p=>MathF.Sin(p.X*3.9f+p.Y*5.3f)>-.55f,size:.8f);
        foreach(float x in new[]{-2.4f,0f,2.4f})foreach(float z in new[]{-1.7f,1.7f}){float high=z<0 ? 2.35f : 2.95f;b.Wood.Stick(new(x,0,z),new(x+b.R(-.04f,.04f),high,z),.085f,.07f,b.Shade("9a7a50",.08f),9);b.SolidBox(new(x,high*.5f,z),new(.17f,high,.17f));}
        foreach(float z in new[]{-1.7f,1.7f})b.Wood.Beam(new(-2.8f,z<0 ? 2.38f : 2.98f,z),new(2.8f,z<0 ? 2.38f : 2.98f,z),.13f,.15f,b.NewWood());
        for(float x=-2.7f;x<2.8f;x+=.68f)b.Wood.Beam(new(x,2.33f,-2.25f),new(x,3.15f,2.3f),.075f,.10f,b.NewWood(),.01f);
        float lean=MathF.Atan2(.82f,4.55f);b.Shingles(new(new Basis(Vector3.Up,MathF.PI)*new Basis(Vector3.Right,lean),new(2.95f,2.40f,-2.35f)),5.9f,4.75f,tint:"9a7650");b.Solid(new BoxShape3D{Size=new(5.9f,.14f,4.7f)},T(0,2.82f,0,0,-lean));
        // A bench with tools, trunks, cut stones, a saw horse.
        b.Wood.Block(T(1.35f,.80f,-.9f),new(1.9f,.09f,.72f),b.NewWood(),.014f);foreach(int sx in new[]{-1,1})foreach(int sz in new[]{-1,1})b.Wood.Block(T(1.35f+sx*.82f,.38f,-.9f+sz*.26f),new(.10f,.78f,.10f),b.NewWood(),.012f);b.SolidBox(new(1.35f,.42f,-.9f),new(1.9f,.85f,.72f));
        b.Wood.Stick(new(.75f,.87f,-.85f),new(1.1f,.87f,-.75f),.016f,.018f,b.OldWood(),7);b.Clay.Block(T(.74f,.88f,-.855f,.3f),new(.07f,.07f,.16f),new("5d646a"),.012f);b.Clay.Block(T(1.75f,.852f,-.95f,.9f),new(.5f,.006f,.09f),new("8b9298"),.002f);b.Wood.Block(T(2.02f,.875f,-.78f,.9f),new(.05f,.05f,.13f),b.OldWood(),.01f);b.Wood.Lump(T(1.35f,.89f,-1.1f),new(.05f,.05f,.12f),b.NewWood(),10,6,.7f);
        for(int i=0;i<9;i++){int row=i<5 ? 0 : i<8 ? 1 : 2,k=row==0 ? i : row==1 ? i-5 : 0;float x=-2.15f+k*.27f+row*.135f;b.Wood.Stick(new(x,.13f+row*.23f,-1.35f),new(x+.02f,.13f+row*.23f,1.0f+b.R(-.2f,.2f)),.13f,.12f,b.Shade("8a6b48",.1f),10);}b.SolidBox(new(-1.62f,.32f,-.2f),new(1.45f,.64f,2.4f));
        for(int i=0;i<7;i++)b.Stone.Block(T(3.35f+(i%3)*.52f-(i/3)*.1f,.16f+(i/3)*.31f,.2f+b.R(-.05f,.05f),b.R(-.08f,.08f)),new(.48f,.30f,.42f),b.StoneShade(),.035f);b.SolidBox(new(3.85f,.4f,.2f),new(1.6f,.8f,.5f));
        Lamps.Add(b.Lamp(new(.4f,2.2f,.4f),.45f,5));b.Finish();
    }
}
