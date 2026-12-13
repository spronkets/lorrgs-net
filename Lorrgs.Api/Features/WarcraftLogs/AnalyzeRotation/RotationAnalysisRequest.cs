namespace Lorrgs.Api.Features.WarcraftLogs.AnalyzeRotation;

/// <summary>Identifies the report, fight and player to analyze.</summary>
public sealed record RotationAnalysisRequest
{
    public required string ReportCode { get; init; }
    public int? FightId { get; init; }
    public int? SourceId { get; init; }
    public string? PlayerName { get; init; }
    public int? ParsePercentile { get; init; }
    public int? ItemLevel { get; init; }
    public bool AutoResolveParsePercentile { get; init; }
    public int EventLimit { get; init; } = 5000;

    /// <summary>Also return the full player breakdown: gear, resources, buffs, cooldowns and consumables.</summary>
    public bool IncludeBreakdown { get; init; }

    /// <summary>Edition slug (retail, mop, forever, ...) used only when the log does not say which game it was recorded in; the log's expansion wins.</summary>
    public string? Edition { get; init; }
}
