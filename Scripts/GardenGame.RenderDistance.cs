using System.IO;
using Godot;

namespace Mori;

internal enum RenderDistance { Low,Medium,High,Ultra }

internal static class SceneRenderDistance
{
    internal static void Apply(Node root,Camera3D camera,RenderDistance distance)
    {
        MeadowGrass.Thickness(distance);
        camera.Far=distance switch { RenderDistance.Low=>420,RenderDistance.Medium=>640,RenderDistance.High=>930,_=>1250 };
        foreach(var child in root.FindChildren("*","MultiMeshInstance3D",true,false))
        {
            if(child is not MultiMeshInstance3D mesh || !mesh.HasMeta("distance_detail"))continue;
            bool detail=mesh.GetMeta("distance_detail").AsBool();
            mesh.VisibilityRangeEnd=distance switch {
                RenderDistance.Low=>detail ? 46 : 132,
                RenderDistance.Medium=>detail ? 92 : 216,
                RenderDistance.High=>detail ? 278 : 0,
                _=>0
            };
            mesh.VisibilityRangeEndMargin=mesh.VisibilityRangeEnd==0 ? 0 : detail ? 12 : 20;
        }
    }
}

public partial class GardenGame
{
    private float horizonLightWait;
    private void UpdateHorizon(float seconds)
    {
        if(zone is not (GardenZone.Garden or GardenZone.Stadium or GardenZone.MarbleIsle))return;
        horizonLightWait-=seconds;
        if(horizonLightWait>0)return;
        horizonLightWait=.3f;
        GardenHorizon.Lighting(world,GardenDayCycle.Evaluate(pet.GardenSeconds),camera.Far);MarbleWaters.Dark=1-GardenDayCycle.Evaluate(pet.GardenSeconds).DaylightIntensity;
    }
    private RenderDistance renderDistance=RenderDistance.High;
    private string DisplaySettingsPath=>Path.Combine(Path.GetDirectoryName(savePath)!,"display-settings.cfg");

    private void AddRenderDistanceSetting()
    {
        using var settings=new ConfigFile();
        if(settings.Load(DisplaySettingsPath)==Error.Ok)
            renderDistance=(RenderDistance)Mathf.Clamp(settings.GetValue("graphics","render_distance",(int)RenderDistance.High).AsInt32(),0,3);
        GameMenu.Say(settingsPage,"Render Distance",16,new(32,261,240,38),GameMenu.Ink);
        var options=new OptionButton { Name="RenderDistance",Position=new(288,256),Size=new(260,38) };
        foreach(var label in System.Enum.GetNames<RenderDistance>())options.AddItem(label);
        options.Select((int)renderDistance);
        settingsPage.AddChild(options);
        options.ItemSelected+=index=>
        {
            renderDistance=(RenderDistance)index;
            ApplyRenderDistance();
            SaveDisplaySetting("graphics","render_distance",(int)renderDistance);
        };
        ApplyRenderDistance();
    }
    private void ApplyRenderDistance()
    {
        SceneRenderDistance.Apply(world,camera,renderDistance);
        horizonLightWait=0;
        UpdateHorizon(0);
        cameraRig.SetWaterPresentation(zone);
        BindPortrait();
    }

    private void SaveDisplaySetting(string section,string key,Variant value)
    {
        using var file=new ConfigFile();
        file.Load(DisplaySettingsPath);
        file.SetValue(section,key,value);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DisplaySettingsPath)!);
            if(file.Save(DisplaySettingsPath)!=Error.Ok)Notify("Could not save display settings.");
        }
        catch(System.Exception error) when(error is IOException or System.UnauthorizedAccessException)
        { Notify("Could not save display settings."); }
    }
}
