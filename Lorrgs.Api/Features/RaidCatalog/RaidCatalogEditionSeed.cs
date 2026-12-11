namespace Lorrgs.Api.Features.RaidCatalog;

public sealed class RaidCatalogEditionSeed
{
    public string Slug { get; set; } = string.Empty;

    /// <summary>Display name; also the value of the frontend's <c>edition</c> query parameter.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Edition slug the world-data, rankings and timeline APIs expect (e.g. "era" for the "classic" catalog).</summary>
    public string ApiSlug { get; set; } = string.Empty;

    /// <summary>Edition icon file name under the frontend's /images/wow/editions/ folder.</summary>
    public string Icon { get; set; } = string.Empty;

    public int Order { get; set; }

    public int ActivePhase { get; set; }

    /// <summary>Hidden editions are left out of the catalog entirely.</summary>
    public bool Hidden { get; set; }

    /// <summary>Playable class ids; empty means every class.</summary>
    public int[] ClassIds { get; set; } = [];

    public List<RaidCatalogDifficultySeed> Difficulties { get; set; } = [];

    public int DefaultDifficultyId { get; set; }

    public List<RaidCatalogRaidSeed> Raids { get; set; } = [];
}

public sealed class RaidCatalogDifficultySeed
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;
}
