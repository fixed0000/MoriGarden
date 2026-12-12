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
}
