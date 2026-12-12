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
}
