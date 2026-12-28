using System;
using System.Linq;
using Godot;

namespace Mori;

// O on an expedition: the player counts with closed eyes, then looks for the Pets.
public partial class GardenGame
{
    private ColorRect hideDark=null!;
    private Label hideNumber=null!,hideText=null!,hideClock=null!;
    private PanelContainer hideBoard=null!;
    private HBoxContainer hideNames=null!;
    private int hideDigit;
    internal bool HidePlaying=>expeditionTeam?.Hide.Active==true;
    // The eyes are closed: neither steps nor a look around.
    internal bool HideCounting=>expeditionTeam?.Hide.Now==HideAndSeek.Phase.Count;
    internal string HideBoardText=>hideBoard.Visible ? string.Join(" ",hideNames.GetChildren().OfType<Label>().Select(l=>l.Text))+" "+hideClock.Text : "";
    private void BuildHideUi()
    {
        hideDark=new ColorRect { Color=new("16202b",0),MouseFilter=Control.MouseFilterEnum.Ignore };photoUi.AddChild(hideDark);hideDark.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Label Say(int size,float y,float height)
        {
            var label=new Label { HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false };label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",new("fff8e6"));
            photoUi.AddChild(label);label.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);label.OffsetLeft=-400;label.OffsetRight=400;label.OffsetTop=y;label.OffsetBottom=y+height;return label;
        }
        hideNumber=Say(150,-150,190);hideText=Say(21,70,40);hideText.Text="No peeking!   ·   Esc Never mind";
        hideBoard=new PanelContainer { MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false };photoUi.AddChild(hideBoard);
        var paper=new StyleBoxFlat { BgColor=new("fff8e6",.94f),ContentMarginLeft=20,ContentMarginRight=20,ContentMarginTop=8,ContentMarginBottom=9,ShadowColor=new(0,0,0,.22f),ShadowSize=5,ShadowOffset=new(0,2) };paper.SetCornerRadiusAll(16);hideBoard.AddThemeStyleboxOverride("panel",paper);
        var row=new HBoxContainer();row.AddThemeConstantOverride("separation",22);hideBoard.AddChild(row);
        hideNames=new HBoxContainer();hideNames.AddThemeConstantOverride("separation",18);row.AddChild(hideNames);
        hideClock=new Label { CustomMinimumSize=new(48,0),HorizontalAlignment=HorizontalAlignment.Right };hideClock.AddThemeFontSizeOverride("font_size",17);hideClock.AddThemeColorOverride("font_color",new("8c7d68"));row.AddChild(hideClock);
    }
    internal bool ToggleHideAndSeek()
    {
        if(HidePlaying){CancelHide();return true;}
        if(!PhotoAllowed || PhotoActive || photoTaking)return false;
        if(expeditionTeam!.StartHide(player.Position) is {} refusal){Notify(refusal);return false;}
        hideDigit=0;foreach(var old in hideNames.GetChildren()){hideNames.RemoveChild(old);old.QueueFree();}
        foreach(var hider in expeditionTeam.Hide.Hiders){var name=new Label();name.AddThemeFontSizeOverride("font_size",17);hideNames.AddChild(name);}
        return true;
    }
    private void CancelHide(){if(!HidePlaying)return;expeditionTeam!.Hide.Cancel();Notify("Come out, the game is over!",3);}
    private void AdvanceHide(float dt)
    {
        var hide=expeditionTeam?.Hide;bool counting=hide?.Now==HideAndSeek.Phase.Count,seeking=hide?.Now==HideAndSeek.Phase.Seek;
        hideDark.Color=new(hideDark.Color,Mathf.MoveToward(hideDark.Color.A,counting ? .985f : 0,dt*(counting ? 3 : 2.2f)));hideDark.Visible=hideDark.Color.A>.002f;
        hideNumber.Visible=hideText.Visible=counting && !paused;hideBoard.Visible=seeking && !paused && !JournalOpen;
        if(hide==null)return;
        if(counting && hide.Digit!=hideDigit){hideDigit=hide.Digit;hideNumber.Text=hideDigit.ToString();photoClick.Stream=photoTick??=PhotoSound(false);photoClick.Play();}
        if(seeking)
        {
            for(int i=0;i<Math.Min(hideNames.GetChildCount(),hide.Hiders.Count);i++)
            {
                var hider=hide.Hiders[i];var name=(Label)hideNames.GetChild(i);string says=(hider.Found ? "✓ " : "? ")+hider.Pet.Pet.State.Name;
                if(name.Text!=says){name.Text=says;name.AddThemeColorOverride("font_color",hider.Found ? new("5f8f5a") : new("4a4034"));}
            }
            int left=Mathf.CeilToInt(hide.Left);hideClock.Text=$"{left/60}:{left%60:00}";
            hideBoard.Size=hideBoard.GetCombinedMinimumSize();hideBoard.Position=new((GetViewport().GetVisibleRect().Size.X-hideBoard.Size.X)/2,18);
        }
        while(hide.News.TryDequeue(out var news))Notify(news,5);
    }
}
