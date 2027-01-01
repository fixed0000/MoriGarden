using System;
using Godot;
using static Mori.VillageBuilder;

namespace Mori;

// Everything that piles up where somebody works and lives: more furniture and a friendly mess on both floors.
internal static partial class VillageCentre
{
    // ---- Pieces ----
    // A stuffed Tamagochi, sewn after the real ones.
    private static void PlushTamagochi(VillageBuilder b,Vector3 at,float s,string tint,float yaw,float lie=0)
    {
        var skin=new StandardMaterial3D{AlbedoColor=new Color(tint).Darkened(.10f),Roughness=1,MetallicSpecular=.05f};
        var figure=MarbleIsle.PetFigure(skin,b.Root,at,yaw,s*1.25f,.55f,.55f,.05f,new StandardMaterial3D{AlbedoColor=new("2e2622"),Roughness=.35f});figure.Name="PlushTamagochi";figure.Rotation=new(-lie,yaw,0);
    }
    private static void Books(VillageBuilder b,Vector3 at,int count,float yaw,float size=.17f)
    {float y=0;for(int i=0;i<count;i++){float h=b.R(.025f,.05f);var p=T(at.X,at.Y+y+h*.5f,at.Z,yaw+b.R(-.35f,.35f));var c=b.Shade(Soft[(i*5+count)%6],.10f);b.Clay.Block(p,new(size,h-.008f,size*1.35f),b.Shade("efe4ca",.03f),.002f);foreach(int s in new[]{-1,1})b.Clay.Block(p*T(.004f,s*(h*.5f-.003f),0),new(size*1.06f,.006f,size*1.42f),c,.002f);b.Clay.Block(p*T(-size*.52f,0,0),new(.008f,h,size*1.42f),c,.002f);y+=h;}}
    private static void Crate(VillageBuilder b,Vector3 at,Vector3 size,float yaw,string tint="b4885a")
    {
        var p=T(at.X,at.Y,at.Z,yaw);int rows=Math.Max(2,(int)(size.Y/.13f));float h=size.Y/rows;
        for(int i=0;i<rows;i++)foreach(int s in new[]{-1,1}){b.Wood.Block(p*T(0,(i+.5f)*h,s*size.Z*.5f),new(size.X,h-.014f,.022f),b.Shade(tint,.08f),.005f);b.Wood.Block(p*T(s*size.X*.5f,(i+.5f)*h,0),new(.022f,h-.014f,size.Z),b.Shade(tint,.08f),.005f);}
        b.Wood.Block(p*T(0,.012f,0),new(size.X,.02f,size.Z),b.Shade("7f5c3a",.05f),.004f);foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})b.Wood.Block(p*T(x*(size.X*.5f-.02f),size.Y*.5f,z*(size.Z*.5f-.02f)),new(.045f,size.Y+.01f,.045f),b.Shade("7f5c3a",.05f),.006f);
    }
    private static void Scrolls(VillageBuilder b,Vector3 at,float radius,float high,int count)
    {for(int i=0;i<count;i++){float a=i*2.4f,q=radius*.7f*MathF.Sqrt((i+.4f)/count);var foot=at+new Vector3(MathF.Cos(a)*q*.7f,.04f,MathF.Sin(a)*q*.7f);var tip=at+new Vector3(MathF.Cos(a)*q*1.7f,high*b.R(1.25f,1.75f),MathF.Sin(a)*q*1.7f);b.Clay.Stick(foot,tip,.026f,.026f,b.Shade(i%4==0 ? "cfdcd2" : "ece0c2",.05f),9);b.Cloth.Stick(foot.Lerp(tip,.72f),foot.Lerp(tip,.76f),.028f,.028f,new(Soft[i%6]),9);}}
    private static void Jar(VillageBuilder b,PieceMesh glass,Vector3 at,float s,string inside)
    {b.Clay.Turned(T(at.X,at.Y+.005f,at.Z),new[]{(0f,0f),(.05f*s,0),(.052f*s,.09f*s),(0,.10f*s)},b.Shade(inside,.05f),14);glass.Turned(T(at.X,at.Y,at.Z),new[]{(0f,0f),(.056f*s,0),(.060f*s,.12f*s),(.044f*s,.145f*s)},new(.82f,.92f,.92f,.28f),16);b.Cloth.Lump(T(at.X,at.Y+.150f*s,at.Z),new(.052f*s,.020f*s,.052f*s),new(Soft[(int)(s*37)%6]),12,6);}
    private static void Mug(VillageBuilder b,Vector3 at,string tint,float yaw=0)
    {b.Clay.Turned(T(at.X,at.Y,at.Z),new[]{(0f,0f),(.036f,0),(.042f,.08f),(.037f,.08f),(.032f,.014f),(0,.014f)},new(tint),14);var p=T(at.X,at.Y,at.Z,yaw);for(int i=0;i<4;i++){float a=-1.3f+i*.65f,c=a+.65f;b.Clay.Stick(p*new Vector3(.036f+MathF.Cos(a)*.026f,.042f+MathF.Sin(a)*.026f,0),p*new Vector3(.036f+MathF.Cos(c)*.026f,.042f+MathF.Sin(c)*.026f,0),.006f,.006f,new(tint),6);}}
    private static void Rug(VillageBuilder b,Vector3 at,Vector2 size,float yaw,string one,string two,string three)
    {var p=T(at.X,at.Y,at.Z,yaw);const int strips=9;for(int i=0;i<strips;i++)b.Cloth.Block(p*T((i-(strips-1)*.5f)*size.X/strips,.007f,0),new(size.X/strips+.002f,.013f,size.Y),b.Shade(i is 0 or 8 ? one : i%2==0 ? two : three,.03f),.003f);foreach(int s in new[]{-1,1})for(int i=0;i<22;i++)b.Cloth.Stick(p*new Vector3((i-10.5f)*size.X/22,.006f,s*size.Y*.5f),p*new Vector3((i-10.5f)*size.X/22+b.R(-.01f,.01f),.004f,s*(size.Y*.5f+.05f)),.005f,.003f,new(two),4);}
    // A string from wall to wall with flags, notes or socks on it.
    private static void Bunting(VillageBuilder b,Vector3 from,Vector3 to,float sag,int count,int kind)
    {
        Vector3 At_(float u)=>from.Lerp(to,u)-Vector3.Up*sag*4*u*(1-u);var side=(to-from) with{Y=0};float yaw=MathF.Atan2(-side.Z,side.X);
        for(int i=0;i<16;i++)b.Wood.Stick(At_(i/16f),At_((i+1)/16f),.004f,.004f,new("d8c9a4"),5);
        for(int i=0;i<count;i++)
        {
            var at=At_((i+.5f)/count);var p=T(at.X,at.Y,at.Z,yaw+b.R(-.1f,.1f),0,b.R(-.06f,.06f));var c=b.Shade(Soft[i%6],.05f);
            if(kind==0)b.Cloth.Sheet((u,v)=>p*new Vector3((u-.5f)*.20f*(1-v),-v*.22f,.012f*MathF.Sin(v*5)),4,5,(_,_)=>c);
            else if(kind==1){b.Clay.Block(p*T(0,-.13f,0),new(.17f,.22f,.004f),b.Shade(i%3==1 ? "f0d9a0" : "f6efdd",.03f),.001f);for(int k=0;k<4;k++)b.Clay.Block(p*T(0,-.07f-k*.035f,.003f),new(.12f,.006f,.002f),new("8d8472"),0);b.Wood.Block(p*T(0,-.015f,0),new(.014f,.045f,.018f),b.NewWood(),.003f);}
            else{b.Cloth.Lump(p*T(0,-.09f,0),new(.030f,.085f,.022f),c,9,7);b.Cloth.Lump(p*T(.022f,-.17f,0),new(.050f,.027f,.022f),c,9,6);b.Wood.Block(p*T(0,-.01f,0),new(.012f,.04f,.018f),b.NewWood(),.003f);}
        }
    }
    private static void Frame(VillageBuilder b,Transform3D at,float wide,float high,string inside,int kind)
    {
        b.Wood.Block(at,new(wide,high,.03f),b.Shade("8a6239",.06f),.01f);b.Clay.Block(at*T(0,0,.010f),new(wide-.07f,high-.07f,.02f),b.Shade(inside,.02f),.002f);float w=wide-.10f,h=high-.10f;
        if(kind==0){Vector3 P(float x,float y)=>at*new Vector3(x*w,y*h,.021f);b.Clay.Lump(at*T(.05f*w,.02f*h,.019f),new(w*.38f,h*.34f,.002f),new("b9cf9a"),18,5);b.Clay.Lump(at*T(-.22f*w,-.10f*h,.021f),new(w*.11f,h*.12f,.002f),new("9cc7d6"),14,5);for(int i=0;i<7;i++){float a=i/7f,c=(i+1)/7f;b.Clay.Stick(P(-.40f+.8f*a,.22f*MathF.Sin(a*5)),P(-.40f+.8f*c,.22f*MathF.Sin(c*5)),.004f,.004f,new("a8703f"),5);}for(int i=0;i<6;i++)b.Clay.Block(at*T(MathF.Sin(i*2.1f)*w*.30f,MathF.Cos(i*1.7f)*h*.26f,.024f),new(.022f,.018f,.004f),new("c8554a"),.001f);}
        else if(kind==1)for(int i=0;i<5;i++){float a=i*MathF.Tau/5;b.Straw.Blade(at*new Vector3(0,-.36f*h,.022f),at*new Vector3(MathF.Sin(a)*.14f*w,0,.024f),at*new Vector3(MathF.Sin(a)*.28f*w,.30f*h*(.6f+.4f*MathF.Cos(a)),.022f),.045f,b.Shade("7d9a58",.1f));}
        else for(int i=0;i<4;i++)b.Clay.Lump(at*T((i%2-.5f)*w*.5f,(i/2-.5f)*h*.45f,.022f),new(w*.15f,h*.14f,.006f),b.Shade(Soft[i+1],.05f),12,6);
    }
    private static void WallShelf(VillageBuilder b,Transform3D at,float wide)
    {b.Wood.Block(at*T(0,0,.11f),new(wide,.03f,.22f),b.Shade("b4885a",.05f),.008f);foreach(int s in new[]{-1,1}){b.Wood.Block(at*T(s*(wide*.5f-.08f),-.08f,.03f),new(.03f,.16f,.04f),b.NewWood(),.006f);b.Wood.Beam(at*new Vector3(s*(wide*.5f-.08f),-.14f,.04f),at*new Vector3(s*(wide*.5f-.08f),-.02f,.17f),.025f,.03f,b.NewWood(),.006f);}}
    private static void Cushions(VillageBuilder b,Vector3 at,int count,float spread)
    {for(int i=0;i<count;i++){float a=i*2.4f,q=spread*MathF.Sqrt((i+.2f)/count);b.Cloth.Lump(T(at.X+MathF.Cos(a)*q,at.Y+.07f+(i%3)*.055f,at.Z+MathF.Sin(a)*q,a,b.R(-.4f,.4f),b.R(-.3f,.3f)),new(.19f,.075f,.19f),b.Shade(Soft[i%6],.06f),16,8,.6f);}}
    private static void Yarn(VillageBuilder b,Vector3 at,float s,string tint)
    {b.Cloth.Lump(T(at.X,at.Y+s,at.Z),new(s,s,s),new(tint),14,9);for(int i=0;i<3;i++){float a=i*2.1f;for(int k=0;k<12;k++){float u=k*MathF.Tau/12,v=(k+1)*MathF.Tau/12;Vector3 P(float t)=>at+new Vector3(0,s,0)+new Basis(Vector3.Up,a)*new Basis(Vector3.Right,.6f+i*.4f)*new Vector3(MathF.Cos(t)*s*1.02f,MathF.Sin(t)*s*1.02f,0);b.Cloth.Stick(P(u),P(v),s*.07f,s*.07f,new Color(tint).Darkened(.12f),5);}}}

    // ---- The hall ----
    private static void MoreOffice(VillageBuilder b)
    {
        Transform3D On(float degrees,float far,float y=0)=>new(new Basis(Vector3.Up,Deg(degrees)+MathF.PI),At(Deg(degrees),far,y));
        Rug(b,new(0,.004f,2.55f),new(1.15f,2.3f),0,"8f4f45","d9c08a","6f8f86");
        // A tall cupboard of folders by the laboratory door, so full that it does not close.
        {
            var q=On(-59,3.86f);b.Wood.Block(q*T(0,.98f,-.16f),new(.92f,1.96f,.03f),b.Shade("7f5c3a",.04f),.006f);foreach(int s in new[]{-1,1})b.Wood.Block(q*T(s*.45f,.98f,0),new(.035f,1.96f,.35f),b.Shade("946c44",.04f),.008f);
            for(int j=0;j<6;j++){b.Wood.Block(q*T(0,.06f+j*.378f,0),new(.90f,.03f,.34f),b.Shade("946c44",.04f),.006f);if(j==5)break;float x=-.40f;while(x<.38f){float w=b.R(.028f,.062f),h=b.R(.20f,.29f);if(b.Maybe(.12f)){x+=.07f;continue;}b.Clay.Block(q*T(x+w*.5f,.08f+j*.378f+h*.5f,.02f,0,0,b.Maybe(.15f) ? -.16f : 0),new(w-.005f,h,.24f),b.Shade(Soft[b.Chance.Next(6)],.12f),.004f);if(w>.045f)b.Clay.Block(q*T(x+w*.5f,.08f+j*.378f+h*.62f,.142f),new(w*.62f,.05f,.003f),new("f2e8d0"),0);x+=w;}}
            Papers(b,q*new Vector3(-.2f,1.97f,0),.34f,q.Basis.GetEuler().Y,.24f);Papers(b,q*new Vector3(.2f,1.97f,.02f),.20f,1,.24f);b.Furniture(q.Origin,new(.94f,.38f),Deg(-59));
            Papers(b,q*new Vector3(-.62f,0,.06f),.55f,.4f,.24f);
        }
        // The clock that is always a little wrong.
        {
            var q=On(50,3.92f);b.Wood.Block(q*T(0,.95f,0),new(.40f,1.9f,.26f),b.Shade("7f5c3a",.04f),.02f);b.Wood.Block(q*T(0,1.94f,0),new(.48f,.08f,.32f),b.Shade("946c44",.04f),.02f);b.Wood.Block(q*T(0,.05f,0),new(.46f,.10f,.31f),b.Shade("946c44",.04f),.02f);
            b.Wood.Block(q*T(0,.80f,.122f),new(.26f,.90f,.02f),b.Shade("4f3a26",.03f),.006f);b.Clay.Stick(q*new Vector3(.02f,1.18f,.142f),q*new Vector3(-.03f,.62f,.142f),.006f,.006f,new("d8ad4a"),6);b.Clay.Lump(q*T(-.033f,.58f,.146f),new(.055f,.055f,.010f),new("d8ad4a"),16,6);
            b.Clay.Lump(q*T(0,1.56f,.128f),new(.155f,.155f,.014f),new("f3ead2"),26,6);for(int i=0;i<12;i++){float a=i*MathF.Tau/12;b.Clay.Block(q*T(MathF.Sin(a)*.118f,1.56f+MathF.Cos(a)*.118f,.139f,0,0,-a),new(.007f,i%3==0 ? .028f : .016f,.004f),new("4a3322"),0);}b.Clay.Stick(q*new Vector3(0,1.56f,.145f),q*new Vector3(.05f,1.60f,.145f),.007f,.004f,new("4a3322"),5);b.Clay.Stick(q*new Vector3(0,1.56f,.148f),q*new Vector3(-.02f,1.655f,.148f),.005f,.003f,new("4a3322"),5);b.Furniture(q.Origin,new(.44f,.30f),Deg(50));
        }
        // Umbrellas, rolled maps, post still to be sorted.
        {var p=At(Deg(18),3.82f);b.Basket(p,.17f,.42f,"8a6239");foreach(var (x,z,c) in new[]{(.05f,.03f,"c8554a"),(-.05f,.04f,"5f7f88"),(.0f,-.06f,"d8b25f")}){b.Cloth.Stick(p+new Vector3(x,.1f,z),p+new Vector3(x*2.4f,.66f,z*2.4f),.014f,.042f,new(c),9);b.Wood.Stick(p+new Vector3(x*2.4f,.66f,z*2.4f),p+new Vector3(x*2.9f,.84f,z*2.9f),.011f,.011f,b.NewWood(),7);}b.Furniture(p,new(.36f,.36f));}
        {var p=new Vector3(-1.35f,0,-2.30f);b.Basket(p,.20f,.40f,"9a7148");Scrolls(b,p,.20f,.42f,11);b.Furniture(p,new(.40f,.40f));}
        {var p=new Vector3(1.70f,0,-1.95f);Crate(b,p,new(.44f,.34f,.36f),.5f);for(int i=0;i<12;i++)b.Clay.Block(T(p.X+b.R(-.13f,.13f),.20f+i*.014f,p.Z+b.R(-.10f,.10f),b.R(0,6),b.R(-.2f,.2f),b.R(-.2f,.2f)),new(.16f,.004f,.11f),b.Shade(i%3==0 ? "f0d9a0" : "f6efdd",.03f),.001f);}
        // Stacks where nobody ought to put them: on the steps, along the wall, behind the counter.
        float span=Head-Foot;foreach(var (i,h) in new[]{(1,.26f),(3,.15f),(6,.34f),(9,.12f),(12,.22f)}){float t=Foot+span*(i+.5f)/19,y=Up/19*(i+.5f);if(i%2==0)Books(b,At(t,4.02f,y),3+i%4,t,.13f);else Papers(b,At(t,4.02f,y),h,t,.15f);}
        foreach(var (x,z,h) in new[]{(-1.38f,-1.55f,.44f),(.72f,-1.28f,.20f),(-.62f,-2.62f,.38f),(.95f,-2.52f,.66f),(1.95f,2.72f,.24f),(-3.35f,1.00f,.30f)})Papers(b,new(x,0,z),h,b.R(0,3),.23f);
        Books(b,new(-1.05f,0,-1.25f),6,.5f);Books(b,new(.45f,0,-2.62f),7,1.1f);Books(b,new(.52f,1.077f,.52f),4,.5f,.14f);Sheets(b,new(-1.9f,0,1.5f),.45f,6);Sheets(b,new(1.3f,0,1.35f),.40f,5);Sheets(b,new(2.3f,0,-.35f),.28f,4);
        for(int i=0;i<9;i++)b.Clay.Lump(T(b.R(-.9f,1.0f),.035f,b.R(-1.75f,-1.05f),b.R(0,6)),new(.042f,.036f,.040f),b.Shade("f2e8d4",.04f),7,5);
        // The globe of a world nobody here can name.
        {var p=At(Deg(-20),3.5f);foreach(int k in new[]{0,1,2}){float a=k*MathF.Tau/3;b.Wood.Stick(p+new Vector3(MathF.Cos(a)*.20f,0,MathF.Sin(a)*.20f),p+new Vector3(0,.34f,0),.018f,.014f,b.NewWood(),7);}b.Wood.Stick(p+Vector3.Up*.30f,p+Vector3.Up*.50f,.018f,.016f,b.NewWood(),8);b.Clay.Lump(T(p.X,.76f,p.Z),new(.22f,.22f,.22f),new("8fb9c4"),22,14);for(int i=0;i<9;i++){float a=i*2.4f,u=-.7f+i*.17f,q=MathF.Sqrt(1-u*u);b.Clay.Lump(new(new Basis(new Quaternion(Vector3.Up,new Vector3(MathF.Cos(a)*q,u,MathF.Sin(a)*q).Normalized())),p+new Vector3(MathF.Cos(a)*q*.215f,.76f+u*.215f,MathF.Sin(a)*q*.215f)),new(.075f,.012f,.055f),b.Shade("a9bd7e",.10f),10,5);}for(int i=0;i<14;i++){float u=-1.5f+i*.215f,v=u+.215f;b.Clay.Stick(p+new Vector3(MathF.Cos(u)*.25f,.76f+MathF.Sin(u)*.25f,0),p+new Vector3(MathF.Cos(v)*.25f,.76f+MathF.Sin(v)*.25f,0),.009f,.009f,new("c99f4c"),6);}b.Furniture(p,new(.40f,.40f));}
        // Maps and pictures on the walls, notes drying on a string, a mug on every surface.
        Frame(b,On(118,4.10f,1.95f),.95f,.68f,"efe2c0",0);Frame(b,On(100,4.10f,2.05f),.34f,.44f,"f3ecdc",1);Frame(b,On(-22,4.10f,1.55f),.36f,.46f,"f3ecdc",1);Frame(b,On(-22,4.10f,2.06f),.40f,.32f,"dfe8e4",2);Frame(b,On(27,4.10f,1.80f),.34f,.34f,"efe2c0",2);
        Bunting(b,At(Deg(-68),4.05f,2.55f),At(Deg(-12),4.05f,2.95f),.22f,11,1);Bunting(b,At(Deg(14),4.05f,2.98f),At(Deg(70),4.05f,2.95f),.05f,10,0);
        foreach(var (x,y,z,c) in new[]{(-1.05f,1.077f,-.10f,"c98a8f"),(.98f,1.077f,.18f,"8fb0a5"),(-.10f,.74f,-1.90f,"e0a956"),(.60f,.74f,-1.84f,"f3ecdc")})Mug(b,new(x,y,z),c,x*3);
        {var p=At(Deg(119.5f),3.90f);Books(b,p+new Vector3(.02f,1.10f,.04f),3,1,.12f);}
        {var t=At(Deg(-37),3.55f);Crate(b,t,new(.42f,.30f,.34f),.8f);Scrolls(b,t+Vector3.Up*.04f,.16f,.30f,7);b.Cushion(At(Deg(88),2.75f),.25f,"e0a956",.4f);PlushTamagochi(b,At(Deg(66),3.85f),.72f,"f2b7c2",Deg(66)+MathF.PI);}
    }

    // ---- The laboratory ----
    private static void MoreLaboratory(VillageBuilder b,PieceMesh glass)
    {
        void Stool(float x,float z,string c){b.Wood.Turned(T(x,.50f,z),new[]{(0f,-.02f),(.17f,-.02f),(.18f,0f),(.17f,.03f),(0,.03f)},b.Shade("b4885a",.05f),20);b.Cloth.Lump(T(x,.545f,z),new(.155f,.035f,.155f),new(c),14,6,.8f);for(int i=0;i<3;i++){float a=i*MathF.Tau/3+.4f;b.Wood.Stick(new(x+MathF.Cos(a)*.19f,0,z+MathF.Sin(a)*.19f),new(x+MathF.Cos(a)*.10f,.50f,z+MathF.Sin(a)*.10f),.020f,.017f,b.NewWood(),7);}Barrier.Round(b.Root,new(x,0,z),.18f,.8f);}
        Stool(-9.66f,-1.0f,"6f8f86");Stool(-9.72f,.72f,"c9785a");
        // A board full of chalk, on wheels, next to the door.
        {
            var q=T(-5.02f,0,-1.62f,-MathF.PI/2+.10f);b.Wood.Block(q*T(0,1.30f,0),new(1.05f,.86f,.04f),b.Shade("946c44",.04f),.012f);b.Clay.Block(q*T(0,1.30f,.012f),new(.96f,.77f,.04f),new("3f5a50"),.004f);var chalk=new Color("e8efe6");
            foreach(int s in new[]{-1,1}){b.Wood.Block(q*T(s*.50f,.88f,0),new(.045f,1.72f,.05f),b.NewWood(),.01f);b.Wood.Block(q*T(s*.50f,.06f,0),new(.05f,.05f,.46f),b.NewWood(),.01f);}b.Wood.Block(q*T(0,.84f,.05f),new(1.0f,.025f,.08f),b.NewWood(),.006f);b.Clay.Block(q*T(.2f,.865f,.055f),new(.07f,.016f,.016f),chalk,.004f);b.Clay.Block(q*T(-.25f,.872f,.055f),new(.11f,.03f,.05f),new("c9785a"),.006f);
            Vector3 P(float x,float y)=>q*new Vector3(x,1.30f+y,.036f);void Line_(float x0,float y0,float x1,float y1)=>b.Clay.Stick(P(x0,y0),P(x1,y1),.0045f,.0045f,chalk,4);
            for(int i=0;i<16;i++){float a=i*MathF.Tau/16,c=(i+1)*MathF.Tau/16;Line_(-.25f+MathF.Cos(a)*.15f,.08f+MathF.Sin(a)*.13f,-.25f+MathF.Cos(c)*.15f,.08f+MathF.Sin(c)*.13f);Line_(-.25f+MathF.Cos(a)*.09f,-.12f+MathF.Sin(a)*.08f,-.25f+MathF.Cos(c)*.09f,-.12f+MathF.Sin(c)*.08f);}
            Line_(-.08f,.1f,.08f,.2f);Line_(-.08f,.02f,.08f,-.05f);for(int i=0;i<6;i++)Line_(.11f,.27f-i*.055f,.11f+b.R(.18f,.33f),.27f-i*.055f);Line_(.10f,-.28f,.42f,-.28f);Line_(.10f,-.28f,.10f,-.08f);for(int i=0;i<5;i++)Line_(.12f+i*.055f,-.27f+i*i*.007f,.175f+i*.055f,-.27f+(i+1)*(i+1)*.007f);b.Furniture(q.Origin,new(1.08f,.30f),-MathF.PI/2+.10f);
        }
        // Small planets on strings over the round table.
        {var hub=new Vector3(-7.75f,2.42f,-.95f);b.Wood.Stick(hub,hub+Vector3.Up*.30f,.006f,.006f,b.OldWood(),6);b.Clay.Lump(T(hub.X,hub.Y-.10f,hub.Z),new(.10f,.10f,.10f),new("f0cf6a"),16,10);for(int i=0;i<6;i++){float a=i*MathF.Tau/6+.3f,q=.24f+.07f*i%1;q=.24f+.055f*i;var at=hub+new Vector3(MathF.Cos(a)*q,-.10f-.05f*(i%3),MathF.Sin(a)*q);b.Clay.Stick(hub,at+Vector3.Up*.05f,.004f,.004f,new("c99f4c"),5);b.Clay.Lump(T(at.X,at.Y,at.Z),Vector3.One*(.035f+.012f*(i%3)),b.Shade(Soft[i],.05f),14,9);if(i==4)b.Clay.Turned(T(at.X,at.Y,at.Z,0,.4f),new[]{(.062f,0f),(.095f,.003f),(.062f,.006f)},new("e9d9ae"),20);}}
        // Herbs from the joists.
        for(int i=0;i<8;i++){float x=-10.15f+(i%4)*.98f,z=i<4 ? .95f : -2.55f;if(i is 2 or 1 && z>0)z=1.25f;var p=new Vector3(x+.02f,2.62f,z);b.Cloth.Stick(p,p-Vector3.Up*.10f,.016f,.016f,new("c9a27a"),7);for(int k=0;k<11;k++){float a=k*2.4f;b.Straw.Blade(p-Vector3.Up*.08f,p+new Vector3(MathF.Cos(a)*.045f,-.20f,MathF.Sin(a)*.045f),p+new Vector3(MathF.Cos(a)*.10f,-.34f-b.R(0,.08f),MathF.Sin(a)*.10f),.03f,b.Shade(i%3==0 ? "a98bb5" : i%3==1 ? "8fa05a" : "c9a050",.12f));}}
        // Shelves both sides of the big window and everything that would not fit anywhere else.
        foreach(var (z,w) in new[]{(1.12f,1.05f),(-2.72f,1.05f)})foreach(float y in new[]{1.42f,1.86f}){WallShelf(b,T(-10.68f,y,z,MathF.PI/2),w);for(int k=0;k<4;k++){var p=new Vector3(-10.56f,y+.016f,z-.38f+k*.25f);int kind=(k+(int)(y*10)+(z>0 ? 1 : 0))%5;if(kind<2)Jar(b,glass,p,1.25f+.2f*(k%2),Soft[(k*2+kind)%6]);else if(kind==2)Books(b,p,4,0,.12f);else if(kind==3)Pot(b,p,.055f,k);else b.Pebble(p,.07f,"8fb1b5");}}
        const float top=.86f;foreach(var (x,z,s,c) in new[]{(-10.52f,-1.15f,1.1f,"c98a8f"),(-10.50f,-.62f,1.3f,"7f9a5a"),(-10.52f,.18f,1.2f,"e0a956"),(-10.05f,1.0f,1.0f,"8f7aa3"),(-10.55f,-2.05f,1.1f,"6f8f86")})Jar(b,glass,new(x,top,z),s,c);
        Books(b,new(-10.12f,top,-2.02f),5,.3f,.15f);Mug(b,new(-10.08f,top,-.08f),"c9785a",2);Sheets(b,new(-10.16f,top,.28f),.14f,5);Scrolls(b,new(-10.48f,top,-2.72f),.06f,.16f,4);
        // An open notebook, a magnifier, a lamp over the work.
        foreach(int s in new[]{-1,1})b.Clay.Block(T(-10.14f,top+.012f,-1.18f+s*.075f,MathF.PI/2,0,s*.06f),new(.145f,.018f,.20f),b.Shade("f4ecd8",.02f),.004f);b.Clay.Turned(T(-10.02f,top+.012f,-.72f),new[]{(.040f,0f),(.050f,.002f),(.050f,.010f),(.040f,.012f)},new("c99f4c"),18);b.Wood.Stick(new(-9.98f,top+.014f,-.68f),new(-9.90f,top+.014f,-.60f),.008f,.008f,b.OldWood(),7);
        b.Clay.Turned(T(-10.52f,top,.06f),new[]{(.075f,0f),(.07f,.02f),(0,.025f)},new("3f4a4e"),16);b.Clay.Stick(new(-10.52f,top,.06f),new(-10.50f,top+.36f,.02f),.010f,.009f,new("3f4a4e"),8);b.Clay.Stick(new(-10.50f,top+.36f,.02f),new(-10.26f,top+.46f,-.04f),.009f,.009f,new("3f4a4e"),8);b.Clay.Turned(T(-10.24f,top+.38f,-.04f,0,0,.2f),new[]{(.085f,0f),(.03f,.085f),(.012f,.10f)},new("7f9a8c"),16);
        // On the floor: crates of finds, heaps, a wicker trunk half open, a stepladder before the shelves.
        Crate(b,new(-8.35f,0,1.32f),new(.0001f+.46f,.34f,.36f),.2f);
        Crate(b,new(-9.35f,0,-2.86f),new(.50f,.36f,.38f),.15f);for(int i=0;i<7;i++)b.Pebble(new(-9.35f+b.R(-.16f,.16f),.20f,-2.86f+b.R(-.10f,.10f)),b.R(.07f,.10f),new[]{"8fb1b5","c98f74","e5dcc4","7d86a5"}[i%4]);b.Furniture(new(-9.35f,0,-2.86f),new(.54f,.42f),.15f);
        for(int i=0;i<5;i++)b.Cloth.Lump(T(-8.35f+b.R(-.12f,.12f),.28f,1.32f+b.R(-.08f,.08f),b.R(0,3)),new(.10f,.07f,.10f),b.Shade(Soft[i],.05f),10,6);b.Furniture(new(-8.35f,0,1.32f),new(.48f,.38f),.2f);
        {var q=T(-7.1f,0,-2.62f,.18f);foreach(int s in new[]{-1,1}){b.Wood.Beam(q*new Vector3(s*.19f,0,.24f),q*new Vector3(s*.15f,1.02f,-.02f),.035f,.05f,b.NewWood(),.008f);b.Wood.Beam(q*new Vector3(s*.19f,0,-.26f),q*new Vector3(s*.15f,1.0f,-.04f),.03f,.04f,b.NewWood(),.008f);}for(int i=0;i<4;i++)b.Wood.Block(q*T(0,.20f+i*.25f,.19f-i*.062f),new(.37f-.02f*i,.03f,.12f),b.Shade("b4885a",.05f),.006f);Books(b,q*new Vector3(.02f,.965f,.02f),3,.3f,.13f);b.Furniture(q.Origin,new(.42f,.54f),.18f);}
        foreach(var (x,z,h) in new[]{(-8.35f,-2.92f,.36f),(-6.25f,-3.02f,.50f),(-9.62f,-1.9f,.18f),(-8.9f,1.02f,.14f)})Papers(b,new(x,0,z),h,b.R(0,3),.22f);Books(b,new(-7.72f,0,-2.95f),7,.4f);Books(b,new(-8.72f,.345f,1.40f),0,0);Books(b,new(-6.72f,0,.98f),5,1.2f,.15f);Sheets(b,new(-7.0f,0,.55f),.45f,6);Sheets(b,new(-8.2f,0,-1.75f),.30f,5);
        Rug(b,new(-6.45f,.006f,-.05f),new(1.0f,1.5f),MathF.PI/2+.06f,"5f7f88","ead2a4","a5654a");
        // On the round table: a tape, little weights, a stuffed Tamagochi that gets measured first.
        var mid=new Vector3(-7.75f,.385f,-.95f);PlushTamagochi(b,mid+new Vector3(.06f,0,-.05f),.62f,"a9d3c4",MathF.PI/2);for(int i=0;i<4;i++)b.Clay.Turned(T(mid.X-.30f+i*.055f,.335f,mid.Z+.50f),new[]{(0f,0f),(.022f-.003f*i,0),(.022f-.003f*i,.04f-.006f*i),(.007f,.046f-.006f*i),(.009f,.058f-.006f*i),(0,.06f-.006f*i)},new("c99f4c"),12);b.Cloth.Turned(T(mid.X+.42f,.335f,mid.Z+.32f),new[]{(.022f,0f),(.05f,0),(.05f,.022f),(.022f,.022f)},new("e3c35f"),18);
        // Papers pinned round the windows.
        foreach(var (x,y,z,yaw) in new[]{(-8.42f,2.35f,Front-.02f,MathF.PI),(-9.0f,.70f,Front-.02f,MathF.PI),(-5.95f,1.55f,Front-.02f,MathF.PI),(-5.55f,1.35f,Front-.02f,MathF.PI),(-5.75f,1.95f,Front-.02f,MathF.PI)})Frame(b,T(x,y,z,yaw),.32f,.38f,"f3ecdc",(int)(x*-7)%3);
        Bunting(b,new(West+.15f,2.50f,Front-.25f),new(-5.0f,2.50f,Front-.25f),.12f,14,1);
    }

    // ---- The home ----
    private static void MoreHome(VillageBuilder b,PieceMesh glass)
    {
        const float y=Up;Vector3 P(float x,float z,float up=0)=>new(x,y+up,z);
        // A wardrobe that will not shut any more.
        {
            var q=new Transform3D(Basis.Identity,P(-8.02f,-3.14f));b.Wood.Block(q*T(0,.84f,-.20f),new(1.0f,1.68f,.03f),b.Shade("946c44",.04f),.008f);foreach(int s in new[]{-1,1})b.Wood.Block(q*T(s*.49f,.84f,0),new(.04f,1.68f,.42f),b.Shade("b4885a",.04f),.010f);foreach(float h in new[]{.07f,.46f,1.66f})b.Wood.Block(q*T(0,h,0),new(1.02f,.04f,.43f),b.Shade("b4885a",.04f),.010f);
            b.Wood.Block(q*T(-.74f,.90f,.34f,-1.0f),new(.50f,1.52f,.03f),b.Shade("c0935f",.04f),.012f);b.Wood.Block(q*T(-.74f,.90f,.362f,-1.0f),new(.36f,1.30f,.015f),b.Shade("dbe3d3",.03f),.01f);
            b.Wood.Stick(q*new Vector3(-.47f,1.50f,0),q*new Vector3(.47f,1.50f,0),.012f,.012f,b.NewWood(),8);string[] coats={"c9785a","f1eee4","6f8f86","d8b25f","8f7aa3","c98a8f","efe2c4"};
            for(int i=0;i<7;i++){float x=-.38f+i*.125f;b.Cloth.Lump(q*T(x,1.08f,.01f,0,0,b.R(-.05f,.05f)),new(.052f,.40f-.05f*(i%3),.17f),new(coats[i]),12,9,.7f);}
            for(int i=0;i<6;i++)b.Cloth.Lump(q*T(-.30f+(i%3)*.30f,.14f+(i/3)*.11f,.02f),new(.145f,.055f,.17f),b.Shade(Soft[(i*2+1)%6],.05f),14,6,.45f);b.Cloth.Sheet((u,v)=>q*new Vector3(.16f+u*.24f,.47f-v*.42f,.22f+.03f*MathF.Sin(u*9+v*3)+.05f*v),8,10,(u,v)=>new Color("e0a956").Darkened(.10f*MathF.Abs(MathF.Sin(u*9))));
            for(int i=0;i<3;i++)Crate(b,q*new Vector3(-.30f+i*.32f,1.69f,0),new(.28f,.20f,.30f),b.R(-.1f,.1f),i==1 ? "c9a27a" : "b4885a");Plush(b,q*new Vector3(-.30f,1.84f,.02f),0,.7f,"d9b98c",.2f);PlushTamagochi(b,q*new Vector3(.34f,1.86f,.02f),.55f,"f0cf6a",-.1f);b.Furniture(q.Origin,new(1.04f,.46f));
        }
        // The stove with a kettle; its pipe goes through the roof.
        {
            var s=P(-5.18f,-2.02f);var iron=new Color("4a5052");b.Clay.Turned(new(Basis.Identity,s),new[]{(.24f,.10f),(.27f,.14f),(.27f,.60f),(.30f,.63f),(.30f,.67f),(0,.67f)},iron,24);for(int i=0;i<4;i++){float a=i*MathF.Tau/4+.4f;b.Clay.Stick(s+new Vector3(MathF.Cos(a)*.20f,.13f,MathF.Sin(a)*.20f),s+new Vector3(MathF.Cos(a)*.25f,0,MathF.Sin(a)*.25f),.022f,.018f,iron,7);}
            b.Clay.Stick(s+new Vector3(.08f,.66f,-.06f),s+new Vector3(.08f,2.72f,-.06f),.062f,.062f,iron,16);foreach(float h in new[]{1.2f,1.9f})b.Clay.Stick(s+new Vector3(.08f,h,-.06f),s+new Vector3(.08f,h+.03f,-.06f),.070f,.070f,iron.Lightened(.1f),16);
            var q=new Transform3D(new Basis(Vector3.Up,-1.0f),s);b.Clay.Block(q*T(0,.36f,.262f),new(.22f,.20f,.03f),iron.Lightened(.08f),.01f);b.Clay.Block(q*T(0,.36f,.280f),new(.14f,.10f,.01f),new("f0a04a"),.006f);b.Clay.Lump(q*T(.08f,.36f,.290f),new(.012f,.012f,.014f),new("c99f4c"),8,5);
            var k=s+new Vector3(-.10f,.67f,.09f);b.Clay.Turned(new(Basis.Identity,k),new[]{(0f,0f),(.09f,0),(.115f,.05f),(.085f,.12f),(.03f,.145f),(.012f,.15f),(.014f,.17f),(0,.175f)},new("c9785a"),18);b.Clay.Stick(k+new Vector3(-.09f,.06f,.03f),k+new Vector3(-.17f,.13f,.06f),.018f,.011f,new("c9785a"),8);for(int i=0;i<6;i++){float a=i*MathF.PI/6,c=(i+1)*MathF.PI/6;b.Clay.Stick(k+new Vector3(MathF.Cos(a)*.08f,.12f+MathF.Sin(a)*.10f,0),k+new Vector3(MathF.Cos(c)*.08f,.12f+MathF.Sin(c)*.10f,0),.007f,.007f,iron,6);}
            b.Furniture(s,new(.56f,.56f));b.Basket(P(-5.15f,-2.72f),.19f,.22f);for(int i=0;i<6;i++)b.Wood.Stick(P(-5.15f-.10f+i*.04f,-2.84f+.03f*(i%2),.14f+.03f*(i%3)),P(-5.15f-.08f+i*.04f,-2.58f,.20f+.03f*(i%3)),.030f,.026f,b.OldWood(),7);
        }
        // Shelves over the bed and beside the window, crowded with small treasures.
        {
            WallShelf(b,new(Basis.Identity,P(-9.62f,-3.37f,1.06f)),1.85f);for(int i=0;i<9;i++){var p=P(-10.42f+i*.20f,-3.25f,1.078f);if(i%4==0)Plush(b,p,new[]{4,1,0}[i/4],.50f,new[]{"f0cf6a","e8c9c0","b98a5c"}[i/4],.1f*i);else if(i%4==1)Snow(b,glass,p,.062f);else if(i%4==2)Mug(b,p,Soft[i%6],1);else b.Treasure(p,.055f,4);}
            WallShelf(b,T(-10.66f,y+1.42f,.92f,MathF.PI/2),1.15f);for(int i=0;i<5;i++){var p=new Vector3(-10.55f,y+1.436f,.46f+i*.23f);if(i==1)PlushTamagochi(b,p,.45f,"b6a3d8",MathF.PI/2);else if(i==3)Pot(b,p,.055f,1);else if(i==2)Snow(b,glass,p,.07f);else Yarn(b,p,.055f,Soft[i]);}
        }
        // A floor lamp, beanbags, an armchair under a heap of blankets.
        {
            var q=new Transform3D(new Basis(Vector3.Up,-2.0f),P(-10.05f,.62f));string c="8fb0a5";b.Cloth.Lump(q*T(0,.24f,0),new(.36f,.16f,.34f),new(c),20,9,.5f);b.Cloth.Lump(q*T(0,.52f,-.27f,0,-.18f),new(.37f,.40f,.13f),new(c),20,10,.5f);foreach(int s in new[]{-1,1})b.Cloth.Lump(q*T(s*.36f,.38f,.02f),new(.10f,.17f,.33f),new Color(c).Darkened(.06f),16,8,.6f);b.Cloth.Lump(q*T(0,.42f,.04f),new(.25f,.07f,.26f),new("efe2c4"),16,7,.5f);
            b.Cloth.Sheet((u,v)=>q*new Vector3(-.30f+u*.56f,v<.35f ? .95f-.02f*u : .95f-(v-.35f)*.95f,v<.35f ? -.40f+v*.55f : -.20f+.10f*MathF.Sin((v-.35f)*2.4f)),14,16,(u,v)=>new(quilt_[((int)(u*5.99f)*3+(int)(v*7.99f)*5)%6]));foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})b.Wood.Block(q*T(x*.30f,.05f,z*.26f),new(.05f,.10f,.05f),b.NewWood(),.01f);
            Plush(b,q*new Vector3(.06f,.47f,.06f),5,.85f,"d98a55",-2.0f);b.Furniture(q.Origin,new(.84f,.80f),-2.0f);
        }
        // The sewing corner: a chest at the foot of the bed with the next friend only half done.
        {
            var q=new Transform3D(Basis.Identity,P(-8.95f,-1.78f));Crate(b,q.Origin,new(.52f,.30f,.34f),.12f,"a67a4d");for(int i=0;i<6;i++)Yarn(b,q*new Vector3(-.15f+(i%3)*.15f,.20f+.06f*(i/3),-.06f+(i/3)*.12f),.065f,new[]{"c9785a","8fb0a5","f0cf6a","c98a8f","8f7aa3","efe2c4"}[i]);Yarn(b,q*new Vector3(.52f,0,.26f),.07f,"c8554a");
            for(int i=0;i<12;i++){float a=i/12f,c=(i+1)/12f;Vector3 W(float u)=>q*new Vector3(.52f+u*.75f,.008f,.26f+.12f*MathF.Sin(u*9));b.Cloth.Stick(W(a),W(c),.006f,.006f,new("c8554a"),5);}foreach(int s in new[]{-1,1})b.Wood.Stick(q*new Vector3(s*.06f,.24f,0),q*new Vector3(s*.16f,.50f,.05f),.007f,.005f,b.NewWood(),6);b.Furniture(q.Origin,new(.54f,.36f),.12f);
        }
        // Soft things everywhere. Nobody tidies up here, and nobody minds.
        Cushions(b,P(-6.95f,1.02f),6,.30f);Cushions(b,P(-7.35f,-2.80f),5,.24f);b.Cushion(P(-6.85f,.28f,.02f),.28f,"c9785a",.9f);b.Cushion(P(-8.85f,-.95f,.02f),.27f,"6f8f86",.2f);
        Rug(b,P(-5.75f,-.35f,.004f),new(.95f,1.35f),1.35f,"6f8f86","efe2c4","c9785a");Rug(b,P(-9.35f,-1.35f,.003f),new(.75f,1.2f),1.45f,"8f7aa3","ead2a4","c98a8f");
        foreach(var (x,z,k,s,c,a,lie) in new[]{(-7.05f,-.95f,1,.85f,"f2c7b8",-.6f,0f),(-8.62f,.95f,3,1.1f,"8fb9c4",2.4f,0f),(-6.10f,-1.45f,5,.72f,"e0a070",.9f,0f),(-6.62f,.62f,0,.75f,"a98260",2.6f,0f),(-10.1f,-1.95f+.28f,4,.8f,"f3d160",.9f,0f),(-5.55f,1.32f,1,1.0f,"cfd8b4",3.9f,0f),(-8.55f,-2.05f,0,.70f,"e3c29a",.4f,1.25f)})Plush(b,P(x,z),k,s,c,a,lie);
        PlushTamagochi(b,P(-6.55f,-.35f),.80f,"8fc3e0",1.9f);PlushTamagochi(b,P(-7.50f,.62f),.70f,"f2b7c2",2.9f);
        // An opened parcel, toys on the way, dishes that wait, one sock.
        {var q=P(-6.95f,-1.72f);Crate(b,q,new(.38f,.24f,.30f),.7f,"c9a27a");for(int i=0;i<14;i++)b.Straw.Blade(q+new Vector3(b.R(-.13f,.13f),.16f,b.R(-.09f,.09f)),q+new Vector3(b.R(-.16f,.16f),.28f,b.R(-.12f,.12f)),q+new Vector3(b.R(-.22f,.22f),.30f,b.R(-.18f,.18f)),.02f,b.Shade("e8d9a8",.06f));Plush(b,q+new Vector3(0,.14f,0),1,.62f,"d6c5e6",.5f);}
        b.Toy(P(-8.55f,-.42f,.004f),3,.4f);b.Toy(P(-7.05f,.02f,.004f),2);b.Toy(P(-9.0f,1.25f),0);b.Toy(P(-6.25f,.18f),1,1.1f);
        foreach(var (x,z,c) in new[]{(-8.75f,-.10f,"c9785a"),(-9.15f,-.55f,"8fb0a5"),(-7.28f,-.92f,"f3ecdc")})Mug(b,P(x,z,.004f),c,x*2);
        foreach(var (x,z,c,a) in new[]{(-8.05f,1.08f,"c8554a",.5f),(-6.0f,-.95f,"6a94b5",2f),(-9.1f,-2.02f+.55f,"e3a84a",1.1f)}){var q=T(x,y+.02f,z,a);b.Cloth.Lump(q,new(.030f,.020f,.085f),new(c),9,6);b.Cloth.Lump(q*T(.03f,0,.07f),new(.055f,.020f,.028f),new(c),9,6);}
        // A little telescope at the front window, on strings: flags, washing and fish-shaped kites.
        {var q=P(-9.98f,-.02f+1.52f);foreach(int i in new[]{0,1,2}){float a=i*MathF.Tau/3+.5f;b.Wood.Stick(q+new Vector3(MathF.Cos(a)*.16f,0,MathF.Sin(a)*.10f),q+Vector3.Up*.55f,.014f,.011f,b.NewWood(),7);}b.Clay.Stick(q+new Vector3(-.02f,.52f,-.16f),q+new Vector3(.03f,.72f,.10f),.030f,.042f,new("c99f4c"),14);}
        Bunting(b,new(West+.1f,y+1.58f,-3.22f),new(-5.35f,y+1.60f,-3.22f),.10f,17,0);Bunting(b,new(-5.35f,y+1.72f,-1.55f),new(-6.95f,y+1.75f,-3.05f),.10f,7,2);Bunting(b,new(West+.1f,y+1.58f,1.62f),new(-5.4f,y+1.58f,1.62f),.10f,16,0);
        // A net under the beam keeps the ones that found no bed.
        {
            var c=new Vector3(-9.4f,y+1.78f,-1.75f);for(int i=0;i<9;i++){float u=i/8f;Vector3 N(float k,float v)=>c+new Vector3(MathF.Sin(k*MathF.Tau)*.36f*MathF.Cos(v*1.35f),-.40f*MathF.Sin(v*1.35f),MathF.Cos(k*MathF.Tau)*.36f*MathF.Cos(v*1.35f));for(int k=0;k<5;k++)b.Wood.Stick(N(u+k*.06f,k/5f),N(u+(k+1)*.06f,(k+1)/5f),.005f,.005f,new("d8c48a"),4);b.Wood.Stick(N(u,0),N(u+.125f,0),.007f,.007f,new("d8c48a"),5);if(i%3==0)b.Wood.Stick(N(u,0),new(c.X,5.50f,c.Z+.05f),.005f,.005f,new("d8c48a"),4);}
            Plush(b,c+new Vector3(-.10f,-.24f,.05f),0,.72f,"c9a27a",.3f);Plush(b,c+new Vector3(.14f,-.22f,-.05f),1,.68f,"b9c7a5",-.4f);PlushTamagochi(b,c+new Vector3(.02f,-.20f,.16f),.55f,"ef9f8f",.1f);
        }
        foreach(var (x,z,up,yaw,w,h,k) in new[]{(-10.15f,Back+.02f,.84f,0f,.30f,.24f,2),(-5.62f,Front-.02f,1.10f,MathF.PI,.34f,.42f,1),(-5.95f,Front-.02f,.86f,MathF.PI,.24f,.28f,2),(-8.45f,Front-.02f,.95f,MathF.PI,.32f,.40f,1)})Frame(b,T(x,y+up,z,yaw),w,h,"f3ecdc",k);
        // The tea table is never empty.
        var tea=P(-8.05f,-.55f,.355f);for(int i=0;i<4;i++)b.Clay.Lump(new(Basis.Identity,tea+new Vector3(-.26f+i*.02f,.02f+i*.035f,-.16f)),new(.055f,.018f,.055f),b.Shade("d19a5c",.05f),12,5);b.Clay.Turned(new(Basis.Identity,tea+new Vector3(.27f,0,-.10f)),new[]{(0f,0f),(.05f,0),(.085f,.05f),(.080f,.05f),(.045f,.01f),(0,.01f)},new("8f7aa3"),16);for(int i=0;i<5;i++)b.Fruit(tea+new Vector3(.27f+MathF.Cos(i*1.3f)*.035f,.02f+.012f*(i%2),-.10f+MathF.Sin(i*1.3f)*.035f),.026f,i%2==0 ? "cf5b45" : "e0a53c");
    }
    private static readonly string[] quilt_={"c98a8f","efe2c4","8fb0a5","e0a956","8f7aa3","e9d9ae"};
    private static void Snow(VillageBuilder b,PieceMesh glass,Vector3 at,float s)
    {b.Wood.Turned(new(Basis.Identity,at),new[]{(0f,0f),(s*.8f,0),(s*.75f,s*.4f),(0,s*.4f)},b.OldWood(),14);b.Clay.Lump(new(Basis.Identity,at+Vector3.Up*s*.62f),new(s*.66f,s*.20f,s*.66f),new("f6f6f2"),12,5);b.Wood.Stick(at+Vector3.Up*s*.6f,at+Vector3.Up*s*1.5f,s*.34f,s*.02f,new("6f9a68"),8);glass.Lump(new(Basis.Identity,at+Vector3.Up*s*1.15f),new(s*.92f,s*.92f,s*.92f),new(.85f,.94f,.96f,.22f),16,10);}
}
