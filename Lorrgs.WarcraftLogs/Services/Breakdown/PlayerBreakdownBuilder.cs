using System.Text.Json;
using Lorrgs.WarcraftLogs.GameData;
using Lorrgs.WarcraftLogs.Models.Breakdown;

namespace Lorrgs.WarcraftLogs.Services.Breakdown;

/// <summary>
/// Turns one player's fight events into a <see cref="PlayerBreakdown"/>. Pure: no I/O, so every
/// section can be tested from hand-written events.
/// </summary>
public static class PlayerBreakdownBuilder
{
    internal const double GlobalCooldownSeconds = 1.5;
    internal const double ThroughputBucketSeconds = 5;
    internal const double CooldownGapSeconds = 20;
    /// <summary>How close an encounter mechanic must hit to a movement ability's use to be listed with it.</summary>
    internal const double MovementMechanicSeconds = 10;
    internal const double PotionCooldownSeconds = 300;
    internal const double PotionGraceSeconds = 25;
    private const long MaxCastBarMs = 10_000;
    private const int MaxResourceSamples = 2000;

    /// <summary>Auto attacks: Melee, Auto Shot, Shoot (wands), Attack. Not part of the rotation's activity.</summary>
    private static readonly HashSet<int> AutoAttackIds = [1, 75, 5019, 6603];

    private static readonly Dictionary<int, string> ResourceNames = new()
    {
        [0] = "Mana", [1] = "Rage", [2] = "Focus", [3] = "Energy", [4] = "Combo Points", [5] = "Runes",
        [6] = "Runic Power", [7] = "Soul Shards", [8] = "Astral Power", [9] = "Holy Power", [11] = "Maelstrom",
        [12] = "Chi", [13] = "Insanity", [16] = "Arcane Charges", [17] = "Fury", [18] = "Pain", [19] = "Essence"
    };

    public static PlayerBreakdown Build(BreakdownInput input)
    {
        var duration = Math.Max((input.FightEnd - input.FightStart) / 1000.0, 1);
        double Seconds(long timestamp) => Math.Round((timestamp - input.FightStart) / 1000.0, 2);

        var casts = PairCastBars(input.Casts);
        var character = input.CombatantInfo is { } info ? BuildCharacter(info, input) : null;
        var buffs = BuildBuffs(input, casts, character, duration, Seconds);

        return new PlayerBreakdown
        {
            Character = character,
            Activity = BuildActivity(casts, input, duration),
            Abilities = BuildAbilities(casts, input, duration),
            Resources = BuildResources(casts, input, Seconds),
            Cooldowns = BuildCooldowns(casts, buffs, input, duration, Seconds),
            Buffs = buffs,
            Consumables = BuildConsumables(casts, character, input, Seconds),
            Throughput = BuildThroughput(input, duration),
            Casts = casts.Select(cast => new CastMark(Seconds(cast.Cast.Timestamp), cast.Cast.SpellId, cast.CastSeconds)).ToList(),
            Survival = SurvivalBuilder.Build(input, Seconds),
            RaidAudit = RaidAuditBuilder.Build(input),
            RaidMechanics = RaidMechanicsBuilder.Build(input)
        };
    }

    private sealed record CompletedCast(BreakdownCast Cast, double? CastSeconds)
    {
        public string Ability => Cast.Ability;
        public bool IsAutoAttack => AutoAttackIds.Contains(Cast.SpellId);
    }

    /// <summary>Completed casts in order, each with its cast bar length when a begin-cast preceded it.</summary>
    private static List<CompletedCast> PairCastBars(IReadOnlyList<BreakdownCast> events)
    {
        var pending = new Dictionary<int, long>();
        var completed = new List<CompletedCast>();
        foreach (var cast in events.OrderBy(cast => cast.Timestamp))
        {
            if (cast.Type == "begincast")
            {
                pending[cast.SpellId] = cast.Timestamp;
                continue;
            }

            double? castSeconds = null;
            if (pending.Remove(cast.SpellId, out var began) && cast.Timestamp - began <= MaxCastBarMs)
            {
                castSeconds = Math.Round((cast.Timestamp - began) / 1000.0, 2);
            }
            completed.Add(new CompletedCast(cast, castSeconds));
        }
        return completed;
    }

