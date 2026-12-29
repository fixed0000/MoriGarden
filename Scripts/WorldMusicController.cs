using System;
using Godot;

namespace Mori;

internal sealed partial class WorldMusicController : Node
{
    private const string MusicBus="Music";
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

    internal static string Context(string area,bool race,bool karate,bool results) =>
        area=="stadium" && !results ? race ? "race" : karate ? "karate" : area : area;

    internal static string TrackPath(string context) => context switch
    {
        "garden" => "res://Audio/garden-loop.wav",
        "race" or "karate" => $"res://Audio/Music/{context}.ogg",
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

    public override void _Process(double delta)
    {
        float seconds=(float)delta;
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
        float smooth=fade*fade*(3-2*fade);
        player.VolumeDb=smooth>0 ? Mathf.LinearToDb(smooth) : -120;
    }
}
