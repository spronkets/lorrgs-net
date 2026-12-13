namespace Lorrgs.WarcraftLogs.GameData;

/// <summary>A game item, with its Wowhead icon file.</summary>
public sealed record GameItem(int Id, string Name, string Icon);

/// <summary>
/// The potion and rune items behind a use spell. Logs name a potion by its spell ("Restore Mana", "Healing Potion")
/// with a placeholder icon, and several items can share a spell; every item with the spell is listed, so nothing is
/// guessed. Each edition has its own items: Classic's were checked against Wowhead's Classic section, the Burning
/// Crusade's against its TBC section, and WoW Forever's against its Forever section (which has the Classic items,
/// some renamed, and none of the Burning Crusade's). Forever's own new potions, such as Major Frenzy Potion, are
/// named and iconed by their spell in Forever's game data, so they need no entry. Left out: joke items, and the
/// Burning Crusade's Unstable Mana and Volatile Healing Potions, which reuse the Major potions' spells.
/// </summary>
public static class PotionItems
{
    private static readonly Dictionary<int, GameItem[]> Classic = new()
    {
        [4042] = [new(3928, "Superior Healing Potion", "inv_potion_53.jpg"), new(18839, "Combat Healing Potion", "inv_potion_39.jpg")],
        [27869] = [new(20520, "Dark Rune", "spell_shadow_sealofkings.jpg")],
        [16666] = [new(12662, "Demonic Rune", "inv_misc_rune_04.jpg")],
        [440] = [new(858, "Lesser Healing Potion", "inv_potion_50.jpg"), new(4596, "Discolored Healing Potion", "inv_potion_35.jpg")],
        [15822] = [new(12190, "Dreamless Sleep Potion", "inv_potion_83.jpg")],
        [7233] = [new(6049, "Fire Protection Potion", "inv_potion_16.jpg")],
        [6615] = [new(5634, "Free Action Potion", "inv_potion_04.jpg")],
        [7239] = [new(6050, "Frost Protection Potion", "inv_potion_13.jpg")],
        [6613] = [new(5633, "Great Rage Potion", "inv_potion_21.jpg")],
        [17549] = [new(13461, "Greater Arcane Protection Potion", "inv_potion_83.jpg")],
        [24360] = [new(20002, "Greater Dreamless Sleep Potion", "inv_potion_83.jpg")],
        [17543] = [new(13457, "Greater Fire Protection Potion", "inv_potion_24.jpg")],
        [17544] = [new(13456, "Greater Frost Protection Potion", "inv_potion_20.jpg")],
        [2024] = [new(1710, "Greater Healing Potion", "inv_potion_52.jpg")],
        [11903] = [new(6149, "Greater Mana Potion", "inv_potion_73.jpg")],
        [17546] = [new(13458, "Greater Nature Protection Potion", "inv_potion_22.jpg")],
        [17548] = [new(13459, "Greater Shadow Protection Potion", "inv_potion_23.jpg")],
        [17540] = [new(13455, "Greater Stoneshield Potion", "inv_potion_69.jpg")],
        [441] = [new(929, "Healing Potion", "inv_potion_51.jpg")],
        [7245] = [new(6051, "Holy Protection Potion", "inv_potion_09.jpg")],
        [11392] = [new(9172, "Invisibility Potion", "inv_potion_25.jpg")],
        [3592] = [new(2633, "Jungle Remedy", "inv_potion_12.jpg")],
        [3680] = [new(3823, "Lesser Invisibility Potion", "inv_potion_18.jpg")],
        [438] = [new(3385, "Lesser Mana Potion", "inv_potion_71.jpg")],
        [4941] = [new(4623, "Lesser Stoneshield Potion", "inv_potion_67.jpg")],
        [6724] = [new(5816, "Light of Elune", "inv_potion_13.jpg")],
        [3169] = [new(3387, "Limited Invulnerability Potion", "inv_potion_62.jpg")],
        [24364] = [new(20008, "Living Action Potion", "inv_potion_07.jpg")],
        [21393] = [new(17348, "Major Healing Draught", "inv_potion_38.jpg")],
        [17534] = [new(13446, "Major Healing Potion", "inv_potion_54.jpg")],
        [21395] = [new(17351, "Major Mana Draught", "inv_potion_80.jpg")],
        [17531] = [new(13444, "Major Mana Potion", "inv_potion_76.jpg")],
        [22729] = [new(18253, "Major Rejuvenation Potion", "inv_potion_47.jpg")],
        [2023] = [new(3827, "Mana Potion", "inv_potion_72.jpg")],
        [17528] = [new(13442, "Mighty Rage Potion", "inv_potion_41.jpg")],
        [439] = [new(118, "Minor Healing Potion", "inv_potion_49.jpg")],
        [2380] = [new(3384, "Minor Magic Resistance Potion", "inv_potion_08.jpg")],
        [437] = [new(2455, "Minor Mana Potion", "inv_potion_70.jpg")],
        [2370] = [new(2456, "Minor Rejuvenation Potion", "inv_potion_02.jpg")],
        [7254] = [new(6052, "Nature Protection Potion", "inv_potion_06.jpg")],
        [806] = [new(1450, "Potion of Fervor", "inv_potion_09.jpg")],
        [17550] = [new(13462, "Purification Potion", "inv_potion_31.jpg")],
        [6612] = [new(5631, "Rage Potion", "inv_potion_24.jpg")],
        [11359] = [new(9030, "Restorative Potion", "inv_potion_01.jpg")],
        [7242] = [new(6048, "Shadow Protection Potion", "inv_potion_44.jpg")],
        [21394] = [new(17349, "Superior Healing Draught", "inv_potion_39.jpg")],
        [21396] = [new(17352, "Superior Mana Draught", "inv_potion_81.jpg")],
        [17530] = [new(13443, "Superior Mana Potion", "inv_potion_74.jpg"), new(18841, "Combat Mana Potion", "inv_potion_81.jpg")],
        [2379] = [new(2459, "Swiftness Potion", "inv_potion_95.jpg")],
        [9512] = [new(7676, "Thistle Tea", "inv_drink_milk_05.jpg")],
        [11387] = [new(9144, "Wildvine Potion", "inv_potion_34.jpg")]
    };

