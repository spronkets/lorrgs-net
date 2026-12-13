using System.Text.Json.Serialization;
using Lorrgs.WarcraftLogs.Services.Breakdown;

namespace Lorrgs.WarcraftLogs.Models;

public class RotationEventPoint
{
    public long Timestamp { get; set; }
    public required string Ability { get; set; }
    public int? SpellId { get; set; }
    public string? EventType { get; set; }

    /// <summary>Class resource readings on the event, used by the breakdown; not sent to clients.</summary>
    [JsonIgnore]
    public IReadOnlyList<ClassResource> Resources { get; set; } = [];

    /// <summary>The cast's target, for externals given; not sent to clients.</summary>
    [JsonIgnore]
    public int? TargetId { get; set; }
}
