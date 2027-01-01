using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mori;

// Authored homes use stable IDs independent of the player's family and save slots.
internal static class TamagochiVillage
{
    // Nobody owns a house here: this is only where each of them is met for the first time.
    internal sealed record Home(string Id, string Name, string Color, WorldPoint Start);
    internal static readonly Home[] Homes =
    {
        new("village-fern", "Fern", "Green", new(-1.4f, 0, -7.9f)),
        new("village-pip", "Pip", "Yellow", new(-10.4f, 0, 8.3f)),
        new("village-reed", "Reed", "Blue", new(10.8f, 0, 5.2f)),
        new("village-mallow", "Mallow", "Pink", new(4.2f, 0, 10.2f))
    };

    internal static WorldPoint Threshold(Home home) => home.Start;

    internal static bool Owns(string id) => Homes.Any(home => home.Id == id);

    internal static IEnumerable<GardenEggState> Residents(PetState garden)
    {
        var records = garden.VillageResidents ??= new();
        foreach (var home in Homes)
        {
            var entry = records.Find(pet => pet.Id == home.Id);
            if (entry == null)
            {
                var at = Threshold(home);
                entry = new GardenEggState
                {
                    Id = home.Id, Color = home.Color, Home = WorldCatalog.Village,
                    Hatched = true, X = at.X, Y = at.Y, Z = at.Z,
                    Tamagochi = new PetState { Name = home.Name, Run = 260, Energy = 85, GardenEggs = new(),
                        Fullness = 85, Fun = 55, FavoriteFruit = FruitKinds.Blue }
                };
                entry.Tamagochi.Validate();
                records.Add(entry);
            }
            yield return entry;
        }
    }
}

public sealed partial class PetState
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<GardenEggState>? VillageResidents { get; set; }
}
