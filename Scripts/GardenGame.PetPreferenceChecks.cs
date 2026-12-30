using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool petPreferenceCheckStarted;

    private async void RunPetPreferenceChecks()
    {
        if (petPreferenceCheckStarted) return;
        petPreferenceCheckStarted = true;
        SetPhysicsProcess(false);
        try
        {
            string directory = Path.GetDirectoryName(savePath)!;
            pet = SaveStore.Load(OS.GetEnvironment("MORI_PREFERENCES_INPUT"), out _);
            SwitchZone(GardenZone.Garden, restoring: true);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            var friendEntry = pet.GardenEggs.First(entry => entry.Hatched && entry.Tamagochi != null);
            var friendState = friendEntry.Tamagochi!;
            var car = world.GetChildren().OfType<ToyCar>().First(toy => toy.PreferenceId == "toy-car");
            var rattle = world.GetChildren().OfType<ToyCar>().First(toy => toy.IsRattle);
            friend.Position = new(20, 0, 14);
            car.Position = rattle.Position = friend.Position + Vector3.Back * .8f;

            void Expect(bool passed, string description)
            {
                if (!passed) throw new Exception(description);
                GD.Print($"PET_PREFERENCES: {description}");
            }

            string? Pick(PetState state, bool carFree = true)
            {
                var interest = new TamagochiInterests();
                interest.BeginSelected(TamagochiActivity.Play, friend, state, Array.Empty<FruitTree>(),
                    new[] { car, rattle }, item => carFree || item != car);
                return (interest.Target as ToyCar)?.PreferenceId;
            }

            var carPet = new PetState { FavoriteToy = "Toy Car", LikesToyCars = true, Fun = 25 };
            var rattlePet = new PetState { FavoriteToy = "Rattle", LikesToyCars = true, Fun = 25 };
            TamagochiToyAutonomy.For(carPet).Bind("preferences-check");
            TamagochiToyAutonomy.For(rattlePet).Bind("preferences-check");
            int carChoices = Enumerable.Range(0, 500).Count(_ => Pick(carPet) == "toy-car");
            int rattleCarChoices = Enumerable.Range(0, 500).Count(_ => Pick(rattlePet) == "toy-car");
            Expect(carChoices is > 250 and < 500 && rattleCarChoices is > 0 and < 250,
                $"Favorite changes actual target draws ({carChoices} vs {rattleCarChoices} car choices in 500), with both available");
            Expect(Pick(carPet, carFree: false) == "rattle", "A reserved favorite cannot win");
            TamagochiToyAutonomy.For(carPet).FinishedToy(carPet, "toy-car");
            Expect(Pick(carPet) == "rattle", "A second copy of the same toy type cannot bypass the repeat interval");
            carPet.History.Advance(TamagochiToyAutonomy.ToyRepeatInterval);
            Expect(Enumerable.Range(0, 32).Any(_ => Pick(carPet) == "toy-car"), "The favorite returns after its repeat interval");

            Expect(pet.TryAwardSpecialMark("main", SpecialMarkCatalog.CloseFriendship, "Test friendship in the garden.",
                relatedPetId: friendEntry.Id, eventOrMissionId: "preferences-check"),
                "An explicit grant records a friendship with the resident's persistent ID");
            Expect(!pet.TryAwardSpecialMark("main", SpecialMarkCatalog.CloseFriendship, "Replayed receipt",
                relatedPetId: friendEntry.Id, eventOrMissionId: "preferences-check") && friendState.SpecialMarks.Count == 0,
                "Replay gives no duplicate and the resident does not receive the owner's mark");

            var roster = new Dictionary<string, PetState> { ["main"] = pet, [friendEntry.Id] = friendState };
            var bridge = new TamagochiEditorBridge(directory);
            bridge.Poll(roster, true);
            string snapshotPath = Path.Combine(directory, "tamagochi-editor-state.json");
            var before = JsonNode.Parse(File.ReadAllText(snapshotPath))!;
            File.WriteAllText(Path.Combine(directory, "tamagochi-editor-request.json"), new JsonObject
            {
                ["session"] = before["session"]!.DeepClone(), ["id"] = "favorite-edit", ["target"] = "main",
                ["patch"] = new JsonObject { ["FavoriteToy"] = "Building Blocks" }
            }.ToJsonString());
            var updated = bridge.Poll(roster, true);
            Expect(updated?.PreferredToy == "Building Blocks" && updated.SpecialMarks.Count == 1,
                "Live editor update preserves the receipt and accepts Building Blocks");
            pet = updated!;
            RebindGardenExecutors("main", pet);

            SaveStore.Save(savePath, pet);
            pet = SaveStore.Load(savePath, out _);
            SwitchZone(GardenZone.CoastalCove, restoring: true);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            Expect(pet.SpecialMarks.Single().RelatedPetId == friendEntry.Id && pet.PreferredToy == "Building Blocks",
                "Save, reload and location change preserve the favorite and mark");

            details.Show();
            OpenSpecialMarks();
            Expect(specialMarksText.Text.Contains("Close Friendship") && specialMarksText.Text.Contains(friendState.Name),
                "The card displays the mark and resolves the linked resident");
            if (DisplayServer.GetName() != "headless")
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var screenshot = GetViewport().GetTexture().GetImage();
                if (screenshot.SavePng(Path.Combine(directory, "special-marks.png")) != Error.Ok)
                    throw new IOException("Could not save screenshot");
            }
            roster["main"] = pet;
            bridge.Poll(roster, true);
            GD.Print("PET_PREFERENCES_OK");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError("PET_PREFERENCES_FAILED: " + error);
            GetTree().Quit(1);
        }
    }
}
