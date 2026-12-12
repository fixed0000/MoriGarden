using Godot;

namespace Mori;

public partial class GardenGame
{
    private void AddMusicVolumeSetting()
    {
        using var settings=new ConfigFile();
        settings.Load(DisplaySettingsPath);
        int percent=Mathf.Clamp(settings.GetValue("audio","music_volume",100).AsInt32(),0,100);
        music.SetVolume(percent);
        Text(pauseMenu,"Music Volume",16,new(22,293,196,34),GardenArt.Ink);
        var slider=new HSlider { Name="MusicVolume", MinValue=0, MaxValue=100, Step=1, Value=percent,
            Position=new(228,294), Size=new(146,30) };
        pauseMenu.AddChild(slider);
        var value=Text(pauseMenu,$"{percent}%",16,new(383,293,62,34),GardenArt.Ink);
        slider.ValueChanged+=amount=>
        {
            int selected=(int)amount;
            value.Text=$"{selected}%";
            music.SetVolume(selected);
        };
        slider.ValueChanged+=amount=>SaveDisplaySetting("audio","music_volume",(int)amount);
    }

    private bool musicPauseCheckStarted;

    private async void RunMusicPauseCheck()
    {
        if(musicPauseCheckStarted)return;
        musicPauseCheckStarted=true;
        try
        {
            if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--race-theme") >= 0)
            {
                await CheckRaceTheme();
                GetTree().Quit();
                return;
            }
            paused=true;
            pausedByFocus=false;
            UpdateUi();
            await ToSignal(GetTree().CreateTimer(1.5),SceneTreeTimer.SignalName.Timeout);
            var player=(AudioStreamPlayer)music.GetChild(0);
            if(!pauseMenu.Visible || !player.Playing || player.VolumeDb!=0)
                throw new System.InvalidOperationException("Music did not reach full volume with the pause menu open");
            music.ToggleMute();
            await ToSignal(GetTree().CreateTimer(.15),SceneTreeTimer.SignalName.Timeout);
            if(!AudioServer.IsBusMute(AudioServer.GetBusIndex("Music")) || !player.Playing)
                throw new System.InvalidOperationException("Pause menu mute changed playback");
            music.ToggleMute();
            var slider=pauseMenu.GetNode<HSlider>("MusicVolume");
            if(System.Array.IndexOf(OS.GetCmdlineUserArgs(),"--music-reopen")>=0)
            {
                if(slider.Value!=37 || Mathf.Abs(AudioServer.GetBusVolumeDb(AudioServer.GetBusIndex("Music"))-
                    (-18+Mathf.LinearToDb(.37f)))>.001f)
                    throw new System.InvalidOperationException("Restart did not restore saved music volume");
                GD.Print("MUSIC_VOLUME_REOPEN_OK");
            }
            else
            {
                slider.Value=37;
                paused=false;
                SwitchZone(GardenZone.Lobby);
                await ToSignal(GetTree().CreateTimer(2.7),SceneTreeTimer.SignalName.Timeout);
                if(music.ActiveStream?.ResourcePath!=WorldMusicController.TrackPath("plaza") || !player.Playing)
                    throw new System.InvalidOperationException("Completed Plaza transition did not start its track");
                GD.Print("MUSIC_TRAVEL_OK");
            }
            GD.Print("MUSIC_PAUSE_MENU_OK");
            GetTree().Quit();
        }
        catch(System.Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private async System.Threading.Tasks.Task CheckRaceTheme()
    {
        SetPhysicsProcess(false);
        SetupStadiumDemo();
        var session = stadium!;
        var player = (AudioStreamPlayer)music.GetChild(0);

        async System.Threading.Tasks.Task WaitForTrack(string track)
        {
            for (int frame = 0; frame < 80; frame++)
            {
                if (player.Playing && music.ActiveStream?.ResourcePath == WorldMusicController.TrackPath(track) &&
                    player.VolumeDb >= -.01f) return;
                await ToSignal(GetTree().CreateTimer(.05), SceneTreeTimer.SignalName.Timeout);
            }
            throw new System.InvalidOperationException("Music did not reach full gain: " + track);
        }

        await WaitForTrack("stadium");
        session.Start("stadium-fern", "race-mushroom-forest-1");
        await WaitForTrack("race");
        if (player.Stream is not AudioStreamOggVorbis { Loop: true } theme || theme.GetLength() < 100)
            throw new System.InvalidOperationException("Race theme is missing its full loop");

        player.Seek((float)theme.GetLength() - .35f);
        for (int frame = 0; frame < 66; frame++)
        {
            await ToSignal(GetTree().CreateTimer(.075), SceneTreeTimer.SignalName.Timeout);
            session.Step(.075f, camera);
            UpdateUi();
        }
        if (session.Race is not { Countdown: <= 0 } || !player.Playing ||
            player.GetPlaybackPosition() is < .1f or > 9f)
            throw new System.InvalidOperationException("The race theme did not loop while the race was running");

        session.Leave();
        await WaitForTrack("stadium");
        GD.Print("RACE_THEME_OK: live race, Vorbis loop, return to Stadium");
    }
}
