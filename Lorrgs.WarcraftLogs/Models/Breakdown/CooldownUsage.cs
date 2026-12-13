namespace Lorrgs.WarcraftLogs.Models.Breakdown;

/// <summary>
/// An ability used rarely enough to be a cooldown, a movement ability or a consumable. <see cref="CooldownSeconds"/>
/// is the cooldown in the game data, when it defines the spell; nothing is guessed from how the player used it.
/// <see cref="PossibleUses"/> counts whole cooldowns that fit in the fight, plus the first use, and only for cooldowns
/// the game data defines. Movement abilities have no count: <see cref="NearbyMechanics"/> lists the encounter
/// mechanics that hit close to each use instead.
/// </summary>
public sealed record CooldownUsage
{
    public required string Ability { get; init; }
    public int SpellId { get; init; }
    public string? Icon { get; init; }
    /// <summary>Cooldown, Movement or Consumable.</summary>
    public required string Category { get; init; }
    public IReadOnlyList<double> UseSeconds { get; init; } = [];
    public double? ShortestGapSeconds { get; init; }
    public double? CooldownSeconds { get; init; }
    public int? PossibleUses { get; init; }
    public IReadOnlyList<NearbyMechanic> NearbyMechanics { get; init; } = [];
}

/// <summary>An encounter mechanic (an avoidable or soak ability) that hit at <see cref="Seconds"/>, near a use at <see cref="UseSeconds"/>.</summary>
public sealed record NearbyMechanic(double UseSeconds, string Ability, double Seconds);