    private static ActivitySummary BuildActivity(List<CompletedCast> casts, BreakdownInput input, double duration)
    {
        // Each cast keeps the player busy for its cast bar, and at least one global cooldown from its start.
        var busy = casts
            .Where(cast => !cast.IsAutoAttack && Consumable(input, cast.Cast.SpellId, cast.Ability) is null)
            .Select(cast =>
            {
                var end = cast.Cast.Timestamp / 1000.0;
                var start = end - (cast.CastSeconds ?? 0);
                return (start, end: Math.Max(end, start + GlobalCooldownSeconds));
            })
            .OrderBy(span => span.start);

        double active = 0, coveredUntil = double.MinValue;
        foreach (var (start, end) in busy)
        {
            var from = Math.Max(start, coveredUntil);
            if (end > from)
            {
                active += end - from;
            }
            coveredUntil = Math.Max(coveredUntil, end);
        }
        active = Math.Min(active, duration);

        return new ActivitySummary
        {
            Casts = casts.Count,
            CastsPerMinute = Math.Round(casts.Count / (duration / 60), 2),
            ActiveTimePercent = Math.Round(active / duration * 100, 1),
            DowntimeSeconds = Math.Round(duration - active, 1)
        };
    }

    private static List<AbilityBreakdown> BuildAbilities(List<CompletedCast> casts, BreakdownInput input, double duration)
    {
        var total = input.Hits.Sum(hit => hit.Amount);
        var castsByName = casts.GroupBy(cast => cast.Ability).ToDictionary(group => group.Key, group => group.ToList());
        var hitsByName = input.Hits.GroupBy(hit => hit.Ability).ToDictionary(group => group.Key, group => group.ToList());

        return castsByName.Keys.Union(hitsByName.Keys)
            .Select(name =>
            {
                var abilityCasts = castsByName.GetValueOrDefault(name) ?? [];
                var hits = hitsByName.GetValueOrDefault(name) ?? [];
                var spellIds = abilityCasts.Select(cast => cast.Cast.SpellId).Concat(hits.Select(hit => hit.SpellId)).Distinct().ToList();
                var amount = hits.Sum(hit => hit.Amount);
                return new AbilityBreakdown
                {
                    Ability = name,
                    SpellIds = spellIds,
                    Icon = IconFor(input, spellIds),
                    Casts = abilityCasts.Count,
                    CastsPerMinute = Math.Round(abilityCasts.Count / (duration / 60), 2),
                    MedianGapSeconds = Median(Gaps(abilityCasts.Select(cast => cast.Cast.Timestamp))),
                    Amount = Math.Round(amount),
                    SharePercent = total > 0 ? Math.Round(amount / total * 100, 2) : 0,
                    Hits = hits.Count,
                    CritPercent = hits.Count > 0 ? Math.Round(hits.Count(hit => hit.HitType == 2) * 100.0 / hits.Count, 1) : null,
                    AverageHit = hits.Count > 0 ? Math.Round(amount / hits.Count) : null
                };
            })
            .OrderByDescending(ability => ability.Amount)
            .ThenByDescending(ability => ability.Casts)
            .ToList();
    }

