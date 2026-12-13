namespace Lorrgs.WarcraftLogs.Models;

/// <summary>Identifies the report, fight and player to analyze.</summary>
public sealed record RotationAnalysisOptions
{
    public required string ReportCode { get; init; }
    public int? FightId { get; init; }
    public int? SourceId { get; init; }
    public string? PlayerName { get; init; }
    public int? ParsePercentile { get; init; }
    public int? ItemLevel { get; init; }
    public bool AutoResolveParsePercentile { get; init; }
    public int EventLimit { get; init; } = 5000;

    /// <summary>Also load gear, buffs and resources and build the full player breakdown.</summary>
    public bool IncludeBreakdown { get; init; }
    /// <summary>The lorrgs-net edition slug (retail, mop, forever, ...), which picks the game data catalog.</summary>
    public string? Edition { get; init; }
}
