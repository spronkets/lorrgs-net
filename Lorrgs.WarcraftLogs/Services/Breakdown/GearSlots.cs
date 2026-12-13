using System.Text.Json;
using Lorrgs.WarcraftLogs.Models.Breakdown;

namespace Lorrgs.WarcraftLogs.Services.Breakdown;

/// <summary>Equipment slots as logs list them (array index = slot), and which ones should carry an enchant.</summary>
public static class GearSlots
{
    public const int MainHand = 15;
    public const int OffHand = 16;
    public const int Ranged = 17;

    private static readonly string[] Names =
    [
        "Head", "Neck", "Shoulder", "Shirt", "Chest", "Waist", "Legs", "Feet", "Wrist", "Hands",
        "Finger 1", "Finger 2", "Trinket 1", "Trinket 2", "Back", "Main hand", "Off hand", "Ranged", "Tabard"
    ];

    /// <summary>Shirt and tabard don't count towards item level.</summary>
    public static readonly IReadOnlySet<int> IgnoredForItemLevel = new HashSet<int> { 3, 18 };

    /// <summary>Retail enchants chest, legs, feet, rings and weapons.</summary>
    private static readonly HashSet<int> RetailEnchantable = [4, 6, 7, 10, 11, MainHand, OffHand];

    /// <summary>Classic editions enchant head and legs (arcanums, libram), shoulder, back, chest, wrist, hands, feet and weapons.</summary>
    private static readonly HashSet<int> ClassicEnchantable = [0, 2, 4, 6, 7, 8, 9, 14, MainHand, OffHand];

    private static readonly HashSet<string> RetailExpansions = new(StringComparer.OrdinalIgnoreCase)
    {
        "legion", "battleforazeroth", "shadowlands", "dragonflight", "thewarwithin", "midnight"
    };

    public static string Name(int slot) => slot >= 0 && slot < Names.Length ? Names[slot] : $"Slot {slot}";

    public static bool IsRetail(string? expansion) =>
        expansion is not null && RetailExpansions.Contains(string.Concat(expansion.Where(char.IsLetter)));

    public static bool IsEnchantable(int slot, bool retail, string? className, string? icon)
    {
        if (slot == OffHand && icon is not null &&
            (icon.Contains("offhand", StringComparison.OrdinalIgnoreCase) || icon.Contains("shield", StringComparison.OrdinalIgnoreCase) ||
             icon.Contains("book", StringComparison.OrdinalIgnoreCase)))
        {
            return false; // held-in-off-hand items take no weapon enchant
        }
        if (slot == Ranged)
        {
            return !retail && string.Equals(className, "Hunter", StringComparison.OrdinalIgnoreCase); // scopes
        }
        return (retail ? RetailEnchantable : ClassicEnchantable).Contains(slot);
    }

    private static readonly (string Name, string[] Fields)[] StatFields =
    [
        ("Strength", ["strength"]), ("Agility", ["agility"]), ("Intellect", ["intellect"]), ("Stamina", ["stamina"]),
        ("Spirit", ["spirit"]), ("Armor", ["armor"]), ("Critical strike", ["critMelee", "critRanged", "critSpell"]),
        ("Haste", ["hasteMelee", "hasteRanged", "hasteSpell"]), ("Mastery", ["mastery"]),
        ("Versatility", ["versatilityDamageDone"]), ("Leech", ["leech"]), ("Speed", ["speed"]), ("Avoidance", ["avoidance"])
    ];

    /// <summary>Non-zero stats at the pull, as the log reports them (ratings in retail).</summary>
    public static List<StatValue> Stats(JsonElement info) =>
        StatFields
            .Select(stat => new StatValue(stat.Name, stat.Fields.Select(field => PlayerBreakdownBuilder.Number(info, field) ?? 0).Max()))
            .Where(stat => stat.Value > 0)
            .ToList();
}
