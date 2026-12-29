using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// What the title screen and the pause menu share: paper, buttons, and the name of the game written by hand.
internal static class GameMenu
{
    internal static readonly Color Paper=new("fbf4e2"),Ink=new("2c4340"),Faint=new("6d7f74"),Line=new("dccfae"),Leaf=new("2f6f5b"),LeafOver=new("3b8a70"),Sun=new("f6c945"),Cream=new("fffaf0");
    internal static StyleBoxFlat Style(Color color,int corner,Color? border=null,int width=0)
    {
        var style=new StyleBoxFlat { BgColor=color,AntiAliasing=true,ContentMarginLeft=14,ContentMarginRight=14,ContentMarginTop=6,ContentMarginBottom=6 };style.SetCornerRadiusAll(corner);
        if(border is {} edge){style.BorderColor=edge;style.SetBorderWidthAll(width);}
        return style;
    }
    internal static Panel Card(Control parent,Rect2 at)
    {
        var card=new Panel { Position=at.Position,Size=at.Size,MouseFilter=Control.MouseFilterEnum.Stop };var style=Style(Paper,20,Line,2);
        style.ShadowColor=new(.05f,.12f,.1f,.35f);style.ShadowSize=16;style.ShadowOffset=new(0,6);card.AddThemeStyleboxOverride("panel",style);parent.AddChild(card);return card;
    }
    internal static Label Say(Control parent,string text,int size,Rect2 at,Color color,bool wrap=false)
    {
        var label=new Label { Text=text,Position=at.Position,Size=at.Size,MouseFilter=Control.MouseFilterEnum.Ignore };if(wrap)label.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",color);parent.AddChild(label);label.Size=at.Size;return label;
    }
    // A button on paper; a strong one is what most people come for.
    internal static void Dress(Button button,bool strong=false,int size=16)
    {
        Color plain=strong ? Leaf : new("efe5c9"),over=strong ? LeafOver : new("fffbef"),text=strong ? Cream : Ink;
        button.AddThemeStyleboxOverride("normal",Style(plain,12,strong ? Leaf : Line,1));button.AddThemeStyleboxOverride("hover",Style(over,12,strong ? LeafOver : Leaf,1));
        button.AddThemeStyleboxOverride("pressed",Style(over,12,Sun,2));button.AddThemeStyleboxOverride("hover_pressed",Style(over,12,Sun,2));
        button.AddThemeStyleboxOverride("focus",Style(new(0,0,0,0),12,Sun,3));button.AddThemeStyleboxOverride("disabled",Style(new(plain,.45f),12,new(Line,.5f),1));
        foreach(string state in new[]{"font_color","font_hover_color","font_pressed_color","font_focus_color","font_hover_pressed_color"})button.AddThemeColorOverride(state,text);
        button.AddThemeColorOverride("font_disabled_color",new(text,.45f));button.AddThemeFontSizeOverride("font_size",size);
    }
    internal static void Dress(ItemList list)
    {
        list.AddThemeStyleboxOverride("panel",Style(new("f4ead0"),12,Line,1));list.AddThemeStyleboxOverride("focus",Style(new(0,0,0,0),12,Sun,2));
        foreach(string state in new[]{"selected","selected_focus","hovered_selected","hovered_selected_focus"})list.AddThemeStyleboxOverride(state,Style(Leaf,8));
        list.AddThemeStyleboxOverride("hovered",Style(new("fffbef"),8));
        list.AddThemeColorOverride("font_color",Ink);list.AddThemeColorOverride("font_hovered_color",Ink);list.AddThemeColorOverride("font_selected_color",Cream);list.AddThemeColorOverride("font_hovered_selected_color",Cream);
        list.AddThemeColorOverride("guide_color",new(0,0,0,0));list.AddThemeConstantOverride("v_separation",7);
    }
    internal static void Dress(CheckButton toggle)
    {
        foreach(string state in new[]{"font_color","font_hover_color","font_pressed_color","font_focus_color","font_hover_pressed_color"})toggle.AddThemeColorOverride(state,Ink);
        foreach(string state in new[]{"normal","hover","pressed","hover_pressed"})toggle.AddThemeStyleboxOverride(state,new StyleBoxEmpty());
        foreach(var (state,on) in new[]{("checked",true),("unchecked",false),("checked_disabled",true),("unchecked_disabled",false)})toggle.AddThemeIconOverride(state,Switch(on));
        toggle.AddThemeStyleboxOverride("focus",Style(new(0,0,0,0),10,Sun,2));toggle.AddThemeFontSizeOverride("font_size",16);
    }
    // A small switch, green with its knob to the right when it is on.
    private static ImageTexture Switch(bool on)
    {
        const int w=46,h=26;var picture=Image.CreateEmpty(w,h,false,Image.Format.Rgba8);Color back=on ? Leaf : new("b9ac8a");
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)
        {
            var p=new Vector2(x+.5f,y+.5f);float r=h/2f-1;
            float bar=Mathf.Clamp(r-p.DistanceTo(new(Mathf.Clamp(p.X,h/2f,w-h/2f),h/2f))+.5f,0,1),knob=Mathf.Clamp(r-3-p.DistanceTo(new(on ? w-h/2f : h/2f,h/2f))+.5f,0,1);
            picture.SetPixel(x,y,new(back.Lerp(Cream,knob),bar));
        }
        return ImageTexture.CreateFromImage(picture);
    }
    internal static void Dress(HSlider slider)
    {
        StyleBoxFlat Bar(Color color){var style=Style(color,4);style.ContentMarginTop=style.ContentMarginBottom=4;return style;}
        slider.AddThemeStyleboxOverride("slider",Bar(new("d8cba8")));slider.AddThemeStyleboxOverride("grabber_area",Bar(Leaf));slider.AddThemeStyleboxOverride("grabber_area_highlight",Bar(LeafOver));
        var round=new Gradient { InterpolationMode=Gradient.InterpolationModeEnum.Linear,Offsets=new[]{0f,.62f,.70f,.90f,1f},Colors=new[]{Cream,Cream,Leaf,Leaf,new Color(Leaf,0)} };
        var knob=new GradientTexture2D { Gradient=round,Width=24,Height=24,Fill=GradientTexture2D.FillEnum.Radial,FillFrom=new(.5f,.5f),FillTo=new(1,.5f) };
        foreach(string state in new[]{"grabber","grabber_highlight","grabber_disabled"})slider.AddThemeIconOverride(state,knob);
        slider.AddThemeStyleboxOverride("focus",Style(new(0,0,0,0),8,Sun,2));
    }

    // Two short taps of wood: moving through a menu, and choosing.
    internal static AudioStreamWav Tap(float pitch,float seconds)
    {
        const int rate=22050;var data=new byte[(int)(seconds*rate)*2];
        for(int i=0;i<data.Length/2;i++)
        {
            float t=(float)i/rate;short value=(short)((Mathf.Sin(Mathf.Tau*pitch*t)+.4f*Mathf.Sin(Mathf.Tau*pitch*2.7f*t))*Mathf.Exp(-t*60)*Mathf.Min(1,t/.002f)*4200);
            data[2*i]=(byte)value;data[2*i+1]=(byte)(value>>8);
        }
        return new AudioStreamWav { Format=AudioStreamWav.FormatEnum.Format16Bits,MixRate=rate,Data=data };
    }
}

