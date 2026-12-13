namespace Lorrgs.Api.Features.WorldData.Models;

/// <summary>
/// Spell/ability. Cooldown and Duration are seconds from the game data (0 when unknown); Event is the log event
/// that marks a use (cast, applybuff or applydebuff); Variations are other ids of the same spell.
/// </summary>
public class WowSpell
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "";
    public string Type { get; set; } = "";
    public double Cooldown { get; set; }
    public double Duration { get; set; }
    public string Color { get; set; } = "";
    public bool Show { get; set; } = true;
    public string Event { get; set; } = "cast";
    public IReadOnlyList<int> Variations { get; set; } = [];
    public IReadOnlyList<string> Tags { get; set; } = [];
}
