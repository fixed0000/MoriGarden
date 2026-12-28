using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The page of stamps: twenty things that can happen on a walk. An empty place only says where to look.
internal sealed partial class ExpeditionJournalUi
{
    private readonly Dictionary<string,(Panel Card,Stamp Picture,Label Title,Label Text,Label When)> stamps=new(StringComparer.Ordinal);
    private Control momentsPage=null!;
    private Button momentsTab=null!;
    internal bool MomentsOpen=>Open && momentsPage.Visible;
    internal string MomentText(string id)=>stamps[id] is var s ? s.Title.Text+" | "+s.Text.Text+" | "+s.When.Text : "";
    private void BuildMoments()
    {
        for(int i=0;i<ExpeditionMoments.All.Count;i++)
        {
            var moment=ExpeditionMoments.All[i];int page=i/10,cell=i%10;
            var at=new Vector2((page==0 ? 46 : 572)+cell%2*238,94+cell/2*108);
            var card=Box(momentsPage,new(at.X,at.Y,232,102),new("fbf6e8"),10,Line,1);
            var picture=Add(card,new Stamp { Moment=moment,MouseFilter=Control.MouseFilterEnum.Ignore },new(8,7,88,88));
            var title=Wrapped(card,"",15,new(102,4,126,38),Ink);title.AddThemeConstantOverride("line_spacing",-3);title.VerticalAlignment=VerticalAlignment.Center;
            var text=Wrapped(card,"",13,new(102,45,126,36),Faint);text.AddThemeConstantOverride("line_spacing",-1);var when=Wrapped(card,"",11,new(102,81,126,18),Faint);
            stamps[moment.Id]=(card,picture,title,text,when);
        }
    }
    internal void TurnToMoments()
    {
        if(owner==null)return;
        HidePhotos();HideGifts();findsPage.Hide();mapPage.Hide();petsPage.Hide();ClearPortrait();momentsPage.Show();stage.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;
        foreach(var (tab,open) in new[]{(findsTab,false),(petsTab,false),(momentsTab,true),(mapTab,false)})Dress(tab,open ? new Color("ffffff") : new("ece0c2"),new("fbf6e8"),Red);
        var names=Household(owner).ToDictionary(p=>p.Id,p=>p.State.Name,StringComparer.Ordinal);
        foreach(var moment in ExpeditionMoments.All)
        {
            var (card,picture,title,text,when)=stamps[moment.Id];bool seen=owner.Expedition.Moments.TryGetValue(moment.Id,out var record);
            card.AddThemeStyleboxOverride("panel",Style(seen ? new("fffdf4") : new("efe5cb"),10,seen ? new Color(moment.Color).Lerp(Line,.45f) : Line,seen ? 2 : 1));
            picture.Seen=seen;picture.QueueRedraw();
            title.Text=seen ? moment.Title : "?";title.AddThemeColorOverride("font_color",seen ? Ink : Faint);
            text.Text=seen ? ExpeditionMoments.Says(moment,names.GetValueOrDefault(record!.Pet)) : moment.Hint;
            when.Text=seen ? record!.Times>1 ? $"{record.Times} times" : "Once so far" : "";
        }
        progressText.Text=$"Windfall Meadow  ·  {ExpeditionMoments.Seen(owner.Expedition)} of {ExpeditionMoments.All.Count} moments";
    }

