namespace Lorrgs.WarcraftLogs.Models.Breakdown;

/// <summary>One class resource (mana, rage, energy, runic power...) over the fight.</summary>
public sealed record ResourceBreakdown
{
    public int Type { get; init; }
    public required string Name { get; init; }
    public double Max { get; init; }
    public double Start { get; init; }
    public double Lowest { get; init; }
    public double Ending { get; init; }
    public double Spent { get; init; }
    public double Gained { get; init; }
    public double Wasted { get; init; }
    /// <summary>The amount just before and just after each cast that reported it.</summary>
    public IReadOnlyList<ResourceSample> Samples { get; init; } = [];
    public IReadOnlyList<ResourceSpend> SpentByAbility { get; init; } = [];
    public IReadOnlyList<ResourceGain> GainsBySource { get; init; } = [];
}

public sealed record ResourceSample(double Seconds, double Amount);

public sealed record ResourceSpend(string Ability, int SpellId, int Casts, double Total);

public sealed record ResourceGain(string Ability, int SpellId, int Count, double Total, double Wasted);
