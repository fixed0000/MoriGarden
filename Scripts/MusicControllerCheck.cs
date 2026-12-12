using System;
using System.Linq;
using Godot;

namespace Mori;

public sealed partial class MusicControllerCheck : Node
{
    public override void _Ready()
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
            foreach(string context in WorldCatalog.Default.Areas.Keys.Where(area=>area!="garden").Concat(new[]{"race","karate"}))
            {
                music.Request(context);
                music._Process(.5);
                Require(music.ActiveStream is AudioStreamOggVorbis {Loop:true} track &&
                    track.GetLength() is >=90 and <=180,"Imported loop "+context);
                Require(music.GetChildren().OfType<AudioStreamPlayer>().Count(player=>player.Playing)==2,
                    "Both streams play during crossfade "+context);
                music._Process(1.5);
                Require(music.GetChildren().OfType<AudioStreamPlayer>().Count(player=>player.Stream!=null)==1,
                    "Outgoing stream released "+context);
            }
            music.ToggleMute();
            music.Request("missing-test-resource");music._Process(.5);
            music.Request(WorldCatalog.Meadow);music._Process(.5);
            music.Request(WorldCatalog.Greenhouse);music._Process(1);
            music._Process(2);
            Require(music.ActiveStream?.ResourcePath==WorldMusicController.TrackPath(WorldCatalog.Greenhouse) &&
                AudioServer.IsBusMute(bus),"Rapid transition lands on Greenhouse and preserves mute");
            music.Request("missing-test-resource");music._Process(2);
            Require(music.ActiveStream==null,"Missing resource fades to silence");
            music.Request("garden");music._Process(2);music.ToggleMute();
            Require(!AudioServer.IsBusMute(bus) && AudioServer.GetBusVolumeDb(0)==master,"Mute restores volume and leaves effects alone");
            foreach(var player in music.GetChildren().OfType<AudioStreamPlayer>())
            {
                player.Stop();
                player.Stream=null;
            }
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
