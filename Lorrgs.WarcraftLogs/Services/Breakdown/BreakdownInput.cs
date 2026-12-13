using Lorrgs.WarcraftLogs.Models.Breakdown;
using System.Text.Json;
using Lorrgs.WarcraftLogs.Models;

namespace Lorrgs.WarcraftLogs.Services.Breakdown;

/// <summary>A class resource reading on a cast: the amount before the cast, its maximum and the cast's cost.</summary>
public sealed record ClassResource(int Type, double Amount, double Max, double Cost);

/// <summary>A cast or begin-cast event by the player.</summary>
public sealed record BreakdownCast(long Timestamp, int SpellId, string Ability, string Type, IReadOnlyList<ClassResource> Resources)
{
    /// <summary>The cast's target, when it had one.</summary>
    public int? TargetId { get; init; }
}

/// <summary>A damage or healing event by the player; hit type 2 is a critical hit.</summary>
public sealed record BreakdownHit(long Timestamp, int SpellId, string Ability, double Amount, int HitType);

/// <summary>The player's events for one fight, as loaded from Warcraft Logs.</summary>
public sealed record BreakdownInput
{
    public long FightStart { get; init; }
    public long FightEnd { get; init; }
    public int SourceId { get; init; }
    public string? ClassName { get; init; }
    public IReadOnlyList<BreakdownCast> Casts { get; init; } = [];
    public IReadOnlyList<BreakdownHit> Hits { get; init; } = [];
    /// <summary>The player's combatant info event, when the log has one.</summary>
    public JsonElement? CombatantInfo { get; init; }
    /// <summary>Buff events on the player (applybuff, removebuff, refreshbuff, stack changes).</summary>
    public IReadOnlyList<JsonElement> BuffEvents { get; init; } = [];
    /// <summary>Resource change events on the player.</summary>
    public IReadOnlyList<JsonElement> ResourceEvents { get; init; } = [];
    public IReadOnlyDictionary<int, RotationSpellMetadata> Spells { get; init; } = new Dictionary<int, RotationSpellMetadata>();
    /// <summary>Spell cooldowns and consumables of the game version, when there is a catalog for it.</summary>
    public GameData.GameCatalog? Catalog { get; init; }
    /// <summary>Damage taken, heals received and deaths of the player (targetID = the player), with hit points.</summary>
    public IReadOnlyList<JsonElement> IncomingEvents { get; init; } = [];
    /// <summary>Names of the report's actors (players, pets and NPCs) by id.</summary>
    public IReadOnlyDictionary<int, string> ActorNames { get; init; } = new Dictionary<int, string>();
    /// <summary>Player actors by id: name and class.</summary>
    /// <summary>The raid's mechanics events (deaths, rule hits, potions, healthstones); null when not loaded.</summary>
    public IReadOnlyList<JsonElement>? RaidEvents { get; init; }
    /// <summary>Actor ids of the fight's tanks.</summary>
    public IReadOnlySet<int> RaidTanks { get; init; } = new HashSet<int>();
    /// <summary>The player's spec as Warcraft Logs names it for the fight ("BeastMastery"), when it gives one.</summary>
    public string? LogSpecName { get; init; }
    /// <summary>"Alliance" or "Horde" from Warcraft Logs, and where it came from: "character" or "guild".</summary>
    public string? LogFaction { get; init; }
    public string? LogFactionSource { get; init; }
    /// <summary>The race's racial traits with Wowhead's descriptions (the builder counts their casts).</summary>
    public IReadOnlyList<RacialTraitInfo> RacialTraits { get; init; } = [];
    /// <summary>The report's ability names by game id.</summary>
    public IReadOnlyDictionary<int, string> AbilityNames { get; init; } = new Dictionary<int, string>();
    public IReadOnlyDictionary<int, (string Name, string? ClassName)> Players { get; init; } = new Dictionary<int, (string Name, string? ClassName)>();
    public string? EncounterName { get; init; }
    /// <summary>"tank", "healer" or "dps", when known.</summary>
    public string? Role { get; init; }
    public string? Edition { get; init; }
    /// <summary>Every raid member's CombatantInfo event of the fight, for the raid audit.</summary>
    public IReadOnlyList<JsonElement> RaidCombatantInfo { get; init; } = [];
    /// <summary>Gem sockets by item key (<see cref="ItemSocketKey"/>); null when the edition has no gems or they couldn't be looked up.</summary>
    public IReadOnlyDictionary<string, int>? ItemSockets { get; init; }
    /// <summary>Names of the player's items and enchants, when they could be looked up.</summary>
    public Services.ItemNames? ItemNames { get; init; }
}
