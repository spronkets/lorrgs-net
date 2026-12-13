using System.Text.RegularExpressions;

namespace Lorrgs.WarcraftLogs.Services.Breakdown;

/// <summary>
/// Recognises consumables by spell name. Logs carry names but no item categories, and names hold up
/// across editions far better than spell id lists, which would need upkeep for every expansion.
/// </summary>
public static class ConsumableClassifier
{
    private static readonly (Regex Pattern, string Category)[] Rules =
    [
        (Words("Flask"), "Flask"),
        (Words("Elixir"), "Elixir"),
        (Words("Well Fed", "Food", "Feast"), "Food"),
        // Light's Potential is The War Within's main combat potion; its name doesn't say so.
        (Words("Potion", "Restore Mana", "Restore Energy", "Light's Potential"), "Potion"),
        (Words("Dark Rune", "Demonic Rune", "Augment Rune", "Augmentation"), "Rune"),
        (Words("Dynamite", "Bomb", "Grenade", "Sapper Charge"), "Explosive"),
        (Words("Healthstone"), "Healthstone"),
        (Words("Juju", "Scroll of"), "Scroll"),
        (Words("Sharpening Stone", "Weightstone", "Wizard Oil", "Mana Oil"), "Weapon")
    ];

    /// <summary>The consumable category for a spell name, or null when it isn't one.</summary>
    public static string? Classify(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        foreach (var (pattern, category) in Rules)
        {
            if (pattern.IsMatch(name))
            {
                return category;
            }
        }

        return null;
    }

    private static Regex Words(params string[] phrases) =>
        new($@"\b({string.Join('|', phrases.Select(Regex.Escape))})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