    private static readonly Dictionary<int, GameItem[]> BurningCrusade = new()
    {
        [41304] = [new(32783, "Blue Ogre Brew", "inv_potion_73.jpg")],
        [41618] = [new(32902, "Bottled Nethergon Energy", "inv_potion_156.jpg")],
        [41620] = [new(32905, "Bottled Nethergon Vapor", "inv_potion_153.jpg")],
        [28508] = [new(22839, "Destruction Potion", "inv_potion_107.jpg")],
        [38929] = [new(31677, "Fel Mana Potion", "inv_potion_138.jpg")],
        [38908] = [new(31676, "Fel Regeneration Potion", "inv_potion_140.jpg")],
        [28507] = [new(22838, "Haste Potion", "inv_potion_108.jpg")],
        [28506] = [new(22837, "Heroic Potion", "inv_potion_106.jpg")],
        [28494] = [new(22828, "Insane Strength Potion", "inv_potion_109.jpg")],
        [28515] = [new(22849, "Ironshield Potion", "inv_potion_133.jpg")],
        [28536] = [new(22845, "Major Arcane Protection Potion", "inv_potion_128.jpg")],
        [28504] = [new(22836, "Major Dreamless Sleep Potion", "inv_potion_139.jpg")],
        [28511] = [new(22841, "Major Fire Protection Potion", "inv_potion_124.jpg")],
        [28512] = [new(22842, "Major Frost Protection Potion", "inv_potion_126.jpg")],
        [28538] = [new(22847, "Major Holy Protection Potion", "inv_potion_125.jpg")],
        [28513] = [new(22844, "Major Nature Protection Potion", "inv_potion_127.jpg")],
        [28537] = [new(22846, "Major Shadow Protection Potion", "inv_potion_123.jpg")],
        [41306] = [new(32784, "Red Ogre Brew", "inv_potion_52.jpg")],
        [28548] = [new(22871, "Shrouding Potion", "inv_potion_144.jpg")],
        [28495] = [new(22829, "Super Healing Potion", "inv_potion_131.jpg"), new(23822, "Healing Potion Injector", "inv_potion_167.jpg"), new(32947, "Auchenai Healing Potion", "inv_potion_131.jpg"), new(33934, "Crystal Healing Potion", "inv_potion_160.jpg")],
        [28499] = [new(22832, "Super Mana Potion", "inv_potion_137.jpg"), new(23823, "Mana Potion Injector", "inv_potion_168.jpg"), new(32948, "Auchenai Mana Potion", "inv_potion_137.jpg"), new(33935, "Crystal Mana Potion", "inv_potion_163.jpg")],
        [28517] = [new(22850, "Super Rejuvenation Potion", "inv_potion_134.jpg")]
    };

    /// <summary>
    /// Classic items that WoW Forever changed, by item id: the Forever use spell and item (Wowhead's Forever section).
    /// Discolored Healing Potion became Minor Discolored Healing Potion, with a use spell of its own instead of 440.
    /// </summary>
    private static readonly Dictionary<int, (int Spell, GameItem Item)> ForeverChanges = new()
    {
        [4596] = (1244863, new(4596, "Minor Discolored Healing Potion", "inv_potion_35.jpg"))
    };

    private static readonly Dictionary<int, GameItem[]> Forever = Classic
        .SelectMany(entry => entry.Value.Where(item => !ForeverChanges.ContainsKey(item.Id)).Select(item => (Spell: entry.Key, Item: item)))
        .Concat(ForeverChanges.Values)
        .GroupBy(entry => entry.Spell)
        .ToDictionary(group => group.Key, group => group.Select(entry => entry.Item).ToArray());

    private static readonly Dictionary<int, GameItem[]> ClassicAndBurningCrusade =
        Classic.Concat(BurningCrusade).ToDictionary(entry => entry.Key, entry => entry.Value);

    private static readonly Dictionary<int, GameItem[]> None = [];

    private static Dictionary<int, GameItem[]> Table(string? edition) => ItemEditions.For(edition) switch
    {
        ItemEdition.Forever => Forever,
        ItemEdition.Classic => Classic,
        ItemEdition.BurningCrusade => ClassicAndBurningCrusade,
        _ => None
    };

    /// <summary>Every (use spell, item) of the edition's table, for checking against Wowhead.</summary>
    internal static IEnumerable<(int Spell, GameItem Item)> Entries(string? edition) =>
        Table(edition).SelectMany(entry => entry.Value.Select(item => (entry.Key, item)));

    /// <summary>The edition's items with the use spell, the usual one first; empty when unknown.</summary>
    public static IReadOnlyList<GameItem> For(string? edition, int spellId) => Table(edition).GetValueOrDefault(spellId) ?? [];

    /// <summary>"Major Healing Potion", or "Superior Mana Potion or Combat Mana Potion" when items share the spell; null when unknown.</summary>
    public static string? Name(string? edition, int spellId) =>
        Table(edition).TryGetValue(spellId, out var items) ? string.Join(" or ", items.Select(item => item.Name)) : null;

    /// <summary>The icon of the spell's usual item in the edition; null when unknown.</summary>
    public static string? Icon(string? edition, int spellId) => Table(edition).TryGetValue(spellId, out var items) ? items[0].Icon : null;
}
