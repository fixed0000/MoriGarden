using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The evening's buttons, big and at both sides, so that the camp between them stays free: at the left the Pets and what is
// for one of them, at the right what everybody does together. The lights at the top are the deeds that are left.
internal sealed partial class CampUi : CanvasLayer
{
    internal Action<int>? Pick;
    internal Action<Key>? Press;
    internal int Picked { get; private set; }
    internal string Line=>note.Visible ? note.Text : "";
    internal int Offered { get; private set; }
    private Control root=null!,sides=null!;
    private Label title=null!,note=null!,caption=null!,stock=null!;
    private VBoxContainer pets=null!;
    private HBoxContainer lights=null!;
    private readonly List<Button> cards=new(),deeds=new();
    private Button feed=null!,leave=null!,bed=null!,cook=null!;
    private readonly ColorRect shade=new() { Color=new(.05f,.08f,.09f,0),MouseFilter=Control.MouseFilterEnum.Ignore };
    private float noteLeft;
    public override void _Ready()
    {
        Layer=7;root=new Control { MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false };AddChild(root);root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        title=Words(30,GameMenu.Cream);title.Position=new(28,20);root.AddChild(title);
        lights=new HBoxContainer { MouseFilter=Control.MouseFilterEnum.Ignore };lights.AddThemeConstantOverride("separation",9);root.AddChild(lights);lights.Position=new(30,66);
        foreach(var (label,at) in new[]{(note=Words(20,new("f6ecd0")),-128),(caption=Words(24,GameMenu.Cream),-74)})
        {
            label.HorizontalAlignment=HorizontalAlignment.Center;root.AddChild(label);label.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);label.OffsetLeft=-400;label.OffsetRight=400;label.OffsetTop=at;label.OffsetBottom=at+36;
        }
        sides=new Control { MouseFilter=Control.MouseFilterEnum.Ignore };root.AddChild(sides);sides.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        VBoxContainer Side(bool right)
        {
            var box=new VBoxContainer { MouseFilter=Control.MouseFilterEnum.Ignore,Alignment=BoxContainer.AlignmentMode.Center };box.AddThemeConstantOverride("separation",7);sides.AddChild(box);
            box.SetAnchorsAndOffsetsPreset(right ? Control.LayoutPreset.RightWide : Control.LayoutPreset.LeftWide);if(right){box.OffsetLeft=-238;box.OffsetRight=-22;}else{box.OffsetLeft=22;box.OffsetRight=206;}box.OffsetTop=100;box.OffsetBottom=-40;return box;
        }
        var left=Side(false);var together=Side(true);pets=new VBoxContainer { MouseFilter=Control.MouseFilterEnum.Ignore };pets.AddThemeConstantOverride("separation",8);left.AddChild(pets);void Head(VBoxContainer box,string text){var label=Words(16,new("e9dcb8"));label.Text=text;label.CustomMinimumSize=new(0,26);label.VerticalAlignment=VerticalAlignment.Bottom;box.AddChild(label);}
        Head(left,"For the chosen one");
        Button Add(VBoxContainer box,string text,Key key,bool deed){var b=Key(text);b.Alignment=HorizontalAlignment.Left;b.Pressed+=()=>{b.ReleaseFocus();Press?.Invoke(key);};box.AddChild(b);if(deed)deeds.Add(b);return b;}
        feed=Add(left,"H  Feed",Godot.Key.H,true);Add(left,"F  Cuddle",Godot.Key.F,true);
        Head(together,"All together");Add(together,"T  Tell a story",Godot.Key.T,true);Add(together,"G  Sing together",Godot.Key.G,true);Add(together,"P  Play a game",Godot.Key.P,true);Add(together,"L  Look at the sky",Godot.Key.L,true);
        stock=Words(16,new("e9dcb8"));stock.CustomMinimumSize=new(0,26);stock.VerticalAlignment=VerticalAlignment.Bottom;together.AddChild(stock);
        Add(together,"W  Firewood and water",Godot.Key.W,true);Add(together,"O  Look for food",Godot.Key.O,true);Add(together,"M  Building materials",Godot.Key.M,true);cook=Add(together,"C  Cook a meal",Godot.Key.C,true);
        Add(together,"U  Improve the camp",Godot.Key.U,false);together.AddChild(new Control { CustomMinimumSize=new(0,4),MouseFilter=Control.MouseFilterEnum.Ignore });bed=Add(together,"B  Go to sleep",Godot.Key.B,false);
        var small=new HBoxContainer { MouseFilter=Control.MouseFilterEnum.Ignore };small.AddThemeConstantOverride("separation",7);sides.AddChild(small);small.SetAnchorsPreset(Control.LayoutPreset.TopRight);small.OffsetLeft=-418;small.OffsetRight=-28;small.OffsetTop=22;small.OffsetBottom=62;small.Alignment=BoxContainer.AlignmentMode.End;
        foreach(var (text,key) in new[]{("N  Journal",Godot.Key.N),("R  Leave",Godot.Key.R)}){var b=Key(text);b.CustomMinimumSize=new(0,40);b.AddThemeFontSizeOverride("font_size",16);b.Pressed+=()=>{b.ReleaseFocus();Press?.Invoke(key);};small.AddChild(b);if(key==Godot.Key.R)leave=b;}
        root.AddChild(Tree);AddChild(shade);shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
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
        var button=new Button { Text=text,FocusMode=Control.FocusModeEnum.None,CustomMinimumSize=new(184,45) };button.AddThemeFontSizeOverride("font_size",17);button.AddThemeColorOverride("font_color",GameMenu.Cream);
        button.AddThemeStyleboxOverride("normal",Box(new(.075f,.13f,.125f,.80f),14,13,6));button.AddThemeStyleboxOverride("hover",Box(new(.14f,.22f,.20f,.90f),14,13,6));button.AddThemeStyleboxOverride("pressed",Box(new(.20f,.30f,.27f,.95f),14,13,6));button.AddThemeStyleboxOverride("disabled",Box(new(.075f,.13f,.125f,.42f),14,13,6));return button;
    }
    internal float Shade { set=>shade.Color=new(shade.Color,Mathf.Clamp(value,0,1)); }
    internal CampTreeUi Tree { get; }=new() { Name="CampTree" };
    internal void Open(string name,ExpeditionTeam team,int count)
    {
        title.Text=name;root.Visible=true;caption.Text="";foreach(var card in cards){pets.RemoveChild(card);card.QueueFree();}cards.Clear();Picked=0;noteLeft=0;
        for(int i=0;i<team.Members.Count;i++){int at=i;var b=Key("");b.Alignment=HorizontalAlignment.Left;b.Pressed+=()=>{b.ReleaseFocus();Pick?.Invoke(at);};pets.AddChild(b);cards.Add(b);}
        foreach(var light in lights.GetChildren()){lights.RemoveChild(light);light.QueueFree();}
        for(int i=0;i<count;i++)lights.AddChild(new Panel { CustomMinimumSize=new(20,20),MouseFilter=Control.MouseFilterEnum.Ignore });Offered=-1;
    }
    internal void Close(){root.Visible=false;noteLeft=0;caption.Text="";}
    internal void Choose(int index){if(index>=0 && index<cards.Count)Picked=index;}
    internal void Say(string text,float seconds=4){note.Text=text;noteLeft=seconds;}
    internal void Caption(string text){if(caption.Text!=text)caption.Text=text;}
    internal void Refresh(ExpeditionTeam team,CampShow camp,bool visible,bool mayChoose,int fruit,bool holding,float dt)
    {
        root.Visible=visible;if(!visible)return;
        noteLeft-=dt;note.Visible=!Tree.Visible && noteLeft>0 && caption.Text.Length==0;sides.Visible=mayChoose && !Tree.Visible;if(!mayChoose)Tree.Shut();Tree.Refresh(camp.Record);
        for(int i=0;i<cards.Count && i<team.Members.Count;i++)
        {
            var m=team.Members[i];string text=$"{i+1}  {m.Pet.State.Name}\n     {camp.Saying(m)}";if(cards[i].Text!=text)cards[i].Text=text;
            cards[i].AddThemeStyleboxOverride("normal",Box(new(.075f,.13f,.125f,i==Picked ? .92f : .62f),14,13,6,i==Picked ? GameMenu.Cream : null));
        }
        string food=holding ? "H  Put away" : $"H  Feed  ({fruit})";if(feed.Text!=food)feed.Text=food;
        foreach(var b in deeds)b.Disabled=camp.Left<=0;feed.Disabled=camp.Left<=0 && !holding || fruit==0 && !holding;leave.Disabled=camp.Left<=0;cook.Disabled|=camp.Missing(fruit)!=null;
        string kept=$"Wood {camp.Stock.Wood}  ·  Water {camp.Stock.Water}  ·  Food {camp.Food}";if(stock.Text!=kept)stock.Text=kept;
        if(Offered==camp.Left)return;
        Offered=camp.Left;int n=0;foreach(var light in lights.GetChildren().OfType<Panel>())light.AddThemeStyleboxOverride("panel",n++<camp.Left ? Box(new("f2b45c"),10,0,0,new("fbe3b4")) : Box(new(.10f,.14f,.15f,.55f),10,0,0,new(1,1,1,.25f)));
        bed.AddThemeStyleboxOverride("normal",Box(new(.075f,.13f,.125f,.80f),14,13,6,camp.Left<=1 ? new Color("f2b45c") : null));
    }
}
