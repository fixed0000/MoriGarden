using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The plan of the camp: three ways of three steps in a flat strip at the bottom, so that the pale picture of what is
// chosen can be seen above it. Below, the store; a press on a thing asks the Pets to look for just that.
internal sealed partial class CampTreeUi : PanelContainer
{
    internal Action<CampUpgrade>? Start,Preview;
    internal Action<ResourceKind>? Ask;
    internal Action? Closed;
    internal CampUpgrade? Chosen { get; private set; }
    private readonly Dictionary<CampUpgrade,Button> steps=new();
    private readonly Dictionary<ResourceKind,Button> goods=new();
    private Label name=null!,effect=null!,cost=null!,state=null!;
    private Button begin=null!;
    private static StyleBoxFlat Box(Color color,Color? edge=null,int round=12){var b=new StyleBoxFlat { BgColor=color,ContentMarginLeft=12,ContentMarginRight=12,ContentMarginTop=6,ContentMarginBottom=6 };b.SetCornerRadiusAll(round);if(edge is {} line){b.BorderColor=line;b.SetBorderWidthAll(2);}return b;}
    private static Label Lab(int size,Color color){var l=new Label { MouseFilter=MouseFilterEnum.Ignore,AutowrapMode=TextServer.AutowrapMode.WordSmart };l.AddThemeFontSizeOverride("font_size",size);l.AddThemeColorOverride("font_color",color);return l;}
    private static Button Key(string text,int wide,int high){var b=new Button { Text=text,FocusMode=FocusModeEnum.None,CustomMinimumSize=new(wide,high) };b.AddThemeFontSizeOverride("font_size",15);b.AddThemeColorOverride("font_color",GameMenu.Cream);b.AddThemeStyleboxOverride("normal",Box(new(.11f,.17f,.16f,.95f)));b.AddThemeStyleboxOverride("hover",Box(new(.17f,.26f,.24f,1)));b.AddThemeStyleboxOverride("pressed",Box(new(.22f,.33f,.30f,1)));b.AddThemeStyleboxOverride("disabled",Box(new(.08f,.11f,.11f,.8f)));return b;}
    public override void _Ready()
    {
        Visible=false;AddThemeStyleboxOverride("panel",Box(new(.045f,.08f,.08f,.90f),new("6f6a4e"),16));SetAnchorsPreset(LayoutPreset.BottomWide);OffsetLeft=60;OffsetRight=-60;OffsetTop=-292;OffsetBottom=-14;GrowVertical=GrowDirection.Begin;
        var all=new VBoxContainer();all.AddThemeConstantOverride("separation",8);AddChild(all);var upper=new HBoxContainer { SizeFlagsVertical=SizeFlags.ExpandFill };upper.AddThemeConstantOverride("separation",18);all.AddChild(upper);
        var tree=new VBoxContainer();tree.AddThemeConstantOverride("separation",6);upper.AddChild(tree);
        foreach(var branch in Enum.GetValues<CampBranch>())
        {
            var row=new HBoxContainer();row.AddThemeConstantOverride("separation",6);tree.AddChild(row);var head=Lab(17,new("e9dcb8"));head.Text=branch.ToString();head.CustomMinimumSize=new(92,0);head.VerticalAlignment=VerticalAlignment.Center;head.SizeFlagsVertical=SizeFlags.Fill;row.AddChild(head);
            foreach(var u in CampTree.All.Where(u=>u.Branch==branch)){var b=Key(u.Title,196,48);b.ClipText=false;b.AutowrapMode=TextServer.AutowrapMode.WordSmart;b.Pressed+=()=>Choose(u);row.AddChild(b);steps[u]=b;}
        }
        var about=new VBoxContainer { SizeFlagsHorizontal=SizeFlags.ExpandFill };about.AddThemeConstantOverride("separation",5);upper.AddChild(about);name=Lab(21,GameMenu.Cream);effect=Lab(16,new("d9d2bb"));cost=Lab(16,new("f2c877"));state=Lab(15,new("a9c39a"));foreach(var l in new[]{name,effect,cost,state})about.AddChild(l);
        about.AddChild(new Control { SizeFlagsVertical=SizeFlags.ExpandFill });var keys=new HBoxContainer();keys.AddThemeConstantOverride("separation",8);about.AddChild(keys);begin=Key("Build it",150,40);begin.Pressed+=()=>{if(Chosen is {} u)Start?.Invoke(u);};keys.AddChild(begin);var close=Key("Back",110,40);close.Pressed+=Shut;keys.AddChild(close);
        var low=new HBoxContainer();low.AddThemeConstantOverride("separation",5);all.AddChild(low);foreach(var kind in ResourceKit.All){var b=Key("",108,36);b.AddThemeFontSizeOverride("font_size",13);b.SizeFlagsHorizontal=SizeFlags.ExpandFill;b.TooltipText="Ask the Pets to look for this";b.Pressed+=()=>{Shut();Ask?.Invoke(kind);};low.AddChild(b);goods[kind]=b;}
    }
    internal void Open(CampRecord record){Visible=true;Chosen=null;Choose(record.Under ?? CampTree.All.FirstOrDefault(u=>record.Level(u.Branch)==u.Level-1) ?? CampTree.All[0]);Refresh(record);}
    internal void Shut(){if(!Visible)return;Visible=false;Closed?.Invoke();}
    internal void Choose(CampUpgrade u){Chosen=u;Preview?.Invoke(u);}
    internal void Refresh(CampRecord record)
    {
        if(Chosen is not {} c)return;
        foreach(var (u,b) in steps){bool there=record.Level(u.Branch)>=u.Level;b.AddThemeStyleboxOverride("normal",Box(there ? new(.18f,.30f,.20f,.95f) : record.Level(u.Branch)==u.Level-1 ? new(.15f,.20f,.19f,.95f) : new(.07f,.10f,.10f,.9f),u==c ? GameMenu.Cream : record.Under==u ? new Color("f2b45c") : null));}
        foreach(var (kind,b) in goods){string t=$"{Words.In(ResourceKit.Title(kind))} {record.Store.Count(kind)}/{record.Most}";if(b.Text!=t)b.Text=t;b.Disabled=record.Store.Room(kind,record.Most)==0;}
        name.Text=c.Title;effect.Text=c.Effect;cost.Text=string.Join("   ",record.CostOf(c).Parts().Select(p=>$"{Words.In(ResourceKit.Title(p.Kind))} {record.Store.Count(p.Kind)}/{p.Count}"));
        bool under=record.Under==c,there2=record.Level(c.Branch)>=c.Level;string? no=record.Refuses(c);cost.Visible=!under && !there2;
        state.Text=under ? $"{(int)(100*record.Progress/record.Needed)} %   "+string.Join(", ",record.Helpers.OrderByDescending(h=>h.Value).Select(h=>$"{Named(h.Key)} {h.Value:0.0}")) : there2 ? "It is there already." : no ?? "";begin.Text=under ? "Go on building" : "Build it";begin.Disabled=!under && no!=null;
    }
    internal Func<string,string> Named=id=>id;
}
