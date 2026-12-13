namespace Lorrgs.WarcraftLogs.Models.Breakdown;

/// <summary>
/// Everything known about one player's fight beyond the rotation summary: character, resources,
/// abilities, cooldowns, buffs and procs, consumables, activity, throughput and every cast.
/// Times are seconds from the start of the fight.
/// </summary>
public sealed record PlayerBreakdown
{
    public CharacterBreakdown? Character { get; init; }
    public required ActivitySummary Activity { get; init; }
    public IReadOnlyList<AbilityBreakdown> Abilities { get; init; } = [];
    public IReadOnlyList<ResourceBreakdown> Resources { get; init; } = [];
    public IReadOnlyList<CooldownUsage> Cooldowns { get; init; } = [];
    public IReadOnlyList<BuffUptime> Buffs { get; init; } = [];
    public required ConsumableBreakdown Consumables { get; init; }
    public IReadOnlyList<ThroughputBucket> Throughput { get; init; } = [];
    public IReadOnlyList<CastMark> Casts { get; init; } = [];
    /// <summary>Damage taken, deaths, defensives, externals and healing items; null without incoming data.</summary>
    public SurvivalBreakdown? Survival { get; init; }
    /// <summary>Every raid member's preparation at the pull.</summary>
    public IReadOnlyList<RaidAuditRow> RaidAudit { get; init; } = [];
    /// <summary>The raid's rule hits, deaths, potions and healthstones; null when they couldn't be loaded.</summary>
    public RaidMechanics? RaidMechanics { get; init; }
}

/// <summary>How busy the player was. Active time is an estimate: cast bars plus a 1.5 s global cooldown per instant.</summary>
public sealed record ActivitySummary
{
    public int Casts { get; init; }
    public double CastsPerMinute { get; init; }
    public double ActiveTimePercent { get; init; }
    public double DowntimeSeconds { get; init; }
}

/// <summary>Damage or healing done in one fixed-width slice of the fight.</summary>
public sealed record ThroughputBucket(double StartSeconds, double Amount, double PerSecond);

/// <summary>One completed cast; <see cref="CastSeconds"/> is the cast bar length when it had one.</summary>
public sealed record CastMark(double Seconds, int SpellId, double? CastSeconds);
