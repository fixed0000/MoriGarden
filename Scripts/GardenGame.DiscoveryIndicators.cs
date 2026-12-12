using System.IO;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool discoveryIndicatorsEnabled=true;

    private void AddDiscoveryIndicatorSetting()
    {
        string path=Path.Combine(Path.GetDirectoryName(savePath)!,"display-settings.cfg");
        using var settings=new ConfigFile();
        if(settings.Load(path)==Error.Ok)
            discoveryIndicatorsEnabled=settings.GetValue("exploration","discovery_indicators",true).AsBool();
        var toggle=new CheckButton
        {
            Text="Exploration indicators",ButtonPressed=discoveryIndicatorsEnabled,
            Position=new(22,186),Size=new(420,42)
        };
        toggle.AddThemeColorOverride("font_color",GardenArt.Ink);
        toggle.AddThemeColorOverride("font_hover_color",GardenArt.Ink);
        toggle.AddThemeColorOverride("font_pressed_color",GardenArt.Ink);
        pauseMenu.AddChild(toggle);
        toggle.Toggled+=enabled=>
        {
            discoveryIndicatorsEnabled=enabled;
            using var file=new ConfigFile();
            file.Load(path);
            file.SetValue("exploration","discovery_indicators",enabled);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                if(file.Save(path)!=Error.Ok)Notify("Could not save the exploration indicator preference.");
            }
            catch(System.Exception error) when(error is IOException or System.UnauthorizedAccessException)
            { Notify("Could not save the exploration indicator preference."); }
        };
    }
}
