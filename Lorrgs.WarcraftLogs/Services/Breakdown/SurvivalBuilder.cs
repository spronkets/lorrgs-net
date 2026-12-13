using System.Text.Json;
using Lorrgs.WarcraftLogs.GameData;
using Lorrgs.WarcraftLogs.Models.Breakdown;
using static Lorrgs.WarcraftLogs.Services.Breakdown.PlayerBreakdownBuilder;

namespace Lorrgs.WarcraftLogs.Services.Breakdown;

/// <summary>
/// The Survival tab: damage taken by ability against the encounter's rules, death recaps
/// (the last seconds, the killing blow and the defensives still usable), defensives, externals,
/// healing items, and damage taken for others.
/// </summary>
internal static class SurvivalBuilder
{
    /// <summary>How far back a death recap reaches.</summary>
    internal const double RecapSeconds = 10;
    private const int RecapEvents = 25;

    public static SurvivalBreakdown? Build(BreakdownInput input, Func<long, double> seconds)
    {
        var incoming = input.IncomingEvents.Where(item => Int(item, "targetID") == input.SourceId).OrderBy(item => Long(item, "timestamp") ?? 0).ToList();
        var buffs = BuffWindows(input);
        if (incoming.Count == 0 && !input.Casts.Any(cast => IsDefensive(input, cast)) && buffs.Count == 0) return null;

        var damage = incoming.Where(item => Text(item, "type") == "damage").ToList();
        var heals = incoming.Where(item => Text(item, "type") == "heal").ToList();
        var rows = damage
            .GroupBy(item => (Spell: Int(item, "abilityGameID") ?? 0, Source: SourceName(input, item)))
            .Select(group =>
            {
                var ability = SpellName(input, group.Key.Spell);
                var rule = EncounterRules.Find(input.EncounterName, ability);
                var applies = rule is not null && !(rule.Kind == "avoidable-unless-role" && SameRole(rule.Role, input.Role));
                return new DamageTakenRow(ability, group.Key.Spell, group.Key.Source, group.Count(),
                    group.Sum(Amount), group.Sum(item => Number(item, "absorbed") ?? 0),
                    applies ? rule!.Kind : null, applies ? rule!.Tip : null);
            })
            .OrderByDescending(row => row.Amount + row.Absorbed)
            .ToList();
        var avoidable = rows.Where(row => row.Rule is "avoidable" or "avoidable-unless-role").ToList();
        var forOthers = rows.Where(row => row.Rule == "soak" || DefensiveSpells.Redirects.Contains(row.Ability)).Sum(row => row.Amount + row.Absorbed);

        var defensives = input.Casts
            .Where(cast => cast.Type == "cast" && IsDefensive(input, cast))
            .Select(cast => new DefensiveUse(seconds(cast.Timestamp), cast.SpellId, cast.Ability))
            .ToList();
        var given = input.Casts
            .Where(cast => cast.Type == "cast" && DefensiveSpells.IsExternal(cast.Ability) &&
                cast.TargetId is { } target && target != input.SourceId)
            .Select(cast => new ExternalUse(seconds(cast.Timestamp), cast.SpellId, cast.Ability, PlayerName(input, cast.TargetId!.Value)))
            .ToList();
        var received = buffs
            .Where(window => window.Source is { } source && source != input.SourceId && DefensiveSpells.IsExternal(window.Name))
            .Select(window => new ExternalUse(seconds(window.Start), window.SpellId, window.Name, PlayerName(input, window.Source!.Value)))
            .ToList();

        return new SurvivalBreakdown
        {
            EncounterRules = EncounterRules.HasRules(input.EncounterName),
            DamageTaken = Math.Round(damage.Sum(Amount)),
            HealingReceived = Math.Round(heals.Sum(Amount)),
            DamageTakenByAbility = rows,
            AvoidableHits = avoidable.Sum(row => row.Hits),
            AvoidableDamage = Math.Round(avoidable.Sum(row => row.Amount + row.Absorbed)),
            DamageTakenForOthers = Math.Round(forOthers),
            // Feign Death is logged as a death with "feign": true
            Deaths = incoming.Where(item => Text(item, "type") == "death" && !(item.TryGetProperty("feign", out var feign) && feign.ValueKind == JsonValueKind.True))
                .Select(death => Recap(input, death, incoming, buffs, seconds)).ToList(),
            Defensives = defensives,
            ExternalsGiven = given,
            ExternalsReceived = received,
            HealingItems = HealingItems(input, heals, seconds)
        };
    }

