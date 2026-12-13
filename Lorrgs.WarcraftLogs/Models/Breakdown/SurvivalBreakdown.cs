namespace Lorrgs.WarcraftLogs.Models.Breakdown;

/// <summary>
/// How the player stayed alive: damage taken by ability (with avoidable and soak rules for the encounter), deaths with
/// what led to them, defensives used, externals given and received, healthstones and healing items, and damage taken
/// for others. Times are seconds from the start of the fight.
/// </summary>
public sealed record SurvivalBreakdown
{
    /// <summary>Whether the encounter has avoidable or soak rules; when not, only rules for every fight (falling) apply.</summary>
    public bool EncounterRules { get; init; }
    public double DamageTaken { get; init; }
    public double HealingReceived { get; init; }
    public IReadOnlyList<DamageTakenRow> DamageTakenByAbility { get; init; } = [];
    /// <summary>Hits from abilities the encounter's rules call avoidable for this player.</summary>
    public int AvoidableHits { get; init; }
    public double AvoidableDamage { get; init; }
    /// <summary>Damage taken from abilities meant to be soaked, and redirected to the player (Blessing of Sacrifice and the like).</summary>
    public double DamageTakenForOthers { get; init; }
    public IReadOnlyList<DeathRecap> Deaths { get; init; } = [];
    public IReadOnlyList<DefensiveUse> Defensives { get; init; } = [];
    public IReadOnlyList<ExternalUse> ExternalsGiven { get; init; } = [];
    public IReadOnlyList<ExternalUse> ExternalsReceived { get; init; } = [];
    public IReadOnlyList<HealingItemUse> HealingItems { get; init; } = [];
}

/// <summary>Damage taken from one ability. <see cref="Rule"/> is "avoidable", "avoidable-unless-role" or "soak" when a rule matched.</summary>
public sealed record DamageTakenRow(
    string Ability, int SpellId, string Source, int Hits, double Amount, double Absorbed, string? Rule, string? Tip);

/// <summary>A death: the events of the seconds before it, the killing blow and the defensives that were still usable.</summary>
public sealed record DeathRecap
{
    public double Seconds { get; init; }
    public string? KillingAbility { get; init; }
    public string? Killer { get; init; }
    public IReadOnlyList<RecapEvent> Events { get; init; } = [];
    public IReadOnlyList<string> DefensivesAvailable { get; init; } = [];
    public IReadOnlyList<string> ExternalsActive { get; init; } = [];
}

/// <summary>One damage taken or heal received before a death; health is the percent after it, when known.</summary>
public sealed record RecapEvent(double Seconds, string Kind, string Ability, string? Source, double Amount, double? HealthPercent);

/// <summary>A personal defensive the player cast.</summary>
public sealed record DefensiveUse(double Seconds, int SpellId, string Ability);

/// <summary>An external cooldown, from one player to another.</summary>
public sealed record ExternalUse(double Seconds, int SpellId, string Ability, string Player);

/// <summary>A healthstone, healing potion or rune: what it healed and the health before it, when known.</summary>
public sealed record HealingItemUse(double Seconds, int SpellId, string Ability, string Kind, double Healed, double? HealthPercentBefore);
