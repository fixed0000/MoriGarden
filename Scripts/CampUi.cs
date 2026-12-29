using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The quiet strip at the bottom of the camp: who does what, and what the player can do.
internal sealed partial class CampUi : CanvasLayer
{
    internal Action<int>? Pick;
    internal Action? Feed,Stroke,Journal,Wood,Leave;
    internal int Picked { get; private set; }
    internal string Line=>note.Visible ? note.Text : "";
    private Control root=null!;
    private Label title=null!,note=null!;
    private HBoxContainer pets=null!;
    private readonly List<Button> cards=new();
    private Button feed=null!,stroke=null!;
    private readonly ColorRect shade=new() { Color=new(.05f,.08f,.09f,0),MouseFilter=Control.MouseFilterEnum.Ignore };
    private float noteLeft;
    public override void _Ready()
    {
        Layer=7;root=new Control { MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false };AddChild(root);root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        title=Words(30,GameMenu.Cream);title.Position=new(34,24);root.AddChild(title);
        note=Words(19,new("f6ecd0"));note.HorizontalAlignment=HorizontalAlignment.Center;root.AddChild(note);note.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);note.OffsetLeft=-420;note.OffsetRight=420;note.OffsetTop=-150;note.OffsetBottom=-116;
        var strip=new CenterContainer { MouseFilter=Control.MouseFilterEnum.Ignore };root.AddChild(strip);strip.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);strip.OffsetTop=-100;strip.OffsetBottom=-14;var panel=new PanelContainer();strip.AddChild(panel);
        panel.AddThemeStyleboxOverride("panel",Box(new(.075f,.13f,.125f,.82f),16,14,10));
        var row=new HBoxContainer();row.AddThemeConstantOverride("separation",8);panel.AddChild(row);pets=new HBoxContainer();pets.AddThemeConstantOverride("separation",8);row.AddChild(pets);
        row.AddChild(new VSeparator());
        Button Add(string text,Action act){var b=Key(text);b.Pressed+=()=>{b.ReleaseFocus();act();};row.AddChild(b);return b;}
        feed=Add("H  Feed",()=>Feed?.Invoke());stroke=Add("F  Pet",()=>Stroke?.Invoke());Add("E  Wood",()=>Wood?.Invoke());Add("N  Journal",()=>Journal?.Invoke());Add("R  Break camp",()=>Leave?.Invoke());
        AddChild(shade);shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }
    private static Label Words(int size,Color color)
    {
        var label=new Label { MouseFilter=Control.MouseFilterEnum.Ignore };label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",color);label.AddThemeColorOverride("font_shadow_color",new(.03f,.09f,.08f,.8f));
        label.AddThemeConstantOverride("shadow_offset_y",2);label.AddThemeConstantOverride("shadow_outline_size",6);return label;
    }
    private static StyleBoxFlat Box(Color color,int round,int wide,int high,Color? edge=null)
    {
        var box=new StyleBoxFlat { BgColor=color,ContentMarginLeft=wide,ContentMarginRight=wide,ContentMarginTop=high,ContentMarginBottom=high };box.SetCornerRadiusAll(round);
        if(edge is {} line){box.BorderColor=line;box.SetBorderWidthAll(2);}return box;
    }
    private static Button Key(string text)
    {
        var button=new Button { Text=text,FocusMode=Control.FocusModeEnum.None,CustomMinimumSize=new(0,52) };button.AddThemeFontSizeOverride("font_size",17);button.AddThemeColorOverride("font_color",GameMenu.Cream);
        button.AddThemeStyleboxOverride("normal",Box(new(1,1,1,.07f),10,12,6));button.AddThemeStyleboxOverride("hover",Box(new(1,1,1,.16f),10,12,6));button.AddThemeStyleboxOverride("pressed",Box(new(1,1,1,.24f),10,12,6));button.AddThemeStyleboxOverride("disabled",Box(new(1,1,1,.03f),10,12,6));return button;
    }
    internal float Shade { set=>shade.Color=new(shade.Color,Mathf.Clamp(value,0,1)); }
    internal void Open(string name,ExpeditionTeam team)
    {
        title.Text=name;root.Visible=true;foreach(var card in cards){pets.RemoveChild(card);card.QueueFree();}cards.Clear();Picked=0;noteLeft=0;
        for(int i=0;i<team.Members.Count;i++){int at=i;var b=Key("");b.Pressed+=()=>{b.ReleaseFocus();Pick?.Invoke(at);};pets.AddChild(b);cards.Add(b);}
    }
    internal void Close(){root.Visible=false;noteLeft=0;}
    internal void Choose(int index){if(index>=0 && index<cards.Count)Picked=index;}
    internal void Say(string text,float seconds=4){note.Text=text;noteLeft=seconds;}
    internal void Refresh(ExpeditionTeam team,CampLife camp,bool visible,int fruit,bool holding,float dt)
    {
        root.Visible=visible;if(!visible)return;
        noteLeft-=dt;note.Visible=noteLeft>0;
        for(int i=0;i<cards.Count && i<team.Members.Count;i++)
        {
            var m=team.Members[i];string text=$"{i+1}  {m.Pet.State.Name}\n{camp.Saying(m)}";if(cards[i].Text!=text)cards[i].Text=text;
            cards[i].AddThemeStyleboxOverride("normal",Box(new(1,1,1,i==Picked ? .18f : .07f),10,12,6,i==Picked ? GameMenu.Cream : null));
        }
        string food=holding ? "H  Put away" : $"H  Feed · {fruit}";if(feed.Text!=food)feed.Text=food;feed.Disabled=fruit==0 && !holding;
    }
}
