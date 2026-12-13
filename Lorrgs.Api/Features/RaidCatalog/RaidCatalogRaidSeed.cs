namespace Lorrgs.Api.Features.RaidCatalog;

public sealed class RaidCatalogRaidSeed
{
    public string? RaidSize { get; set; }
    public int ZoneId { get; set; }

    public string Slug { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public int Phase { get; set; }

    public string[] Bosses { get; set; } = [];

    /// <summary>
    /// Optional Warcraft Logs encounter IDs, index-aligned with <see cref="Bosses"/>. When set, they take
    /// precedence over IDs looked up from local world data (which can belong to another edition's boss of the
    /// same name, e.g. Classic Onyxia vs. Forever Onyxia).
    /// </summary>
    public int[] EncounterIds { get; set; } = [];

    /// <summary>The zone's own difficulties (a Mythic+ season's dungeons); empty means the edition's.</summary>
    public List<RaidCatalogDifficultySeed> Difficulties { get; set; } = [];
}
