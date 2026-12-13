namespace Lorrgs.WarcraftLogs.Services.Breakdown;

/// <summary>
/// Abilities used to move faster or reposition, by name (which holds across ranks and expansions). They are used
/// when a mechanic calls for moving, so they are listed with the mechanics around each use rather than counted.
/// </summary>
public static class MovementSpells
{
    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        "Aspect of the Cheetah", "Aspect of the Pack", "Disengage", "Sprint", "Shadowstep", "Blink", "Shimmer",
        "Dash", "Stampeding Roar", "Tiger's Dash", "Wild Charge", "Travel Form", "Ghost Wolf", "Spiritwalker's Grace",
        "Gust of Wind", "Divine Steed", "Speed of Light", "Angelic Feather", "Leap of Faith", "Burning Rush",
        "Demonic Circle: Teleport", "Demonic Gateway", "Roll", "Chi Torpedo", "Transcendence: Transfer", "Tiger's Lust",
        "Heroic Leap", "Fel Rush", "Vengeful Retreat", "Infernal Strike", "Hover", "Death's Advance", "Wraith Walk",
        "Ice Floes"
    };

    public static bool IsMovement(string? name) => name is not null && Names.Contains(name);
}
