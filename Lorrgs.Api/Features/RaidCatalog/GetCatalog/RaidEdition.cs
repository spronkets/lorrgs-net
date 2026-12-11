namespace Lorrgs.Api.Features.RaidCatalog.GetCatalog;

public class RaidEdition
{
    public string Slug { get; set; } = "";
    public string Name { get; set; } = "";
    public string ApiSlug { get; set; } = "";
    public string Icon { get; set; } = "";
    public int Order { get; set; }
    public int ActivePhase { get; set; }
    public int[] ClassIds { get; set; } = [];
    public List<RaidDifficulty> Difficulties { get; set; } = [];
    public int DefaultDifficultyId { get; set; }
}

public class RaidDifficulty
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}