    private static List<ResourceBreakdown> BuildResources(List<CompletedCast> casts, BreakdownInput input, Func<long, double> seconds)
    {
        var gains = input.ResourceEvents
            .Select(change => (
                Type: Int(change, "resourceChangeType") ?? -1,
                SpellId: Int(change, "abilityGameID") ?? 0,
                Change: Number(change, "resourceChange") ?? 0,
                Waste: Number(change, "waste") ?? 0,
                Max: ScaledMax(Int(change, "resourceChangeType") ?? -1, Number(change, "maxResourceAmount") ?? 0)))
            .Where(change => change.Type >= 0 && change.Change > 0)
            .ToList();
        var readings = casts
            .SelectMany(cast => cast.Cast.Resources.Select(resource => (cast, resource: Scaled(resource))))
            .Where(reading => reading.resource.Type >= 0)
            .ToList();

        return readings.Select(reading => reading.resource.Type).Concat(gains.Select(gain => gain.Type)).Distinct().Order()
            .Select(type =>
            {
                var typed = readings.Where(reading => reading.resource.Type == type).ToList();
                var typeGains = gains.Where(gain => gain.Type == type).ToList();
                var samples = new List<ResourceSample>();
                foreach (var (cast, resource) in typed)
                {
                    var at = seconds(cast.Cast.Timestamp);
                    samples.Add(new ResourceSample(at, resource.Amount));
                    if (resource.Cost > 0)
                    {
                        samples.Add(new ResourceSample(at, resource.Amount - resource.Cost));
                    }
                }
                var after = typed.Select(reading => reading.resource.Amount - reading.resource.Cost).ToList();

                return new ResourceBreakdown
                {
                    Type = type,
                    Name = ResourceNames.GetValueOrDefault(type, $"Resource {type}"),
                    Max = typed.Select(reading => reading.resource.Max).Concat(typeGains.Select(gain => gain.Max)).DefaultIfEmpty(0).Max(),
                    Start = typed.Count > 0 ? typed[0].resource.Amount : 0,
                    Lowest = Math.Max(after.DefaultIfEmpty(0).Min(), 0),
                    Ending = Math.Max(after.LastOrDefault(), 0),
                    Spent = typed.Sum(reading => reading.resource.Cost),
                    Gained = Math.Round(typeGains.Sum(gain => gain.Change - gain.Waste)),
                    Wasted = Math.Round(typeGains.Sum(gain => gain.Waste)),
                    Samples = Thin(samples, MaxResourceSamples),
                    SpentByAbility = typed
                        .Where(reading => reading.resource.Cost > 0)
                        .GroupBy(reading => reading.cast.Ability)
                        .Select(group => new ResourceSpend(group.Key, group.First().cast.Cast.SpellId, group.Count(), group.Sum(reading => reading.resource.Cost)))
                        .OrderByDescending(spend => spend.Total)
                        .ToList(),
                    GainsBySource = typeGains
                        .GroupBy(gain => gain.SpellId)
                        .Select(group => new ResourceGain(
                            SpellName(input, group.Key), group.Key, group.Count(),
                            Math.Round(group.Sum(gain => gain.Change - gain.Waste)), Math.Round(group.Sum(gain => gain.Waste))))
                        .OrderByDescending(gain => gain.Total)
                        .ToList()
                };
            })
            .ToList();
    }

    /// <summary>Rage-like resources are logged in tenths on casts (max 1000 for 100 runic power), but in whole units on gains.</summary>
    private static readonly HashSet<int> TenthsResources = [1, 6, 8, 11, 13, 17, 18];

    private static bool InTenths(int type, double max) => TenthsResources.Contains(type) && max > 150;

    private static ClassResource Scaled(ClassResource resource) =>
        InTenths(resource.Type, resource.Max)
            ? resource with { Amount = resource.Amount / 10, Max = resource.Max / 10, Cost = resource.Cost / 10 }
            : resource;

    private static double ScaledMax(int type, double max) => InTenths(type, max) ? max / 10 : max;

