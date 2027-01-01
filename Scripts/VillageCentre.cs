using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Mori.VillageBuilder;

namespace Mori;

// The research centre: an old round tower the people finished anew. The round hall is the village office, a door leads on
// to the laboratory, and the stair along the wall goes up to the small home over it. Nobody lives there yet.
internal static class VillageCentre
{
    internal const float Ring=4.5f,Thick=.7f,Up=3f,High=6.9f,In=2.95f,Out=4.2f;
    internal const float Foot=135*MathF.PI/180,Head=248*MathF.PI/180,End=292*MathF.PI/180;
    internal const float West=-10.7f,Back=-3.4f,Front=1.8f,Middle=-.8f,Ridge=6.85f,Pitch=.686f;
    internal static Vector3 At(float turn,float far,float y=0)=>new(MathF.Sin(turn)*far,y,MathF.Cos(turn)*far);
    private static float Deg(float d)=>d*MathF.PI/180;
    // The height of the floor under a point of the house; `y` tells which storey it belongs to.
    internal static float Floor(Vector3 p,float y)
    {
        float far=MathF.Sqrt(p.X*p.X+p.Z*p.Z),turn=MathF.Atan2(p.X,p.Z);if(turn<0)turn+=MathF.Tau;
        if(far is >In-.05f and <Out+.1f && turn>=Foot && turn<=Head)return Up*(turn-Foot)/(Head-Foot);
        if(y<1.5f)return 0;
        if(far is >In-.05f and <Out+.1f && turn>=Head && turn<=End+.05f)return Up;
        return p.X<-3.9f && p.X>West-.3f && p.Z>Back-.3f && p.Z<Front+.3f && (far>Ring || MathF.Abs(p.Z)<.8f) ? Up : 0;
    }

    private static readonly string[] Soft={"c9785a","6f8f86","d8b25f","8f7aa3","7f9a5a","c98a8f"};
    internal static void Build(Node3D root)
    {
        // Two builders: the renderer allows eight lights on one mesh, so the tower and the long house are lit apart.
        var tower=new VillageBuilder(root,"ResearchCentre",VillagePlan.Centre,6101);var wing=new VillageBuilder(root,"ResearchCentreWing",VillagePlan.Centre,6102);var glass=new PieceMesh();var top=new PieceMesh();
        Walls(tower,wing);Floors(tower,wing);Stair(tower);Roofs(tower,wing,top);Office(tower);Laboratory(wing,glass);Home(wing,glass);
        foreach(var (pane,b) in new[]{(glass,wing),(top,tower)})pane.Put(b.Root,"Glass",new StandardMaterial3D{VertexColorUseAsAlbedo=true,Transparency=BaseMaterial3D.TransparencyEnum.Alpha,Roughness=.08f,MetallicSpecular=.7f,CullMode=BaseMaterial3D.CullModeEnum.Disabled},false);
        foreach(var (b,layer) in new[]{(tower,1u<<17),(wing,1u<<18)})
        {
            b.Finish();
            foreach(var child in b.Root.GetChildren()){if(child is MeshInstance3D mesh)mesh.Layers=layer;else if(child is OmniLight3D light)light.LightCullMask=1u|layer;}
        }
    }
    // A piece of a ring: from one turn to another, between two distances from the middle.
    private static void Sector(PieceMesh into,float t0,float t1,float r0,float r1,float y0,float y1,Color tint,Vector3 middle=default,float bevel=.012f)
    {
        float w=(t1-t0)*(r0+r1)*.5f,h=y1-y0,d=r1-r0;
        var pose=new Transform3D(new Basis(Vector3.Up,(t0+t1)*.5f),middle);var back=pose.AffineInverse();
        into.Block(pose,new(w,h,d),tint,bevel,v=>back*(middle+At(Mathf.Lerp(t0,t1,v.X/w+.5f),Mathf.Lerp(r0,r1,v.Z/d+.5f),y0+h*.5f+v.Y)));
    }
    private static void Wedge(VillageBuilder b,float t0,float t1,float r0,float r1,float low,float h0,float h1)=>
        b.Solid(new ConvexPolygonShape3D{Points=new[]{At(t0,r0,h0),At(t0,r1,h0),At(t1,r0,h1),At(t1,r1,h1),At(t0,r0,low),At(t0,r1,low),At(t1,r0,low),At(t1,r1,low)}},Transform3D.Identity);

    private static void Walls(VillageBuilder b,VillageBuilder wing)
    {
        float U(float degrees)=>(Deg(degrees)+MathF.PI)*Ring;float round=MathF.Tau*Ring;const float seam=2.9f;
        // The tower: dark old courses below, the new ones over them.
        b.Wall(b.Dark,Ring_(0),round,Thick,_=>seam-.05f,new Gap[]{new(U(0),1.9f,0,2.72f,true),new(U(37),1.0f,0,.95f,true),new(U(73),1.35f,.9f,2.5f,true),new(U(-90),1.5f,0,2.38f,true)},block:.66f);
        b.Wall(b.Stone,Ring_(0),round,Thick,_=>High,new Gap[]{new(U(-90),1.25f,Up,5.15f,true),new(U(0),1.5f,3.7f,5.75f,true),new(U(-45),1.15f,3.9f,5.6f,true),new(U(45),1.15f,3.9f,5.6f,true),new(U(90),1.15f,3.9f,5.6f,true),new(U(137),1.15f,3.9f,5.6f,true),new(U(-145),1.15f,4.3f,5.9f,true)},from:seam,block:.60f);
        for(int i=0;i<46;i++){float a=i*MathF.Tau/46,t=Mathf.Wrap(a,-MathF.PI,MathF.PI);if(MathF.Abs(t)<.27f || MathF.Abs(t-Deg(37))<.16f || t<-.9f && t>-2.5f)continue;b.Dark.Block(T(MathF.Sin(a)*4.93f,.13f,MathF.Cos(a)*4.93f,a),new(.68f,b.R(.26f,.38f),.28f),b.StoneShade(),.06f);}
        // A band of pale stone where the old work ends.
        for(int i=0;i<44;i++){float a=i*MathF.Tau/44;Sector(b.Floor,a+.002f,a+MathF.Tau/44-.002f,4.11f,4.91f,2.70f,2.985f,b.Shade("e6dcc4",.05f),bevel:.03f);Sector(b.Wood,a,a+MathF.Tau/44+.003f,4.16f,4.84f,High-.34f,High+.06f,b.NewWood(),bevel:.02f);}
        // The long house leans against it.
        const float f=Front+.3f,k=Back-.3f,w=West-.3f;float ridge(float u)=>Ridge-.16f-MathF.Abs(u-2.9f)*Pitch;
        Gap[] front={new(1.8f,1.5f,.85f,2.4f,true),new(3.95f,1.5f,.85f,2.4f,true),new(5.75f,1.0f,0,.95f,true)},high={new(1.8f,.9f,3.45f,4.27f,true),new(3.95f,.9f,3.45f,4.27f,true)};
        wing.Wall(wing.Dark,Line(new(w-.3f,0,f),new(-4.15f,0,f)),7.15f,.6f,_=>seam-.05f,front);wing.Wall(wing.Stone,Line(new(w-.3f,0,f),new(-4.15f,0,f)),7.15f,.6f,_=>4.56f,high,from:seam);
        wing.Wall(wing.Dark,Line(new(w-.3f,0,k),new(-3.4f,0,k)),7.9f,.6f,_=>seam-.05f,Array.Empty<Gap>());wing.Wall(wing.Stone,Line(new(w-.3f,0,k),new(-3.4f,0,k)),7.9f,.6f,_=>4.56f,new Gap[]{new(4.6f,.9f,3.45f,4.27f,true)},from:seam);
        foreach(float z in new[]{f,k}){for(float x=w-.34f;x<(z>0 ? -4.3f : -3.7f);x+=.84f)wing.Floor.Block(T(x+.42f,2.842f,z),new(.83f,.285f,.68f),wing.Shade("e6dcc4",.05f),.03f);float q=z-MathF.Sign(z-Middle)*.19f;wing.Wood.Beam(new(w-.3f,4.66f,q),new(z>0 ? -4.4f : -3.9f,4.66f,q),.40f,.34f,wing.NewWood());}
        for(float z=k-.3f;z<f+.2f;z+=.80f)wing.Floor.Block(T(w,2.842f,z+.40f),new(.69f,.285f,.79f),wing.Shade("e6dcc4",.05f),.03f);
        wing.Wall(wing.Dark,Line(new(w,0,k),new(w,0,f)),5.8f,.6f,_=>seam-.05f,new Gap[]{new(2.9f,2.5f,.95f,2.6f,true)});wing.Wall(wing.Stone,Line(new(w,0,k),new(w,0,f)),5.8f,.6f,ridge,new Gap[]{new(2.9f,1.7f,3.42f,5.3f,true)},from:seam);
    }
    private static Func<float,(Vector3,Vector3)> Ring_(float _)=>VillageBuilder.Ring(Vector3.Zero,Ring,-MathF.PI);

