namespace Lorrgs.WarcraftLogs.Models.Breakdown;

/// <summary>Consumables up at the pull, used during the fight, and the expected ones that are missing.</summary>
public sealed record ConsumableBreakdown
{
    public IReadOnlyList<ConsumableUse> Prepull { get; init; } = [];
    public IReadOnlyList<ConsumableUse> InFight { get; init; } = [];
    public IReadOnlyList<WeaponEnhancement> WeaponEnhancements { get; init; } = [];
    public IReadOnlyList<string> Missing { get; init; } = [];
    /// <summary>Potions at the pull and during the fight.</summary>
    public int PotionsUsed { get; init; }
    /// <summary>Most potions the shared cooldown allows; only known for retail, where it is 5 minutes.</summary>
    public int? PotionsPossible { get; init; }
}

/// <summary>Category: Flask, Elixir, Food, Potion, Rune, Explosive, Healthstone, Scroll or Weapon.</summary>
public sealed record ConsumableUse
{
    public required string Ability { get; init; }
    public int SpellId { get; init; }
    public string? Icon { get; init; }
    public required string Category { get; init; }
    /// <summary>The item behind a potion or rune spell ("Major Mana Potion" for Restore Mana), when known.</summary>
    public string? Item { get; init; }
    public IReadOnlyList<double> UseSeconds { get; init; } = [];
}

/// <summary>A temporary weapon enchant (oil, stone, rune) at the pull, with its name and its item's icon when known.</summary>
public sealed record WeaponEnhancement(string SlotName, int EnchantId, string? Name = null, string? Icon = null);
