namespace Lorrgs.WarcraftLogs.GameData;

/// <summary>
/// The oil or stone behind a temporary weapon enchant. Logs give the enchant id only, and Wowhead names stones by
/// their effect ("Sharpened +8"); each entry was checked against Wowhead: the enchant's name or effect matches the
/// item's name or "Use:" text, in the edition's own Wowhead section: WoW Forever has the Classic oils and stones, and
/// none of the Burning Crusade's. Poisons and shaman imbues aren't items with one enchant, so they aren't listed.
/// </summary>
public static class WeaponEnhancementItems
{
    private static readonly Dictionary<int, GameItem> Classic = new()
    {
        [2623] = new(20744, "Minor Wizard Oil", "inv_poison_mindnumbing.jpg"),
        [2624] = new(20745, "Minor Mana Oil", "inv_potion_98.jpg"),
        [2625] = new(20747, "Lesser Mana Oil", "inv_potion_99.jpg"),
        [2626] = new(20746, "Lesser Wizard Oil", "inv_potion_103.jpg"),
        [2627] = new(20750, "Wizard Oil", "inv_potion_104.jpg"),
        [2628] = new(20749, "Brilliant Wizard Oil", "inv_potion_105.jpg"),
        [2629] = new(20748, "Brilliant Mana Oil", "inv_potion_100.jpg"),
        [25] = new(3824, "Shadow Oil", "inv_potion_23.jpg"),
        [26] = new(3829, "Frost Oil", "inv_potion_20.jpg"),
        [2685] = new(23123, "Blessed Wizard Oil", "inv_potion_26.jpg"),
        [2684] = new(23122, "Consecrated Sharpening Stone", "inv_stone_sharpeningstone_02.jpg"),
        [2506] = new(18262, "Elemental Sharpening Stone", "inv_stone_02.jpg"),
        [40] = new(2862, "Rough Sharpening Stone", "inv_stone_sharpeningstone_01.jpg"),
        [13] = new(2863, "Coarse Sharpening Stone", "inv_stone_sharpeningstone_02.jpg"),
        [14] = new(2871, "Heavy Sharpening Stone", "inv_stone_sharpeningstone_03.jpg"),
        [483] = new(7964, "Solid Sharpening Stone", "inv_stone_sharpeningstone_04.jpg"),
        [1643] = new(12404, "Dense Sharpening Stone", "inv_stone_sharpeningstone_05.jpg"),
        [19] = new(3239, "Rough Weightstone", "inv_stone_weightstone_01.jpg"),
        [20] = new(3240, "Coarse Weightstone", "inv_stone_weightstone_02.jpg"),
        [21] = new(3241, "Heavy Weightstone", "inv_stone_weightstone_03.jpg"),
        [484] = new(7965, "Solid Weightstone", "inv_stone_weightstone_04.jpg"),
        [1703] = new(12643, "Dense Weightstone", "inv_stone_weightstone_05.jpg")
    };

    private static readonly Dictionary<int, GameItem> BurningCrusade = new()
    {
        [2677] = new(22521, "Superior Mana Oil", "inv_potion_101.jpg"),
        [2678] = new(22522, "Superior Wizard Oil", "inv_potion_141.jpg"),
        [2712] = new(23528, "Fel Sharpening Stone", "inv_stone_sharpeningstone_06.jpg"),
        [2713] = new(23529, "Adamantite Sharpening Stone", "inv_stone_sharpeningstone_07.jpg"),
        [2954] = new(28420, "Fel Weightstone", "inv_stone_weightstone_06.jpg"),
        [2955] = new(28421, "Adamantite Weightstone", "inv_stone_weightstone_07.jpg")
    };

    private static readonly Dictionary<int, GameItem> ClassicAndBurningCrusade =
        Classic.Concat(BurningCrusade).ToDictionary(entry => entry.Key, entry => entry.Value);

    /// <summary>Every (enchant, item) of the edition's table, for checking against Wowhead.</summary>
    internal static IEnumerable<(int Enchant, GameItem Item)> Entries(string? edition) => ItemEditions.For(edition) switch
    {
        ItemEdition.Forever or ItemEdition.Classic => Classic.Select(entry => (entry.Key, entry.Value)),
        ItemEdition.BurningCrusade => ClassicAndBurningCrusade.Select(entry => (entry.Key, entry.Value)),
        _ => []
    };

    /// <summary>The edition's item that applies the enchant; null when it isn't one of the edition's known oils and stones.</summary>
    public static GameItem? For(string? edition, int enchantId) => ItemEditions.For(edition) switch
    {
        ItemEdition.Forever or ItemEdition.Classic => Classic.GetValueOrDefault(enchantId),
        ItemEdition.BurningCrusade => ClassicAndBurningCrusade.GetValueOrDefault(enchantId),
        _ => null
    };
}