    private static void Floors(VillageBuilder b,VillageBuilder wing)
    {
        b.Dark.Turned(T(0,-.075f,0),new[]{(4.75f,0f),(0f,0f)},new("6f675a"),44);wing.Dark.Block(T(-7.2f,-.10f,Middle),new(7.2f,.06f,5.5f),new("6f675a"),.01f);
        // Rings of stone and a star of two colours in the middle.
        for(int ring=0;ring<8;ring++)
        {
            float inner=ring*.53f,outer=inner+.53f;int n=ring==0 ? 8 : ring<4 ? 16 : 32;
            for(int i=0;i<n;i++){float a=i*MathF.Tau/n,step=MathF.Tau/n;bool pale=ring is 1 or 2 && i%2==0 || ring==4 || ring==0;Sector(b.Floor,a+.004f/Mathf.Max(inner,.2f),a+step-.008f/Mathf.Max(inner,.2f),inner+.004f,outer-.008f,-.10f,b.R(-.006f,.002f),pale ? b.Shade("e8d9b6",.07f) : b.Shade("a8977f",.09f),bevel:.008f);}
        }
        foreach(var (t,wide) in new[]{(0f,1.85f),(Deg(37),.97f),(-MathF.PI/2,1.46f)})for(int i=0;i<2;i++){var at=At(t,4.35f+i*.42f);b.Stone.Block(T(at.X,-.045f,at.Z,t),new(wide,.09f,.41f),b.StoneShade(),.02f);}
        wing.Paving(wing.Floor,West,-3.4f,Back,Front,keep:p=>p.Length()>4.7f,size:.62f);wing.Paving(wing.Stone,-6.35f,-5.35f,Front,2.45f,size:.6f);
        // The upper floor: joists, boards over them.
        for(float x=West+.55f;x<-4.2f;x+=.98f)wing.Wood.Beam(new(x,2.73f,Back-.05f),new(x,2.73f,Front+.05f),.15f,.20f,wing.NewWood(),.014f);
        for(float z=Back;z<Front-.01f;)
        {
            float w=MathF.Min(wing.R(.19f,.27f),Front-z);if(Front-z-w<.1f)w=Front-z;float mid=z+w*.5f,end=MathF.Abs(mid)<.66f ? -4.1f : -MathF.Sqrt(MathF.Max(0,4.9f*4.9f-mid*mid))+.12f,x=West;
            while(x<end-.02f){float l=MathF.Min(wing.R(1.7f,3.1f),end-x);if(end-x-l<.3f)l=end-x;wing.Wood.Block(T(x+l*.5f,Up-.022f,mid),new(l-.007f,.044f,w-.007f),wing.Shade("bd9162",.08f),.005f);wing.Wood.Block(T(x+l*.5f,Up-.10f,mid),new(l,.10f,w),wing.Shade("8f6c47",.08f),.003f);x+=l;}z+=w;
        }
        wing.SolidBox(new((West-.15f-4.05f)*.5f,Up-.12f,Middle),new(6.8f,.24f,5.5f));
    }

    private static void Stair(VillageBuilder b)
    {
        const int steps=19,wedges=16;float span=Head-Foot,rise=Up/steps;
        for(int i=0;i<wedges;i++)Wedge(b,Foot+span*i/wedges,Foot+span*(i+1)/wedges,In,Out+.1f,-.2f,Up*i/wedges,Up*(i+1)/wedges);
        for(int i=0;i<steps;i++)
        {
            float t0=Foot+span*i/steps,t1=Foot+span*(i+1)/steps,y=rise*(i+.5f);Sector(b.Dark,t0,t1,In+.03f,Out,-.05f,y-.045f,b.StoneShade(),bevel:.018f);Sector(b.Wood,t0-.012f,t1+.004f,In-.02f,Out-.02f,y-.05f,y,b.Shade("b98c5c",.07f),bevel:.012f);
            // A runner of cloth up the middle.
            Sector(b.Cloth,t0-.014f,t1-.004f,3.27f,3.88f,y-.01f,y+.012f,b.Shade(i%4==3 ? "e0c98f" : "8f4f45",.05f),bevel:.004f);
        }
        for(int i=0;i<4;i++){float t0=Mathf.Lerp(Head,End,i/4f),t1=Mathf.Lerp(Head,End,(i+1)/4f);Wedge(b,t0,t1,In,Out+.1f,Up-.2f,Up,Up);for(int k=0;k<5;k++)Sector(b.Wood,t0+.002f,t1-.002f,In+k*.25f,In+k*.25f+.243f,Up-.16f,Up,b.Shade("bd9162",.09f),bevel:.008f);}
        foreach(float t in new[]{Head+.02f,End-.02f})b.Wood.Beam(At(t,In+.05f,Up-.24f),At(t,Out+.1f,Up-.24f),.14f,.17f,b.NewWood());
        // The rail: turned posts, a smooth hand line, closed at the far end of the balcony.
        float H(float t)=>t<Head ? Up*(t-Foot)/span : Up;float a=Foot+.10f;
        while(a<End-.02f){float c=MathF.Min(a+.115f,End-.02f);var p=At(a,In+.05f,H(a));var q=At(c,In+.05f,H(c));b.Wood.Stick(p,p+Vector3.Up*.9f,.020f,.016f,b.NewWood(),7);b.Wood.Lump(new(Basis.Identity,p+Vector3.Up*.45f),new(.030f,.06f,.030f),b.NewWood(),8,5);b.Wood.Beam(p+Vector3.Up*.92f,q+Vector3.Up*.92f,.075f,.06f,b.Shade("a06f42",.04f),.014f);Rail(p,q);a+=.115f;}
        void Rail(Vector3 p,Vector3 q){var way=q-p;Barrier.Box(b.Root,(p+q)*.5f,new(new Vector2(way.X,way.Z).Length()+.03f,.07f),MathF.Atan2(-way.Z,way.X),1.5f);}
        for(float r=In+.05f;r<Out-.05f;r+=.19f){var p=At(End-.02f,r,Up);b.Wood.Stick(p,p+Vector3.Up*.9f,.020f,.016f,b.NewWood(),7);}
        b.Wood.Beam(At(End-.02f,In,Up+.92f),At(End-.02f,Out,Up+.92f),.075f,.06f,b.Shade("a06f42",.04f),.014f);Rail(At(End-.02f,In,Up),At(End-.02f,Out,Up));
        var newel=At(Foot+.10f,In+.05f);b.Wood.Block(T(newel.X,.58f,newel.Z,Foot),new(.13f,1.12f,.13f),b.Shade("a06f42",.04f),.02f);b.Wood.Lump(T(newel.X,1.20f,newel.Z),new(.085f,.085f,.085f),b.Shade("a06f42",.04f),12,8);
        // Under the high part everything is pigeonholes.
        const float s0=Deg190,s1=Deg244;int columns=7;
        for(int i=0;i<=columns;i++){float t=Mathf.Lerp(s0,s1,i/(float)columns);float top=H(t)-.16f;Sector(b.Wood,t-.008f,t+.008f,2.66f,In+.02f,0,top,b.NewWood(),bevel:.006f);}
        for(int i=0;i<columns;i++)
        {
            float t0=Mathf.Lerp(s0,s1,i/(float)columns),t1=Mathf.Lerp(s0,s1,(i+1f)/columns),top=H(t0)-.17f,mid=(t0+t1)*.5f;int rows=(int)(top/.34f);
            for(int j=0;j<=rows;j++)Sector(b.Wood,t0,t1,2.66f,In+.02f,j*top/rows-(j==0 ? 0 : .025f),j*top/rows+(j==0 ? .03f : 0),b.NewWood(),bevel:.005f);
            for(int j=0;j<rows;j++)
            {
                float y=j*top/rows+.032f,room=top/rows-.07f;int kind=(i*3+j*5)%4;
                if(kind==0)for(int q=0;q<5;q++){var at=At(mid+(q%3-1)*.030f+(q/3)*.015f,2.68f,y+.035f+(q/3)*.065f);var back=At(mid+(q%3-1)*.030f+(q/3)*.015f,2.93f,at.Y);b.Clay.Stick(at,back,.033f,.033f,b.Shade("ece0c2",.06f),9);b.Cloth.Stick(at.Lerp(back,.28f),at.Lerp(back,.36f),.0345f,.0345f,new(Soft[(i+q)%6]),9);}
                else if(kind==3)for(int q=0;q<6;q++){float t=Mathf.Lerp(t0+.018f,t1-.018f,(q+.5f)/6);Sector(b.Clay,t-.0062f,t+.0062f,2.70f,2.92f,y,y+room*b.R(.72f,.96f),b.Shade(Soft[(q*2+i+j)%6],.07f),bevel:.004f);}
                else Papers(b,At(mid,2.80f,y),room*b.R(.55f,.95f),mid,.20f);
            }
        }
        for(int i=0;i<4;i++){float t=Mathf.Lerp(s0,s1,(i+.5f)/4);var at=At(t,2.79f);Barrier.Box(b.Root,at,new((s1-s0)*2.79f/4+.02f,.30f),t,1.2f);}
    }
    private const float Deg190=190*MathF.PI/180,Deg244=244*MathF.PI/180;

