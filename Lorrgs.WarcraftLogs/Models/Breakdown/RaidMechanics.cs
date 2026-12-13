namespace Lorrgs.WarcraftLogs.Models.Breakdown;

/// <summary>
/// The raid view of the fight: each encounter rule's hits by player, deaths, and potions and healthstones
/// used. Times are seconds from the pull, so a view can leave out what happened after the raid's Nth death.
/// </summary>
public sealed record RaidMechanics
{
    public IReadOnlyList<RaidRuleSummary> Rules { get; init; } = [];
    public IReadOnlyList<RaidDeath> Deaths { get; init; } = [];
    public IReadOnlyList<RaidConsumableUse> Consumables { get; init; } = [];
    /// <summary>The fight's tanks, who are exempt from avoidable-unless-tank rules.</summary>
    public IReadOnlyList<string> Tanks { get; init; } = [];
}

public sealed record RaidRuleSummary(string Kind, string Ability, string? Role, string? Tip, IReadOnlyList<RaidRuleHit> Hits);

public sealed record RaidRuleHit(double Seconds, string Player, string? ClassName, double Amount);

public sealed record RaidDeath(double Seconds, string Player, string? ClassName, string? KillingAbility);

/// <summary>Kind: Potion, Healthstone, Healing potion or Rune.</summary>
public sealed record RaidConsumableUse(double Seconds, string Player, string? ClassName, string Ability, string Kind);
