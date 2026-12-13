namespace Lorrgs.WarcraftLogs.Models.Breakdown;

/// <summary>
/// One raid member's preparation at the pull, from their CombatantInfo: item level, enchants, weapon oils and stones,
/// and the consumables they had up (flask or elixirs, food, scrolls, runes).
/// </summary>
public sealed record RaidAuditRow
{
    public int SourceId { get; init; }
    public required string Name { get; init; }
    public string? ClassName { get; init; }
    public double AverageItemLevel { get; init; }
    public IReadOnlyList<string> MissingEnchantSlots { get; init; } = [];
    /// <summary>Weapon slots without an oil or stone (editions where they exist), null when not checked.</summary>
    public IReadOnlyList<string>? MissingWeaponEnhancements { get; init; }
    /// <summary>Gems socketed in the gear.</summary>
    public int Gems { get; init; }
    /// <summary>Slots with empty sockets, null when not checked (no gems in the edition, or sockets unknown).</summary>
    public IReadOnlyList<string>? EmptySocketSlots { get; init; }
    public IReadOnlyList<string> Flasks { get; init; } = [];
    public IReadOnlyList<string> Elixirs { get; init; } = [];
    public IReadOnlyList<string> Food { get; init; } = [];
    public IReadOnlyList<string> Scrolls { get; init; } = [];
    public IReadOnlyList<string> Runes { get; init; } = [];
    public int RaidBuffs { get; init; }
}