    private static void Roofs(VillageBuilder b,VillageBuilder wing,PieceMesh glass)
    {
        const float eave=5.5f,low=6.72f,rim=.62f,top=9.15f;const int around=18;float drop=(top-low)/(eave-rim);
        for(int i=0;i<around;i++){float a=i*MathF.Tau/around;b.Wood.Beam(At(a,rim-.05f,top-.10f),At(a,eave,low-.02f),.10f,.13f,b.NewWood(),.012f);}
        for(int i=0;i<9;i++){float a=(i+.5f)*MathF.Tau/9,c=(i+1.5f)*MathF.Tau/9;b.Wood.Beam(At(a,4.3f,High+.04f),At(c,4.3f,High+.04f),.17f,.16f,b.NewWood());b.Wood.Beam(At(a,2.2f,low+(eave-2.2f)*drop-.16f),At(c,2.2f,low+(eave-2.2f)*drop-.16f),.10f,.10f,b.NewWood());}
        b.Wood.Turned(Transform3D.Identity,new[]{(eave+.02f,low+.055f),(rim,top-.01f)},b.Shade("8a6a4a",.04f),48);b.Wood.Turned(Transform3D.Identity,new[]{(rim,top-.03f),(eave+.02f,low+.035f)},b.Shade("a47f58",.04f),48);
        const int rows=16;float lean=MathF.Atan(drop);
        for(int j=0;j<rows;j++)
        {
            float t=j/(float)rows,far=Mathf.Lerp(eave+.10f,rim+.06f,t),y=Mathf.Lerp(low-.05f,top-.05f,t)+.10f;int n=Math.Max(9,(int)(MathF.Tau*far/.30f));
            for(int i=0;i<n;i++){float a=(i+b.R(-.12f,.12f)+.5f*(j%2))*MathF.Tau/n;b.Wood.Block(new(Basis.FromEuler(new(lean-.07f,a,0))*Basis.FromEuler(new(0,b.R(-.03f,.03f),0)),At(a,far,y)),new(MathF.Tau*(far+.1f)/n*b.R(.86f,1.02f),.032f,.62f),b.Maybe(.13f) ? b.Shade("7d8265",.12f) : b.Shade(b.Maybe(.3f) ? "7c7466" : "8f6a48",.15f),.008f);}
        }
        // A small lantern of glass on top lets the sky into the hall.
        for(int i=0;i<8;i++){float a=i*MathF.Tau/8;b.Wood.Beam(At(a,.58f,top-.12f),At(a,.58f,top+.72f),.07f,.07f,b.NewWood(),.01f);}
        glass.Turned(Transform3D.Identity,new[]{(.56f,top-.05f),(.56f,top+.70f)},new(.80f,.90f,.88f,.35f),24);
        b.Wood.Turned(Transform3D.Identity,new[]{(.56f,top+.66f),(.86f,top+.66f),(.84f,top+.74f),(.45f,top+1.02f),(.10f,top+1.24f),(.07f,top+1.46f),(.11f,top+1.54f),(.05f,top+1.68f),(0,top+1.70f)},b.Shade("7c7466",.05f),20);
        b.Solid(new ConvexPolygonShape3D{Points=Enumerable.Range(0,14).SelectMany(i=>new[]{At(i*MathF.Tau/14,eave,low+.12f),At(i*MathF.Tau/14,rim,top)}).ToArray()},Transform3D.Identity);
        // The saddle roof of the long house: open rafters inside, shingles outside, the tower cuts into it.
        const float half=3.55f;float foot=Ridge-half*Pitch,long_=MathF.Sqrt(half*half+(Ridge-foot)*(Ridge-foot)),tilt=MathF.Atan(Pitch);
        foreach(int s in new[]{-1,1})
        {
            for(float x=West-.35f;x<-4.0f;x+=.72f){if(x>-5.3f){float z=MathF.Sqrt(MathF.Max(0,4.9f*4.9f-x*x));float off=MathF.Max(0,z-s*Middle);if(off>3.1f)continue;wing.Wood.Beam(new(x,Ridge-.06f-off*Pitch,Middle+s*off),new(x,foot-.03f,Middle+s*half),.09f,.12f,wing.NewWood(),.01f);}else wing.Wood.Beam(new(x,Ridge-.06f,Middle),new(x,foot-.03f,Middle+s*half),.09f,.12f,wing.NewWood(),.01f);}
            const float wide=7.9f;var slope=new Transform3D(new Basis(Vector3.Up,s>0 ? 0 : MathF.PI)*new Basis(Vector3.Right,tilt),new(s>0 ? West-.75f : West-.75f+wide,foot+.04f,Middle+s*half));
            wing.Shingles(slope,wide,long_+.04f,keep:(u,v)=>{var p=slope*new Vector3(u,0,-v);return new Vector2(p.X,p.Z).Length()>4.72f;});
            wing.Solid(new BoxShape3D{Size=new(7.2f,.16f,long_)},new(new Basis(Vector3.Right,s*tilt),new(-7.85f,(Ridge+foot)*.5f+.06f,Middle+s*half*.5f)));
        }
        wing.Wood.Beam(new(West-.5f,Ridge-.06f,Middle),new(-4.7f,Ridge-.06f,Middle),.16f,.20f,wing.NewWood());
        for(float x=West-.7f;x<-4.9f;x+=.42f)foreach(int s in new[]{-1,1})wing.Wood.Block(T(x+.2f,Ridge+.09f,Middle+s*.12f,0,s*.56f),new(.40f,.035f,.32f),wing.Shade("7c7466",.12f),.008f);
        foreach(float x in new[]{-9.4f,-7.0f})wing.Wood.Beam(new(x,5.55f,Middle-1.75f),new(x,5.55f,Middle+1.75f),.12f,.14f,wing.NewWood());
        // The porch and the sign over the door.
        foreach(int s in new[]{-1,1}){b.Wood.Beam(new(s*1.45f,0,6.15f),new(s*1.45f,2.9f,6.15f),.15f,.15f,b.NewWood());b.Stone.Block(T(s*1.45f,.07f,6.15f),new(.32f,.16f,.32f),b.StoneShade(),.04f);b.SolidBox(new(s*1.45f,1.45f,6.15f),new(.17f,2.9f,.17f));b.Wood.Beam(new(s*1.45f,2.35f,6.15f),new(s*.95f,2.84f,6.15f),.08f,.09f,b.NewWood(),.012f);b.Wood.Beam(new(s*1.45f,2.93f,6.3f),new(s*1.45f,3.52f,4.6f),.10f,.12f,b.NewWood(),.012f);}
        b.Wood.Beam(new(-1.9f,2.95f,6.15f),new(1.9f,2.95f,6.15f),.15f,.16f,b.NewWood());
        b.Shingles(new(new Basis(Vector3.Right,.335f),new(-1.95f,2.98f,6.62f)),3.9f,2.05f,tint:"a07a50");
        Sign(b,T(0,2.66f,6.24f),"Research Centre",1.75f,.34f);foreach(int s in new[]{-1,1})b.Wood.Stick(new(s*.7f,2.82f,6.22f),new(s*.7f,2.92f,6.20f),.012f,.012f,b.OldWood(),6);
        // Flower tubs by the door.
        foreach(int s in new[]{-1,1}){var at=new Vector3(s*2.15f,0,5.55f);b.Basket(at,.27f,.30f,"9a7148");Bunch(b,at+Vector3.Up*.26f,.24f,16,new[]{"e9b7c6","f1ead2","e8cf6a"});}
    }