    private static DeathRecap Recap(BreakdownInput input, JsonElement death, List<JsonElement> incoming,
        List<BuffWindow> buffs, Func<long, double> seconds)
    {
        var at = Long(death, "timestamp") ?? 0;
        var from = at - (long)(RecapSeconds * 1000);
        var events = incoming
            .Where(item => Text(item, "type") is "damage" or "heal" && Long(item, "timestamp") is { } time && time >= from && time <= at)
            .TakeLast(RecapEvents)
            .Select(item => new RecapEvent(seconds(Long(item, "timestamp")!.Value), Text(item, "type")!,
                SpellName(input, Int(item, "abilityGameID") ?? 0), SourceName(input, item), Amount(item), HealthPercent(item)))
            .ToList();
        var lastHit = incoming.LastOrDefault(item => Text(item, "type") == "damage" && (Long(item, "timestamp") ?? 0) <= at);
        var killingId = Int(death, "killingAbilityGameID") ?? (lastHit.ValueKind == JsonValueKind.Object ? Int(lastHit, "abilityGameID") : null);
        var killerId = Int(death, "killerID") ?? (lastHit.ValueKind == JsonValueKind.Object ? Int(lastHit, "sourceID") : null);
        var deathSeconds = seconds(at);

        // The class's defensives in the game data, usable unless cast within their cooldown before the death
        // (on anyone: the cooldown runs either way).
        var known = input.Catalog?.SpellsFor(input.ClassName, null) ?? [];
        var available = known
            .Where(spell => DefensiveSpells.IsPersonal(spell.Name) || DefensiveSpells.SelfSaves.Contains(spell.Name))
            .Where(spell =>
            {
                var last = input.Casts.Where(cast => cast.Type == "cast" && GameCatalogs.SameName(cast.Ability, spell.Name) && cast.Timestamp <= at)
                    .Select(cast => (double?)seconds(cast.Timestamp)).LastOrDefault();
                return last is null || spell.Cooldown <= 0 || last + spell.Cooldown <= deathSeconds;
            })
            .Select(spell => spell.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var active = buffs
            .Where(window => window.Start <= at && window.End >= at &&
                (DefensiveSpells.IsExternal(window.Name) || DefensiveSpells.IsPersonal(window.Name)))
            .Select(window => window.Name).Distinct().ToList();

        return new DeathRecap
        {
            Seconds = deathSeconds,
            KillingAbility = killingId is { } ability ? SpellName(input, ability) : null,
            Killer = killerId is { } killer ? input.ActorNames.GetValueOrDefault(killer) : null,
            Events = events,
            DefensivesAvailable = available,
            ExternalsActive = active
        };
    }

    private static List<HealingItemUse> HealingItems(BreakdownInput input, List<JsonElement> heals, Func<long, double> seconds) =>
        input.Casts
            .Where(cast => cast.Type == "cast" && DefensiveSpells.HealingItemKind(cast.Ability) is not null)
            .Select(cast =>
            {
                // the heal lands with the cast, or within a moment of it
                var heal = heals.FirstOrDefault(item => Int(item, "sourceID") == input.SourceId &&
                    Long(item, "timestamp") is { } time && time >= cast.Timestamp && time - cast.Timestamp <= 1000 &&
                    DefensiveSpells.HealingItemKind(SpellName(input, Int(item, "abilityGameID") ?? 0)) is not null);
                var healed = heal.ValueKind == JsonValueKind.Object ? Amount(heal) : 0;
                double? before = null;
                if (heal.ValueKind == JsonValueKind.Object && Number(heal, "hitPoints") is { } hp && Number(heal, "maxHitPoints") is double max and > 0)
                    before = Math.Round(Math.Clamp((hp - healed) / max * 100, 0, 100), 1);
                return new HealingItemUse(seconds(cast.Timestamp), cast.SpellId, cast.Ability,
                    DefensiveSpells.HealingItemKind(cast.Ability)!, Math.Round(healed), before);
            })
            .ToList();

    private sealed record BuffWindow(int SpellId, string Name, int? Source, long Start, long End);

    /// <summary>When each buff on the player was up, and who gave it.</summary>
    private static List<BuffWindow> BuffWindows(BreakdownInput input)
    {
        var windows = new List<BuffWindow>();
        var open = new Dictionary<(int, int?), long>();
        foreach (var item in input.BuffEvents.OrderBy(item => Long(item, "timestamp") ?? 0))
        {
            if (Int(item, "abilityGameID") is not { } spell || Long(item, "timestamp") is not { } time) continue;
            var key = (spell, Int(item, "sourceID"));
            switch (Text(item, "type"))
            {
                case "applybuff":
                    open[key] = time;
                    break;
                case "removebuff":
                    windows.Add(new BuffWindow(spell, SpellName(input, spell), key.Item2, open.Remove(key, out var start) ? start : input.FightStart, time));
                    break;
            }
        }
        windows.AddRange(open.Select(pair => new BuffWindow(pair.Key.Item1, SpellName(input, pair.Key.Item1), pair.Key.Item2, pair.Value, input.FightEnd)));
        return windows.OrderBy(window => window.Start).ToList();
    }

    /// <summary>A personal defensive, or an external the player cast on themselves.</summary>
    private static bool IsDefensive(BreakdownInput input, BreakdownCast cast) =>
        DefensiveSpells.IsPersonal(cast.Ability) || (DefensiveSpells.IsExternal(cast.Ability) && cast.TargetId == input.SourceId);

    private static bool SameRole(string? rule, string? role) =>
        rule is not null && role is not null && (GameCatalogs.SameName(rule, role) || (rule == "tank" && role.StartsWith("tank", StringComparison.OrdinalIgnoreCase)));

    private static double Amount(JsonElement item) => Number(item, "amount") ?? 0;

    /// <summary>The target's health after the event, when the event's resources are the target's (or it hit itself).</summary>
    private static double? HealthPercent(JsonElement item) =>
        (Int(item, "resourceActor") is null or 2 || Int(item, "sourceID") == Int(item, "targetID")) && Number(item, "hitPoints") is double hp && Number(item, "maxHitPoints") is double max and > 0 && hp >= 0 && hp <= max
            ? Math.Round(hp / max * 100, 1) : null;

    private static string SourceName(BreakdownInput input, JsonElement item) =>
        Int(item, "sourceID") is { } source && input.ActorNames.TryGetValue(source, out var name) ? name : "Environment";

    private static string PlayerName(BreakdownInput input, int id) =>
        input.Players.TryGetValue(id, out var player) ? player.Name : input.ActorNames.GetValueOrDefault(id) ?? $"#{id}";
}
