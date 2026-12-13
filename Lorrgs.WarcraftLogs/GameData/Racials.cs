namespace Lorrgs.WarcraftLogs.GameData;

/// <summary>
/// Races told by the racial abilities they alone can cast. Logs don't name a player's race, so it is known only when they
/// cast one of these. Casts only: some names are also buffs from other sources (the Berserking weapon enchant).
/// Races of both factions (Pandaren, Dracthyr, Earthen) have no faction here.
/// </summary>
public static class Racials
{
    public sealed record Racial(string Race, string? Faction);

    private const string Alliance = "Alliance";
    private const string Horde = "Horde";

    private static readonly Dictionary<string, Racial> ByAbility = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Perception"] = new("Human", Alliance),
        ["Every Man for Himself"] = new("Human", Alliance),
        ["Will to Survive"] = new("Human", Alliance),
        ["Stoneform"] = new("Dwarf", Alliance),
        ["Shadowmeld"] = new("Night Elf", Alliance),
        ["Escape Artist"] = new("Gnome", Alliance),
        ["Gift of the Naaru"] = new("Draenei", Alliance),
        ["Darkflight"] = new("Worgen", Alliance),
        ["Spatial Rift"] = new("Void Elf", Alliance),
        ["Light's Judgment"] = new("Lightforged Draenei", Alliance),
        ["Fireblood"] = new("Dark Iron Dwarf", Alliance),
        ["Haymaker"] = new("Kul Tiran", Alliance),
        ["Hyper Organic Light Originator"] = new("Mechagnome", Alliance),
        ["Blood Fury"] = new("Orc", Horde),
        ["Will of the Forsaken"] = new("Undead", Horde),
        ["Cannibalize"] = new("Undead", Horde),
        ["War Stomp"] = new("Tauren", Horde),
        ["Berserking"] = new("Troll", Horde),
        ["Arcane Torrent"] = new("Blood Elf", Horde),
        ["Mana Tap"] = new("Blood Elf", Horde),
        ["Rocket Barrage"] = new("Goblin", Horde),
        ["Rocket Jump"] = new("Goblin", Horde),
        ["Bull Rush"] = new("Highmountain Tauren", Horde),
        ["Arcane Pulse"] = new("Nightborne", Horde),
        ["Ancestral Call"] = new("Mag'har Orc", Horde),
        ["Regeneratin'"] = new("Zandalari Troll", Horde),
        ["Bag of Tricks"] = new("Vulpera", Horde),
        // WoW Forever's own racials
        ["Artisan's Precision"] = new("Dwarf", Alliance),
        ["Big Game Hunter"] = new("Dwarf", Alliance),
        ["Elune's Light"] = new("Night Elf", Alliance),
        ["Eureka!"] = new("Gnome", Alliance),
        ["Shatter Curse"] = new("Orc", Horde),
        ["Plainsrunning"] = new("Tauren", Horde),
        ["Rapid Regeneration"] = new("Troll", Horde),
        ["Touch of the Grave"] = new("Undead", Horde),
        ["Quaking Palm"] = new("Pandaren", null),
        ["Tail Swipe"] = new("Dracthyr", null),
        ["Wing Buffet"] = new("Dracthyr", null)
    };

    /// <summary>The race a cast ability belongs to, or null when it isn't a racial.</summary>
    public static Racial? ForAbility(string? ability) =>
        ability is not null && ByAbility.TryGetValue(ability.Trim(), out var racial) ? racial : null;

    /// <summary>The first racial among the abilities a player cast, with the ability; null when they cast none.</summary>
    public static (string Ability, Racial Racial)? FromAbilities(IEnumerable<string?> abilities)
    {
        foreach (var ability in abilities)
            if (ability is not null && ForAbility(ability) is { } racial)
                return (ability.Trim(), racial);
        return null;
    }

    /// <summary>"Alliance" or "Horde" from a faction's name as Warcraft Logs gives it; null for anything else.</summary>
    public static string? FactionName(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "alliance" => Alliance,
        "horde" => Horde,
        _ => null
    };
}
