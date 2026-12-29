using System;
using System.Linq;
using Godot;

namespace Mori;

// Who walks in the garden: the hero or the heroine. The gardens, the Pets, the bags and the progress are the same for
// everybody, but for the Pets they are different people: each has a friendship of its own (PetState.Characters.cs).
public partial class GardenGame
{
    private string gardener=PersonLooks.Boy;

    private void ReadHeroChoice()
    {
        using var settings=new ConfigFile();
        if(settings.Load(DisplaySettingsPath)==Error.Ok)gardener=HeroModels.Known(settings.GetValue("hero","look",PersonLooks.Boy).AsString());
        // A test run can ask for either of them.
        if(OS.GetEnvironment("MORI_TEST_DIRECTORY").Length>0 && OS.HasEnvironment("MORI_HERO"))gardener=HeroModels.Known(OS.GetEnvironment("MORI_HERO"));
        PlayAs(gardener);
    }
    // From here on everything a Pet goes through with the player belongs to this person.
    private static void PlayAs(string id){TamagochiDrawing.Gardener=id;GameContext.Activate(id);}

    private void AddHeroSetting()
    {
        GameMenu.Say(settingsPage,"Gardener",16,new(32,205,240,38),GameMenu.Ink);
        var options=new OptionButton { Name="Gardener",Position=new(288,200),Size=new(260,38) };
        foreach(var (_,title) in HeroModels.Choices)options.AddItem(title);
        options.Select(Math.Max(0,Array.FindIndex(HeroModels.Choices,c=>c.Id==gardener)));
        settingsPage.AddChild(options);
        options.ItemSelected+=index=>
        {
            if(WearHero(HeroModels.Choices[(int)index].Id))SaveDisplaySetting("hero","look",gardener);
            else options.Select(Math.Max(0,Array.FindIndex(HeroModels.Choices,c=>c.Id==gardener)));
        };
    }

    // The new model takes the place of the old one; if it cannot be loaded, the old one stays.
    private bool WearHero(string id)
    {
        if(id==gardener && importedAvatar!=null)return true;
        string before=gardener;var old=importedAvatar;
        gardener=HeroModels.Known(id);
        if(!LoadAvatar()){gardener=before;old?.Show();Notify("This model could not be loaded.");return false;}
        old?.QueueFree();
        PlayAs(gardener);
        BindPortrait();
        return true;
    }
}