    private static List<BuffUptime> BuildBuffs(
        BreakdownInput input, List<CompletedCast> casts, CharacterBreakdown? character, double duration, Func<long, double> seconds)
    {
        var tracks = new Dictionary<int, BuffTrack>();
        BuffTrack Track(int spellId) => tracks.TryGetValue(spellId, out var track) ? track : tracks[spellId] = new BuffTrack();

        // Auras up at the pull start open, so a later removebuff closes them.
        foreach (var aura in PullAuras(input))
        {
            var track = Track(aura.SpellId);
            track.Source = aura.Source;
            track.Name ??= aura.Name;
            track.Icon ??= aura.Icon;
            track.Open(input.FightStart);
        }

        foreach (var buff in input.BuffEvents.OrderBy(buff => Long(buff, "timestamp") ?? 0))
        {
            if (Int(buff, "abilityGameID") is not { } spellId || Long(buff, "timestamp") is not { } timestamp)
            {
                continue;
            }
            var track = Track(spellId);
            track.Source = Int(buff, "sourceID") ?? track.Source;
            track.Changed = true;
            switch (Text(buff, "type"))
            {
                case "applybuff":
                    track.Open(timestamp);
                    break;
                case "removebuff":
                    if (!track.IsOpen && track.Windows.Count == 0)
                    {
                        track.Open(input.FightStart); // up before the pull, never logged as applied
                    }
                    track.Close(timestamp);
                    break;
                default: // refreshes and stack changes prove it's up
                    if (!track.IsOpen && track.Windows.Count == 0)
                    {
                        track.Open(input.FightStart);
                    }
                    break;
            }
        }

        var castIds = casts.Select(cast => cast.Cast.SpellId).ToHashSet();
        var castNames = casts.Select(cast => cast.Ability).ToHashSet();
        var staticAuras = (character?.Talents ?? []).Select(aura => aura.SpellId).ToHashSet();

        return tracks
            .Select(entry =>
            {
                var (spellId, track) = entry;
                track.Close(input.FightEnd);
                var name = input.Spells.TryGetValue(spellId, out var spell) ? spell.Name : track.Name ?? $"Spell #{spellId}";
                var external = track.Source is { } source && source != input.SourceId;
                var category = Consumable(input, spellId, name) is not null ? "Consumable"
                    : external ? "External"
                    : castIds.Contains(spellId) || castNames.Contains(name) ? "Cooldown"
                    : "Proc";
                var windows = track.Windows
                    .Select(window => new TimeWindow(Math.Max(seconds(window.Start), 0), seconds(window.End)))
                    .Where(window => window.End > window.Start)
                    .ToList();
                var uptime = Math.Min(windows.Sum(window => window.End - window.Start) / duration * 100, 100);
                return (spellId, track, buff: new BuffUptime
                {
                    Ability = name,
                    SpellId = spellId,
                    Icon = spell?.Icon ?? track.Icon,
                    Category = category,
                    UptimePercent = Math.Round(uptime, 1),
                    Applications = track.Applications,
                    Windows = windows
                });
            })
            // Talents and static raid buffs sit at full uptime all fight; Character lists them instead.
            .Where(item => item.buff.Windows.Count > 0 &&
                !(staticAuras.Contains(item.spellId) && !item.track.Changed) &&
                !(item.buff.Category == "External" && item.buff.UptimePercent >= 99 && item.track.Applications <= 1))
            .Select(item => item.buff)
            .OrderBy(buff => Array.IndexOf(["Cooldown", "Proc", "Consumable", "External"], buff.Category))
            .ThenByDescending(buff => buff.UptimePercent)
            .ToList();
    }

    private sealed class BuffTrack
    {
        public List<(long Start, long End)> Windows { get; } = [];
        public long? OpenedAt { get; private set; }
        public int Applications { get; private set; }
        public int? Source { get; set; }
        public string? Name { get; set; }
        public string? Icon { get; set; }
        public bool Changed { get; set; }
        public bool IsOpen => OpenedAt.HasValue;

        public void Open(long timestamp)
        {
            if (IsOpen)
            {
                return;
            }
            OpenedAt = timestamp;
            Applications++;
        }

        public void Close(long timestamp)
        {
            if (OpenedAt is { } start)
            {
                Windows.Add((start, timestamp));
                OpenedAt = null;
            }
        }
    }

    private static List<CooldownUsage> BuildCooldowns(
        List<CompletedCast> casts, List<BuffUptime> buffs, BreakdownInput input, double duration, Func<long, double> seconds)
    {
        var shortBuffs = buffs.Where(buff => buff.UptimePercent < 90).Select(buff => buff.Ability).ToHashSet();
        var mechanics = MechanicTimes(input);

        return casts
            .Where(cast => !cast.IsAutoAttack)
            .GroupBy(cast => cast.Ability)
            .Select(group =>
            {
                var times = group.Select(cast => cast.Cast.Timestamp).ToList();
                var gaps = Gaps(times);
                var spellId = group.First().Cast.SpellId;
                var consumable = Consumable(input, spellId, group.Key);
                var shortest = gaps.Count > 0 ? gaps.Min() : (double?)null;
                var known = group.Select(cast => input.Catalog?.FindSpell(cast.Cast.SpellId)).FirstOrDefault(spell => spell is { Cooldown: > 0 });
                var movement = consumable is null && MovementSpells.IsMovement(group.Key);
                // A spell the game data gives a cooldown is a cooldown; otherwise judge by how rarely it was cast.
                var isCooldown = consumable is not null
                    || movement
                    || known is not null
                    || shortest >= CooldownGapSeconds
                    || (times.Count == 1 && shortBuffs.Contains(group.Key));
                var useSeconds = times.Select(seconds).ToList();
                return (isCooldown, usage: new CooldownUsage
                {
                    Ability = group.Key,
                    SpellId = group.First().Cast.SpellId,
                    Icon = IconFor(input, [group.First().Cast.SpellId]),
                    Category = consumable is not null ? "Consumable" : movement ? "Movement" : "Cooldown",
                    UseSeconds = useSeconds,
                    ShortestGapSeconds = shortest is { } gap ? Math.Round(gap, 1) : null,
                    CooldownSeconds = known?.Cooldown is { } length ? Math.Round(length, 1) : null,
                    // Counted only from a cooldown in the game data, never guessed from the player's gaps. Potions share
                    // one cooldown, so a count per potion would mislead (see ConsumableBreakdown); movement is used when
                    // the fight calls for it, so it is shown against the mechanics instead.
                    PossibleUses = consumable is null && !movement && known?.Cooldown is { } cooldown
                        ? Math.Max(times.Count, (int)Math.Floor(duration / cooldown) + 1)
                        : null,
                    NearbyMechanics = movement ? NearbyMechanics(useSeconds, mechanics) : []
                });
            })
            .Where(item => item.isCooldown)
            .Select(item => item.usage)
            .OrderBy(usage => Array.IndexOf(["Cooldown", "Movement", "Consumable"], usage.Category))
            .ThenBy(usage => usage.UseSeconds[0])
            .ToList();
    }

