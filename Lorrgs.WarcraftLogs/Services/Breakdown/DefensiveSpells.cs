namespace Lorrgs.WarcraftLogs.Services.Breakdown;

/// <summary>
/// Defensive cooldowns by name, which hold across ranks and expansions (ids would need a list per rank and version).
/// Externals are cast on others: from the player they are "given", on the player from someone else "received".
/// Redirects are abilities whose damage the player takes for someone else.
/// </summary>
public static class DefensiveSpells
{
    public static readonly IReadOnlySet<string> Externals = Set(
        "Blessing of Protection", "Hand of Protection", "Lay on Hands", "Blessing of Sacrifice", "Hand of Sacrifice",
        "Blessing of Freedom", "Hand of Freedom", "Blessing of Spellwarding", "Divine Intervention", "Pain Suppression",
        "Guardian Spirit", "Power Infusion", "Power Word: Shield", "Innervate", "Ironbark", "Life Cocoon",
        "Time Dilation", "Rescue", "Vigilance", "Intervene", "Misdirection", "Tricks of the Trade", "Soulstone Resurrection",
        "Rallying Cry", "Aura Mastery", "Power Word: Barrier", "Spirit Link Totem", "Darkness", "Anti-Magic Zone",
        "Tranquility", "Divine Hymn", "Revival", "Zephyr", "Ancestral Guidance", "Bloodlust", "Heroism", "Time Warp");

    public static readonly IReadOnlySet<string> Personal = Set(
        "Divine Shield", "Divine Protection", "Shield Wall", "Last Stand", "Ice Block", "Ice Barrier", "Barkskin",
        "Survival Instincts", "Frenzied Regeneration", "Evasion", "Cloak of Shadows", "Feint", "Icebound Fortitude",
        "Anti-Magic Shell", "Vampiric Blood", "Dancing Rune Weapon", "Astral Shift", "Shamanistic Rage",
        "Unending Resolve", "Dark Pact", "Dispersion", "Desperate Prayer", "Fortifying Brew", "Dampen Harm",
        "Diffuse Magic", "Touch of Karma", "Blur", "Netherwalk", "Metamorphosis", "Aspect of the Turtle",
        "Survival of the Fittest", "Exhilaration", "Feign Death", "Deterrence", "Obsidian Scales", "Renewing Blaze",
        "Ardent Defender", "Guardian of Ancient Kings", "Enraged Regeneration", "Die by the Sword", "Spell Reflection",
        "Mana Shield", "Greater Invisibility", "Alter Time", "Mirror Image", "Ignore Pain", "Shield Block");

    /// <summary>Externals a player can also cast on themselves to survive.</summary>
    public static readonly IReadOnlySet<string> SelfSaves = Set(
        "Lay on Hands", "Blessing of Protection", "Hand of Protection", "Pain Suppression", "Guardian Spirit", "Ironbark", "Life Cocoon");

    public static readonly IReadOnlySet<string> Redirects = Set("Blessing of Sacrifice", "Hand of Sacrifice", "Spirit Link");

    public static bool IsExternal(string? name) => name is not null && Externals.Contains(name);
    public static bool IsPersonal(string? name) => name is not null && Personal.Contains(name);

    /// <summary>Healthstones, healing potions and runes, by name.</summary>
    public static string? HealingItemKind(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        if (name.Contains("Healthstone", StringComparison.OrdinalIgnoreCase)) return "Healthstone";
        if (name.Contains("Healing Potion", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Rejuvenation Potion", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Healing Draught", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Healing Injector", StringComparison.OrdinalIgnoreCase)) return "Healing potion";
        if (name.Contains("Dark Rune", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Demonic Rune", StringComparison.OrdinalIgnoreCase)) return "Rune";
        return null;
    }

    private static HashSet<string> Set(params string[] names) => new(names, StringComparer.OrdinalIgnoreCase);
}
