using System;
using System.Linq;
using System.Text.Json;
using Mori;

internal static class SpecialMarkChecks
{
    internal static void Run(Action<bool, string> check)
    {
        const string kind = SpecialMarkCatalog.CloseFriendship;
        var older = JsonSerializer.Deserialize<PetState>("{}")!;
        check(older.SpecialMarks.Count == 0, "Old save without special marks loads with an empty collection");
        older.FavoriteToy = "Building Blocks";
        older.Validate();
        check(older.PreferredToy == "Building Blocks", "Building Blocks survive favorite validation");
        check(!older.TryAwardSpecialMark("main", kind, "Missing peer") &&
              !older.TryAwardSpecialMark("main", kind, "Self", relatedPetId: "main") &&
              !older.TryAwardSpecialMark("main", "unknown", "Unregistered type"),
            "Mark catalog rejects unknown, unlinked and self-linked awards");
        older.History.Advance(48);
        check(older.TryAwardSpecialMark("main", kind, "Met on a walk", "blue-pet", eventOrMissionId: "walk-1"),
            "Explicit award records a friendship");
        older.History.Advance(34);
        check(!older.TryAwardSpecialMark("main", kind, "Second award", "blue-pet", eventOrMissionId: "walk-2") &&
              older.TryAwardSpecialMark("main", kind, "Played together", "gold-pet", eventOrMissionId: "walk-1"),
            "Friendship marks belong to specific peers and replay cannot create another mark");
        var copy = JsonSerializer.Deserialize<PetState>(JsonSerializer.Serialize(older))!;
        copy.Validate();
        check(copy.SpecialMarks.SequenceEqual(older.SpecialMarks) && copy.SpecialMarks[0].EarnedAtSeconds == 48 &&
              !copy.TryAwardSpecialMark("main", kind, "Replay after load", "blue-pet", eventOrMissionId: "walk-1"),
            "Mark metadata, order and replay protection survive save round-trip");
        var duplicate = JsonSerializer.SerializeToNode(copy)!.AsObject();
        var marks = duplicate["SpecialMarks"]!.AsArray();
        marks.Add(marks[0]!.DeepClone());
        var loaded = duplicate.Deserialize<PetState>()!;
        loaded.Validate();
        check(loaded.SpecialMarks.SequenceEqual(copy.SpecialMarks), "Old duplicate receipts collapse on load");
    }
}
