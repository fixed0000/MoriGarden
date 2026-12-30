using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --opening-check: the film before the title runs, waits for nobody but Esc, and leaves the game as it should be.
public partial class GardenGame
{
    private bool openingCheckStarted;
    private async void RunOpeningCheck()
    {
        if(openingCheckStarted)return;openingCheckStarted=true;
        try
        {
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);int checks=0;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("OPENING: "+text);}
            async System.Threading.Tasks.Task Wait(double seconds)=>await ToSignal(GetTree().CreateTimer(seconds),SceneTreeTimer.SignalName.Timeout);
            async System.Threading.Tasks.Task Look(string name)
            {
                if(DisplayServer.GetName()=="headless")return;
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);using var picture=GetViewport().GetTexture().GetImage();picture.SavePng(Path.Combine(directory,name+".png"));
            }
            void Press(Key key)
            {
                foreach(bool down in new[]{true,false})GetViewport().PushInput(new InputEventKey{PhysicalKeycode=key,Keycode=key,Pressed=down});
            }
            Check(OpeningFilm.Exists,"The film lies in the game");
            OpenTitle();PlayOpeningFilm();var film=openingFilm!;
            for(int i=0;i<100 && film.At<1;i++)await Wait(.1);
            double garden=pet.GardenSeconds;Check(film.Running && film.At>=1,"It begins by itself");
            Check(GetTree().Paused && GetViewport().Disable3D,"and the garden waits below it");
            Press(Key.Enter);Press(Key.Space);Press(Key.B);await Wait(.3);Check(film.Running && titleOpen && titleLeave<0 && !paused && !showBag,"No other key goes through to the title");
            for(int i=0;i<30 && music.ActiveStream!=null;i++)await Wait(.1);Check(music.ActiveStream==null,"No music of the garden plays into the film");
            Check(film.Words=="","No words before the first thought");await Look("1-train");
            foreach(var (from,to,text) in OpeningFilm.Lines)
            {
                film.GoTo(from+.4);for(int i=0;i<40 && film.At<from+.3;i++)await Wait(.05);await Wait(.4);
                Check(film.Words==text,$"{from:0.0} s: {text}");Check(!Words.In(text).Any(c=>c is >='\u0400' and <='\u04ff'),$"in the chosen language: {Words.In(text)}");await Look($"2-words-{from:00}");
            }
            Check(pet.GardenSeconds==garden,"No garden time has gone by");
            Press(Key.Escape);Check(!film.Running && openingFilm==null,"Esc ends it at once");
            Check(!GetTree().Paused && !GetViewport().Disable3D && titleOpen && menuRoot.Visible,"and the title stands there, awake");
            await Wait(1);Check(music.ActiveStream?.ResourcePath==WorldMusicController.TrackPath("title"),"Now the music of the title begins");Check(!IsInstanceValid(film) && titleOpen && titleLeave<0 && !paused,"The same Esc does nothing else");await Look("3-title");
            titleColumn.GetNode<Button>("Continue").EmitSignal(BaseButton.SignalName.Pressed);await Wait(1.6);Check(!titleOpen && !paused,"Continue leads to the garden");
            OpenTitle();PlayOpeningFilm();film=openingFilm!;for(int i=0;i<100 && film.At<.5;i++)await Wait(.1);
            film.GoTo(88);for(int i=0;i<120 && openingFilm!=null;i++)await Wait(.1);
            Check(openingFilm==null && !GetTree().Paused && titleOpen,"Seen to the end, it gives way to the title by itself");
            GD.Print($"OPENING_CHECK_OK {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("OPENING_CHECK_FAILED "+error);GetTree().Quit(1);}
    }
}
