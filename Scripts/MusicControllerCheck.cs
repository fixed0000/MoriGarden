using System;
using System.Linq;
using Godot;

namespace Mori;

public sealed partial class MusicControllerCheck : Node
{
    public override async void _Ready()
    {
        try
        {
            var music=new WorldMusicController();
            AddChild(music);
            music.SetProcess(false);
            foreach(var area in WorldCatalog.Default.Areas.Keys)
            {
                Require(WorldMusicController.Context(area,false,false,false)==area,"Area context");
                Require(WorldMusicController.TrackPath(area).Contains(area=="garden" ? "garden-loop" : area),"Area resource");
            }
            Require(WorldMusicController.Context("stadium",true,false,false)=="race","Race");
            Require(WorldMusicController.Context("stadium",false,true,false)=="karate","Karate");
            Require(WorldMusicController.Context("stadium",true,false,true)=="stadium","Results");
            Require(WorldMusicController.Context("stadium",false,false,false)=="stadium","Cancelled");
            Require(WorldMusicController.Context("garden",false,false,false,title:true)=="title" && WorldMusicController.Context("garden",false,false,false,night:true)=="garden-night","Title and night");
            Require(WorldMusicController.Context("stadium",true,false,false,jewel:true)=="jewel-race" && WorldMusicController.Context("stadium",true,false,true,jewel:true,podium:true)=="podium","Jewel courses and the podium");
            Require(WorldMusicController.Context("plaza",false,false,false,night:true)=="plaza" && WorldMusicController.Context("coastal-cove",false,false,false,night:true)=="coastal-cove","Night changes the garden only");
            var bus=AudioServer.GetBusIndex("Music");
            float master=AudioServer.GetBusVolumeDb(0);
            foreach(int percent in new[]{0,50,100})
            {
                music.SetVolume(percent);
                Require(AudioServer.IsBusMute(bus)==(percent==0),"Zero volume");
                if(percent>0)Require(Math.Abs(AudioServer.GetBusVolumeDb(bus)-(-18+Mathf.LinearToDb(percent/100f)))<.001f,"Volume curve");
            }
            music.Request("garden");music._Process(2);
            var garden=music.ActiveStream;
            Require(garden is AudioStreamWav { LoopMode:AudioStreamWav.LoopModeEnum.Forward },"Garden loop");
            music.Request("garden");music._Process(2);
            Require(ReferenceEquals(music.ActiveStream,garden),"No restart");
            var player=music.GetChildren().OfType<AudioStreamPlayer>().Single();
            music.Request("plaza");
            music._Process(.3);
            float fading=player.VolumeDb;
            Require(fading<0 && fading>-120 && ReferenceEquals(music.ActiveStream,garden),"Outgoing fades first");
            music.Request("garden");
            music._Process(0);
            Require(player.VolumeDb==fading && ReferenceEquals(music.ActiveStream,garden),"Reversal preserves the current gain and stream");
            music._Process(.1);
            Require(player.VolumeDb>fading && player.VolumeDb<0,"Reversal raises gain gradually");
            music._Process(2);
            foreach(string context in WorldCatalog.Default.Areas.Keys.Where(area=>area!="garden").Concat(new[]{"race","karate","title","garden-night","jewel-race","podium"}))
            {
                var outgoing=music.ActiveStream;
                music.Request(context);
                for(int frame=0;frame<24;frame++)
                {
                    music._Process(.1);
                    Require(music.GetChildren().OfType<AudioStreamPlayer>().Count(p=>p.Playing)<=1,"Only one stream");
                    if(frame<11)Require(ReferenceEquals(outgoing,music.ActiveStream),"Outgoing retained until fade ends");
                }
                Require(music.ActiveStream is AudioStreamOggVorbis {Loop:true} track &&
                    track.GetLength() is >=90 and <=180 &&
                    track.ResourcePath==WorldMusicController.TrackPath(context),"Imported loop "+context);
                Require(player.VolumeDb<0 && player.VolumeDb>-1,"Incoming still gently rising");
                music._Process(.1);
                Require(player.VolumeDb==0,"Incoming reached full gain");
            }
            music.SetVolume(50);
            float configured=AudioServer.GetBusVolumeDb(bus);
            music.ToggleMute();
            music.Request("missing-test-resource");music._Process(.3);
            music.Request(WorldCatalog.Meadow);music._Process(.3);
            music.Request(WorldCatalog.Greenhouse);music._Process(.7);
            Require(music.ActiveStream?.ResourcePath==WorldMusicController.TrackPath(WorldCatalog.Greenhouse) &&
                AudioServer.IsBusMute(bus),"Rapid transition skips obsolete contexts and preserves mute");
            float incoming=player.VolumeDb;
            music.Request("stadium");music._Process(0);
            Require(player.VolumeDb==incoming,"Interrupted fade-in keeps its gain");
            music._Process(.3);
            Require(music.ActiveStream?.ResourcePath==WorldMusicController.TrackPath("stadium"),"New context replaces a quiet incoming track");
            music.Request("missing-test-resource");music._Process(2);
            Require(music.ActiveStream==null,"Missing resource fades to silence");
            music.Request("garden");music._Process(2);music.ToggleMute();
            Require(!AudioServer.IsBusMute(bus) && AudioServer.GetBusVolumeDb(bus)==configured &&
                AudioServer.GetBusVolumeDb(0)==master,"Mute restores selected volume and leaves effects alone");
            GetTree().Paused=true;
            music.SetProcess(true);
            music.Request("plaza");
            await ToSignal(GetTree().CreateTimer(2.6),SceneTreeTimer.SignalName.Timeout);
            Require(music.ActiveStream?.ResourcePath==WorldMusicController.TrackPath("plaza") &&
                player.VolumeDb==0,"Processing continues through a tree pause");
            GetTree().Paused=false;
            player.Stop();
            player.Stream=null;
            GD.Print("WORLD_MUSIC_CHECK_OK");
            GetTree().Quit();
        }
        catch(Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }
    private static void Require(bool condition,string label)
    {
        if(!condition)throw new InvalidOperationException(label);
    }
}
