namespace Lorrgs.WarcraftLogs.Models.Breakdown;

/// <summary>One ability by name, every rank and spell id merged: casts and the damage or healing it did.</summary>
public sealed record AbilityBreakdown
{
    public required string Ability { get; init; }
    public IReadOnlyList<int> SpellIds { get; init; } = [];
    public string? Icon { get; init; }
    public int Casts { get; init; }
    public double CastsPerMinute { get; init; }
    public double? MedianGapSeconds { get; init; }
    public double Amount { get; init; }
    public double SharePercent { get; init; }
    public int Hits { get; init; }
    public double? CritPercent { get; init; }
    public double? AverageHit { get; init; }
}