    /// <summary>
    /// When the encounter's own rule abilities (avoidable, soak) hit anyone: the raid's events when loaded, plus the
    /// player's damage taken. Seconds from the pull, with the ability's name.
    /// </summary>
    private static List<(double Seconds, string Ability)> MechanicTimes(BreakdownInput input)
    {
        var rules = EncounterRules.For(input.EncounterName);
        if (rules.Count == 0)
            return [];
        return (input.RaidEvents ?? []).Concat(input.IncomingEvents)
            .Where(item => Text(item, "type") == "damage")
            .Select(item => (Item: item, Id: Int(item, "abilityGameID")))
            .Where(hit => hit.Id is not null)
            .Select(hit => (
                Seconds: Math.Round(((Long(hit.Item, "timestamp") ?? 0) - input.FightStart) / 1000.0, 1),
                Ability: input.AbilityNames.GetValueOrDefault(hit.Id!.Value) ?? SpellName(input, hit.Id.Value)))
            .Where(hit => rules.Any(rule => GameCatalogs.SameName(rule.Ability, hit.Ability)))
            .ToList();
    }

    /// <summary>For each use, the encounter mechanics that hit within <see cref="MovementMechanicSeconds"/>: the closest hit of each.</summary>
    private static List<NearbyMechanic> NearbyMechanics(List<double> useSeconds, List<(double Seconds, string Ability)> mechanics) =>
        useSeconds
            .SelectMany(use => mechanics
                .Where(hit => Math.Abs(hit.Seconds - use) <= MovementMechanicSeconds)
                .GroupBy(hit => hit.Ability, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.MinBy(hit => Math.Abs(hit.Seconds - use)))
                .OrderBy(hit => hit.Seconds)
                .Select(hit => new NearbyMechanic(use, hit.Ability, hit.Seconds)))
            .ToList();

