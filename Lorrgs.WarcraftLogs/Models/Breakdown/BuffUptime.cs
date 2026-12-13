namespace Lorrgs.WarcraftLogs.Models.Breakdown;

/// <summary>
/// A buff on the player and when it was up. Category: "Cooldown" (they cast it), "Proc" (their own
/// buff they didn't cast: weapon, trinket, talent procs), "External" (from someone else) or "Consumable".
/// </summary>
public sealed record BuffUptime
{
    public required string Ability { get; init; }
    public int SpellId { get; init; }
    public string? Icon { get; init; }
    public required string Category { get; init; }
    public double UptimePercent { get; init; }
    public int Applications { get; init; }
    public IReadOnlyList<TimeWindow> Windows { get; init; } = [];
}

public sealed record TimeWindow(double Start, double End);
