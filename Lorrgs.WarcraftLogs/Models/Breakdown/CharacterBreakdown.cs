namespace Lorrgs.WarcraftLogs.Models.Breakdown;

/// <summary>The player's gear, stats and auras at the pull, from the log's combatant info.</summary>
public sealed record CharacterBreakdown
{
    public string? Expansion { get; init; }
    public double AverageItemLevel { get; init; }
    public IReadOnlyList<GearItem> Gear { get; init; } = [];
    public IReadOnlyList<string> MissingEnchantSlots { get; init; } = [];
    /// <summary>Slots with empty gem sockets; null when the edition has no gems or sockets couldn't be looked up.</summary>
    public IReadOnlyList<string>? EmptySocketSlots { get; init; }
    public IReadOnlyList<StatValue> Stats { get; init; } = [];
    /// <summary>The player's own auras at the pull that aren't consumables: talents, passives, forms.</summary>
    public IReadOnlyList<AuraInfo> Talents { get; init; } = [];
    /// <summary>Auras other players gave them at the pull.</summary>
    public IReadOnlyList<AuraInfo> RaidBuffs { get; init; } = [];
    /// <summary>The spec id the log gives, when it gives one. Warcraft Logs' own id, not the talent tree's.</summary>
    public int? SpecId { get; init; }
    /// <summary>
    /// The spec id of the player's talent tree in the log's edition, worked out from their talents; null when the
    /// edition has no trees or the talents match none.
    /// </summary>
    public int? TalentSpecId { get; init; }
    /// <summary>
    /// The player's spec ("Beast Mastery"): their talent tree's spec where the edition has trees, otherwise the spec
    /// Warcraft Logs gives for them in the fight; null when neither is known.
    /// </summary>
    public string? SpecName { get; init; }
    /// <summary>The player's race, known only from a racial ability they cast in the fight; null otherwise.</summary>
    public string? Race { get; init; }
    /// <summary>The racial ability that tells the race.</summary>
    public string? RaceAbility { get; init; }
    /// <summary>"Alliance" or "Horde"; null when unknown.</summary>
    public string? Faction { get; init; }
    /// <summary>Where the faction comes from: "racial", "character" (their Warcraft Logs character) or "guild" (the log's guild).</summary>
    public string? FactionSource { get; init; }
    /// <summary>Talent tree choices, node entry id to rank (Retail and WoW Forever); empty when the log has none.</summary>
    public IReadOnlyDictionary<int, int> TalentTree { get; init; } = new Dictionary<int, int>();
    /// <summary>
    /// The race's racial traits in the edition with what each does (WoW Forever), or the racials the player cast where
    /// the edition's list isn't known; empty when the race isn't known.
    /// </summary>
    public IReadOnlyList<RacialTraitInfo> RacialTraits { get; init; } = [];
}

/// <summary>A racial trait, as Wowhead describes it, and how often the player cast it in the fight.</summary>
public sealed record RacialTraitInfo(int SpellId, string Name, string? Icon, string? Description, string? Cooldown, int Casts = 0);

/// <summary>An equipped item. Enchant and gem values are game ids; the log gives no names.</summary>
public sealed record GearItem
{
    public int Slot { get; init; }
    public required string SlotName { get; init; }
    public int ItemId { get; init; }
    /// <summary>The item's name, when it could be looked up (logs give only the id).</summary>
    public string? Name { get; init; }
    public int ItemLevel { get; init; }
    public int Quality { get; init; }
    public string? Icon { get; init; }
    public int? PermanentEnchant { get; init; }
    public int? TemporaryEnchant { get; init; }
    public string? PermanentEnchantName { get; init; }
    public string? TemporaryEnchantName { get; init; }
    public IReadOnlyList<GemInfo> Gems { get; init; } = [];
    /// <summary>The item's gem sockets, when known.</summary>
    public int? Sockets { get; init; }
    /// <summary>Sockets without a gem, when the item's sockets are known.</summary>
    public int? EmptySockets => Sockets is { } sockets ? Math.Max(0, sockets - Gems.Count(gem => gem.Id > 0)) : null;
    public bool Enchantable { get; init; }
    public bool MissingEnchant { get; init; }
}

public sealed record GemInfo(int Id, int ItemLevel, string? Icon);

public sealed record StatValue(string Name, double Value);

public sealed record AuraInfo(int SpellId, string Name, string? Icon);
