using System.Text.Json.Serialization;

namespace Lorrgs.WarcraftLogs.Models;

/// <summary>
/// A player in a ranking report.
/// </summary>
public class RankingPlayer
{
    /// <summary>Warcraft Logs parse percentile for the player's role-appropriate metric.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ParsePercentile { get; set; }
    /// <summary>The player's rank among all parses of their spec on this boss (Warcraft Logs "rank").</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ParseRank { get; set; }
    /// <summary>True when Warcraft Logs only knows the rank approximately (sent as "~515").</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ParseRankApproximate { get; set; }
    /// <summary>Number of parses the rank is out of.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ParseTotal { get; set; }
    /// <summary>The player's complete timeline loaded with composition kill details.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReportTimeline? Timeline { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RoleCode { get; set; }
    public int PlayerId { get; set; }
    public required string Name { get; set; }
    public string? GuildName { get; set; }
    public int? FactionId { get; set; }
    public string? ServerRegion { get; set; }
    /// <summary>The realm display name, preserving its upstream casing and punctuation.</summary>
    public string? ServerName { get; set; }

    /// <summary>The realm slug used for character lookups, separate from the display name.</summary>
    [JsonIgnore]
    public string? ServerSlug { get; set; }

    public int ClassId { get; set; }
    public int SpecId { get; set; }
    public required string SpecSlug { get; set; }
    public double Performance { get; set; } // DPS or HPS value
    public List<RankingCast> Casts { get; set; } = [];

    /// <summary>
    /// Talents as node entry id to rank, from the fight's CombatantInfo (Retail and WoW Forever only).
    /// Null when not loaded, empty when the log has none.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? Talents { get; set; }
}