// "MoriGarden", written with one brush, letter after letter.
internal sealed partial class MenuLogo : Control
{
    private const float Unit=74,Width=15;
    private readonly List<(Vector2[] Points,float Length)> strokes=new();
    private Vector2 dot;
    private float total,shown;
    internal bool Written=>shown>=total+60;

    public override void _Ready()
    {
        MouseFilter=MouseFilterEnum.Ignore;float x=0;int n=0;
        static Vector2[] Arc(float cx,float cy,float rx,float ry,float from,float to)
        {
            int steps=Math.Max(6,(int)(Mathf.Abs(to-from)/9));
            return Enumerable.Range(0,steps+1).Select(i=>{float a=Mathf.DegToRad(Mathf.Lerp(from,to,(float)i/steps));return new Vector2(cx+rx*Mathf.Cos(a),cy+ry*Mathf.Sin(a));}).ToArray();
        }
        static Vector2[] Path(params float[] at)=>Enumerable.Range(0,at.Length/2).Select(i=>new Vector2(at[2*i],at[2*i+1])).ToArray();
        void Letter(float wide,params Vector2[][] parts)
        {
            // A hand does not set every letter at the same height.
            float tilt=Mathf.DegToRad(new[]{-2f,3,-3,2,2.5f,-3,2,-2,3,-2}[n%10]),lift=new[]{0f,.03f,-.02f,.02f,0,.03f,-.03f,.02f,-.02f,.02f}[n%10];n++;
            foreach(var part in parts)
            {
                var points=part.Select(p=>(p.Rotated(tilt)+new Vector2(x,lift))*Unit+new Vector2(18,1.75f*Unit)).ToArray();float length=0;
                for(int i=1;i<points.Length;i++)length+=points[i].DistanceTo(points[i-1]);
                strokes.Add((points,length));total+=length;
            }
            x+=wide;
        }
        var stem=Path(0,-1,0,0);
        Letter(1.86f,Path(0,0,.05f,-.8f,.14f,-1.52f,.44f,-.95f,.74f,-.5f,1.06f,-.98f,1.36f,-1.52f,1.45f,-.8f,1.5f,0));
        Letter(1.32f,Arc(.5f,-.5f,.49f,.5f,-80,285));
        Letter(.80f,stem,Arc(.44f,-.44f,.44f,.52f,180,300));
        dot=new Vector2(x+.02f,-1.42f)*Unit+new Vector2(18,1.75f*Unit);
        Letter(.42f,stem);
        Letter(1.80f,Arc(.76f,-.77f,.74f,.79f,-42,-360).Concat(Path(1.5f,-.70f,.92f,-.70f)).ToArray());
        Letter(1.36f,Arc(.46f,-.5f,.45f,.49f,-30,-385),Path(.93f,-1,.93f,0));
        Letter(.80f,stem,Arc(.44f,-.44f,.44f,.52f,180,300));
        Letter(1.38f,Arc(.46f,-.5f,.45f,.49f,-30,-385),Path(.94f,-1.6f,.94f,0));
        Letter(1.28f,Path(.06f,-.52f,.5f,-.54f,.93f,-.55f).Concat(Arc(.49f,-.5f,.46f,.5f,-8,-318)).ToArray());
        Letter(1.0f,stem,Arc(.44f,-.46f,.42f,.52f,180,360).Concat(Path(.87f,-.2f,.87f,0)).ToArray());
        CustomMinimumSize=Size=new(x*Unit+30,2.1f*Unit);
    }
    internal void Begin(bool whole=false){shown=whole ? 1e6f : 0;QueueRedraw();}
    public override void _Process(double delta)
    {
        if(!IsVisibleInTree() || Written)return;
        shown+=(float)delta*1500;QueueRedraw();
    }
    public override void _Draw()
    {
        foreach(int layer in new[]{0,1,2})
        {
            Color color=layer==0 ? new(.04f,.14f,.12f,.35f) : layer==1 ? new("28594b") : new("fffaf0");float width=layer==2 ? Width : Width+9;var move=layer==0 ? new Vector2(3,8) : Vector2.Zero;float left=shown;
            foreach(var (points,length) in strokes)
            {
                if(left<=0)break;
                var part=Part(points,Math.Min(left,length),move);left-=length;
                if(part.Length>1)DrawPolyline(part,color,width,true);
                foreach(var p in part)DrawCircle(p,width/2,color,true,-1,true);
            }
            // The dot of the "i" is the drop above a Pet.
            float grown=Mathf.Clamp((shown-total)/60,0,1);if(grown<=0)continue;
            float r=(layer==2 ? 11 : 15.5f)*grown*(1+.35f*Mathf.Sin(grown*Mathf.Pi));var c=dot+move;var fill=layer==2 ? GameMenu.Sun : color;
            DrawCircle(c,r,fill,true,-1,true);DrawColoredPolygon(new[]{c+new Vector2(-r*.93f,-r*.36f),c+new Vector2(0,-r*2.15f),c+new Vector2(r*.93f,-r*.36f)},fill);
        }
    }
    private static Vector2[] Part(Vector2[] points,float length,Vector2 move)
    {
        var part=new List<Vector2>{points[0]+move};
        for(int i=1;i<points.Length && length>0;i++)
        {
            float step=points[i].DistanceTo(points[i-1]);
            part.Add((step<=length ? points[i] : points[i-1].Lerp(points[i],length/step))+move);length-=step;
        }
        return part.ToArray();
    }
}
