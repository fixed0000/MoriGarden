using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool discoveryIndicatorsEnabled=true;

    private void AddDiscoveryIndicatorSetting()
    {
        using var settings=new ConfigFile();
        if(settings.Load(DisplaySettingsPath)==Error.Ok)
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
            SaveDisplaySetting("exploration","discovery_indicators",enabled);
        };
    }
}
