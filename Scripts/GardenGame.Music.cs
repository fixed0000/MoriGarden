using Godot;

namespace Mori;

public partial class GardenGame
{
    // Dark enough for the quiet track of the garden; two borders, so dusk does not change it twice.
    private bool gardenDark;
    private bool GardenIsDark(){float light=GardenDayCycle.Evaluate(pet.GardenSeconds).DaylightIntensity;return gardenDark=light<(gardenDark ? .34f : .20f);}
    private void AddSoundSettings()
    {
        using var settings=new ConfigFile();
        settings.Load(DisplaySettingsPath);
        void Loudness(string name,string title,string key,float y,System.Action<int> set)
        {
            int percent=Mathf.Clamp(settings.GetValue("audio",key,100).AsInt32(),0,100);set(percent);
            GameMenu.Say(settingsPage,title,16,new(32,y,240,34),GameMenu.Ink);
            var value=GameMenu.Say(settingsPage,$"{percent}%",16,new(564,y,80,34),GameMenu.Ink);
            var slider=new HSlider { Name=name,MinValue=0,MaxValue=100,Step=1,Value=percent,Position=new(288,y+1),Size=new(260,30) };
            settingsPage.AddChild(slider);
            slider.ValueChanged+=amount=>
            {
                int selected=(int)amount;value.Text=$"{selected}%";set(selected);SaveDisplaySetting("audio",key,selected);
            };
        }
        // The Master bus carries everything, the music too.
        Loudness("OverallVolume","Overall Volume","overall_volume",92,percent=>
        {
            AudioServer.SetBusVolumeDb(0,Mathf.LinearToDb(System.Math.Max(percent/100f,.0001f)));AudioServer.SetBusMute(0,percent==0);
        });
        Loudness("MusicVolume","Music Volume","music_volume",146,percent=>music.SetVolume(percent));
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
            var slider=settingsPage.GetNode<HSlider>("MusicVolume");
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