    private static ConsumableBreakdown BuildConsumables(
        List<CompletedCast> casts, CharacterBreakdown? character, BreakdownInput input, Func<long, double> seconds)
    {
        var prepull = new Dictionary<string, ConsumableUse>();
        foreach (var aura in PullAuras(input))
        {
            if (Consumable(input, aura.SpellId, aura.Name) is { } category)
            {
                prepull.TryAdd(aura.Name, new ConsumableUse { Ability = aura.Name, SpellId = aura.SpellId, Icon = aura.Icon, Category = category });
            }
        }
        // A buff whose first event removes or refreshes it was already up at the pull, e.g. a pre-potion.
        foreach (var first in input.BuffEvents
            .Where(buff => Int(buff, "abilityGameID") is not null)
            .GroupBy(buff => Int(buff, "abilityGameID")!.Value)
            .Select(group => group.OrderBy(buff => Long(buff, "timestamp") ?? 0).First()))
        {
            var spellId = Int(first, "abilityGameID")!.Value;
            var name = SpellName(input, spellId);
            if (Text(first, "type") != "applybuff" && Consumable(input, spellId, name) is { } category)
            {
                prepull.TryAdd(name, new ConsumableUse { Ability = name, SpellId = spellId, Icon = IconFor(input, [spellId]), Category = category });
            }
        }

        var inFight = casts
            .Where(cast => Consumable(input, cast.Cast.SpellId, cast.Ability) is not null)
            .GroupBy(cast => cast.Ability)
            .Select(group => new ConsumableUse
            {
                Ability = group.Key,
                SpellId = group.First().Cast.SpellId,
                Icon = IconFor(input, [group.First().Cast.SpellId]),
                Category = Consumable(input, group.First().Cast.SpellId, group.Key)!,
                Item = PotionItems.Name(GameEdition(input), group.First().Cast.SpellId),
                UseSeconds = group.Select(cast => seconds(cast.Cast.Timestamp)).ToList()
            })
            .OrderBy(use => use.UseSeconds[0])
            .ToList();

        var enhancements = (character?.Gear ?? [])
            .Where(item => item.TemporaryEnchant is > 0)
            .Select(item => new WeaponEnhancement(item.SlotName, item.TemporaryEnchant!.Value, item.TemporaryEnchantName,
                WeaponEnhancementItems.For(GameEdition(input), item.TemporaryEnchant!.Value)?.Icon))
            .ToList();

        var missing = new List<string>();
        if (character is not null)
        {
            var categories = prepull.Values.Select(use => use.Category).ToHashSet();
            if (!categories.Contains("Flask") && !categories.Contains("Elixir"))
            {
                missing.Add("Flask or elixir");
            }
            if (!categories.Contains("Food"))
            {
                missing.Add("Food buff");
            }
            // Hunters fight with their ranged weapon, which takes no oil or stone.
            if (enhancements.Count == 0 && character.Gear.Any(item => item.Slot == GearSlots.MainHand) &&
                !string.Equals(input.ClassName, "Hunter", StringComparison.OrdinalIgnoreCase))
            {
                missing.Add("Weapon enhancement");
            }
        }

        // Retail potions share one 5 minute cooldown: one pre-pull plus one per full 5 minutes after the first 25 seconds.
        var retail = character is not null && GearSlots.IsRetail(character.Expansion);
        var potionsUsed = prepull.Values.Count(use => use.Category == "Potion") +
            inFight.Where(use => use.Category == "Potion").Sum(use => use.UseSeconds.Count);
        var fightSeconds = (input.FightEnd - input.FightStart) / 1000.0;

        return new ConsumableBreakdown
        {
            Prepull = prepull.Values.OrderBy(use => use.Category).ToList(),
            InFight = inFight,
            WeaponEnhancements = enhancements,
            Missing = missing,
            PotionsUsed = potionsUsed,
            PotionsPossible = retail ? 1 + (int)Math.Floor(Math.Max(fightSeconds - PotionGraceSeconds, 0) / PotionCooldownSeconds) : null
        };
    }

    private static List<ThroughputBucket> BuildThroughput(BreakdownInput input, double duration)
    {
        var count = (int)Math.Ceiling(duration / ThroughputBucketSeconds);
        var amounts = new double[count];
        foreach (var hit in input.Hits)
        {
            var index = (int)((hit.Timestamp - input.FightStart) / 1000.0 / ThroughputBucketSeconds);
            if (index >= 0 && index < count)
            {
                amounts[index] += hit.Amount;
            }
        }
        return amounts
            .Select((amount, index) =>
            {
                var start = index * ThroughputBucketSeconds;
                var width = Math.Min(ThroughputBucketSeconds, duration - start);
                return new ThroughputBucket(start, Math.Round(amount), Math.Round(amount / width, 1));
            })
            .ToList();
    }

