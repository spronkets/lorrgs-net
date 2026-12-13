namespace Lorrgs.WarcraftLogs.GameData;

/// <summary>
/// Each race's racial traits by edition, as Wowhead lists them on its race pages (WoW Forever reworked several:
/// Human Ruthless, Orc Shatter Curse, Tauren Plainsrunning). Some traits come in one spell per class, which the class mask
/// tells apart. Names, icons and descriptions come from Wowhead's tooltips; this only holds which spells a race has.
/// Editions without a list here show only the racials a player cast.
/// </summary>
public static class RacialTraits
{
    /// <summary>A trait's spell; a class mask (bit <c>1 &lt;&lt; (classId - 1)</c>) limits it to some classes, 0 to none.</summary>
    public sealed record Trait(int SpellId, string Name, int ClassMask = 0);

    private const int Warrior = 1, Paladin = 2, Hunter = 4, Rogue = 8, Priest = 16, Mage = 128, Warlock = 256;

    private static readonly Dictionary<string, Trait[]> Forever = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Human"] = [new(20597, "Ruthless"), new(20598, "The Human Spirit"), new(20600, "Perception"), new(1259718, "Will to Survive")],
        ["Orc"] =
        [
            new(20572, "Blood Fury"), new(20573, "Hardiness"),
            // Wowhead's race page lists the Warlock spell; its tooltips have the Hunter one too
            new(20575, "Command", Warlock), new(20576, "Command", Hunter),
            new(1299026, "Shatter Curse")
        ],
        ["Dwarf"] = [new(2481, "Find Treasure"), new(20594, "Stoneform"), new(1259719, "Artisan's Precision"), new(1259721, "Big Game Hunter")],
        ["Night Elf"] = [new(20580, "Shadowmeld", Rogue), new(20582, "Quickness"), new(20585, "Wisp Spirit"), new(1259799, "Elune's Light")],
        ["Undead"] =
        [
            new(5227, "Underwater Breathing"), new(7744, "Will of the Forsaken"), new(20577, "Cannibalize"),
            new(1260189, "Touch of the Grave", Warrior | Paladin | Rogue), new(1260201, "Touch of the Grave", Priest | Mage | Warlock)
        ],
        ["Tauren"] = [new(20549, "War Stomp"), new(20550, "Endurance"), new(20552, "Cultivation"), new(1259918, "Plainsrunning")],
        ["Gnome"] =
        [
            new(20589, "Escape Artist"), new(20593, "Engineering Specialization"),
            new(20591, "Expansive Mind", Priest | Mage | Warlock), new(1259802, "Expansive Mind", Warrior), new(1259803, "Expansive Mind", Rogue),
            new(1259812, "Eureka!", Rogue), new(1259813, "Eureka!", Warrior), new(1259817, "Eureka!", Mage),
            new(1259821, "Eureka!", Warlock), new(1259823, "Eureka!", Priest)
        ],
        ["Troll"] = [new(20554, "Berserking"), new(20555, "Regeneration"), new(20557, "Beast Slaying"), new(1260270, "Rapid Regeneration")]
    };

    private static readonly Dictionary<string, int> ClassIds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Warrior"] = 1, ["Paladin"] = 2, ["Hunter"] = 3, ["Rogue"] = 4, ["Priest"] = 5, ["DeathKnight"] = 6, ["Death Knight"] = 6,
        ["Shaman"] = 7, ["Mage"] = 8, ["Warlock"] = 9, ["Monk"] = 10, ["Druid"] = 11, ["DemonHunter"] = 12, ["Demon Hunter"] = 12,
        ["Evoker"] = 13
    };

    /// <summary>
    /// The race's traits for the player's class in the edition, one spell per trait: the class's own where a trait has
    /// one per class, and none where every spell of a trait is for other classes. Empty when the edition has no list.
    /// </summary>
    public static IReadOnlyList<Trait> For(string? edition, string? race, string? className)
    {
        if (GameCatalogs.VersionFor(edition) != "forever" || race is null || !Forever.TryGetValue(race, out var traits)) return [];
        var classBit = className is not null && ClassIds.TryGetValue(className.Trim(), out var classId) ? 1 << (classId - 1) : 0;
        return traits
            .GroupBy(trait => trait.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.FirstOrDefault(trait => trait.ClassMask != 0 && (trait.ClassMask & classBit) != 0)
                ?? group.FirstOrDefault(trait => trait.ClassMask == 0))
            .OfType<Trait>()
            .ToList();
    }
}
