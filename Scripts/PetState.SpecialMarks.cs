using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mori;

public sealed record SpecialMarkDefinition(string Id, string Category, string Name, string Description, bool RequiresPet);
public sealed record SpecialMark(string TypeId, double EarnedAtSeconds, string Circumstances,
    string? RelatedPetId = null, string? RelatedCharacterId = null, string? EventOrMissionId = null);

public static class SpecialMarkCatalog
{
    public const string CloseFriendship = "close-friendship";

    private static readonly IReadOnlyDictionary<string, SpecialMarkDefinition> Definitions =
        new Dictionary<string, SpecialMarkDefinition>(StringComparer.Ordinal)
        {
            [CloseFriendship] = new(CloseFriendship, "Relationships", "Close Friendship",
                "Recognizes a close friendship with another Pet.", RequiresPet: true)
        };

    public static SpecialMarkDefinition? Find(string id) => Definitions.GetValueOrDefault(id);

    internal static bool Valid(SpecialMark? mark)
    {
        if (mark == null || !DiscoveryMemory.ValidId(mark.TypeId) ||
            !double.IsFinite(mark.EarnedAtSeconds) || mark.EarnedAtSeconds < 0 ||
            string.IsNullOrWhiteSpace(mark.Circumstances) || mark.Circumstances.Length > 400)
            return false;

        return (mark.RelatedPetId == null || DiscoveryMemory.ValidId(mark.RelatedPetId)) &&
            (mark.RelatedCharacterId == null || DiscoveryMemory.ValidId(mark.RelatedCharacterId)) &&
            (mark.RelatedPetId == null || mark.RelatedCharacterId == null) &&
            (mark.EventOrMissionId == null || DiscoveryMemory.ValidId(mark.EventOrMissionId)) &&
            (Find(mark.TypeId)?.RequiresPet != true || mark.RelatedPetId != null);
    }

    internal static bool SameAward(SpecialMark a, SpecialMark b)
    {
        if (a.TypeId != b.TypeId) return false;
        if (a.EventOrMissionId != null && a.EventOrMissionId == b.EventOrMissionId &&
            a.RelatedPetId == b.RelatedPetId && a.RelatedCharacterId == b.RelatedCharacterId) return true;
        return a.RelatedPetId == b.RelatedPetId && a.RelatedCharacterId == b.RelatedCharacterId &&
            (a.TypeId == CloseFriendship || a.EventOrMissionId == b.EventOrMissionId);
    }
}

public sealed partial class PetState
{
    [JsonInclude]
    public IReadOnlyList<SpecialMark> SpecialMarks { get; private set; } = Array.Empty<SpecialMark>();

    public bool TryAwardSpecialMark(string ownerId, string typeId, string circumstances,
        string? relatedPetId = null, string? relatedCharacterId = null, string? eventOrMissionId = null)
    {
        if (!DiscoveryMemory.ValidId(ownerId) || ownerId == relatedPetId ||
            !DiscoveryMemory.ValidId(typeId) || SpecialMarkCatalog.Find(typeId) == null)
            return false;

        var award = new SpecialMark(typeId, History.Seconds, circumstances, relatedPetId, relatedCharacterId, eventOrMissionId);
        if (!SpecialMarkCatalog.Valid(award) || SpecialMarks.Any(existing => SpecialMarkCatalog.SameAward(existing, award)))
            return false;

        SpecialMarks = Array.AsReadOnly(SpecialMarks.Append(award).ToArray());
        return true;
    }

    internal void ValidateSpecialMarks()
    {
        if (SpecialMarks == null || SpecialMarks.Any(mark => !SpecialMarkCatalog.Valid(mark)))
            throw new ArgumentException("Invalid special marks. The save was kept.");

        // Keep the first receipt if a save already contains a replay.
        var distinct = new List<SpecialMark>();
        foreach (var mark in SpecialMarks)
            if (!distinct.Any(existing => SpecialMarkCatalog.SameAward(existing, mark))) distinct.Add(mark);
        SpecialMarks = distinct.Count == 0 ? Array.Empty<SpecialMark>() : distinct.AsReadOnly();
    }

    internal IEnumerable<object> SpecialMarkDiagnostics() => SpecialMarks.Select(mark =>
    {
        var definition = SpecialMarkCatalog.Find(mark.TypeId);
        return new { mark.TypeId, Name = definition?.Name ?? mark.TypeId, Category = definition?.Category ?? "Other",
            Description = definition?.Description ?? "", mark.EarnedAtSeconds, mark.Circumstances,
            mark.RelatedPetId, mark.RelatedCharacterId, mark.EventOrMissionId };
    });
}
