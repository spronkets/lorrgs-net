using System.Text.Json;
using Lorrgs.WarcraftLogs.GameData;
using Lorrgs.WarcraftLogs.Models.Breakdown;
using static Lorrgs.WarcraftLogs.Services.Breakdown.PlayerBreakdownBuilder;

namespace Lorrgs.WarcraftLogs.Services.Breakdown;

/// <summary>Builds the raid's mechanics (rule hits, deaths, potions and healthstones) from one filtered event query.</summary>
internal static class RaidMechanicsBuilder
{
    /// <summary>
    /// Classic and Burning Crusade combat potions whose spell names don't say "potion" (Haste, Destruction, Ironshield,
    /// Heroic, Insane Strength, Fel Mana, Mighty Rage, Free Action, Greater Stoneshield) and Flame Cap.
    /// </summary>
    internal static readonly IReadOnlySet<int> KnownPotionIds = new HashSet<int> { 28507, 28508, 28515, 28506, 28494, 38929, 17528, 6615, 17540, 28714 };

    /// <summary>The report's potion, rune and healthstone abilities: by name, by the catalog, or known potion ids.</summary>
    public static IReadOnlyList<int> ConsumableIds(IReadOnlyDictionary<int, string> abilities, GameCatalog? catalog) =>
        abilities.Where(pair => KindOf(pair.Key, pair.Value, catalog) is not null).Select(pair => pair.Key).Order().ToList();

    /// <summary>
    /// The filter for the raid's mechanics events: deaths, hits from the encounter's rules, and the casts and heals of
    /// the report's potions, runes and healthstones. (Warcraft Logs' filter has no LIKE, so abilities are listed.)
    /// </summary>
    public static string Filter(string? encounterName, IReadOnlyList<int> consumableIds)
    {
        var parts = new List<string> { "type = 'death'" };
        var rules = EncounterRules.For(encounterName).Select(rule => rule.Ability).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (rules.Count > 0)
            parts.Add($"(type = 'damage' and ability.name in ({List(rules)}))");
        if (consumableIds.Count > 0)
            parts.Add($"(type in ('cast', 'heal') and ability.id in ({string.Join(", ", consumableIds)}))");
        return string.Join(" or ", parts);
    }

    /// <summary>Healthstone, Healing potion, Rune or Potion; null for anything else (and for creating healthstones).</summary>
    internal static string? KindOf(int abilityId, string? name, GameCatalog? catalog)
    {
        if (name is null || name.StartsWith("Create ", StringComparison.OrdinalIgnoreCase))
            return null;
        if (DefensiveSpells.HealingItemKind(name) is { } kind)
            return kind;
        if (KnownPotionIds.Contains(abilityId) || catalog?.FindConsumable(abilityId)?.Category == "Potion")
            return "Potion";
        var category = ConsumableClassifier.Classify(name);
        return category is "Potion" or "Rune" ? category : null;
    }

    public static RaidMechanics? Build(BreakdownInput input)
    {
        if (input.RaidEvents is not { } events)
            return null;
        var rules = EncounterRules.For(input.EncounterName);
        var hits = rules.ToDictionary(rule => rule, _ => new List<RaidRuleHit>());
        var deaths = new List<RaidDeath>();
        var consumables = new List<RaidConsumableUse>();
        var lastUse = new Dictionary<(int, string), long>();

        foreach (var item in events.OrderBy(item => Long(item, "timestamp") ?? 0))
        {
            var timestamp = Long(item, "timestamp") ?? 0;
            var seconds = Math.Round((timestamp - input.FightStart) / 1000.0, 1);
            var ability = Int(item, "abilityGameID") is { } id ? input.AbilityNames.GetValueOrDefault(id) ?? SpellName(input, id) : null;
            switch (Text(item, "type"))
            {
                case "damage" when Player(input, Int(item, "targetID")) is { } target && ability is not null:
                    var rule = rules.FirstOrDefault(rule => GameCatalogs.SameName(rule.Ability, ability));
                    if (rule is null || (rule.Kind == "avoidable-unless-role" && rule.Role == "tank" && input.RaidTanks.Contains(target.Id)))
                        break;
                    hits[rule].Add(new RaidRuleHit(seconds, target.Name, target.ClassName, (Number(item, "amount") ?? 0) + (Number(item, "absorbed") ?? 0)));
                    break;
                case "death" when Player(input, Int(item, "targetID")) is { } died && !(item.TryGetProperty("feign", out var feign) && feign.ValueKind == JsonValueKind.True):
                    var killing = Int(item, "killingAbilityGameID") is { } killingId and > 0 ? input.AbilityNames.GetValueOrDefault(killingId) ?? SpellName(input, killingId) : null;
                    deaths.Add(new RaidDeath(seconds, died.Name, died.ClassName, killing));
                    break;
                case "cast" or "heal" when Player(input, Int(item, "sourceID")) is { } user && ability is not null:
                    var kind = KindOf(Int(item, "abilityGameID") ?? 0, ability, input.Catalog);
                    // A potion's cast and a healthstone's heal can both be logged; count one use.
                    if (kind is null || (lastUse.TryGetValue((user.Id, ability), out var last) && timestamp - last < 2000))
                        break;
                    lastUse[(user.Id, ability)] = timestamp;
                    consumables.Add(new RaidConsumableUse(seconds, user.Name, user.ClassName, ability, kind));
                    break;
            }
        }

        return new RaidMechanics
        {
            Rules = rules.Select(rule => new RaidRuleSummary(rule.Kind, rule.Ability, rule.Role, rule.Tip, hits[rule])).ToList(),
            Deaths = deaths,
            Consumables = consumables,
            Tanks = input.RaidTanks.Select(id => Player(input, id)?.Name).OfType<string>().Order(StringComparer.OrdinalIgnoreCase).ToList()
        };
    }

    private static (int Id, string Name, string? ClassName)? Player(BreakdownInput input, int? id) =>
        id is { } value && input.Players.TryGetValue(value, out var player) ? (value, player.Name, player.ClassName) : null;

    private static string List(IEnumerable<string> names) =>
        string.Join(", ", names.Select(name => $"'{name.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal)}'"));
}