    // A round stamp with a drawn sign; without the moment only its dashed place.
    private sealed partial class Stamp : Control
    {
        internal ExpeditionMoment Moment { get; init; }=null!;
        internal bool Seen;
        private static readonly Color Light=new("fffaf0"),Shade=new(0,0,0,.18f);
        private Vector2 centre;
        private Vector2 P(float x,float y)=>centre+new Vector2(x,y);
        private void Dot(float x,float y,float r,Color c)=>DrawCircle(P(x,y),r,c,true,-1,true);
        private void Bar(float x1,float y1,float x2,float y2,float w,Color c)=>DrawLine(P(x1,y1),P(x2,y2),c,w,true);
        private void Shape(Color c,params float[] xy){var points=new Vector2[xy.Length/2];for(int i=0;i<points.Length;i++)points[i]=P(xy[2*i],xy[2*i+1]);DrawColoredPolygon(points,c);DrawPolyline(points.Append(points[0]).ToArray(),c,1,true);}
        private void Ring(float x,float y,float r,float from,float to,float w,Color c)=>DrawArc(P(x,y),r,from,to,28,c,w,true);
        // A little Pet: a round head on a small body with its orb.
        private void Pet(float x,float y,float s,Color c){Dot(x,y,8*s,c);Dot(x,y+10*s,5*s,c);Dot(x,y-12.5f*s,2.2f*s,c);}
        private void Drop(float x,float y,float s,Color c){Dot(x,y,3*s,c);Shape(c,x-2.7f*s,y-1.2f*s,x+2.7f*s,y-1.2f*s,x,y-7*s);}
        public override void _Draw()
        {
            centre=Size/2;var ink=new Color(Moment.Color);
            if(!Seen){for(int i=0;i<20;i++)DrawArc(centre,39,i*Mathf.Tau/20,(i+.55f)*Mathf.Tau/20,5,new("c9b992"),2,true);return;}
            DrawCircle(centre+new Vector2(1.5f,2.5f),42,Shade,true,-1,true);DrawCircle(centre,42,ink,true,-1,true);DrawArc(centre,37,0,Mathf.Tau,60,new(Light,.75f),1.6f,true);
            switch(Moment.Id)
            {
                case "rainbow": int band=0;foreach(string c in new[]{"f08a7a","f6d27a","a9dc9a","9fd0f2"})Ring(0,12,27-5*band++,Mathf.Pi,Mathf.Tau,5,new(c));Pet(0,9,.8f,Light);break;
                case "rain-dance": Pet(0,2,1.1f,Light);Bar(-6,12,-17,3,3.4f,Light);Bar(6,12,17,3,3.4f,Light);foreach(var (x,y) in new[]{(-21f,-11f),(-10f,-22f),(11f,-20f),(23f,-7f),(-24f,14f),(24f,16f)})Drop(x,y,.9f,new("bfe0f5"));break;
                case "shelter": Bar(0,-4,0,22,6,new("d9b98a"));Dot(-10,-10,12,Light);Dot(10,-10,12,Light);Dot(0,-18,13,Light);Pet(15,12,.62f,new("ffe08a"));foreach(var x in new[]{-27f,27f})Drop(x,6,.8f,new("bfe0f5"));break;
                case "puddle": DrawSetTransform(centre+new Vector2(0,20),0,new(1,.32f));DrawCircle(Vector2.Zero,25,new("bfe6ec"),true,-1,true);DrawSetTransform(Vector2.Zero);Pet(0,-8,1,Light);foreach(var (x,y) in new[]{(-20f,8f),(-26f,0f),(20f,8f),(26f,0f)})Drop(x,y,.9f,new("e4f6f8"));break;
                case "butterfly": Pet(0,13,1,Light);Shape(new("ffe08a"),-1,-10,-15,-26,-19,-12);Shape(new("ffe08a"),1,-10,15,-26,19,-12);Shape(new("f6c65e"),-1,-9,-13,-10,-9,-1);Shape(new("f6c65e"),1,-9,13,-10,9,-1);break;
                case "firefly": Pet(0,13,1,Light);Dot(0,-15,15,new(1,1,.55f,.22f));Dot(0,-15,9,new(1,1,.55f,.4f));Dot(0,-15,4.5f,new("f4ff9a"));foreach(var (x,y) in new[]{(-23f,-6f),(22f,-2f),(17f,-24f)})Dot(x,y,1.8f,new("f4ff9a"));break;
                case "song": Fire(-9);Dot(13,4,5,Light);Bar(17.5f,4,17.5f,-18,2.8f,Light);Bar(17.5f,-18,25,-12,4,Light);break;
                case "story": Fire(-13);Shape(Light,2,-22,27,-22,27,-3,14,-3,8,5,8,-3,2,-3);foreach(var x in new[]{8f,14.5f,21f})Dot(x,-12.5f,2,ink);break;
                case "berries": Dot(-9,8,10,new("ffd0dc"));Dot(10,10,10,new("ffd0dc"));Bar(-8,-2,2,-20,2.4f,Light);Bar(9,0,2,-20,2.4f,Light);Shape(new("bfe0a0"),2,-20,20,-26,23,-15,10,-13);Dot(-12,5,2.4f,Light);Dot(7,7,2.4f,Light);break;
                case "night": Ring(0,0,24,0,Mathf.Tau,1.2f,new(1,1,1,.3f));Shape(new("bff0ff"),-7,18,-11,-3,0,-20,11,-3,7,18);Shape(Light,-2,16,-5,-2,0,-14,1,-2);foreach(var (x,y) in new[]{(-24f,-10f),(22f,-15f),(-18f,14f),(24f,9f)}){Bar(x-3,y,x+3,y,1.4f,Light);Bar(x,y-3,x,y+3,1.4f,Light);}break;
                case "bridge": Bar(-30,14,-9,14,5,new("e6cba0"));Bar(9,14,30,14,5,new("e6cba0"));foreach(var x in new[]{-24f,-14f,14f,24f})Bar(x,14,x,26,3,new("e6cba0"));Pet(0,-9,.95f,Light);Ring(0,14,19,Mathf.Pi+.5f,Mathf.Tau-.5f,1.6f,new(Light,.6f));break;
                case "stones": foreach(var (x,y) in new[]{(-22f,18f),(1f,14f),(23f,18f)}){DrawSetTransform(centre+new Vector2(x,y),0,new(1,.45f));DrawCircle(Vector2.Zero,9.5f,new("dfe7ea"),true,-1,true);}DrawSetTransform(Vector2.Zero);Pet(1,-8,.95f,Light);Ring(-11,12,12,Mathf.Pi+.4f,Mathf.Tau-.4f,1.6f,new(Light,.6f));break;
                case "dared": Bar(-13,24,-13,-24,3.4f,Light);Shape(new("fff0c0"),-12,-24,20,-15,-12,-5);Pet(9,8,.85f,Light);break;
                case "animal": Dot(0,9,12,Light);Dot(-14,-3,5.2f,Light);Dot(-5,-13,5.6f,Light);Dot(6,-13,5.6f,Light);Dot(15,-3,5.2f,Light);break;
                case "called": Pet(-9,4,1.05f,Light);Bar(-3,14,7,4,3.2f,Light);Bar(17,-22,17,-4,5,new("ffe08a"));Dot(17,5,3.2f,new("ffe08a"));break;
                case "wind": Pet(-4,2,1.05f,Light);Bar(-10,11,-25,5,3.6f,Light);Bar(2,11,17,5,3.6f,Light);foreach(var (x,y,l) in new[]{(-27f,-16f,17f),(5f,-23f,18f),(8f,22f,18f)}){Bar(x,y,x+l,y,2,new(Light,.85f));Ring(x+l,y-3.5f,3.5f,-Mathf.Pi,Mathf.Pi*.5f,2,new(Light,.85f));}Shape(new("ffe08a"),20,-6,27,-11,30,-4,24,-1);break;
                case "photo": Shape(Light,-26,-15,26,-15,26,21,-26,21);Shape(Light,-9,-15,-6,-22,6,-22,9,-15);Dot(0,3,13.5f,ink);Dot(0,3,10,new("bfe0f5"));Dot(-3.5f,-.5f,3,Light);Dot(19.5f,-8.5f,2.6f,ink);break;
                case "seek": Bar(-8,25,-8,-10,13,new("d9b98a"));Dot(-16,-15,11,Light);Dot(0,-15,11,Light);Dot(-8,-23,10,Light);Pet(9,8,.85f,new("ffe08a"));Bar(23,-14,23,0,4.4f,Light);Dot(23,7.5f,2.8f,Light);break;
                case "well-hidden": Shape(new("cfd6d2"),-25,22,-22,2,-9,-8,8,-6,22,6,26,22);Dot(-6,-10,7,new("ffe08a"));Dot(-6,-21,2,new("ffe08a"));Shape(new("cfd6d2"),-20,8,-9,-4,8,-4,16,8);Dot(-8.5f,-11,1.5f,ink);Dot(-3.5f,-11,1.5f,ink);foreach(var (x,y,r) in new[]{(16f,-15f,5f)}){Ring(x,y,r,-Mathf.Pi,Mathf.Pi*.4f,2.6f,Light);Bar(x+1.5f,y+4.7f,x+1,y+9,2.6f,Light);Dot(x+1,y+13.5f,1.8f,Light);}break;
                default: Pet(-11,2,.95f,Light);Pet(11,2,.95f,new("ffe08a"));Bar(-7,24,7,24,2,new(Light,.7f));Dot(-2.6f,-19,3.6f,new("ff9fb0"));Dot(2.6f,-19,3.6f,new("ff9fb0"));Shape(new("ff9fb0"),-6,-17.5f,6,-17.5f,0,-10);break;
            }
        }
        private void Fire(float x)
        {
            Bar(x-10,23,x+10,17,4,new("e6cba0"));Bar(x-10,17,x+10,23,4,new("e6cba0"));
            Shape(new("ffb648"),x-9,14,x-11,2,x-3,-5,x,-17,x+7,-4,x+11,4,x+8,14);Shape(new("fff0a8"),x-4,14,x-5,6,x,-3,x+5,6,x+4,14);
        }
    }
}
