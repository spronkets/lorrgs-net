using System.Reflection;
using System.Text.Json;

namespace Lorrgs.WarcraftLogs.GameData;

/// <summary>A damage rule of an encounter: avoidable, avoidable unless the player has <see cref="Role"/>, or soak.</summary>
public sealed record EncounterRule(string Kind, string Ability, string? Role, string? Tip);

/// <summary>Per-encounter damage rules (embedded <c>encounter-rules.json</c>), matched by encounter and ability name.</summary>
public static class EncounterRules
{
    private sealed record Entry(string Encounter, IReadOnlyList<EncounterRule> Rules);
    private sealed record Document(IReadOnlyList<Entry> Encounters);

    private static readonly Lazy<IReadOnlyList<Entry>> Entries = new(Load);

    /// <summary>The rule for an ability in an encounter (the encounter's own rules first, then the ones for every fight).</summary>
    public static EncounterRule? Find(string? encounter, string? ability) =>
        Entries.Value
            .Where(entry => entry.Encounter == "*" || GameCatalogs.SameName(entry.Encounter, encounter))
            .OrderBy(entry => entry.Encounter == "*" ? 1 : 0)
            .SelectMany(entry => entry.Rules)
            .FirstOrDefault(rule => GameCatalogs.SameName(rule.Ability, ability));

    /// <summary>Whether the encounter has its own rules (beyond the ones for every fight).</summary>
    public static bool HasRules(string? encounter) =>
        Entries.Value.Any(entry => entry.Encounter != "*" && GameCatalogs.SameName(entry.Encounter, encounter));

    /// <summary>The encounter's own rules.</summary>
    public static IReadOnlyList<EncounterRule> For(string? encounter) =>
        Entries.Value.Where(entry => entry.Encounter != "*" && GameCatalogs.SameName(entry.Encounter, encounter)).SelectMany(entry => entry.Rules).ToList();

    private static IReadOnlyList<Entry> Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Lorrgs.WarcraftLogs.GameData.encounter-rules.json")!;
        return JsonSerializer.Deserialize<Document>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!.Encounters;
    }
}
