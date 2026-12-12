using System;
using Godot;

namespace Mori;

internal sealed partial class WorldMusicController : Node
{
    private const string MusicBus="Music";
    private const float FadeSeconds=2;
    private readonly AudioStreamPlayer[] players=new AudioStreamPlayer[2];
    private int bus, current;
    private float fade=1;
    private string? active;
    private string requested="garden";
    private bool muted;
    private int volume=100;
    internal AudioStream? ActiveStream=>players[current].Stream;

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
        for(int i=0;i<players.Length;i++)
        {
            players[i]=new AudioStreamPlayer { Bus=MusicBus };
            AddChild(players[i]);
        }
        ApplyVolume();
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
        if(fade>=1 && requested!=active)
        {
            active=requested;
            var path=TrackPath(active);
            var stream=path.Length>0 && ResourceLoader.Exists(path)
                ? ResourceLoader.Load<AudioStream>(path,cacheMode:ResourceLoader.CacheMode.Ignore) : null;
            current=1-current;
            if(stream is AudioStreamOggVorbis ogg)ogg.Loop=true;
            if(stream is AudioStreamWav wav)
            {
                wav.LoopMode=AudioStreamWav.LoopModeEnum.Forward;
                wav.LoopEnd=Mathf.RoundToInt((float)wav.GetLength()*wav.MixRate);
            }
            var incoming=players[current];
            incoming.Stream=stream;
            SetGain(incoming,0);
            if(stream!=null)incoming.Play();
            fade=0;
        }
        if(fade>=1)return;
        fade=Math.Min(1,fade+(float)delta/FadeSeconds);
        SetGain(players[current],fade);
        var outgoing=players[1-current];
        SetGain(outgoing,1-fade);
        if(fade>=1)
        {
            outgoing.Stop();
            outgoing.Stream=null;
        }
    }

    private static void SetGain(AudioStreamPlayer player,float linear) =>
        player.VolumeDb=Mathf.LinearToDb(Math.Max(linear,.0001f));
}
