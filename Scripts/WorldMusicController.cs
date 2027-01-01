using System;
using Godot;

namespace Mori;

internal sealed partial class WorldMusicController : Node
{
    internal const string MusicBus="Music";
    private const float FadeOutSeconds=1.2f;
    private const float FadeInSeconds=1.25f;
    private AudioStreamPlayer player=null!;
    private int bus;
    // The same progress drives both directions, so a reversal keeps the current gain.
    private float fade;
    private string? active;
    private string requested="garden";
    private bool muted;
    private int volume=100;
    internal AudioStream? ActiveStream=>player.Stream;

    // Besides the places: the title screen, the garden while it is dark, the Jewel courses and the podium after a race.
    internal static string Context(string area,bool race,bool karate,bool results,bool title=false,bool night=false,bool jewel=false,bool podium=false) =>
        title ? "title" : area=="stadium" ? podium ? "podium" : results ? area : race ? jewel ? "jewel-race" : "race" : karate ? "karate" : area : area=="garden" && night ? "garden-night" : area;

    internal static string TrackPath(string context) => context switch
    {
        WorldCatalog.Station or WorldCatalog.Hillside => "", // The two arrival places use the environmental mix.
        "garden" or WorldCatalog.Village => "res://Audio/garden-loop.wav",
        "race" or "karate" or "jewel-race" or "podium" or "title" or "garden-night" => $"res://Audio/Music/{context}.ogg",
        _ when WorldCatalog.Default.Areas.ContainsKey(context) => $"res://Audio/Music/{context}.ogg",
        _ => ""
    };

    public override void _Ready()
    {
        bus=AudioServer.GetBusIndex(MusicBus);
        if(bus<0)
        {
            AudioServer.AddBus();
            bus=AudioServer.BusCount-1;
            AudioServer.SetBusName(bus,MusicBus);
        }
        ProcessMode=ProcessModeEnum.Always;
        player=new AudioStreamPlayer { Bus=MusicBus };
        AddChild(player);
        ApplyVolume();
    }

    // A track the editor has not imported yet is read from the file itself, like the models.
    private static AudioStream? Straight(string path)
    {
        if(!path.EndsWith(".ogg") || !FileAccess.FileExists(path) || AudioStreamOggVorbis.LoadFromFile(ProjectSettings.GlobalizePath(path)) is not {} track)return null;
        track.TakeOverPath(path);return track;
    }
    internal void Request(string context)=>requested=context;
    internal void ToggleMute()
    {
        muted=!muted;
        ApplyVolume();
    }
    internal void SetVolume(int percent)
    {
        volume=Math.Clamp(percent,0,100);
        ApplyVolume();
    }
    private void ApplyVolume()
    {
        AudioServer.SetBusVolumeDb(bus,-18+Mathf.LinearToDb(Math.Max(volume/100f,.0001f)));
        AudioServer.SetBusMute(bus,muted || volume==0);
    }

    // While the Pets have a tune of their own nearby, the music of the place steps back.
    internal bool Hushed;
    private float level=1;
    public override void _Process(double delta)
    {
        float seconds=(float)delta;
        float wanted=Hushed ? .16f : 1;if(level!=wanted){level=Mathf.MoveToward(level,wanted,seconds/.9f);ApplyGain();}
        if(requested!=active)
        {
            if(player.Stream!=null)
            {
                float remaining=fade*FadeOutSeconds;
                if(seconds<remaining)
                {
                    fade=Math.Max(0,fade-seconds/FadeOutSeconds);
                    ApplyGain();
                    return;
                }
                seconds-=remaining;
                fade=0;
                ApplyGain();
                player.Stop();
                player.Stream=null;
            }
            StartRequestedTrack();
        }
        if(player.Stream==null || fade>=1)return;
        fade=Math.Min(1,fade+seconds/FadeInSeconds);
        ApplyGain();
    }

    private void StartRequestedTrack()
    {
        active=requested;
        var path=TrackPath(active);
        var stream=path.Length>0 && ResourceLoader.Exists(path)
            ? ResourceLoader.Load<AudioStream>(path,cacheMode:ResourceLoader.CacheMode.Ignore) : Straight(path);
        if(stream is AudioStreamOggVorbis ogg)ogg.Loop=true;
        if(stream is AudioStreamWav wav)
        {
            wav.LoopMode=AudioStreamWav.LoopModeEnum.Forward;
            wav.LoopEnd=Mathf.RoundToInt((float)wav.GetLength()*wav.MixRate);
        }
        if(stream==null)return;
        player.Stream=stream;
        fade=0;
        ApplyGain();
        player.Play();
    }

    private void ApplyGain()
    {
        float smooth=fade*fade*(3-2*fade)*level;
        player.VolumeDb=smooth>0 ? Mathf.LinearToDb(smooth) : -120;
    }
}
