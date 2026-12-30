using System;
using Godot;

namespace Mori;

// The film before the title: the night train out of Tokyo. It lies over everything, the garden waits while it runs, and
// Esc leaves it at once. The words are written here and not into the picture, so another language only needs other words.
public partial class OpeningFilm : CanvasLayer
{
    internal const string FilePath="res://Assets/Cutscene/night-train.ogv";
    private const float Width=1280,Height=800,Picture=Width*652/1536,FadeOut=.45f;
    // From and to in seconds of the film.
    internal static readonly (double From,double To,string Words)[] Lines=
    {
        (6.7,9.3,"Опоздал. Мама будет злиться…"),
        (9.9,11.8,"Ну и морока…"),
        (12.2,14.8,"И каникулы кончились. Завтра в школу."),
        (45.7,49.0,"Всё-таки как уезжаешь из Токио, за окном ничего не видно."),
        (63.2,65.1,"Почему не объявили станцию?"),
        (65.4,67.2,"Мне же не до конечной!"),
        (78.8,81.2,"Где я?..")
    };
    private VideoStreamPlayer video=null!;
    private Label words=null!,hint=null!;
    private Control sheet=null!;
    private float shown,leaving=-1;
    private bool started,away;
    internal bool WaitsForFocus=true; // a film in another window goes on only in the checks
    internal event Action? Ended;
    internal double At=>video.StreamPosition;
    internal string Words=>words.Text;
    internal bool Running=>started && leaving<0;
    internal void GoTo(double seconds)=>video.StreamPosition=seconds;

    internal static bool Exists=>FileAccess.FileExists(FilePath);

    public override void _Ready()
    {
        Name="OpeningFilm";Layer=40;ProcessMode=ProcessModeEnum.Always;
        sheet=new Control { MouseFilter=Control.MouseFilterEnum.Stop };AddChild(sheet);sheet.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var night=new ColorRect { Color=Colors.Black,MouseFilter=Control.MouseFilterEnum.Ignore };sheet.AddChild(night);night.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        video=new VideoStreamPlayer { Stream=new VideoStreamTheora { File=FilePath },Expand=true,Position=new(0,(Height-Picture)/2),Size=new(Width,Picture),MouseFilter=Control.MouseFilterEnum.Ignore };sheet.AddChild(video);
        words=Say(26,new(0,(Height+Picture)/2+18,Width,60),HorizontalAlignment.Center,new(.94f,.94f,.92f));
        hint=Say(15,new(Width-260,24,232,28),HorizontalAlignment.Right,new(1,1,1,.55f));hint.Text="Esc   Skip";
        video.Finished+=Leave;
        GetTree().Paused=true;GetViewport().Disable3D=true;
    }
    private Label Say(int size,Rect2 at,HorizontalAlignment side,Color colour)
    {
        var label=new Label { Position=at.Position,Size=at.Size,HorizontalAlignment=side,MouseFilter=Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",colour);sheet.AddChild(label);return label;
    }

    public override void _Process(double delta)
    {
        // The first pictures of a game take long; the film begins once they are past.
        if(!started){if(++shown<4)return;started=true;shown=0;video.Play();video.Paused=away;return;}
        if(leaving>=0)
        {
            leaving+=Math.Min((float)delta,.05f);sheet.Modulate=new(1,1,1,Math.Clamp(1-leaving/FadeOut,0,1));
            if(leaving>=FadeOut)QueueFree();
            return;
        }
        if(!away)shown+=(float)delta;
        hint.Modulate=new(1,1,1,Math.Clamp(6-shown,.35f,1));
        double now=video.StreamPosition;string line="";float clear=0;
        foreach(var (from,to,text) in Lines)if(now>=from && now<=to){line=text;clear=(float)Math.Clamp(Math.Min(now-from,to-now)/.25,0,1);}
        words.Text=line;words.Modulate=new(1,1,1,clear);
    }
    // Nothing below hears a key or the mouse before the film is over.
    public override void _Input(InputEvent @event)
    {
        if(leaving>=0)return;
        if(@event is InputEventKey { Pressed:true,Echo:false } key && (key.PhysicalKeycode==Key.Escape || key.Keycode==Key.Escape))Leave();
        if(@event is InputEventKey or InputEventMouse or InputEventJoypadButton)GetViewport().SetInputAsHandled();
    }
    public override void _Notification(int what)
    {
        if(!WaitsForFocus)return;
        if(what==NotificationApplicationFocusOut)away=true;else if(what==NotificationApplicationFocusIn)away=false;else return;
        if(started && leaving<0)video.Paused=away;
    }
    private void Leave()
    {
        if(leaving>=0)return;
        leaving=0;words.Text="";hint.Hide();video.Stop();sheet.MouseFilter=Control.MouseFilterEnum.Ignore;WakeGarden();Ended?.Invoke();
    }
    private void WakeGarden(){GetTree().Paused=false;GetViewport().Disable3D=false;}
    public override void _ExitTree(){if(leaving<0)WakeGarden();}
}