    private static CharacterBreakdown BuildCharacter(JsonElement info, BreakdownInput input)
    {
        var expansion = Text(info, "expansion");
        var gear = ReadGear(info, input.ClassName, input.ItemSockets, input.ItemNames, GameEdition(input));
        var talents = GameData.TalentTrees.FromCombatantInfo(info);
        var talentSpecId = GameData.TalentTrees.SpecIdForTalents(GameEdition(input), talents);
        var racial = GameData.Racials.FromAbilities(input.Casts.Where(cast => cast.Type == "cast").Select(cast => cast.Ability));
        var (faction, factionSource) = racial?.Racial.Faction is { } racialFaction
            ? (racialFaction, "racial")
            : (input.LogFaction, input.LogFaction is null ? null : input.LogFactionSource);

        var auras = PullAuras(input).Where(aura => Consumable(input, aura.SpellId, aura.Name) is null).ToList();
        var counted = gear.Where(item => !GearSlots.IgnoredForItemLevel.Contains(item.Slot)).ToList();
        return new CharacterBreakdown
        {
            Expansion = expansion,
            AverageItemLevel = counted.Count > 0 ? Math.Round(counted.Average(item => item.ItemLevel), 1) : 0,
            Gear = gear,
            MissingEnchantSlots = gear.Where(item => item.MissingEnchant).Select(item => item.SlotName).ToList(),
            EmptySocketSlots = EmptySocketSlots(gear, input.ItemSockets),
            Stats = GearSlots.Stats(info),
            Talents = auras.Where(aura => aura.Source == input.SourceId).Select(aura => new AuraInfo(aura.SpellId, aura.Name, aura.Icon)).ToList(),
            RaidBuffs = auras.Where(aura => aura.Source != input.SourceId)
                .GroupBy(aura => aura.SpellId).Select(group => group.First())
                .Select(aura => new AuraInfo(aura.SpellId, aura.Name, aura.Icon)).ToList(),
            SpecId = info.TryGetProperty("specID", out var spec) && spec.TryGetInt32(out var specId) && specId > 0 ? specId : null,
            TalentTree = talents,
            TalentSpecId = talentSpecId,
            SpecName = GameData.TalentTrees.SpecName(GameEdition(input), talentSpecId) ?? LogSpecName(input),
            Race = racial?.Racial.Race,
            RaceAbility = racial?.Ability,
            RacialTraits = input.RacialTraits
                .Select(trait => trait with
                {
                    Casts = input.Casts.Count(cast => cast.Type == "cast" &&
                        (cast.SpellId == trait.SpellId || string.Equals(cast.Ability, trait.Name, StringComparison.OrdinalIgnoreCase)))
                })
                .ToList(),
            Faction = faction,
            FactionSource = factionSource
        };
    }

    /// <summary>Warcraft Logs' spec for the player, spelled as the edition's game data spells it ("BeastMastery" is "Beast Mastery").</summary>
    private static string? LogSpecName(BreakdownInput input)
    {
        if (string.IsNullOrWhiteSpace(input.LogSpecName)) return null;
        return input.Catalog?.FindSpec(input.ClassName, input.LogSpecName)?.Name
            ?? System.Text.RegularExpressions.Regex.Replace(input.LogSpecName.Trim(), "(?<=[a-z])(?=[A-Z])", " ");
    }

    /// <summary>The equipped items of a CombatantInfo event, with each slot's enchant state.</summary>
    internal static List<GearItem> ReadGear(
        JsonElement info, string? className, IReadOnlyDictionary<string, int>? sockets = null, Services.ItemNames? names = null,
        string? edition = null)
    {
        var expansion = Text(info, "expansion");
        var itemEdition = edition ?? expansion;
        var retail = GearSlots.IsRetail(expansion);
        var gear = new List<GearItem>();
        if (info.TryGetProperty("gear", out var gearNode) && gearNode.ValueKind == JsonValueKind.Array)
        {
            var slot = 0;
            foreach (var item in gearNode.EnumerateArray())
            {
                var index = slot++;
                if ((Int(item, "id") ?? 0) <= 0)
                {
                    continue;
                }
                var icon = Text(item, "icon");
                var enchantable = GearSlots.IsEnchantable(index, retail, className, icon);
                var permanent = Positive(Int(item, "permanentEnchant"));
                var temporary = Positive(Int(item, "temporaryEnchant"));
                gear.Add(new GearItem
                {
                    Slot = index,
                    SlotName = GearSlots.Name(index),
                    ItemId = Int(item, "id")!.Value,
                    Name = names?.Items.GetValueOrDefault(Int(item, "id")!.Value),
                    ItemLevel = Int(item, "itemLevel") ?? 0,
                    Quality = Int(item, "quality") ?? 0,
                    Icon = icon,
                    PermanentEnchant = permanent,
                    TemporaryEnchant = temporary,
                    PermanentEnchantName = permanent is { } p ? names?.Enchants.GetValueOrDefault(p) : null,
                    // The oil or stone's name where it is known: Wowhead names stones by their effect ("Sharpened +8").
                    TemporaryEnchantName = temporary is { } t ? WeaponEnhancementItems.For(itemEdition, t)?.Name ?? names?.Enchants.GetValueOrDefault(t) : null,
                    Gems = item.TryGetProperty("gems", out var gems) && gems.ValueKind == JsonValueKind.Array
                        ? gems.EnumerateArray().Select(gem => new GemInfo(Int(gem, "id") ?? 0, Int(gem, "itemLevel") ?? 0, Text(gem, "icon"))).ToList()
                        : [],
                    Sockets = sockets is not null && sockets.TryGetValue(ItemSocketKey.Of(item)!, out var count) ? count : null,
                    Enchantable = enchantable,
                    MissingEnchant = enchantable && permanent is null
                });
            }
        }
        return gear;
    }

