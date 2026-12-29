using System;
using System.Linq;
using Godot;

namespace Mori;

// The stadium on the screen: choosing (StadiumUi.Menu.cs), the race or the bout, the results.
internal partial class StadiumUi : CanvasLayer
{
    private Control menu=null!,result=null!;
    private StadiumBroadcast broadcast=null!;
    private Button next=null!,returnButton=null!;
    private Label resultText=null!;
    private Panel resultsPanel=null!;
    private Label resultsTitle=null!;
    private Func<PetState> owner=null!;
    internal Action<string,string>? Start;
    internal Action? Leave,Next,Cheer;
    internal bool MenuVisible=>menu.Visible;
    internal bool ResultsVisible=>result.Visible;
    internal void Initialize(Func<PetState> data){owner=data;}
    private static Panel Box(Control root,Rect2 rect)
    {
        var panel=new Panel{Position=rect.Position,Size=rect.Size};root.AddChild(panel);panel.AddThemeStyleboxOverride("panel",new StyleBoxFlat{BgColor=new(.96f,.94f,.87f,.94f),CornerRadiusTopLeft=14,CornerRadiusTopRight=14,CornerRadiusBottomLeft=14,CornerRadiusBottomRight=14});return panel;
    }
    private static Label Text(Control root,string value,int size,Rect2 rect)
    {var label=new Label{Text=value,Position=rect.Position,Size=rect.Size,AutowrapMode=TextServer.AutowrapMode.WordSmart};label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",GardenArt.Ink);root.AddChild(label);return label;}
    // Which start of a championship this is, and the points of everybody before it (nothing in a single competition).
    internal string Stage {get=>broadcast.Stage;set=>broadcast.Stage=value;}
    internal System.Collections.Generic.Dictionary<string,int>? Totals {set=>broadcast.Totals=value;}
    internal void Warn(string text){broadcast.Warning=text;broadcast.QueueRedraw();}
    internal string Warning=>broadcast.Warning;
    private static Button Button(Control root,string label,Rect2 rect,Action action)
    {var b=new Button{Text=label,Position=rect.Position,Size=rect.Size};root.AddChild(b);b.Pressed+=action;return b;}
    public override void _Ready()
    {
        Layer=9;menu=new Control();AddChild(menu);menu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);BuildMenu();
        broadcast=new StadiumBroadcast{MouseFilter=Control.MouseFilterEnum.Ignore};AddChild(broadcast);
        var cheerButton=new Button{Position=new(450,752),Size=new(380,45),Flat=true,MouseDefaultCursorShape=Control.CursorShape.PointingHand};broadcast.AddChild(cheerButton);cheerButton.Pressed+=()=>Cheer?.Invoke();
        result=new Control();AddChild(result);var results=Box(result,new(820,130,430,560));resultsPanel=results;resultsTitle=Text(results,"COMPETITION RESULTS",21,new(24,16,380,38));resultText=Text(results,"",15,new(24,68,380,365));
        next=Button(results,"Next bout",new(24,445,380,42),()=>Next?.Invoke());returnButton=Button(results,"Return to Stadium",new(24,495,380,42),()=>Leave?.Invoke());BuildBoards();HideAll();
    }
    internal void HideAll(){menu.Hide();result.Hide();broadcast.Hide();}
    internal void KarateHud(TamagochiKarate fight,int round,int rounds,int wins){menu.Hide();if(!fight.Finished)result.Hide();broadcast.Karate(fight,round,rounds,wins);}
    internal void RaceHud(TamagochiRace race,RaceEntrant selected) {menu.Hide();result.Hide();broadcast.Race(race,selected);}
    internal void Results(string text,bool more,string action="Next bout")
    {
        menu.Hide();HideBoards();if(!broadcast.IsKarate)broadcast.Hide();result.Show();resultsTitle.Text="COMPETITION RESULTS";resultText.Text=text;next.Visible=more;next.Text=action;
        if(broadcast.IsKarate){resultsPanel.Position=new(340,552);resultsPanel.Size=new(600,148);resultsTitle.Hide();resultText.Position=new(18,10);resultText.Size=new(564,75);next.Position=new(18,96);next.Size=new(250,36);returnButton.Position=new(286,96);returnButton.Size=new(296,36);}
        else{resultsPanel.Position=new(820,130);resultsPanel.Size=new(430,560);resultsTitle.Show();resultText.Position=new(24,68);resultText.Size=new(380,365);next.Position=new(24,445);next.Size=new(380,42);returnButton.Position=new(24,495);returnButton.Size=new(380,42);}
        if(more)next.GrabFocus();
    }
}
