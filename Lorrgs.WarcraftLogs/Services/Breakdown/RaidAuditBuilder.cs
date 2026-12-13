using System.Text.Json;
using Lorrgs.WarcraftLogs.GameData;
using Lorrgs.WarcraftLogs.Models.Breakdown;
using static Lorrgs.WarcraftLogs.Services.Breakdown.PlayerBreakdownBuilder;

namespace Lorrgs.WarcraftLogs.Services.Breakdown;

/// <summary>
/// The raid audit: every raid member's preparation at the pull, from their CombatantInfo.
/// Weapon oils and stones are only checked in editions that have them (before Cataclysm).
/// </summary>
internal static class RaidAuditBuilder
{
    private static readonly string[] WeaponIcons = ["sword", "axe", "mace", "hammer", "dagger", "knife", "staff", "spear", "polearm", "fist", "weapon"];

    public static IReadOnlyList<RaidAuditRow> Build(BreakdownInput input)
    {
        var checksWeapons = GameCatalogs.HasWeaponEnhancements(GameEdition(input));
        return input.RaidCombatantInfo
            .Where(info => Int(info, "sourceID") is > 0)
            .GroupBy(info => Int(info, "sourceID")!.Value)
            .Select(group => Row(input, group.Key, group.First(), checksWeapons))
            .OrderBy(row => row.ClassName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static RaidAuditRow Row(BreakdownInput input, int sourceId, JsonElement info, bool checksWeapons)
    {
        var (name, className) = input.Players.TryGetValue(sourceId, out var player)
            ? player : (input.ActorNames.GetValueOrDefault(sourceId) ?? $"#{sourceId}", (string?)null);
        var gear = ReadGear(info, className, input.ItemSockets, edition: GameEdition(input));
        var counted = gear.Where(item => !GearSlots.IgnoredForItemLevel.Contains(item.Slot)).ToList();
        var consumables = new Dictionary<string, List<string>>();
        var raidBuffs = 0;
        if (info.TryGetProperty("auras", out var auras) && auras.ValueKind == JsonValueKind.Array)
        {
            foreach (var aura in auras.EnumerateArray())
            {
                if (Int(aura, "ability") is not { } spellId) continue;
                var auraName = Text(aura, "name") ?? SpellName(input, spellId);
                if (Consumable(input, spellId, auraName) is { } category)
                {
                    var display = input.Catalog?.FindConsumable(spellId)?.Name ?? auraName;
                    if (!consumables.TryGetValue(category, out var names)) consumables[category] = names = [];
                    if (!names.Contains(display)) names.Add(display);
                }
                else if (Int(aura, "source") is { } source && source != sourceId)
                {
                    raidBuffs++;
                }
            }
        }

        return new RaidAuditRow
        {
            SourceId = sourceId,
            Name = name,
            ClassName = className,
            AverageItemLevel = counted.Count > 0 ? Math.Round(counted.Average(item => item.ItemLevel), 1) : 0,
            MissingEnchantSlots = gear.Where(item => item.MissingEnchant).Select(item => item.SlotName).ToList(),
            MissingWeaponEnhancements = checksWeapons && !string.Equals(className, "Hunter", StringComparison.OrdinalIgnoreCase)
                ? gear.Where(item => item.Slot is GearSlots.MainHand or GearSlots.OffHand && IsWeapon(item) && item.TemporaryEnchant is null)
                    .Select(item => item.SlotName).ToList()
                : null,
            Gems = gear.Sum(item => item.Gems.Count(gem => gem.Id > 0)),
            EmptySocketSlots = EmptySocketSlots(gear, input.ItemSockets),
            Flasks = consumables.GetValueOrDefault("Flask") ?? [],
            Elixirs = consumables.GetValueOrDefault("Elixir") ?? [],
            Food = consumables.GetValueOrDefault("Food") ?? [],
            Scrolls = consumables.GetValueOrDefault("Scroll") ?? [],
            Runes = consumables.GetValueOrDefault("Rune") ?? [],
            RaidBuffs = raidBuffs
        };
    }

    private static bool IsWeapon(GearItem item) =>
        item.Slot == GearSlots.MainHand || (item.Icon is { } icon && WeaponIcons.Any(part => icon.Contains(part, StringComparison.OrdinalIgnoreCase)));
}