    // ---- Small things everybody needs here ----
    private static void Sign(VillageBuilder b,Transform3D at,string text,float wide,float high)
    {
        b.Wood.Block(at,new(wide,high,.05f),b.Shade("9a6d42",.03f),.016f);b.Wood.Block(at*T(0,0,.012f),new(wide-.09f,high-.09f,.05f),b.Shade("e2c793",.02f),.008f);
        b.Root.AddChild(new Label3D{Text=text,Transform=at*T(0,0,.042f),FontSize=64,PixelSize=high*.0078f,Width=0,Modulate=new("4a3322"),OutlineSize=0,DoubleSided=false,Shaded=false,Name="Sign "+text});
    }
    // A pile of papers: sheets, folders, a string round some of it; nothing lies quite straight.
    private static void Papers(VillageBuilder b,Vector3 at,float high,float yaw=0,float size=.23f)
    {
        float y=0;float lean=b.R(-.04f,.04f);
        while(y<high)
        {
            float h=MathF.Min(b.R(.016f,.055f),high-y+.008f);bool folder=b.Maybe(.34f);var pose=T(at.X+lean*y,at.Y+y+h*.5f,at.Z+lean*y*.6f,yaw+b.R(-.20f,.20f));
            if(folder){var c=b.Shade(Soft[b.Chance.Next(6)],.08f);b.Clay.Block(pose*T(0,-h*.5f+.004f,0),new(size*1.06f,.008f,size*1.38f),c,.002f);b.Clay.Block(pose*T(0,h*.5f-.004f,0),new(size*1.06f,.008f,size*1.38f),c,.002f);b.Clay.Block(pose,new(size*.98f,h-.014f,size*1.30f),b.Shade("f2e8d0",.03f),.002f);}
            else b.Clay.Block(pose,new(size*b.R(.94f,1.02f),h-.002f,size*1.32f),b.Shade("f4ecd8",.045f),.003f);
            y+=h;
        }
    }
    private static void Sheets(VillageBuilder b,Vector3 at,float spread,int count)
    {for(int i=0;i<count;i++){float a=i*2.4f,q=spread*MathF.Sqrt((i+.3f)/count);b.Clay.Block(T(at.X+MathF.Cos(a)*q,at.Y+.004f+i*.0016f,at.Z+MathF.Sin(a)*q,b.R(0,6)),new(.21f,.003f,.29f),b.Shade("f4ecd8",.04f),.001f);}}
    private static void Bunch(VillageBuilder b,Vector3 at,float size,int count,string[] blooms)
    {
        for(int i=0;i<count;i++){float a=i*2.39996f,q=size*MathF.Sqrt((i+.5f)/count);var tip=at+new Vector3(MathF.Cos(a)*q,size*b.R(.7f,1.25f),MathF.Sin(a)*q);b.Straw.Blade(at+new Vector3(MathF.Cos(a),0,MathF.Sin(a))*q*.4f,at.Lerp(tip,.55f)+Vector3.Up*.02f,tip,.035f,b.Shade("6f9148",.12f));b.Leaf(at.Lerp(tip,.6f),size*.28f,"7da050");if(i%2==0)for(int k=0;k<5;k++){float t=k*MathF.Tau/5;b.Clay.Lump(T(tip.X+MathF.Cos(t)*.022f,tip.Y,tip.Z+MathF.Sin(t)*.022f),new(.016f,.008f,.016f),new(blooms[i/2%blooms.Length]),6,4);}}
    }
    private static void Pot(VillageBuilder b,Vector3 at,float size,int kind)
    {
        b.Clay.Turned(T(at.X,at.Y,at.Z),new[]{(0f,0f),(size*.62f,0),(size*.86f,size*1.25f),(size,size*1.28f),(size,size*1.5f),(size*.84f,size*1.5f),(size*.80f,size*1.3f),(0,size*1.3f)},b.Shade(kind%2==0 ? "b9683f" : "c9b184",.06f),16);
        Bunch(b,at+Vector3.Up*size*1.3f,size*(1.5f+.3f*(kind%3)),12+kind%3*5,kind%3==0 ? new[]{"f0b9c4","f1ead2"} : new[]{"c9b2ea","e8cf6a"});
    }
    private static void Table(VillageBuilder b,Vector3 at,Vector2 size,float high,float yaw=0,bool solid=true)
    {
        var p=T(at.X,at.Y,at.Z,yaw);b.Wood.Block(p*T(0,high-.03f,0),new(size.X,.06f,size.Y),b.Shade("b4885a",.05f),.014f);b.Wood.Block(p*T(0,high-.11f,0),new(size.X-.16f,.10f,size.Y-.14f),b.Shade("946c44",.05f),.01f);
        foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})b.Wood.Block(p*T(x*(size.X*.5f-.08f),(high-.06f)*.5f,z*(size.Y*.5f-.08f)),new(.075f,high-.06f,.075f),b.Shade("946c44",.05f),.012f);
        if(solid)b.Furniture(at,size,yaw);
    }
    private static void Chair(VillageBuilder b,Vector3 at,float yaw,string cushion)
    {
        var p=T(at.X,at.Y,at.Z,yaw);b.Wood.Block(p*T(0,.43f,0),new(.44f,.045f,.42f),b.Shade("b4885a",.05f),.014f);foreach(int x in new[]{-1,1}){foreach(int z in new[]{-1,1})b.Wood.Stick(p*new Vector3(x*.20f,0,z*.19f),p*new Vector3(x*.18f,.42f,z*.17f),.020f,.024f,b.NewWood(),7);b.Wood.Stick(p*new Vector3(x*.18f,.44f,-.18f),p*new Vector3(x*.19f,.94f,-.25f),.020f,.018f,b.NewWood(),7);}
        for(int i=0;i<3;i++)b.Wood.Block(p*T(0,.60f+i*.14f,-.205f-i*.018f,0,-.12f),new(.40f,.075f,.022f),b.Shade("b4885a",.05f),.01f);b.Cloth.Lump(p*T(0,.475f,0),new(.20f,.035f,.19f),new(cushion),14,6,.6f);b.Furniture(at,new(.46f,.46f),yaw);
    }

    private static void Office(VillageBuilder b)
    {
        // The counter: high enough to lean on, and one low end for whoever is small.
        var c=new Vector3(.1f,0,-.9f);const int parts=13;float a0=Deg(-64),a1=Deg(50);
        for(int i=0;i<parts;i++)
        {
            float t0=Mathf.Lerp(a0,a1,i/(float)parts),t1=Mathf.Lerp(a0,a1,(i+1f)/parts);bool low=i<3;float h=low ? .46f : 1.02f;
            Sector(b.Wood,t0+.004f,t1-.004f,1.36f,1.64f,.06f,h,b.Shade(i%2==0 ? "a67a4d" : "9d7146",.05f),c);Sector(b.Wood,t0,t1,1.34f,1.67f,0,.09f,b.Shade("7f5c3a",.05f),c);Sector(b.Wood,t0-.002f,t1+.002f,1.24f,1.74f,h,h+.055f,b.Shade("c89c68",.04f),c,.014f);
            if(!low)Sector(b.Cloth,t0+.035f,t1-.035f,1.635f,1.652f,.24f,h-.14f,b.Shade(i%2==0 ? "6f8f86" : "d9c08a",.04f),c,.004f);
            var mid=c+At((t0+t1)*.5f,1.5f);Barrier.Box(b.Root,mid,new((t1-t0)*1.74f+.02f,.44f),(t0+t1)*.5f);
        }
        Vector3 Top(float degrees,float far=1.48f)=>c+At(Deg(degrees),far,1.077f);
        Papers(b,Top(-31),.34f,Deg(-31));Papers(b,Top(-15),.15f,Deg(-10));Papers(b,Top(24),.44f,Deg(26));Papers(b,Top(36),.22f,Deg(40));Papers(b,Top(45),.10f,Deg(50));
        var bell=Top(4,1.60f);b.Clay.Turned(T(bell.X,bell.Y,bell.Z),new[]{(.055f,0f),(.06f,.012f),(.052f,.02f),(.045f,.045f),(.02f,.062f),(.008f,.066f),(.008f,.078f),(0,.08f)},new("d8ad4a"),16);
        Sheets(b,Top(8,1.42f),.14f,4);var ink=Top(13,1.36f);b.Clay.Turned(T(ink.X,ink.Y,ink.Z),new[]{(0f,0f),(.035f,0),(.036f,.04f),(.018f,.05f),(.018f,.062f),(0,.058f)},new("3a4a68"),12);b.Straw.Blade(ink+Vector3.Up*.05f,ink+new Vector3(.03f,.17f,.02f),ink+new Vector3(.08f,.28f,.05f),.045f,new("eef0ee"));
        // Stamps in a little rack.
        for(int i=0;i<3;i++){var p=Top(-5+i*3.4f,1.37f);b.Wood.Lump(T(p.X,p.Y+.075f,p.Z),new(.020f,.024f,.020f),new(Soft[i*2]),9,6);b.Wood.Stick(p+Vector3.Up*.02f,p+Vector3.Up*.07f,.012f,.010f,b.NewWood(),7);b.Wood.Block(T(p.X,p.Y+.012f,p.Z,Deg(-5+i*3)),new(.045f,.024f,.045f),b.OldWood(),.005f);}
        b.Cushion(c+At(Deg(-51),1.48f,.512f),.24f,"d8b25f",Deg(-51));
        // The small desk behind it, drowning in papers.
        var desk=new Vector3(.12f,0,-2.05f);Table(b,desk,new(1.35f,.62f),.74f);Chair(b,new(.10f,0,-1.42f),MathF.PI,"c9785a");
        Papers(b,desk+new Vector3(-.50f,.74f,-.05f),.52f,.1f);Papers(b,desk+new Vector3(-.22f,.74f,-.10f),.27f,-.15f);Papers(b,desk+new Vector3(.50f,.74f,-.06f),.40f,.2f);Sheets(b,desk+new Vector3(.10f,.74f,.08f),.13f,5);
        b.Clay.Turned(T(.38f,.74f,-1.86f),new[]{(0f,0f),(.040f,0),(.046f,.085f),(.040f,.085f),(.036f,.012f),(0,.012f)},new("7fa3b5"),14);
        // More of it on the floor, on the bench and in boxes.
        foreach(var (x,z,h) in new[]{(-.95f,-1.95f,.62f),(-.82f,-1.58f,.34f),(1.10f,-2.05f,.50f),(1.30f,-1.68f,.26f),(1.02f,-1.45f,.14f)})Papers(b,new(x,0,z),h,b.R(0,3),.25f);
        b.Furniture(new(-.90f,0,-1.8f),new(.42f,.72f));b.Furniture(new(1.16f,0,-1.8f),new(.55f,.85f));Sheets(b,new(-.35f,0,-1.15f),.35f,5);Sheets(b,new(1.9f,0,.9f),.18f,3);
        foreach(var (t,f) in new[]{(Deg(96),3.72f),(Deg(107),3.70f)}){var p=At(t,f);b.Wood.Block(T(p.X,.20f,p.Z,t),new(.56f,.40f,.44f),b.NewWood(),.016f);b.Wood.Block(T(p.X,.39f,p.Z,t),new(.48f,.06f,.36f),b.Shade("6a4c30",.05f),.006f);Papers(b,new(p.X,.36f,p.Z),.22f,t,.26f);b.Furniture(p,new(.6f,.5f),t);}
        // A cabinet of little drawers between the window and the stair.
        {float t=Deg(119.5f);var p=At(t,3.90f);var q=T(p.X,0,p.Z,t+MathF.PI);b.Wood.Block(q*T(0,.55f,0),new(.72f,1.10f,.36f),b.Shade("946c44",.04f),.016f);for(int i=0;i<12;i++){var d=q*T((i%3-1)*.222f,.16f+(i/3)*.255f,.185f);b.Wood.Block(d,new(.205f,.225f,.02f),b.Shade("c0935f",.06f),.008f);b.Clay.Lump(d*T(0,0,.02f),new(.014f,.014f,.014f),new("d8ad4a"),8,5);}Papers(b,q*new Vector3(-.12f,1.10f,0),.20f,t);Pot(b,q*new Vector3(.20f,1.10f,0),.075f,1);b.Furniture(p,new(.72f,.38f),t);}
        // The board everybody reads, a bench under it.
        {
            float t=Deg(-37);var at=At(t,4.10f,1.62f);var q=new Transform3D(new Basis(Vector3.Up,t+MathF.PI),at);b.Wood.Block(q,new(1.75f,1.05f,.05f),b.Shade("8a6239",.04f),.016f);b.Cloth.Block(q*T(0,0,.012f),new(1.62f,.92f,.05f),new("c2a06c"),.004f);
            for(int i=0;i<11;i++){float x=-.66f+(i%5)*.325f+(i>4 ? .13f*(i>9 ? 0 : 1) : 0)*.2f,y=i<5 ? .24f : i<10 ? -.06f : -.34f;if(i==10)x=.1f;var p=q*T(x,y+b.R(-.03f,.03f),.041f,0,0,b.R(-.09f,.09f));b.Clay.Block(p,new(.20f,.255f,.004f),b.Shade(i%4==1 ? "f0d9a0" : i%4==3 ? "cfe0da" : "f6efdd",.03f),.001f);b.Clay.Lump(p*T(0,.105f,.008f),new(.012f,.012f,.010f),new(Soft[i%6]),7,5);for(int k=0;k<5;k++)b.Clay.Block(p*T(k==4 ? -.03f : 0,.065f-k*.035f,.0035f),new(k==4 ? .09f : .15f,.006f,.001f),new("8d8472"),0);}
            var s=At(t,3.62f);b.Wood.Block(T(s.X,.24f,s.Z,t),new(1.7f,.055f,.40f),b.NewWood(),.014f);foreach(int k in new[]{-1,1}){var l=T(s.X,0,s.Z,t)*new Vector3(k*.68f,.11f,0);b.Wood.Block(T(l.X,.11f,l.Z,t),new(.08f,.22f,.34f),b.NewWood(),.01f);}
            b.Cushion(T(s.X,.265f,s.Z,t)*new Vector3(-.5f,0,0),.22f,"8f7aa3",t);b.Cushion(T(s.X,.265f,s.Z,t)*new Vector3(.15f,0,0),.22f,"6f8f86",t+.1f);Papers(b,T(s.X,.265f,s.Z,t)*new Vector3(.62f,0,0),.19f,t);b.Furniture(s,new(1.7f,.42f),t);
        }
        Sign(b,T(0,2.10f,-.0f)*T(0,0,0),"Village Office",1.25f,.25f);foreach(int s in new[]{-1,1})b.Wood.Stick(new(s*.52f,2.2f,0),new(s*.52f,3.55f,0),.009f,.009f,b.OldWood(),6);b.Wood.Beam(new(-.75f,3.58f,0),new(.75f,3.58f,0),.07f,.07f,b.NewWood());foreach(int s in new[]{-1,1})b.Wood.Stick(new(s*.7f,3.6f,0),new(s*.5f,7.3f,0),.010f,.010f,b.OldWood(),6);
        {var d=At(-MathF.PI/2,4.12f,2.62f);Sign(b,new(new Basis(Vector3.Up,MathF.PI/2),d),"Laboratory",.95f,.20f);}
        // A resting place for visitors under the window, and the drawings they left.
        b.Bed(At(Deg(73),3.35f),.50f,"5f7f88","ecdcb6");b.Cushion(At(Deg(52),3.55f),.27f,"c98a8f",.8f);b.Toy(At(Deg(58),2.85f),1,2.2f);
        int seed=0;foreach(var (t,y) in new[]{(-63f,.72f),(-68f,1.15f),(55f,1.25f),(22f,1.35f),(93f,1.5f)}){var at=At(Deg(t),4.10f,y);b.Drawing(at,Deg(t)+MathF.PI,new[]{"flower","fruit","imagination","garden","pond"}[seed%5],2+seed%3,900+seed++,.33f,0,"sun");}
        foreach(float h in new[]{2.3f,5.2f})b.Root.AddChild(new OmniLight3D{Position=new(.3f,h,.6f),LightColor=new("fff0d6"),LightEnergy=1.25f,OmniRange=7f,OmniAttenuation=.7f,ShadowEnabled=false});
        VillageHomes.Lamps.Add(b.Lamp(new(1.9f,3.3f,.9f),3.6f,7));VillageHomes.Lamps.Add(b.Lamp(new(-1.5f,3.7f,-1.1f),3.2f,7));VillageHomes.Lamps.Add(b.Lamp(new(1.1f,2.45f,5.6f),.55f,5));
    }

    private static void Laboratory(VillageBuilder b,PieceMesh glass)
    {
        var clear=new Color(.82f,.92f,.92f,.30f);
        void Flask(Vector3 at,float s,string drink,bool round=true)
        {
            var c=new Color(drink);if(round){b.Clay.Turned(T(at.X,at.Y+.006f,at.Z),new[]{(0f,0f),(.045f*s,.004f*s),(.066f*s,.04f*s),(.060f*s,.075f*s),(0,.076f*s)},c,16);glass.Turned(T(at.X,at.Y,at.Z),new[]{(0f,0f),(.055f*s,0),(.075f*s,.045f*s),(.060f*s,.095f*s),(.022f*s,.135f*s),(.020f*s,.20f*s),(.027f*s,.205f*s)},clear,18);}
            else{b.Clay.Turned(T(at.X,at.Y+.006f,at.Z),new[]{(0f,0f),(.040f*s,0),(.040f*s,.10f*s),(0,.101f*s)},c,14);glass.Turned(T(at.X,at.Y,at.Z),new[]{(0f,0f),(.046f*s,0),(.046f*s,.19f*s),(.052f*s,.195f*s)},clear,16);}
        }
        // The long bench under the western window.
        var bench=new Vector3(-10.32f,0,-.8f);Table(b,bench,new(.70f,4.3f),.86f);b.Wood.Block(T(-10.30f,.30f,-.8f),new(.60f,.04f,4.1f),b.NewWood(),.01f);
        const float y=.86f;Microscope(b,new(-10.25f,y,-.95f),MathF.PI/2);Sheets(b,new(-10.12f,y,-.45f),.13f,5);Papers(b,new(-10.38f,y,-.20f),.10f,MathF.PI/2);
        Flask(new(-10.40f,y,.45f),1.3f,"7fb8a0");Flask(new(-10.18f,y,.62f),1,"d98f6a");Flask(new(-10.42f,y,.80f),1.1f,"8f9fd0",false);Flask(new(-10.20f,y,.92f),.9f,"e3c35f",false);
        // A rack of small tubes.
        b.Wood.Block(T(-10.36f,y+.10f,1.17f),new(.09f,.018f,.34f),b.NewWood(),.005f);b.Wood.Block(T(-10.36f,y+.02f,1.17f),new(.11f,.03f,.34f),b.NewWood(),.005f);for(int i=0;i<5;i++){var p=new Vector3(-10.36f,y+.035f,1.04f+i*.065f);b.Clay.Stick(p,p+Vector3.Up*b.R(.05f,.09f),.014f,.014f,new(Soft[i]),8);glass.Turned(T(p.X,p.Y-.003f,p.Z),new[]{(0f,0f),(.018f,0),(.018f,.14f)},clear,10);}
        Scales(b,new(-10.32f,y,-1.75f),MathF.PI/2);Pot(b,new(-10.40f,y,-2.35f),.09f,0);Pot(b,new(-10.22f,y,-2.66f),.07f,2);b.Treasure(new(-10.15f,y,-1.35f),.10f,5);
        for(int i=0;i<5;i++)b.Basket(new(-10.30f,.32f,-2.5f+i*.85f),.20f,.17f);
        // Finds of all kinds on the shelves, each with its little label.
        const float back=Back+.20f;foreach(float x in new[]{-10.0f,-8.75f,-7.5f,-6.25f})b.Wood.Block(T(x,1.10f,back),new(.05f,2.20f,.36f),b.NewWood(),.01f);
        for(int j=0;j<5;j++)for(int i=0;i<3;i++)
        {
            float h=.10f+j*.50f,x0=-10.0f+i*1.25f;b.Wood.Block(T(x0+.625f,h,back),new(1.22f,.035f,.36f),b.NewWood(),.008f);if(j==4)continue;
            for(int k=0;k<4;k++)
            {
                var p=new Vector3(x0+.19f+k*.29f,h+.018f,back+b.R(-.03f,.04f));int kind=(i*4+j*3+k)%7;b.Clay.Block(T(p.X,h,back+.183f),new(.09f,.035f,.004f),new("f2e6c8"),.001f);
                if(kind==0){Flask(p,1.5f,Soft[(i+k)%6],false);}
                else if(kind==1)b.Pebble(p,b.R(.07f,.095f),new[]{"8fb1b5","c98f74","e5dcc4","7d86a5"}[k]);
                else if(kind==2)b.Treasure(p,.07f,5);
                else if(kind==3)for(int q=0;q<4;q++)b.Clay.Block(T(p.X-.06f+q*.042f,p.Y+.13f,p.Z,0,0,q==3 ? -.12f : 0),new(.036f,b.R(.22f,.27f),.19f),b.Shade(Soft[(q+i+j)%6],.07f),.004f);
                else if(kind==4)Pot(b,p,.062f,k);
                else if(kind==5){b.Clay.Lump(T(p.X,p.Y+.10f,p.Z),new(.075f,.10f,.075f),b.Shade(new[]{"efe3c8","b9d3cf","ecc9b0"}[k%3],.03f),14,9);for(int q=0;q<6;q++)b.Clay.Lump(T(p.X+MathF.Cos(q*1.1f)*.058f,p.Y+.06f+q*.015f,p.Z+.03f+MathF.Sin(q*1.9f)*.03f),new(.016f,.018f,.010f),new(Soft[q%6]),7,5);}
                else{glass.Turned(T(p.X,p.Y,p.Z),new[]{(.095f,0f),(.095f,.14f),(.075f,.20f),(.035f,.235f),(0,.24f)},clear,18);Bunch(b,p,.085f,7,new[]{"f0b9c4","c9b2ea"});}
            }
        }
        b.Furniture(new(-8.12f,0,back),new(3.85f,.40f));Papers(b,new(-8.0f,2.12f,back),.25f,.2f);Papers(b,new(-9.4f,2.12f,back),.16f,-.3f);b.Basket(new(-6.9f,2.12f,back),.16f,.14f);
        // The low round table in the middle is for the Pets themselves: a cushion, a scale to stand on, a measuring post.
        var mid=new Vector3(-7.75f,0,-.95f);b.Wood.Turned(T(mid.X,0,mid.Z),new[]{(.30f,0f),(.34f,.04f),(.15f,.09f),(.13f,.22f),(.50f,.27f),(.62f,.28f),(.63f,.33f),(0,.335f)},b.Shade("b4885a",.03f),28);b.Cloth.Lump(T(mid.X,.345f,mid.Z),new(.48f,.045f,.48f),new("dfe0cf"),24,6,.9f);Barrier.Round(b.Root,mid,.56f);
        for(int i=0;i<12;i++)b.Clay.Block(T(-6.48f,.10f+i*.125f,1.74f),new(i%2==0 ? .13f : .08f,.012f,.012f),new(i%2==0 ? "c8554a" : "5d7c83"),.002f);b.Wood.Block(T(-6.48f,.80f,1.775f),new(.20f,1.55f,.04f),b.Shade("e6cf9e",.02f),.01f);b.Toy(new(-6.95f,0,1.35f),0);
        // A tall glass with water plants that glow a little.
        var tank=new Vector3(-5.75f,0,-2.75f);b.Wood.Turned(T(tank.X,0,tank.Z),new[]{(0f,0f),(.42f,0),(.44f,.10f),(.38f,.20f),(.36f,.26f),(0,.26f)},b.Shade("7f5c3a",.03f),24);b.Wood.Turned(T(tank.X,1.86f,tank.Z),new[]{(0f,0f),(.37f,0),(.40f,.07f),(.30f,.15f),(0,.17f)},b.Shade("7f5c3a",.03f),24);
        glass.Turned(T(tank.X,.25f,tank.Z),new[]{(.34f,0f),(.34f,1.62f)},new(.55f,.85f,.82f,.34f),28);for(int i=0;i<16;i++){float a=i*2.4f,q=.05f+.20f*MathF.Sqrt(i/16f);var p=tank+new Vector3(MathF.Cos(a)*q,.27f,MathF.Sin(a)*q);float h=b.R(.5f,1.25f);b.Straw.Blade(p,p+new Vector3(.05f*MathF.Sin(i),h*.5f,.05f*MathF.Cos(i)),p+new Vector3(-.03f,h,.03f),.055f,b.Shade("6fae86",.14f));}for(int i=0;i<9;i++)b.Pebble(tank+new Vector3(MathF.Cos(i*2.4f)*.2f,.26f,MathF.Sin(i*2.4f)*.2f),.045f,"c9d3c4");
        b.Root.AddChild(new OmniLight3D{Position=tank+Vector3.Up*1.1f,LightColor=new("9fe6d2"),LightEnergy=.7f,OmniRange=2.6f,ShadowEnabled=false});b.Furniture(tank,new(.78f,.78f));
        // Seedlings on a low board under the front windows, a basket to sleep in beside the work.
        b.LowShelf(new(-8.45f,0,1.56f),2.5f,MathF.PI,1);for(int i=0;i<7;i++)Pot(b,new(-9.45f+i*.33f,.077f,1.56f),.065f+.01f*(i%3),i);b.Basket(new(-9.95f,0,1.45f),.20f,.24f);for(int i=0;i<5;i++)b.Clay.Stick(new(-9.95f+.03f*i-.06f,.1f,1.45f),new(-9.95f+.07f*i-.14f,.46f,1.45f+.05f*(i%2)),.022f,.022f,b.Shade("ece0c2",.05f),8);
        b.Bed(new(-8.9f,0,-2.25f),.50f,"a5654a","ead2a4");
        Sheets(b,new(-9.55f,0,.55f),.14f,3);b.Cushion(new(-6.35f,0,-1.75f),.27f,"7f9a5a",.4f);
        int seed=0;foreach(var (x,yy) in new[]{(-8.45f,1.35f),(-8.42f,1.88f)})b.Drawing(new(x,yy,Front-.03f),MathF.PI,seed==0 ? "imagination" : "flower",3,940+seed++,.36f,0,"sun");
        VillageHomes.Lamps.Add(b.Lamp(new(-8.6f,2.18f,.35f),.28f,6));VillageHomes.Lamps.Add(b.Lamp(new(-6.3f,2.18f,-1.5f),.28f,6));
        b.Root.AddChild(new OmniLight3D{Position=new(-7.9f,2.2f,-.8f),LightColor=new("fff0d6"),LightEnergy=.85f,OmniRange=6,OmniAttenuation=.8f,ShadowEnabled=false});
    }
    private static void Microscope(VillageBuilder b,Vector3 at,float yaw)
    {
        var p=T(at.X,at.Y,at.Z,yaw);var brass=new Color("c99f4c");var dark=new Color("3f4a4e");
        b.Clay.Block(p*T(0,.015f,0),new(.16f,.03f,.22f),dark,.008f);b.Clay.Beam(p*new Vector3(0,.02f,-.075f),p*new Vector3(0,.20f,-.085f),.03f,.03f,dark,.006f);b.Clay.Beam(p*new Vector3(0,.20f,-.085f),p*new Vector3(0,.27f,-.02f),.03f,.035f,dark,.006f);b.Clay.Block(p*T(0,.105f,.01f),new(.12f,.012f,.12f),dark,.003f);b.Clay.Stick(p*new Vector3(0,.135f,.018f),p*new Vector3(0,.30f,-.022f),.022f,.022f,brass,14);b.Clay.Stick(p*new Vector3(0,.30f,-.022f),p*new Vector3(0,.37f,-.040f),.016f,.019f,brass,14);b.Clay.Stick(p*new Vector3(-.035f,.17f,-.085f),p*new Vector3(.035f,.17f,-.085f),.018f,.018f,brass,12);
    }
    private static void Scales(VillageBuilder b,Vector3 at,float yaw)
    {
        var p=T(at.X,at.Y,at.Z,yaw);var brass=new Color("c99f4c");b.Wood.Block(p*T(0,.02f,0),new(.34f,.04f,.13f),b.OldWood(),.01f);b.Clay.Stick(p*new Vector3(0,.04f,0),p*new Vector3(0,.34f,0),.010f,.008f,brass,10);b.Clay.Stick(p*new Vector3(-.17f,.325f,0),p*new Vector3(.17f,.345f,0),.007f,.007f,brass,8);
        foreach(int s in new[]{-1,1}){var q=p*new Vector3(s*.165f,.335f+s*.01f,0);for(int i=0;i<3;i++){float a=i*MathF.Tau/3;b.Clay.Stick(q,q+new Vector3(MathF.Cos(a)*.055f,-.18f,MathF.Sin(a)*.055f),.0025f,.0025f,brass,5);}b.Clay.Turned(T(q.X,q.Y-.195f,q.Z),new[]{(0f,0f),(.045f,.005f),(.066f,.018f),(.060f,.020f),(0,.008f)},brass,16);b.Pebble(q+Vector3.Down*.188f,.022f+.006f*s,"8fb1b5");}
    }

    // A stuffed friend: 0 bear, 1 rabbit, 2 little Pet, 3 whale, 4 star, 5 fox.
    private static void Plush(VillageBuilder b,Vector3 at,int kind,float s,string tint,float yaw,float lie=0)
    {
        var p=T(at.X,at.Y,at.Z,yaw)*new Transform3D(new Basis(Vector3.Right,-lie),new(0,lie>0 ? .08f*s : 0,0));var c=new Color(tint);var pale=c.Lerp(new("fff4e0"),.62f);var eye=new Color("2e2622");var m=b.Cloth;
        void Lump(float x,float y,float z,float rx,float ry,float rz,Color k,float sq=1,float turn=0)=>m.Lump(p*T(x*s,y*s,z*s,0,0,turn),new(rx*s,ry*s,rz*s),k,16,9,sq);
        void Eye(float x,float y,float z,float r=.0125f)=>b.Clay.Lump(p*T(x*s,y*s,z*s),new(r*s,r*s*1.15f,r*s*.6f),eye,9,6);
        if(kind==3)
        {
            Lump(0,.11f,0,.13f,.11f,.19f,c);Lump(0,.075f,.035f,.115f,.075f,.165f,pale);Lump(0,.15f,-.21f,.032f,.03f,.06f,c);foreach(int q in new[]{-1,1}){Lump(q*.07f,.19f,-.265f,.068f,.018f,.038f,c,1,q*.35f);Lump(q*.145f,.07f,.03f,.05f,.016f,.036f,c,1,-q*.5f);Eye(q*.098f,.125f,.125f);}return;
        }
        if(kind==4)
        {
            Lump(0,.16f,0,.085f,.085f,.055f,c);for(int i=0;i<5;i++){float a=i*MathF.Tau/5;var d=new Vector3(MathF.Sin(a),MathF.Cos(a),0);m.Lump(p*T(d.X*.095f*s,(.16f+d.Y*.095f)*s,0,0,0,-a),new(.042f*s,.085f*s,.038f*s),c,12,8);}foreach(int q in new[]{-1,1}){Eye(q*.032f,.17f,.055f);Lump(q*.055f,.145f,.045f,.016f,.010f,.012f,new("f0a08f"));}return;
        }
        Lump(0,.115f,0,.098f,.112f,.086f,c);Lump(0,.11f,.030f,.068f,.082f,.066f,pale);
        foreach(int q in new[]{-1,1}){Lump(q*.108f,.145f,.030f,.032f,.062f,.034f,c,1,q*.5f);Lump(q*.060f,.036f,.085f,.040f,.038f,.064f,c);Lump(q*.060f,.040f,.145f,.026f,.026f,.008f,pale);}
        if(kind==2)
        {
            Lump(0,.285f,.005f,.108f,.098f,.098f,c);m.Turned(p*new Transform3D(new Basis(Vector3.Right,-.25f).Scaled(Vector3.One*s),new(0,.35f*s,-.01f*s)),new[]{(.070f,-.02f),(.048f,.035f),(.022f,.085f),(0,.115f)},c,14);b.Cloth.Lump(p*T(0,.52f*s,-.02f*s),new(.030f*s,.030f*s,.030f*s),new("f3d160"),10,7);b.Wood.Stick(p*new Vector3(0,.45f*s,-.03f*s),p*new Vector3(0,.50f*s,-.02f*s),.003f*s,.003f*s,new("d8c48a"),5);
            foreach(int q in new[]{-1,1}){Eye(q*.040f,.295f,.095f,.015f);Lump(q*.070f,.265f,.078f,.016f,.010f,.010f,new("f0a08f"));}return;
        }
        Lump(0,.272f,.008f,.096f,.088f,.086f,c);Lump(0,.250f,.072f,.042f,.032f,.030f,pale);b.Clay.Lump(p*T(0,.262f*s,.102f*s),new(.012f*s,.009f*s,.007f*s),eye,8,5);
        foreach(int q in new[]{-1,1})
        {
            Eye(q*.040f,.290f,.082f);
            if(kind==0){Lump(q*.070f,.350f,-.005f,.034f,.034f,.020f,c);Lump(q*.070f,.350f,.010f,.020f,.020f,.010f,pale);}
            else if(kind==1){Lump(q*.042f,.425f,-.015f,.024f,.098f,.017f,c,1,-q*.16f);Lump(q*.042f,.425f,-.002f,.013f,.075f,.008f,new("f2c0b8"),1,-q*.16f);}
            else m.Turned(p*new Transform3D(new Basis(Vector3.Back,-q*.25f).Scaled(new(s,s,s*.6f)),new(q*.060f*s,.335f*s,0)),new[]{(.040f,-.02f),(.030f,.03f),(.010f,.075f),(0,.085f)},c,10);
        }
        if(kind==0 && ((int)(at.X*13+at.Z*7)&1)==0){Lump(0,.205f,.055f,.030f,.018f,.014f,new("c8554a"));foreach(int q in new[]{-1,1})Lump(q*.035f,.207f,.058f,.026f,.020f,.010f,new("c8554a"));}
    }

    private static void Home(VillageBuilder b,PieceMesh glass)
    {
        const float y=Up;var at=new Vector3(0,y,0);Vector3 P(float x,float z,float up=0)=>new(x,y+up,z);
        // Boards in soft colours along the long walls.
        for(int side=0;side<2;side++)for(float x=West;x<(side==0 ? -4.55f : -4.2f);x+=.21f){float z=side==0 ? Front-.015f : Back+.015f;if(MathF.Sqrt(x*x+z*z)<4.95f)break;b.Wood.Block(T(x+.105f,y+.28f,z),new(.20f,.56f,.03f),b.Shade(((int)MathF.Round(x/.21f)&1)==0 ? "dbe3d3" : "e9dfc6",.025f),.006f);b.Wood.Block(T(x+.105f,y+.57f,z),new(.212f,.035f,.055f),b.Shade("b4885a",.04f),.006f);}
        // The bed with a quilt of many patches, and who sleeps in it.
        var bed=P(-9.62f,-2.72f);b.Wood.Block(new(Basis.Identity,bed+Vector3.Up*.20f),new(2.05f,.16f,1.12f),b.Shade("b4885a",.03f),.03f);b.Wood.Block(new(Basis.Identity,bed+new Vector3(-1.02f,.45f,0)),new(.07f,.86f,1.14f),b.Shade("a67a4d",.03f),.03f);b.Wood.Block(new(Basis.Identity,bed+new Vector3(1.02f,.30f,0)),new(.07f,.52f,1.14f),b.Shade("a67a4d",.03f),.03f);foreach(int s in new[]{-1,1})foreach(int k in new[]{-1,1})b.Wood.Block(new(Basis.Identity,bed+new Vector3(s*.95f,.07f,k*.48f)),new(.09f,.14f,.09f),b.NewWood(),.012f);
        b.Cloth.Lump(new(Basis.Identity,bed+Vector3.Up*.36f),new(.99f,.125f,.53f),new("f3ecdc"),26,8,.35f);b.Cloth.Lump(new(Basis.Identity,bed+new Vector3(-.70f,.51f,0)),new(.20f,.075f,.38f),new("f6efe0"),18,7,.6f);b.Cloth.Lump(new(Basis.FromEuler(new(0,.15f,.25f)),bed+new Vector3(-.62f,.60f,-.12f)),new(.16f,.06f,.24f),new("c98a8f"),16,7,.6f);
        string[] quilt={"e0a956","c9785a","8fb0a5","e9d9ae","8f7aa3","c98a8f","7f9a5a","efe2c4"};
        b.Cloth.Sheet((u,v)=>{float x=-.38f+u*1.36f,z=(v*2-1),hang=MathF.Max(0,MathF.Abs(z)-.80f)/.20f;return bed+new Vector3(x,.505f-.24f*hang*hang-.012f*MathF.Cos(u*40)*MathF.Cos(v*36)*.6f-.03f*MathF.Pow(MathF.Abs(u*2-1),6),z*.60f);},48,36,(u,v)=>new(quilt[((int)(u*7.99f)*3+(int)(v*5.99f)*5)%8]));
        b.Furniture(bed,new(2.1f,1.16f));Plush(b,bed+new Vector3(-.66f,.55f,.22f),1,.85f,"e8c9c0",1.3f);Plush(b,bed+new Vector3(-.42f,.50f,.30f),2,.75f,"7fb0c9",1.1f);Plush(b,bed+new Vector3(.55f,.50f,-.12f),3,1.0f,"6f95b5",.6f);Plush(b,bed+new Vector3(-.62f,.60f,-.30f),0,.9f,"b98a5c",1.7f);
        // The window seat.
        b.Wood.Block(T(-10.42f,y+.19f,-.8f),new(.56f,.38f,1.95f),b.Shade("b4885a",.04f),.02f);b.Cloth.Lump(T(-10.42f,y+.40f,-.8f),new(.28f,.055f,.95f),new("6f8f86"),22,6,.3f);b.Furniture(P(-10.42f,-.8f),new(.58f,1.95f));
        foreach(var (z,k,c,s) in new[]{(-1.55f,0,"d9b98c",1.0f),(-1.15f,5,"d98a55",.85f),(-.35f,4,"f0cf6a",.9f),(-.02f,1,"b9c7a5",.85f)})Plush(b,new(-10.44f,y+.44f,z),k,s,c,MathF.PI/2+.2f*MathF.Sin(z*9));b.Cushion(new(-10.5f,y+.43f,-.74f),.20f,"d8b25f",.2f);
        foreach(int s in new[]{-1,1}){float z0=-.8f+s*1.05f;b.Cloth.Sheet((u,v)=>new(-10.64f+.03f*MathF.Sin(u*17),y+2.25f-v*1.65f,z0+(u-.5f)*.36f*(1-.35f*MathF.Sin(v*MathF.PI))),14,10,(u,v)=>new Color("e7c9a6").Darkened(.06f*MathF.Abs(MathF.Sin(u*17))));}b.Wood.Stick(new(-10.62f,y+2.27f,-2.1f),new(-10.62f,y+2.27f,.5f),.014f,.014f,b.NewWood(),8);
        // Tea for whoever comes: a round rug, a low table, cushions.
        b.Cloth.Turned(T(-7.9f,y+.004f,-.55f),new[]{(1.38f,0f),(1.34f,.016f),(1.02f,.017f)},new("c98a8f"),48);b.Cloth.Turned(T(-7.9f,y+.004f,-.55f),new[]{(1.04f,.018f),(.66f,.018f)},new("efe2c4"),48);b.Cloth.Turned(T(-7.9f,y+.004f,-.55f),new[]{(.68f,.019f),(.34f,.019f)},new("8fb0a5"),48);b.Cloth.Turned(T(-7.9f,y+.004f,-.55f),new[]{(.36f,.020f),(0,.020f)},new("e0a956"),32);
        var tea=P(-8.05f,-.55f);b.Wood.Turned(new(Basis.Identity,tea),new[]{(.20f,0f),(.22f,.03f),(.07f,.08f),(.06f,.26f),(.34f,.30f),(.42f,.31f),(.42f,.35f),(0,.355f)},b.Shade("c0935f",.03f),28);Barrier.Round(b.Root,tea,.40f,1.2f);
        b.Clay.Turned(new(Basis.Identity,tea+new Vector3(.02f,.355f,-.08f)),new[]{(0f,0f),(.06f,0),(.095f,.045f),(.085f,.095f),(.045f,.12f),(.012f,.125f),(.016f,.145f),(0,.15f)},new("7fa3b5"),18);b.Clay.Stick(tea+new Vector3(.10f,.40f,-.08f),tea+new Vector3(.17f,.46f,-.08f),.016f,.010f,new("7fa3b5"),9);
        foreach(var (x,z,c) in new[]{(-.20f,.10f,"e9d9ae"),(.20f,.14f,"c98a8f")})b.Clay.Turned(new(Basis.Identity,tea+new Vector3(x,.355f,z)),new[]{(0f,0f),(.030f,0),(.044f,.055f),(.039f,.055f),(.027f,.010f),(0,.010f)},new(c),14);
        for(int i=0;i<5;i++)b.Clay.Lump(new(Basis.Identity,tea+new Vector3(-.03f+MathF.Cos(i*1.26f)*.05f,.375f,.24f+MathF.Sin(i*1.26f)*.05f)),new(.030f,.012f,.030f),b.Shade("d19a5c",.06f),10,5);b.Clay.Turned(new(Basis.Identity,tea+new Vector3(-.03f,.356f,.24f)),new[]{(0f,0f),(.085f,.002f),(.11f,.014f)},new("f3ecdc"),18);
        b.Cushion(P(-7.25f,-.20f,.02f),.32f,"d8b25f",.4f);b.Cushion(P(-8.3f,.28f,.02f),.30f,"8f7aa3",1.3f);b.Cushion(P(-7.75f,-1.35f,.02f),.31f,"7f9a5a",-.3f);Plush(b,P(-8.3f,.28f,.11f),0,1.05f,"c9a27a",2.9f);
        // A long shelf of treasures; only three books found a place on it.
        {
            var shelf=P(-7.75f,1.58f);b.LowShelf(shelf,3.1f,MathF.PI,2);string[] tints={"d9b98c","e8c9c0","8fb0a5","f0cf6a","7fb0c9","d98a55","c9b2ea","b9c7a5","e3a0a0"};int[] kinds={0,1,2,4,3,5,1,2,0};
            for(int i=0;i<9;i++)Plush(b,new(-9.05f+i*.325f,y+.307f,1.60f),kinds[i],.66f+.10f*(i%3),tints[i],MathF.PI+.25f*MathF.Sin(i*2));
            for(int i=0;i<3;i++)b.Clay.Block(T(-9.12f+i*.045f,y+.17f,1.58f),new(.038f,.18f+.01f*i,.15f),b.Shade(Soft[i*2],.04f),.004f);b.Treasure(new(-8.55f,y+.078f,1.55f),.13f,8);b.Basket(new(-7.95f,y+.078f,1.56f),.14f,.10f);for(int i=0;i<5;i++)b.Cloth.Lump(T(-7.95f+MathF.Cos(i*1.3f)*.06f,y+.18f,1.56f+MathF.Sin(i*1.3f)*.06f),new(.045f,.045f,.045f),new(Soft[i]),10,7);
            b.Toy(new(-7.45f,y+.078f,1.56f),2);b.Toy(new(-7.05f,y+.078f,1.56f),1,2.6f);for(int i=0;i<3;i++)b.Clay.Turned(T(-6.72f+i*.15f,y+.078f,1.56f),new[]{(0f,0f),(.045f,0),(.055f,.05f),(.038f,.10f),(.042f,.115f),(0,.115f)},b.Shade(Soft[i+3],.04f),12);
        }
        // The biggest bear of all keeps the corner; the others lean against it.
        Plush(b,P(-5.95f,1.18f),0,2.5f,"c79a68",MathF.PI+.55f);Plush(b,P(-6.42f,.92f),1,1.25f,"f0e2d0",MathF.PI+.2f);Plush(b,P(-5.62f,.72f),2,1.2f,"f0b9c4",MathF.PI+.9f);Plush(b,P(-6.15f,.62f),5,.95f,"d98a55",MathF.PI+.5f);b.Furniture(P(-5.98f,1.05f),new(.95f,.72f));
        // A soft place for whoever comes up the stair, a heap of cushions, more friends.
        b.Bed(P(-6.35f,-2.55f),.60f,"c98a8f","f3ecdc");Plush(b,P(-5.62f,-3.0f),3,1.5f,"8fa8c9",.5f);Plush(b,P(-7.25f,-3.05f),4,1.35f,"f0cf6a",.1f);Plush(b,P(-7.62f,-3.0f),1,1.1f,"c9b2ea",-.1f);b.Cushion(P(-8.15f,-2.85f),.27f,"6f8f86",.3f);
        // A hat and a white coat on the stand, slippers by the bed, plants on the sill.
        {var s=P(-10.25f,1.25f);b.Wood.Stick(s,s+Vector3.Up*1.55f,.024f,.018f,b.NewWood(),9);b.Wood.Turned(new(Basis.Identity,s),new[]{(.22f,0f),(.20f,.04f),(0,.06f)},b.NewWood(),18);b.Cloth.Turned(new(Basis.Identity,s+new Vector3(0,.62f,0)),new[]{(.20f,0f),(.19f,.30f),(.15f,.60f),(.06f,.74f)},new("f1eee4"),20,(a,h)=>.02f*MathF.Sin(a*5)*(1-h));foreach(int q in new[]{-1,1})b.Cloth.Stick(s+new Vector3(.02f,1.25f,q*.15f),s+new Vector3(.03f,.78f,q*.23f),.055f,.045f,new("f1eee4"),10);b.Straw.Turned(new(Basis.FromEuler(new(.12f,0,.1f)),s+Vector3.Up*1.50f),new[]{(.24f,0f),(.22f,.018f),(.12f,.03f),(.11f,.11f),(.05f,.14f),(0,.14f)},new("d9bd7c"),22);b.Furniture(s,new(.42f,.42f));}
        foreach(int q in new[]{-1,1})b.Cloth.Lump(T(-8.75f+q*.06f,y+.03f,-1.95f,.1f*q),new(.045f,.035f,.11f),new("c98a8f"),12,6);
        foreach(var (x,i) in new[]{(-9.5f,0),(-7.35f,2)})Pot(b,new(x,y+.58f,Front-.11f),.06f,i);
        // Paper stars and small lights along the beams.
        var (light,glow)=b.Lamp(new(-7.9f,y+2.15f,-.8f),1.15f,7);VillageHomes.Lamps.Add((light,glow));
        for(int k=0;k<2;k++)for(int i=0;i<15;i++){float u=(i+.5f)/15,x=Mathf.Lerp(West+.1f,-5.2f,u),z=k==0 ? -2.15f : .55f,sag=.22f*MathF.Sin(u*MathF.PI*3)*MathF.Sin(u*MathF.PI*3);float h=Ridge-.24f-MathF.Abs(z-Middle)*Pitch-sag;b.Root.AddChild(new MeshInstance3D{Mesh=Bulb,Position=new(x,h,z),MaterialOverride=glow,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});if(i<14){float u2=(i+1.5f)/15,x2=Mathf.Lerp(West+.1f,-5.2f,u2),sag2=.22f*MathF.Sin(u2*MathF.PI*3)*MathF.Sin(u2*MathF.PI*3);b.Wood.Stick(new(x,h+.02f,z),new(x2,Ridge-.22f-MathF.Abs(z-Middle)*Pitch-sag2,z),.004f,.004f,new("6b5a3c"),4);}}
        for(int i=0;i<6;i++){float x=-9.9f+i*.9f,h=Ridge-.45f-.12f*(i%3);var p=T(x,h,Middle+.35f*MathF.Sin(i*2.1f),i);b.Wood.Stick(p*new Vector3(0,.07f,0),new(x,Ridge-.1f,p.Origin.Z),.003f,.003f,new("d8c48a"),4);for(int k=0;k<5;k++){float a=k*MathF.Tau/5;b.Straw.Blade(p*new Vector3(0,0,-.012f),p*new Vector3(MathF.Sin(a)*.05f,MathF.Cos(a)*.05f,.014f),p*new Vector3(MathF.Sin(a)*.12f,MathF.Cos(a)*.12f,0),.05f,new(i%2==0 ? "f0cf6a" : "e9dfc6"));}}
        int seed=0;foreach(var (x,z,yaw,h) in new[]{(-8.7f,Back+.03f,0f,1.05f),(-7.75f,Back+.03f,0f,1.1f)})b.Drawing(new(x,y+h,z),yaw,seed==0 ? "imagination" : "garden",4,970+seed++,.42f,0,"sun");
        b.Root.AddChild(new OmniLight3D{Position=P(-7.8f,-.8f,2.0f),LightColor=new("ffe6c4"),LightEnergy=1.0f,OmniRange=5.5f,OmniAttenuation=.8f,ShadowEnabled=false});
    }
    private static Mesh Bulb=>GodotObject.IsInstanceValid(bulb) ? bulb! : bulb=new SphereMesh{Radius=.026f,Height=.056f,RadialSegments=10,Rings=5};
    private static Mesh? bulb;
}
