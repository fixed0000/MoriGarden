using System;
using Godot;
using static Mori.VillageBuilder;

namespace Mori;

// The large furniture of the home upstairs: more of it than the room was ever meant for, so one has to squeeze through.
internal static partial class VillageCentre
{
    private static void BigHome(VillageBuilder b,PieceMesh glass)
    {
        const float y=Up;Vector3 P(float x,float z,float up=0)=>new(x,y+up,z);const string dark="7f5c3a",warm="a67a4d",pale="c0935f";var brass=new Color("c99f4c");
        void Box(Transform3D q,float x,float h,float z,float w,float t,float d,string tint,float bevel=.01f)=>b.Wood.Block(q*T(x,h,z),new(w,t,d),b.Shade(tint,.05f),bevel);
        // A bookcase up to the slope of the roof, between the two small windows.
        {
            var q=T(-8.42f,y,1.60f,MathF.PI);Box(q,0,.86f,-.15f,1.14f,1.72f,.03f,dark);foreach(int s in new[]{-1,1})Box(q,s*.555f,.86f,0,.04f,1.74f,.33f,warm);Box(q,0,1.75f,.01f,1.22f,.05f,.38f,warm,.015f);
            for(int j=0;j<5;j++)
            {
                float h=.06f+j*.335f;Box(q,0,h,0,1.10f,.03f,.32f,warm,.006f);float x=-.52f;
                if(j==2){b.Clay.Lump(q*T(-.38f,h+.15f,.02f),new(.10f,.10f,.10f),new("8fb9c4"),18,11);b.Clay.Stick(q*new Vector3(-.38f,h+.02f,.02f),q*new Vector3(-.38f,h+.06f,.02f),.05f,.02f,brass,12);Jar(b,glass,q*new Vector3(-.17f,h+.016f,.02f),1.3f,"d8b25f");Model(b,q*T(.20f,h+.016f,.03f));x=.45f;}
                while(x<.50f){float w=b.R(.028f,.058f),tall=b.R(.19f,.27f);if(b.Maybe(.09f)){x+=.06f;continue;}b.Clay.Block(q*T(x+w*.5f,h+.016f+tall*.5f,.03f,0,0,b.Maybe(.14f) ? -.15f : 0),new(w-.004f,tall,.21f),b.Shade(Soft[b.Chance.Next(6)],.14f),.004f);x+=w;}
            }
            Papers(b,q*new Vector3(-.3f,1.775f,0),.16f,.2f,.22f);b.Basket(q*new Vector3(.28f,1.775f,0),.15f,.14f);b.Furniture(q.Origin,new(1.18f,.38f));
        }
        // A heavy writing desk under the window, a typewriter on it, the chair pushed back.
        {
            var q=T(-7.12f,y,1.47f,MathF.PI);Box(q,0,.745f,0,1.24f,.05f,.60f,pale,.014f);
            foreach(int s in new[]{-1,1}){Box(q,s*.43f,.36f,-.02f,.34f,.70f,.52f,warm,.012f);for(int i=0;i<3;i++){Box(q,s*.43f,.14f+i*.22f,.245f,.29f,.19f,.02f,pale,.008f);b.Clay.Lump(q*T(s*.43f,.14f+i*.22f,.262f),new(.014f,.014f,.012f),brass,8,5);}}
            var m=q*T(-.05f,.77f,.04f,.08f);var iron=new Color("46585a");b.Clay.Block(m*T(0,.05f,0),new(.30f,.10f,.25f),iron,.02f);b.Clay.Block(m*T(0,.12f,-.06f),new(.26f,.06f,.12f),iron.Lightened(.06f),.015f);b.Clay.Stick(m*new Vector3(-.19f,.165f,-.08f),m*new Vector3(.19f,.165f,-.08f),.022f,.022f,new("2f3638"),12);b.Clay.Block(m*T(0,.25f,-.09f,0,-.18f),new(.20f,.19f,.003f),new("f6efdd"),.001f);
            for(int r=0;r<3;r++)for(int i=0;i<8;i++)b.Clay.Lump(m*T(-.105f+i*.030f,.105f-r*.012f,.045f+r*.028f),new(.010f,.006f,.010f),new("efe6d0"),7,4);
            Papers(b,q*new Vector3(.42f,.77f,-.06f),.24f,.1f,.20f);Books(b,q*new Vector3(-.45f,.77f,-.10f),5,.3f,.15f);Mug(b,q*new Vector3(.24f,.77f,.18f),"c9785a",1);Sheets(b,q*new Vector3(-.36f,.77f,.16f),.08f,3);
            b.Clay.Turned(q*T(.18f,.77f,-.18f),new[]{(.07f,0f),(.06f,.02f),(0,.025f)},brass,14);b.Clay.Stick(q*new Vector3(.18f,.78f,-.18f),q*new Vector3(.18f,1.06f,-.16f),.010f,.009f,brass,8);b.Clay.Turned(q*T(.18f,1.02f,-.15f),new[]{(.11f,0f),(.05f,.10f),(.02f,.11f)},new("6f9a80"),16);
            b.Furniture(q.Origin,new(1.26f,.62f));Chair(b,P(-7.02f,.86f),MathF.PI-.35f,"6f8f86");
        }
        // A chest of drawers with a round mirror; one drawer never closes.
        {
            var q=T(-5.78f,y,1.38f,MathF.PI+.10f);Box(q,0,.42f,0,.96f,.80f,.42f,warm,.014f);Box(q,0,.84f,.01f,1.04f,.045f,.48f,pale,.014f);
            for(int i=0;i<3;i++){float open=i==1 ? .10f : 0;Box(q,0,.17f+i*.245f,.215f+open*.5f,.88f,.215f,.02f+open,pale,.008f);foreach(int s in new[]{-1,1})b.Clay.Lump(q*T(s*.24f,.17f+i*.245f,.238f+open),new(.017f,.017f,.014f),brass,8,5);}
            b.Cloth.Lump(q*T(-.14f,.53f,.24f),new(.17f,.05f,.07f),new("e0a956"),12,6);b.Cloth.Lump(q*T(.18f,.54f,.27f,.3f),new(.10f,.07f,.07f),new("8f7aa3"),12,6);
            b.Clay.Lump(q*T(0,1.25f,-.14f,0,-.08f),new(.29f,.33f,.016f),b.Shade("8a6239",.03f),26,7);b.Clay.Lump(q*T(0,1.25f,-.127f,0,-.08f),new(.25f,.29f,.014f),new("bcd3d6"),26,7);foreach(int s in new[]{-1,1})b.Wood.Stick(q*new Vector3(s*.31f,.86f,-.14f),q*new Vector3(s*.31f,1.28f,-.14f),.020f,.015f,b.NewWood(),8);
            Pot(b,q*new Vector3(-.40f,.865f,.03f),.07f,1);Jar(b,glass,q*new Vector3(.38f,.865f,.06f),1.1f,"c98a8f");Jar(b,glass,q*new Vector3(.27f,.865f,.13f),.8f,"8fb0a5");b.Basket(q*new Vector3(.02f,.865f,.12f),.10f,.06f);b.Furniture(q.Origin,new(1.02f,.50f),.10f);
        }
        // A small sofa with its back to the bookcase, and the one bear who is allowed to sit there.
        {
            var q=T(-8.60f,y,.94f,MathF.PI-.05f);const string c="b5695a";foreach(int s in new[]{-1,1})foreach(int k in new[]{-1,1})b.Wood.Stick(q*new Vector3(s*.52f,0,k*.20f),q*new Vector3(s*.50f,.13f,k*.19f),.018f,.026f,b.NewWood(),7);
            b.Cloth.Lump(q*T(0,.20f,0),new(.60f,.10f,.29f),new Color(c).Darkened(.08f),24,8,.35f);foreach(int s in new[]{-1,1})b.Cloth.Lump(q*T(s*.26f,.32f,.03f),new(.265f,.075f,.25f),b.Shade(c,.03f),20,8,.5f);b.Cloth.Lump(q*T(0,.50f,-.24f,0,-.12f),new(.59f,.29f,.10f),new(c),24,10,.4f);foreach(int s in new[]{-1,1})b.Cloth.Lump(q*T(s*.60f,.34f,.01f),new(.085f,.18f,.30f),new Color(c).Darkened(.05f),16,9,.6f);
            b.Cushion(q*new Vector3(.34f,.38f,.02f),.17f,"d8b25f",.5f);Plush(b,q*new Vector3(-.28f,.38f,.02f),0,1.15f,"c79a68",MathF.PI+.15f);b.Cloth.Sheet((u,v)=>q*new Vector3(.10f+u*.34f,.80f-.02f*MathF.Cos(u*9)-MathF.Max(0,v-.3f)*.55f,-.33f+v*.28f),10,12,(u,v)=>new(quilt_[((int)(u*4.99f)*3+(int)(v*5.99f)*5)%6]));b.Furniture(q.Origin,new(1.34f,.62f));
        }
        // Travelling trunks, one on the other, with a gramophone on top.
        {
            var q=T(-7.30f,y,-3.10f,.06f);string[] tints={"8a5a3c","5f7f6a"};
            for(int i=0;i<2;i++){float w=.58f-.06f*i,h=.32f-.05f*i,low=i*.32f;var t=q*T(.01f*i,low+h*.5f,0,i*.14f);b.Wood.Block(t,new(w,h,.44f-.03f*i),b.Shade(tints[i],.03f),.03f);foreach(int s in new[]{-1,1}){b.Wood.Block(t*T(s*w*.30f,0,0),new(.045f,h+.012f,.45f-.03f*i),b.Shade("c9a27a",.03f),.008f);b.Clay.Block(t*T(s*w*.30f,h*.10f,.226f-.015f*i),new(.05f,.05f,.012f),brass,.004f);}}
            var g=q*T(0,.60f,0,.25f);b.Wood.Block(g*T(0,.065f,0),new(.34f,.13f,.32f),b.Shade(dark,.03f),.015f);b.Clay.Turned(g*T(0,.135f,.02f),new[]{(.13f,0f),(.13f,.010f),(.03f,.012f),(0,.012f)},new("2b2a2c"),26);var horn=new Transform3D(new Basis(Vector3.Right,.85f),new(0,.34f,-.10f));b.Clay.Stick(g*new Vector3(0,.13f,-.13f),g*new Vector3(0,.34f,-.11f),.014f,.018f,brass,9);b.Clay.Turned(g*horn,new[]{(.018f,0f),(.03f,.08f),(.065f,.17f),(.15f,.25f),(.145f,.252f),(.055f,.17f),(.012f,.05f)},brass,20);b.Furniture(q.Origin,new(.62f,.48f));
        }
    }
    // A little ship somebody has been building for a long time.
    private static void Model(VillageBuilder b,Transform3D p)
    {
        b.Wood.Block(p*T(0,.012f,0),new(.24f,.02f,.07f),b.OldWood(),.005f);b.Wood.Lump(p*T(0,.06f,0),new(.14f,.035f,.040f),b.Shade("a8703f",.04f),16,7,.7f);
        foreach(float x in new[]{-.06f,.05f}){b.Wood.Stick(p*new Vector3(x,.07f,0),p*new Vector3(x,.25f,0),.005f,.003f,b.NewWood(),5);b.Cloth.Sheet((u,v)=>p*new Vector3(x+.022f*MathF.Sin(u*MathF.PI)*MathF.Sin(v*MathF.PI)+.006f,.24f-v*.13f,(u-.5f)*(.09f+.04f*v)),5,5,(_,_)=>new("f3ecdc"));}
    }
}
