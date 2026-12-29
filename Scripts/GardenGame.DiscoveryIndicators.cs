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
            Position=new(32,322),Size=new(516,42)
        };
        settingsPage.AddChild(toggle);
        toggle.Toggled+=enabled=>
        {
            discoveryIndicatorsEnabled=enabled;
            SaveDisplaySetting("exploration","discovery_indicators",enabled);
        };
    }
}