    /// <summary>Slots with an empty socket, or null when sockets weren't looked up.</summary>
    internal static List<string>? EmptySocketSlots(IReadOnlyList<GearItem> gear, IReadOnlyDictionary<string, int>? sockets) =>
        sockets is null ? null : gear.Where(item => item.EmptySockets > 0).Select(item => item.SlotName).ToList();

    private sealed record PullAura(int SpellId, string Name, string? Icon, int? Source);

    private static IEnumerable<PullAura> PullAuras(BreakdownInput input)
    {
        if (input.CombatantInfo is not { } info || !info.TryGetProperty("auras", out var auras) || auras.ValueKind != JsonValueKind.Array)
        {
            yield break;
        }
        foreach (var aura in auras.EnumerateArray())
        {
            if (Int(aura, "ability") is { } spellId)
            {
                yield return new PullAura(spellId, Text(aura, "name") ?? SpellName(input, spellId), Text(aura, "icon"), Int(aura, "source"));
            }
        }
    }

    /// <summary>The consumable category: by spell id from the game data first, then by name.</summary>
    internal static string? Consumable(BreakdownInput input, int spellId, string? name) =>
        input.Catalog?.FindConsumable(spellId)?.Category ?? ConsumableClassifier.Classify(name);

    internal static string SpellName(BreakdownInput input, int spellId) =>
        input.Spells.TryGetValue(spellId, out var spell) ? spell.Name
        : input.Catalog?.FindSpell(spellId) is { Name.Length: > 0 } known ? known.Name
        : $"Spell #{spellId}";

    /// <summary>
    /// The spell's icon from the log or the catalog. Item effects such as potions come with a placeholder icon
    /// ("temp"), so the item's icon stands in for those.
    /// </summary>
    private static string? IconFor(BreakdownInput input, IEnumerable<int> spellIds) =>
        spellIds.Select(id => input.Spells.TryGetValue(id, out var spell) && spell.Icon is not null && !IsPlaceholderIcon(spell.Icon) ? spell.Icon
                : input.Catalog?.FindSpell(id) is { Icon.Length: > 0 } known ? known.Icon
                : PotionItems.Icon(GameEdition(input), id))
            .FirstOrDefault(icon => icon is not null);

    /// <summary>The game the log was recorded in: the analysis' edition, or the player's combatant info expansion.</summary>
    internal static string? GameEdition(BreakdownInput input) =>
        input.Edition ?? (input.CombatantInfo is { ValueKind: JsonValueKind.Object } info ? Text(info, "expansion") : null);

    internal static bool IsPlaceholderIcon(string icon) =>
        Path.GetFileNameWithoutExtension(icon).ToLowerInvariant() is "temp" or "classic_temp" or "inv_misc_questionmark";

    private static List<double> Gaps(IEnumerable<long> timestamps)
    {
        var ordered = timestamps.Order().ToList();
        return ordered.Skip(1).Select((timestamp, index) => (timestamp - ordered[index]) / 1000.0).ToList();
    }

    private static double? Median(List<double> values)
    {
        if (values.Count == 0)
        {
            return null;
        }
        var sorted = values.Order().ToList();
        var mid = sorted.Count / 2;
        return Math.Round(sorted.Count % 2 == 0 ? (sorted[mid - 1] + sorted[mid]) / 2 : sorted[mid], 2);
    }

    private static List<ResourceSample> Thin(List<ResourceSample> samples, int limit)
    {
        if (samples.Count <= limit)
        {
            return samples;
        }
        var step = (int)Math.Ceiling(samples.Count / (double)limit);
        return samples.Where((_, index) => index % step == 0 || index == samples.Count - 1).ToList();
    }

    private static int? Positive(int? value) => value is > 0 ? value : null;

    internal static int? Int(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;

    internal static long? Long(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? number : null;

    internal static double? Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;

    internal static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
