using System.Text.Json;
using Lorrgs.WarcraftLogs.GameData;
using Lorrgs.WarcraftLogs.Models;
using Lorrgs.WarcraftLogs.Models.Breakdown;
using Lorrgs.WarcraftLogs.Services.Breakdown;
using Microsoft.Extensions.Logging;
using WclClient = Lorrgs.WarcraftLogs.WarcraftLogsClient;

namespace Lorrgs.WarcraftLogs.Services;

public class RotationAnalysisService(
    ILogger<RotationAnalysisService> logger,
    WclClient warcraftLogsClient,
    IItemSocketService? itemSockets = null,
    IItemNameService? itemNames = null,
    ISpellTooltipService? spellTooltips = null)
{
    private readonly ILogger<RotationAnalysisService> _logger = logger;
    private readonly WclClient _warcraftLogsClient = warcraftLogsClient;

    private static readonly string ReportMetadataQuery =
            GraphQlResourceLoader.Load("Rotation.ReportMetadata.graphql");

    private static readonly string RotationEventsQuery =
            GraphQlResourceLoader.Load("Rotation.RotationEvents.graphql");

    private static readonly string RotationDamageEventsQuery =
            GraphQlResourceLoader.Load("Rotation.RotationDamageEvents.graphql");

    private static readonly string RotationHealingEventsQuery =
            GraphQlResourceLoader.Load("Rotation.RotationHealingEvents.graphql");

    private static readonly string PlayerIncomingQuery =
            GraphQlResourceLoader.Load("Rotation.PlayerIncoming.graphql");
    private static readonly string RaidCombatantInfoQuery =
            GraphQlResourceLoader.Load("Rotation.RaidCombatantInfo.graphql");
    private static readonly string RaidMechanicsQuery =
            GraphQlResourceLoader.Load("Rotation.RaidMechanics.graphql");
    private static readonly string PlayerFactionQuery =
            GraphQlResourceLoader.Load("Rotation.PlayerFaction.graphql");
    private static readonly string CharacterFactionQuery =
            GraphQlResourceLoader.Load("Rotation.CharacterFaction.graphql");
    private static readonly string RaidRolesQuery =
            GraphQlResourceLoader.Load("Rotation.RaidRoles.graphql");
    private static readonly string PlayerCombatantInfoQuery =
            GraphQlResourceLoader.Load("Rotation.PlayerCombatantInfo.graphql");

    private static readonly string PlayerBuffsQuery =
            GraphQlResourceLoader.Load("Rotation.PlayerBuffs.graphql");

    private static readonly string PlayerResourcesQuery =
            GraphQlResourceLoader.Load("Rotation.PlayerResources.graphql");

    private static readonly string RotationFightRankingsQuery =
            GraphQlResourceLoader.Load("Rotation.RotationFightRankings.graphql");

    public async Task<RotationAnalysisResult> AnalyzeAsync(
        RotationAnalysisOptions request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ReportCode))
        {
            throw new ArgumentException("ReportCode is required.");
        }
        string? notesFromRoleInference = null;

        var metadata = await _warcraftLogsClient.QueryGraphQLAsync(
            ReportMetadataQuery,
            new { code = request.ReportCode.Trim() },
            cancellationToken: cancellationToken
        );

        if (!TryGetReport(metadata, out var report))
        {
            throw new InvalidOperationException("Report not found or inaccessible.");
        }

        var selectedFight = ResolveFight(report, request.FightId);
        var selectedActor = ResolveActor(report, request.SourceId, request.PlayerName);
        var roleHint = InferRole(selectedActor.subType);
        var spellMetadata = BuildSpellMetadata(report);
        _logger.LogInformation("Retrieved rotation report report={ReportCode} title={ReportTitle} fight={FightId} name={FightName} source={SourceId} player={PlayerName}",
            report.element.TryGetProperty("code", out var code) ? code.GetString() : null,
            report.element.TryGetProperty("title", out var title) ? title.GetString() : null,
            selectedFight.id, selectedFight.name, selectedActor.id, selectedActor.name);

        var fightStart = selectedFight.startTime;
        var fightEnd = selectedFight.endTime;
        var eventLimit = Math.Clamp(request.EventLimit, 100, 10000);
        var timeline = await LoadRotationCastTimeline(
            request.ReportCode.Trim(),
            selectedActor.id,
            selectedFight.id,
            fightStart,
            fightEnd,
            eventLimit,
            cancellationToken);
        var damageTimeline = new List<RotationDamagePoint>();
        if (roleHint == "unknown")
        {
            var healingTimeline = await LoadRotationThroughputTimeline(
                request.ReportCode.Trim(),
                selectedActor.id,
                selectedFight.id,
                fightStart,
                fightEnd,
                eventLimit,
                "healer",
                cancellationToken);
            var offensiveTimeline = await LoadRotationThroughputTimeline(
                request.ReportCode.Trim(),
                selectedActor.id,
                selectedFight.id,
                fightStart,
                fightEnd,
                eventLimit,
                "dps",
                cancellationToken);
            var healingTotal = healingTimeline.Sum(point => point.Amount);
            var offensiveTotal = offensiveTimeline.Sum(point => point.Amount);
            if (healingTotal > offensiveTotal * 1.1 && healingTotal > 0)
            {
                roleHint = "healer";
                damageTimeline = healingTimeline;
                notesFromRoleInference = "Detected healer playstyle from throughput profile.";
            }
            else
            {
                roleHint = "dps";
                damageTimeline = offensiveTimeline;
                notesFromRoleInference = "Detected offensive playstyle from throughput profile.";
            }
        }
        else
        {
            damageTimeline = await LoadRotationThroughputTimeline(
                request.ReportCode.Trim(),
                selectedActor.id,
                selectedFight.id,
                fightStart,
                fightEnd,
                eventLimit,
                roleHint,
                cancellationToken);
        }

        timeline = timeline.OrderBy(point => point.Timestamp).ToList();
        foreach (var point in timeline)
        {
            if (point.SpellId is > 0 && spellMetadata.TryGetValue(point.SpellId.Value, out var metadataPoint))
            {
                point.Ability = metadataPoint.Name;
            }
        }
        // Spells with a cast bar log a begin-cast and a cast; only the cast is a use of the ability.
        var allCastEvents = timeline;
        timeline = timeline.Where(point => point.EventType != "begincast").ToList();
        var abilitySummary = BuildAbilitySummary(timeline);
        var damageSummary = BuildDamageSummary(damageTimeline, spellMetadata);
        var durationSeconds = Math.Max((fightEnd - fightStart) / 1000.0, 1);
        var castsPerMinute = timeline.Count / (durationSeconds / 60.0);
        var phases = BuildFightPhases(selectedFight.phases, durationSeconds);
        var phaseSummaries = BuildPhaseSummaries(timeline, damageTimeline, spellMetadata, phases, fightStart, fightEnd);

        var parsePercentile = request.ParsePercentile;
        if (!parsePercentile.HasValue && request.AutoResolveParsePercentile)
        {
            parsePercentile = await LoadParsePercentile(
                request.ReportCode.Trim(),
                selectedFight.id,
                selectedActor.name,
                selectedActor.className,
                roleHint,
                cancellationToken);
        }

        var (score, notes, verdict) = ScoreRotation(
            castsPerMinute,
            abilitySummary,
            parsePercentile,
            request.ItemLevel,
            roleHint
        );
        if (!string.IsNullOrWhiteSpace(notesFromRoleInference))
        {
            notes.Add(notesFromRoleInference);
        }
        notes.Add($"Observed cast cadence: {Math.Round(castsPerMinute, 2)} casts/min across {Math.Round(durationSeconds, 1)}s.");
        notes.Add($"Tracked unique cast abilities: {abilitySummary.Count}.");
        if (damageSummary.Count > 0)
        {
            var topThroughput = string.Join(", ", damageSummary.Take(3)
                .Select(row => $"{row.Ability} ({row.SharePercent}%)"));
            var throughputLabel = roleHint == "healer" ? "healing" : "damage";
            notes.Add($"Top {throughputLabel} contributors: {topThroughput}.");
        }
        if (phaseSummaries.Count > 1)
        {
            notes.Add($"Phase-aware rotation summary generated across {phaseSummaries.Count} phases.");
            var phaseMin = phaseSummaries.Min(phase => phase.CastsPerMinute);
            var phaseMax = phaseSummaries.Max(phase => phase.CastsPerMinute);
            notes.Add($"Phase cast cadence range: {phaseMin} to {phaseMax} casts/min.");
        }

        PlayerBreakdown? breakdown = null;
        if (request.IncludeBreakdown)
        {
            breakdown = await BuildBreakdown(
                request.ReportCode.Trim(), selectedActor, selectedFight.id, fightStart, fightEnd, eventLimit,
                allCastEvents, damageTimeline, spellMetadata, request.Edition, report.element, selectedFight.name, roleHint, cancellationToken);
        }

        return new RotationAnalysisResult
        {
            ReportCode = request.ReportCode.Trim(),
            FightId = selectedFight.id,
            FightName = selectedFight.name,
            PlayerName = selectedActor.name,
            SourceId = selectedActor.id,
            SpecHint = selectedActor.subType,
            RoleHint = roleHint,
            GameExpansionHint = TryGetNestedString(report.element, "zone", "name"),
            ParsePercentile = parsePercentile,
            ItemLevel = request.ItemLevel,
            FightDurationSeconds = durationSeconds,
            CastsPerMinute = Math.Round(castsPerMinute, 2),
            Verdict = verdict,
            Score = score,
            Notes = notes,
            AbilitySummary = abilitySummary,
            DamageSummary = damageSummary,
            RotationTimeline = timeline.Take(200).ToList(),
            Phases = phases,
            PhaseSummaries = phaseSummaries,
            SpellMetadata = spellMetadata.Values.OrderBy(spell => spell.SpellId).ToList(),
            Breakdown = breakdown
        };
    }

    private static (int score, List<string> notes, string verdict) ScoreRotation(
        double castsPerMinute,
        List<RotationAbilitySummary> abilitySummary,
        int? parsePercentile,
        int? itemLevel,
        string roleHint)
    {
        var score = 40;
        var notes = new List<string>();

        if (castsPerMinute >= 25)
        {
            score += 20;
            notes.Add("Cast cadence cleared the high-activity threshold (>=25 casts/min).");
        }
        else if (castsPerMinute >= 18)
        {
            score += 10;
            notes.Add("Cast cadence cleared the baseline activity threshold (>=18 casts/min).");
        }
        else
        {
            notes.Add("Cast cadence was below the baseline activity threshold (18 casts/min).");
        }

        var distinctAbilities = abilitySummary.Count;
        if (distinctAbilities >= 8)
        {
            score += 10;
            notes.Add("Ability diversity bonus applied (>=8 distinct casts).");
        }
        else if (distinctAbilities <= 3)
        {
            notes.Add("Ability diversity penalty warning (<=3 distinct casts).");
        }

        if (parsePercentile.HasValue)
        {
            if (parsePercentile.Value >= 85)
            {
                score += 20;
                notes.Add($"Parse percentile bonus applied ({parsePercentile.Value}th percentile).");
            }
            else if (parsePercentile.Value >= 60)
            {
                score += 10;
                notes.Add($"Parse percentile baseline bonus applied ({parsePercentile.Value}th percentile).");
            }
            else
            {
                notes.Add($"Parse percentile below baseline ({parsePercentile.Value}th percentile).");
            }
        }
        else
        {
            score = Math.Min(score, 65);
            notes.Add("No parse percentile supplied; score is heuristic-only and capped.");
        }

        if (itemLevel.HasValue)
        {
            if (itemLevel.Value < 500 && (parsePercentile ?? 0) >= 70)
            {
                score += 8;
                notes.Add("Low-ilvl efficiency bonus applied (ilvl < 500 with >=70 parse).");
            }
            else if (itemLevel.Value >= 520 && (parsePercentile ?? 0) < 50)
            {
                notes.Add("High-ilvl underperformance warning triggered (ilvl >= 520 with <50 parse).");
            }
        }

        score = Math.Clamp(score, 0, 100);
        var verdict = parsePercentile.HasValue
            ? score >= 70 ? "optimal" : "needs_improvement"
            : "needs_context";
        return (score, notes, verdict);
    }

    private static string InferRole(string specHint)
    {
        var spec = specHint?.ToLowerInvariant() ?? string.Empty;
        if (spec.Contains("holy") || spec.Contains("restoration") || spec.Contains("discipline") || spec.Contains("mistweaver") || spec.Contains("preservation"))
        {
            return "healer";
        }

        if (spec.Contains("protection") || spec.Contains("blood") || spec.Contains("guardian") || spec.Contains("vengeance") || spec.Contains("brewmaster"))
        {
            return "tank";
        }

        if (spec is "warrior" or "paladin" or "hunter" or "rogue" or "priest" or "death knight" or "shaman" or "mage" or "warlock" or "monk" or "druid" or "demon hunter" or "evoker")
        {
            return "unknown";
        }

        return "dps";
    }

    private static string? TryGetNestedString(JsonElement element, string parent, string child)
    {
        if (!element.TryGetProperty(parent, out var parentElement))
        {
            return null;
        }

        if (!parentElement.TryGetProperty(child, out var childElement))
        {
            return null;
        }

        return childElement.GetString();
    }

    private static List<RotationAbilitySummary> BuildAbilitySummary(List<RotationEventPoint> timeline)
    {
        var total = Math.Max(timeline.Count, 1);
        var grouped = timeline
            .GroupBy(point => (point.Ability, point.SpellId))
            .Select(group =>
            {
                var ordered = group.OrderBy(point => point.Timestamp).ToList();
                var intervals = new List<double>();

                for (var i = 1; i < ordered.Count; i++)
                {
                    intervals.Add((ordered[i].Timestamp - ordered[i - 1].Timestamp) / 1000.0);
                }

                intervals.Sort();
                double? median = null;

                if (intervals.Count > 0)
                {
                    var mid = intervals.Count / 2;
                    median = intervals.Count % 2 == 0
                        ? (intervals[mid - 1] + intervals[mid]) / 2.0
                        : intervals[mid];
                }

                return new RotationAbilitySummary
                {
                    Ability = group.Key.Ability,
                    SpellId = group.Key.SpellId,
                    CastCount = group.Count(),
                    SharePercent = Math.Round((group.Count() * 100.0) / total, 2),
                    MedianIntervalSeconds = median
                };
            })
            .OrderByDescending(summary => summary.CastCount)
            .Take(20)
            .ToList();

        return grouped;
    }

    private async Task<List<RotationEventPoint>> LoadRotationCastTimeline(
        string reportCode,
        int sourceId,
        int fightId,
        long fightStart,
        long fightEnd,
        int eventLimit,
        CancellationToken cancellationToken)
    {
        var timeline = new List<RotationEventPoint>();
        var pageStart = fightStart;

        while (pageStart < fightEnd && timeline.Count < eventLimit)
        {
            var pagePayload = await _warcraftLogsClient.QueryGraphQLAsync(
                RotationEventsQuery,
                new
                {
                    code = reportCode,
                    startTime = pageStart,
                    endTime = fightEnd,
                    sourceId,
                    fightIds = new[] { fightId },
                    limit = eventLimit
                },
                cancellationToken: cancellationToken
            );

            var page = ParseRotationEvents(pagePayload);
            if (page.Events.Count == 0)
            {
                break;
            }

            timeline.AddRange(page.Events);

            if (!page.NextPageTimestamp.HasValue || page.NextPageTimestamp.Value <= pageStart)
            {
                break;
            }

            pageStart = (long)Math.Ceiling(page.NextPageTimestamp.Value);
        }

        return timeline;
    }

    private async Task<List<RotationDamagePoint>> LoadRotationThroughputTimeline(
        string reportCode,
        int sourceId,
        int fightId,
        long fightStart,
        long fightEnd,
        int eventLimit,
        string roleHint,
        CancellationToken cancellationToken)
    {
        var timeline = new List<RotationDamagePoint>();
        var pageStart = fightStart;
        var query = roleHint == "healer" ? RotationHealingEventsQuery : RotationDamageEventsQuery;

        while (pageStart < fightEnd && timeline.Count < eventLimit)
        {
            var pagePayload = await _warcraftLogsClient.QueryGraphQLAsync(
                query,
                new
                {
                    code = reportCode,
                    startTime = pageStart,
                    endTime = fightEnd,
                    sourceId,
                    fightIds = new[] { fightId },
                    limit = eventLimit
                },
                cancellationToken: cancellationToken
            );

            var page = ParseRotationDamageEvents(pagePayload);
            if (page.Events.Count == 0)
            {
                break;
            }

            timeline.AddRange(page.Events);

            if (!page.NextPageTimestamp.HasValue || page.NextPageTimestamp.Value <= pageStart)
            {
                break;
            }

            pageStart = (long)Math.Ceiling(page.NextPageTimestamp.Value);
        }

        return timeline;
    }

    private static IReadOnlyDictionary<int, RotationSpellMetadata> BuildSpellMetadata(JsonReport report)
    {
        if (!report.element.TryGetProperty("masterData", out var masterData) ||
            !masterData.TryGetProperty("abilities", out var abilities) ||
            abilities.ValueKind != JsonValueKind.Array)
        {
            return new Dictionary<int, RotationSpellMetadata>();
        }

        return abilities.EnumerateArray()
            .Where(item =>
                item.TryGetProperty("gameID", out var gameIdNode) &&
                gameIdNode.ValueKind == JsonValueKind.Number &&
                gameIdNode.TryGetInt32(out var gameId) &&
                gameId > 0)
            .Select(item =>
            {
                var spellId = item.GetProperty("gameID").GetInt32();
                var name = item.TryGetProperty("name", out var nameNode) ? nameNode.GetString() : null;
                var icon = item.TryGetProperty("icon", out var iconNode) ? iconNode.GetString() : null;
                return new RotationSpellMetadata
                {
                    SpellId = spellId,
                    Name = string.IsNullOrWhiteSpace(name) ? $"Spell {spellId}" : name.Trim(),
                    Icon = string.IsNullOrWhiteSpace(icon) ? null : icon.Trim()
                };
            })
            .GroupBy(spell => spell.SpellId)
            .Select(group => group.First())
            .ToDictionary(spell => spell.SpellId);
    }

    private static List<RotationDamageSummary> BuildDamageSummary(
        List<RotationDamagePoint> timeline,
        IReadOnlyDictionary<int, RotationSpellMetadata> spellMetadata)
    {
        var totalDamage = Math.Max(timeline.Sum(point => point.Amount), 1);
        return timeline
            .GroupBy(point => point.SpellId)
            .Select(group => new RotationDamageSummary
            {
                Ability = spellMetadata.TryGetValue(group.Key, out var metadata)
                    ? metadata.Name
                    : group.Select(point => point.Ability).FirstOrDefault() ?? $"Spell:{group.Key}",
                SpellId = group.Key,
                TotalDamage = Math.Round(group.Sum(point => point.Amount), 2),
                HitCount = group.Count(),
                SharePercent = Math.Round(group.Sum(point => point.Amount) * 100.0 / totalDamage, 2)
            })
            .OrderByDescending(summary => summary.TotalDamage)
            .Take(20)
            .ToList();
    }

    private static List<TimelinePhase> BuildFightPhases(IReadOnlyList<TimelinePhase> phases, double durationSeconds)
    {
        var durationMs = Math.Max(durationSeconds * 1000.0, 1);
        var normalized = phases
            .Where(phase => !phase.IsIntermission && phase.Timestamp >= 0 && phase.Timestamp <= durationMs)
            .OrderBy(phase => phase.Timestamp)
            .Select(phase => new TimelinePhase(
                phase.NotePhaseId ?? checked((int)Math.Round(phase.Id)),
                phase.Timestamp,
                false,
                phase.NotePhaseId))
            .GroupBy(phase => Math.Round(phase.Timestamp, 3))
            .Select(group => group.First())
            .ToList();

        if (normalized.Count == 0 || normalized[0].Timestamp > 0)
        {
            normalized.Insert(0, new TimelinePhase(1, 0));
        }

        return normalized;
    }

    private static List<RotationPhaseSummary> BuildPhaseSummaries(
        List<RotationEventPoint> timeline,
        List<RotationDamagePoint> damageTimeline,
        IReadOnlyDictionary<int, RotationSpellMetadata> spellMetadata,
        IReadOnlyList<TimelinePhase> phases,
        long fightStart,
        long fightEnd)
    {
        var durationMs = Math.Max(fightEnd - fightStart, 1);
        var summaries = new List<RotationPhaseSummary>();

        for (var index = 0; index < phases.Count; index++)
        {
            var phase = phases[index];
            var phaseStart = Math.Clamp(phase.Timestamp, 0, durationMs);
            var phaseEnd = index + 1 < phases.Count
                ? Math.Clamp(phases[index + 1].Timestamp, phaseStart, durationMs)
                : durationMs;

            if (phaseEnd <= phaseStart)
            {
                continue;
            }

            var phaseEvents = timeline
                .Where(point =>
                {
                    var relative = point.Timestamp - fightStart;
                    return relative >= phaseStart && relative < phaseEnd;
                })
                .ToList();
            var durationSeconds = Math.Max((phaseEnd - phaseStart) / 1000.0, 1);
            var abilitySummary = BuildAbilitySummary(phaseEvents).Take(5).ToList();
            var phaseDamageEvents = damageTimeline
                .Where(point =>
                {
                    var relative = point.Timestamp - fightStart;
                    return relative >= phaseStart && relative < phaseEnd;
                })
                .ToList();
            var phaseDamageSummary = BuildDamageSummary(phaseDamageEvents, spellMetadata).Take(5).ToList();
            summaries.Add(new RotationPhaseSummary
            {
                PhaseId = checked((int)Math.Round(phase.Id)),
                StartSeconds = Math.Round(phaseStart / 1000.0, 1),
                EndSeconds = Math.Round(phaseEnd / 1000.0, 1),
                DurationSeconds = Math.Round(durationSeconds, 1),
                CastCount = phaseEvents.Count,
                CastsPerMinute = Math.Round(phaseEvents.Count / (durationSeconds / 60.0), 2),
                TotalDamage = Math.Round(phaseDamageEvents.Sum(point => point.Amount), 2),
                RotationPattern = BuildRotationPattern(phaseEvents, spellMetadata),
                TopAbilities = abilitySummary,
                CooldownSpellIds = DetectCooldownSpellIds(abilitySummary),
                TopDamageAbilities = phaseDamageSummary
            });
        }

        return summaries;
    }

    private static string BuildRotationPattern(
        List<RotationEventPoint> phaseEvents,
        IReadOnlyDictionary<int, RotationSpellMetadata> spellMetadata)
    {
        if (phaseEvents.Count == 0)
        {
            return "No casts recorded in this phase.";
        }

        var ordered = phaseEvents.OrderBy(point => point.Timestamp).ToList();
        var intervals = new List<double>();
        for (var i = 1; i < ordered.Count; i++)
        {
            intervals.Add((ordered[i].Timestamp - ordered[i - 1].Timestamp) / 1000.0);
        }

        var medianInterval = intervals.Count > 0 ? Median(intervals) : 0;
        var waitThreshold = Math.Max(2.5, medianInterval * 1.8);
        var steps = new List<string>();
        string? previousStep = null;
        long? previousTimestamp = null;

        foreach (var point in ordered.Take(18))
        {
            if (previousTimestamp.HasValue)
            {
                var gapSeconds = (point.Timestamp - previousTimestamp.Value) / 1000.0;
                if (gapSeconds >= waitThreshold)
                {
                    steps.Add("wait");
                    previousStep = "wait";
                }
            }

            var label = DescribeSpell(point, spellMetadata);
            if (string.Equals(previousStep, label, StringComparison.Ordinal))
            {
                previousTimestamp = point.Timestamp;
                continue;
            }

            steps.Add(label);
            previousStep = label;
            previousTimestamp = point.Timestamp;
        }

        if (steps.Count == 0)
        {
            return "No cast sequence detected.";
        }

        var sequence = string.Join(" → ", steps);
        if (ordered.Count > 18)
        {
            sequence += " → …";
        }

        return sequence;
    }

    private static double Median(List<double> values)
    {
        values.Sort();
        var middle = values.Count / 2;
        return values.Count % 2 == 0
            ? (values[middle - 1] + values[middle]) / 2.0
            : values[middle];
    }

    private static string DescribeSpell(
        RotationEventPoint point,
        IReadOnlyDictionary<int, RotationSpellMetadata> spellMetadata)
    {
        if (point.SpellId is > 0 && spellMetadata.TryGetValue(point.SpellId.Value, out var metadata))
        {
            return metadata.Name;
        }

        if (point.SpellId is > 0)
        {
            return $"spell #{point.SpellId.Value}";
        }

        if (string.IsNullOrWhiteSpace(point.Ability))
        {
            return "unknown";
        }

        return point.Ability.StartsWith("Spell:", StringComparison.OrdinalIgnoreCase)
            ? point.Ability.Replace(":", " #", StringComparison.OrdinalIgnoreCase)
            : point.Ability;
    }

    private static List<int> DetectCooldownSpellIds(List<RotationAbilitySummary> abilitySummary)
    {
        return abilitySummary
            .Where(summary =>
                summary.SpellId is > 0 &&
                (summary.CastCount <= 3 || summary.MedianIntervalSeconds is >= 25))
            .Select(summary => summary.SpellId!.Value)
            .Distinct()
            .ToList();
    }

    private static RotationEventPage ParseRotationEvents(JsonElement eventsPayload)
    {
        var timeline = new List<RotationEventPoint>();
        double? nextPageTimestamp = null;

        if (!eventsPayload.TryGetProperty("reportData", out var reportData) ||
            !reportData.TryGetProperty("report", out var report) ||
            !report.TryGetProperty("events", out var eventsNode) ||
            !eventsNode.TryGetProperty("data", out var eventsData) ||
            eventsData.ValueKind != JsonValueKind.Array)
        {
            return new RotationEventPage(timeline, nextPageTimestamp);
        }

        if (eventsNode.TryGetProperty("nextPageTimestamp", out var nextPageNode) &&
            nextPageNode.ValueKind == JsonValueKind.Number &&
            nextPageNode.TryGetDouble(out var nextPageValue))
        {
            nextPageTimestamp = nextPageValue;
        }

        foreach (var item in eventsData.EnumerateArray())
        {
            if (!item.TryGetProperty("abilityGameID", out var abilityIdNode) ||
                abilityIdNode.ValueKind != JsonValueKind.Number ||
                !abilityIdNode.TryGetInt32(out var abilityId) ||
                !item.TryGetProperty("timestamp", out var timestampElement))
            {
                continue;
            }

            string ability;
            if (item.TryGetProperty("ability", out var abilityNode) && abilityNode.TryGetProperty("name", out var abilityName))
            {
                ability = abilityName.GetString() ?? "Unknown";
            }
            else
            {
                ability = $"Spell:{abilityId}";
            }

            timeline.Add(new RotationEventPoint
            {
                Timestamp = timestampElement.GetInt64(),
                Ability = ability,
                SpellId = abilityId,
                EventType = item.TryGetProperty("type", out var typeNode) ? typeNode.GetString() : "cast",
                Resources = ParseClassResources(item),
                TargetId = item.TryGetProperty("targetID", out var targetNode) && targetNode.ValueKind == JsonValueKind.Number && targetNode.TryGetInt32(out var target) && target > 0 ? target : null
            });
        }

        return new RotationEventPage(timeline, nextPageTimestamp);
    }

    private static RotationDamagePage ParseRotationDamageEvents(JsonElement eventsPayload)
    {
        var timeline = new List<RotationDamagePoint>();
        double? nextPageTimestamp = null;

        if (!eventsPayload.TryGetProperty("reportData", out var reportData) ||
            !reportData.TryGetProperty("report", out var report) ||
            !report.TryGetProperty("events", out var eventsNode) ||
            !eventsNode.TryGetProperty("data", out var eventsData) ||
            eventsData.ValueKind != JsonValueKind.Array)
        {
            return new RotationDamagePage(timeline, nextPageTimestamp);
        }

        if (eventsNode.TryGetProperty("nextPageTimestamp", out var nextPageNode) &&
            nextPageNode.ValueKind == JsonValueKind.Number &&
            nextPageNode.TryGetDouble(out var nextPageValue))
        {
            nextPageTimestamp = nextPageValue;
        }

        foreach (var item in eventsData.EnumerateArray())
        {
            if (!item.TryGetProperty("abilityGameID", out var abilityIdNode) ||
                abilityIdNode.ValueKind != JsonValueKind.Number ||
                !abilityIdNode.TryGetInt32(out var abilityId) ||
                !item.TryGetProperty("timestamp", out var timestampElement) ||
                !item.TryGetProperty("amount", out var amountNode) ||
                amountNode.ValueKind != JsonValueKind.Number)
            {
                continue;
            }

            string ability;
            if (item.TryGetProperty("ability", out var abilityNode) && abilityNode.TryGetProperty("name", out var abilityName))
            {
                ability = abilityName.GetString() ?? $"Spell:{abilityId}";
            }
            else
            {
                ability = $"Spell:{abilityId}";
            }

            timeline.Add(new RotationDamagePoint(
                timestampElement.GetInt64(),
                ability,
                abilityId,
                amountNode.GetDouble(),
                item.TryGetProperty("hitType", out var hitTypeNode) && hitTypeNode.TryGetInt32(out var hitType) ? hitType : 0));
        }

        return new RotationDamagePage(timeline, nextPageTimestamp);
    }

    private async Task<PlayerBreakdown> BuildBreakdown(
        string reportCode,
        (int id, string name, string subType, string className) actor,
        int fightId,
        long fightStart,
        long fightEnd,
        int eventLimit,
        List<RotationEventPoint> castEvents,
        List<RotationDamagePoint> hits,
        IReadOnlyDictionary<int, RotationSpellMetadata> spellMetadata,
        string? edition,
        JsonElement metadata,
        string? encounterName,
        string? role,
        CancellationToken cancellationToken)
    {
        var combatantInfo = await LoadRawEvents(PlayerCombatantInfoQuery, reportCode, actor.id, fightId, fightStart, fightEnd, 10, cancellationToken);
        var buffs = await LoadRawEvents(PlayerBuffsQuery, reportCode, actor.id, fightId, fightStart, fightEnd, eventLimit, cancellationToken);
        var resources = await LoadRawEvents(PlayerResourcesQuery, reportCode, actor.id, fightId, fightStart, fightEnd, eventLimit, cancellationToken);
        var incoming = await LoadRawEvents(PlayerIncomingQuery, reportCode, actor.id, fightId, fightStart, fightEnd, eventLimit, cancellationToken,
            IncomingFilter(actor.name));
        var raid = await LoadRaidCombatantInfo(reportCode, fightId, fightStart, fightEnd, cancellationToken);
        var info = combatantInfo.FirstOrDefault(item => item.TryGetProperty("gear", out _)) is { ValueKind: JsonValueKind.Object } found ? found : (JsonElement?)null;
        var expansion = info is { } element && element.TryGetProperty("expansion", out var expansionNode) && expansionNode.ValueKind == JsonValueKind.String
            ? expansionNode.GetString()
            : null;

        // The log knows which game it was recorded in; the page's selected edition is only a fallback, so a Forever
        // log never reads Classic data (or Wowhead's Classic items) because another edition was selected.
        var logEdition = string.IsNullOrWhiteSpace(expansion) ? edition : expansion;
        var catalog = GameCatalogs.For(expansion) ?? GameCatalogs.For(edition);
        var (tanks, abilityNames, specs) = await LoadRaidRoles(reportCode, fightId, fightStart, fightEnd, cancellationToken);
        var (faction, factionSource) = await LoadFaction(reportCode, actor.id, actor.name, cancellationToken);
        var className = string.IsNullOrWhiteSpace(actor.className) ? actor.subType : actor.className;
        var racialTraits = await LoadRacialTraits(logEdition, className, castEvents, cancellationToken);
        var raidEvents = await LoadOptional(() => LoadRawEvents(RaidMechanicsQuery, reportCode, actor.id, fightId, fightStart, fightEnd, eventLimit, cancellationToken,
            RaidMechanicsBuilder.Filter(encounterName, RaidMechanicsBuilder.ConsumableIds(abilityNames, catalog))));
        var sockets = itemSockets is null ? null : await itemSockets.SocketCountsAsync(logEdition,
            raid.Append(info ?? default).SelectMany(ItemKeys).ToHashSet(), cancellationToken);
        var names = itemNames is null || info is not { } player ? null : await itemNames.NamesAsync(logEdition, NameLookups(player), cancellationToken);

        return PlayerBreakdownBuilder.Build(new BreakdownInput
        {
            FightStart = fightStart,
            FightEnd = fightEnd,
            SourceId = actor.id,
            ClassName = string.IsNullOrWhiteSpace(actor.className) ? actor.subType : actor.className,
            Casts = castEvents
                .Where(point => point.SpellId is > 0)
                .Select(point => new BreakdownCast(point.Timestamp, point.SpellId!.Value, point.Ability, point.EventType ?? "cast", point.Resources) { TargetId = point.TargetId })
                .ToList(),
            Hits = hits.Select(hit => new BreakdownHit(
                hit.Timestamp, hit.SpellId,
                spellMetadata.TryGetValue(hit.SpellId, out var spell) ? spell.Name : hit.Ability,
                hit.Amount, hit.HitType)).ToList(),
            CombatantInfo = info,
            BuffEvents = buffs,
            ResourceEvents = resources,
            Spells = spellMetadata,
            Catalog = catalog,
            IncomingEvents = incoming,
            RaidCombatantInfo = raid,
            ItemSockets = sockets,
            ItemNames = names,
            RaidEvents = raidEvents,
            RaidTanks = tanks,
            LogSpecName = specs.GetValueOrDefault(actor.id),
            LogFaction = faction,
            LogFactionSource = factionSource,
            RacialTraits = racialTraits,
            AbilityNames = abilityNames,
            ActorNames = ActorNames(metadata),
            Players = PlayerActors(metadata),
            EncounterName = encounterName,
            Role = role,
            Edition = logEdition
        });
    }

    private async Task<List<JsonElement>?> LoadOptional(Func<Task<List<JsonElement>>> load)
    {
        try
        {
            return await load();
        }
        catch (WarcraftLogsGraphQlException)
        {
            _logger.LogWarning("Raid mechanics events could not be loaded");
            return null;
        }
    }

    /// <summary>The fight's tanks and each player's spec (from the report's player details), and the report's ability names.</summary>
    private async Task<(HashSet<int> Tanks, Dictionary<int, string> Abilities, Dictionary<int, string> Specs)> LoadRaidRoles(
        string reportCode, int fightId, long fightStart, long fightEnd, CancellationToken cancellationToken)
    {
        var tanks = new HashSet<int>();
        var abilities = new Dictionary<int, string>();
        var specs = new Dictionary<int, string>();
        try
        {
            var payload = await _warcraftLogsClient.QueryGraphQLAsync(RaidRolesQuery,
                new { code = reportCode, startTime = fightStart, endTime = fightEnd, fightIds = new[] { fightId } },
                cancellationToken: cancellationToken);
            if (!payload.TryGetProperty("reportData", out var reportData) || !reportData.TryGetProperty("report", out var report))
                return (tanks, abilities, specs);
            if (report.TryGetProperty("playerDetails", out var details) && details.ValueKind == JsonValueKind.Object &&
                details.TryGetProperty("data", out var data) && data.TryGetProperty("playerDetails", out var players) &&
                players.ValueKind == JsonValueKind.Object)
            {
                foreach (var role in players.EnumerateObject())
                {
                    if (role.Value.ValueKind != JsonValueKind.Array) continue;
                    foreach (var player in role.Value.EnumerateArray())
                    {
                        if (!player.TryGetProperty("id", out var id) || !id.TryGetInt32(out var playerId)) continue;
                        if (role.Name == "tanks") tanks.Add(playerId);
                        if (FirstSpec(player) is { } spec) specs.TryAdd(playerId, spec);
                    }
                }
            }
            if (report.TryGetProperty("masterData", out var master) && master.TryGetProperty("abilities", out var list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (var ability in list.EnumerateArray())
                    if (ability.TryGetProperty("gameID", out var id) && id.TryGetInt32(out var gameId) &&
                        ability.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String)
                        abilities.TryAdd(gameId, name.GetString()!);
            }
        }
        catch (WarcraftLogsGraphQlException)
        {
            _logger.LogWarning("Raid roles could not be loaded");
        }
        return (tanks, abilities, specs);
    }

    /// <summary>
    /// The player's faction: their character's on Warcraft Logs (found by name, the server the log gives them and the
    /// guild's region), else the faction of the guild that logged the report. Source is "character" or "guild".
    /// Optional: a failed lookup leaves the faction unknown.
    /// </summary>
    private async Task<(string? Faction, string? Source)> LoadFaction(
        string reportCode, int actorId, string actorName, CancellationToken cancellationToken)
    {
        string? guildFaction = null;
        try
        {
            var payload = await _warcraftLogsClient.QueryGraphQLAsync(PlayerFactionQuery, new { code = reportCode },
                cancellationToken: cancellationToken);
            if (!payload.TryGetProperty("reportData", out var reportData) || !reportData.TryGetProperty("report", out var report) ||
                report.ValueKind != JsonValueKind.Object)
                return (null, null);
            var guild = report.TryGetProperty("guild", out var guildNode) && guildNode.ValueKind == JsonValueKind.Object ? guildNode : default;
            guildFaction = guild.ValueKind == JsonValueKind.Object && guild.TryGetProperty("faction", out var factionNode) &&
                factionNode.ValueKind == JsonValueKind.Object && factionNode.TryGetProperty("name", out var factionName) &&
                factionName.ValueKind == JsonValueKind.String
                ? Racials.FactionName(factionName.GetString())
                : null;
            var region = guild.ValueKind == JsonValueKind.Object && guild.TryGetProperty("server", out var server) &&
                server.ValueKind == JsonValueKind.Object && server.TryGetProperty("region", out var regionNode) &&
                regionNode.ValueKind == JsonValueKind.Object && regionNode.TryGetProperty("slug", out var slug) &&
                slug.ValueKind == JsonValueKind.String
                ? slug.GetString()
                : null;
            var serverName = report.TryGetProperty("masterData", out var master) && master.ValueKind == JsonValueKind.Object &&
                master.TryGetProperty("actors", out var actors) && actors.ValueKind == JsonValueKind.Array
                ? actors.EnumerateArray()
                    .Where(entry => entry.TryGetProperty("id", out var id) && id.TryGetInt32(out var value) && value == actorId)
                    .Select(entry => entry.TryGetProperty("server", out var name) && name.ValueKind == JsonValueKind.String ? name.GetString() : null)
                    .FirstOrDefault()
                : null;
            if (!string.IsNullOrWhiteSpace(region) && ServerSlug(serverName) is { } serverSlug)
            {
                var character = await _warcraftLogsClient.QueryGraphQLAsync(CharacterFactionQuery,
                    new { name = actorName, serverSlug, serverRegion = region },
                    cancellationToken: cancellationToken);
                if (character.TryGetProperty("characterData", out var data) && data.ValueKind == JsonValueKind.Object &&
                    data.TryGetProperty("character", out var found) && found.ValueKind == JsonValueKind.Object &&
                    found.TryGetProperty("faction", out var faction) && faction.ValueKind == JsonValueKind.Object &&
                    faction.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String &&
                    Racials.FactionName(name.GetString()) is { } characterFaction)
                    return (characterFaction, "character");
            }
        }
        catch (WarcraftLogsGraphQlException)
        {
            _logger.LogWarning("The player's faction could not be loaded");
        }
        return guildFaction is null ? (null, null) : (guildFaction, "guild");
    }

    /// <summary>Warcraft Logs' slug for a server name: "Mal'Ganis" is "malganis", "Burning Blade" is "burning-blade".</summary>
    internal static string? ServerSlug(string? server)
    {
        var words = new string((server ?? "").ToLowerInvariant().Where(c => c != '\'' && c != '\u2019').Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length == 0 ? null : string.Join('-', words);
    }

    /// <summary>
    /// The player's racial traits, when a racial they cast tells their race: the race's list in the edition, or else the
    /// racials they cast, each with Wowhead's name, icon and description (left out when the tooltip can't be read).
    /// </summary>
    private async Task<IReadOnlyList<RacialTraitInfo>> LoadRacialTraits(
        string? edition, string? className, IReadOnlyList<RotationEventPoint> casts, CancellationToken cancellationToken)
    {
        var playerCasts = casts.Where(cast => cast.EventType is null or "cast").ToList();
        if (Racials.FromAbilities(playerCasts.Select(cast => cast.Ability)) is not { } racial) return [];
        var traits = RacialTraits.For(edition, racial.Racial.Race, className);
        var ids = traits.Count > 0
            ? traits.Select(trait => trait.SpellId).ToList()
            : playerCasts.Where(cast => Racials.ForAbility(cast.Ability) is not null && cast.SpellId is > 0)
                .Select(cast => cast.SpellId!.Value).Distinct().ToList();
        if (ids.Count == 0) return [];
        IReadOnlyDictionary<int, SpellTooltip> tooltips = new Dictionary<int, SpellTooltip>();
        if (spellTooltips is not null)
        {
            try
            {
                tooltips = await spellTooltips.TooltipsAsync(edition, ids, cancellationToken);
            }
            catch (HttpRequestException)
            {
                _logger.LogWarning("Racial trait tooltips could not be loaded");
            }
        }
        return ids.Select(id => tooltips.TryGetValue(id, out var spell)
                ? new RacialTraitInfo(id, spell.Name, spell.Icon, spell.Description, spell.Cooldown)
                : new RacialTraitInfo(id, traits.FirstOrDefault(trait => trait.SpellId == id)?.Name
                    ?? playerCasts.First(cast => cast.SpellId == id).Ability, null, null, null))
            .ToList();
    }

    /// <summary>A player details entry's first spec: specs are listed as names or as objects with a <c>spec</c>.</summary>
    internal static string? FirstSpec(JsonElement player)
    {
        if (!player.TryGetProperty("specs", out var specs) || specs.ValueKind != JsonValueKind.Array) return null;
        foreach (var spec in specs.EnumerateArray())
        {
            var name = spec.ValueKind == JsonValueKind.String ? spec.GetString()
                : spec.ValueKind == JsonValueKind.Object && spec.TryGetProperty("spec", out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()
                : null;
            if (!string.IsNullOrWhiteSpace(name)) return name;
        }
        return null;
    }

    /// <summary>Each of the player's items with its permanent enchant, plus the weapons again with their temporary one.</summary>
    private static List<ItemNameLookup> NameLookups(JsonElement info) =>
        info.TryGetProperty("gear", out var gear) && gear.ValueKind == JsonValueKind.Array
            ? gear.EnumerateArray()
                .Select(item => (Id: PositiveInt(item, "id"), Permanent: PositiveInt(item, "permanentEnchant"), Temporary: PositiveInt(item, "temporaryEnchant")))
                .Where(item => item.Id is not null)
                .SelectMany(item => item.Temporary is null
                    ? [new ItemNameLookup(item.Id!.Value, item.Permanent)]
                    : new[] { new ItemNameLookup(item.Id!.Value, item.Permanent), new ItemNameLookup(item.Id!.Value, item.Temporary) })
                .ToList()
            : [];

    private static int? PositiveInt(JsonElement element, string name) =>
        element.TryGetProperty(name, out var node) && node.ValueKind == JsonValueKind.Number && node.TryGetInt32(out var value) && value > 0 ? value : null;

    private static IEnumerable<string> ItemKeys(JsonElement info) =>
        info.ValueKind == JsonValueKind.Object && info.TryGetProperty("gear", out var gear) && gear.ValueKind == JsonValueKind.Array
            ? gear.EnumerateArray().Select(ItemSocketKey.Of).OfType<string>()
            : [];

    /// <summary>Every raid member's CombatantInfo for the fight, for the raid audit; empty when it can't be loaded.</summary>
    private async Task<List<JsonElement>> LoadRaidCombatantInfo(
        string reportCode, int fightId, long fightStart, long fightEnd, CancellationToken cancellationToken)
    {
        try
        {
            var payload = await _warcraftLogsClient.QueryGraphQLAsync(RaidCombatantInfoQuery,
                new { code = reportCode, startTime = fightStart, endTime = fightEnd, fightIds = new[] { fightId } },
                cancellationToken: cancellationToken);
            return payload.TryGetProperty("reportData", out var reportData) && reportData.TryGetProperty("report", out var report) &&
                report.TryGetProperty("events", out var events) && events.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array
                ? data.EnumerateArray().Select(item => item.Clone()).ToList()
                : [];
        }
        catch (WarcraftLogsGraphQlException)
        {
            _logger.LogWarning("Raid combatant info could not be loaded");
            return [];
        }
    }

    /// <summary>
    /// Damage, heals and deaths on the player. Warcraft Logs ignores targetID and target.id for all-event queries,
    /// so the player is matched by name.
    /// </summary>
    internal static string IncomingFilter(string playerName)
    {
        var escaped = playerName.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal);
        return $"target.name = '{escaped}' and type in ('damage', 'heal', 'death')";
    }

    /// <summary>Names of the report's players, NPCs and pets by actor id.</summary>
    internal static Dictionary<int, string> ActorNames(JsonElement metadata)
    {
        var names = new Dictionary<int, string>();
        if (!metadata.TryGetProperty("masterData", out var master) || master.ValueKind != JsonValueKind.Object) return names;
        foreach (var list in new[] { "actors", "npcs", "pets" })
        {
            if (!master.TryGetProperty(list, out var actors) || actors.ValueKind != JsonValueKind.Array) continue;
            foreach (var actor in actors.EnumerateArray())
            {
                if (actor.TryGetProperty("id", out var id) && id.TryGetInt32(out var actorId) &&
                    actor.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String)
                    names.TryAdd(actorId, name.GetString()!);
            }
        }
        return names;
    }

    /// <summary>The report's players by actor id, with their class.</summary>
    internal static Dictionary<int, (string Name, string? ClassName)> PlayerActors(JsonElement metadata)
    {
        var players = new Dictionary<int, (string Name, string? ClassName)>();
        if (!metadata.TryGetProperty("masterData", out var master) || !master.TryGetProperty("actors", out var actors) ||
            actors.ValueKind != JsonValueKind.Array) return players;
        foreach (var actor in actors.EnumerateArray())
        {
            if (actor.TryGetProperty("id", out var id) && id.TryGetInt32(out var actorId) &&
                actor.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String)
                players.TryAdd(actorId, (name.GetString()!, actor.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String ? type.GetString() : null));
        }
        return players;
    }

    /// <summary>Loads every page of one kind of event for the player, kept as raw JSON.</summary>
    private async Task<List<JsonElement>> LoadRawEvents(
        string query, string reportCode, int sourceId, int fightId, long fightStart, long fightEnd, int limit, CancellationToken cancellationToken,
        string? filter = null)
    {
        var events = new List<JsonElement>();
        var pageStart = fightStart;
        while (pageStart < fightEnd)
        {
            var payload = await _warcraftLogsClient.QueryGraphQLAsync(
                query,
                filter is null
                    ? new { code = reportCode, startTime = pageStart, endTime = fightEnd, sourceId, fightIds = new[] { fightId }, limit }
                    : (object)new { code = reportCode, startTime = pageStart, endTime = fightEnd, fightIds = new[] { fightId }, limit, filter },
                cancellationToken: cancellationToken);
            if (!payload.TryGetProperty("reportData", out var reportData) ||
                !reportData.TryGetProperty("report", out var report) ||
                !report.TryGetProperty("events", out var eventsNode) ||
                !eventsNode.TryGetProperty("data", out var data) ||
                data.ValueKind != JsonValueKind.Array)
            {
                break;
            }
            events.AddRange(data.EnumerateArray().Select(item => item.Clone()));
            if (!eventsNode.TryGetProperty("nextPageTimestamp", out var next) ||
                next.ValueKind != JsonValueKind.Number ||
                next.GetDouble() <= pageStart)
            {
                break;
            }
            pageStart = (long)Math.Ceiling(next.GetDouble());
        }
        return events;
    }

    private static List<ClassResource> ParseClassResources(JsonElement item)
    {
        if (!item.TryGetProperty("classResources", out var resources) || resources.ValueKind != JsonValueKind.Array)
        {
            return [];
        }
        return resources.EnumerateArray()
            .Where(resource => resource.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.Number)
            .Select(resource => new ClassResource(
                resource.GetProperty("type").GetInt32(),
                PlayerBreakdownBuilder.Number(resource, "amount") ?? 0,
                PlayerBreakdownBuilder.Number(resource, "max") ?? 0,
                PlayerBreakdownBuilder.Number(resource, "cost") ?? 0))
            .ToList();
    }

    private async Task<int?> LoadParsePercentile(
        string reportCode,
        int fightId,
        string actorName,
        string actorClass,
        string roleHint,
        CancellationToken cancellationToken)
    {
        var rankingsPayload = await _warcraftLogsClient.QueryGraphQLAsync(
            RotationFightRankingsQuery,
            new
            {
                code = reportCode,
                fightIds = new[] { fightId }
            },
            cancellationToken: cancellationToken
        );

        if (!rankingsPayload.TryGetProperty("reportData", out var reportData) ||
            !reportData.TryGetProperty("report", out var reportElement))
        {
            return null;
        }

        var rankingFields = roleHint switch
        {
            "healer" => new[] { "healingRankings", "damageRankings" },
            "tank" => new[] { "damageRankings", "healingRankings" },
            _ => new[] { "damageRankings", "healingRankings" }
        };

        var roleOrder = roleHint switch
        {
            "healer" => new[] { "healers", "dps", "tanks" },
            "tank" => new[] { "tanks", "dps", "healers" },
            _ => new[] { "dps", "tanks", "healers" }
        };

        var matches = new List<double>();
        foreach (var rankingField in rankingFields)
        {
            if (!reportElement.TryGetProperty(rankingField, out var rankingsElement) ||
                rankingsElement.ValueKind != JsonValueKind.Object ||
                !rankingsElement.TryGetProperty("data", out var dataElement) ||
                dataElement.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var fightElement in dataElement.EnumerateArray())
            {
                if (!fightElement.TryGetProperty("fightID", out var fightIdNode) ||
                    fightIdNode.ValueKind != JsonValueKind.Number ||
                    fightIdNode.GetInt32() != fightId ||
                    !fightElement.TryGetProperty("roles", out var rolesElement))
                {
                    continue;
                }

                foreach (var role in roleOrder)
                {
                    if (!rolesElement.TryGetProperty(role, out var roleElement) ||
                        !roleElement.TryGetProperty("characters", out var charactersElement) ||
                        charactersElement.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    foreach (var character in charactersElement.EnumerateArray())
                    {
                        if (!character.TryGetProperty("name", out var nameElement) ||
                            !string.Equals(nameElement.GetString(), actorName, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        var classMatches = !character.TryGetProperty("class", out var classElement) ||
                            string.IsNullOrWhiteSpace(actorClass) ||
                            string.Equals(actorClass, "Player", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(classElement.GetString(), actorClass, StringComparison.OrdinalIgnoreCase);
                        if (!classMatches)
                        {
                            continue;
                        }

                        if (character.TryGetProperty("rankPercent", out var rankPercentElement) &&
                            rankPercentElement.ValueKind == JsonValueKind.Number &&
                            rankPercentElement.TryGetDouble(out var value) &&
                            value is >= 0 and <= 100)
                        {
                            matches.Add(value);
                        }
                    }
                }
            }
        }

        if (matches.Count == 0)
        {
            _logger.LogInformation(
                "No parse percentile match found report={ReportCode} fight={FightId} actor={ActorName} class={ActorClass} role={RoleHint}",
                SanitizeForLog(reportCode),
                fightId,
                SanitizeForLog(actorName),
                SanitizeForLog(actorClass),
                SanitizeForLog(roleHint));
            return null;
        }

        var parse = (int)Math.Round(matches.Max(), MidpointRounding.AwayFromZero);
        _logger.LogInformation(
            "Resolved parse percentile report={ReportCode} fight={FightId} actor={ActorName} role={RoleHint} percentile={ParsePercentile}",
            SanitizeForLog(reportCode),
            fightId,
            SanitizeForLog(actorName),
            SanitizeForLog(roleHint),
            parse);
        return parse;
    }

    /// <summary>A player actor's class: its subType ("Hunter"), or its type where that names the class instead of "Player".</summary>
    internal static string ActorClass(JsonElement actor)
    {
        static string? Text(JsonElement element, string name) =>
            element.TryGetProperty(name, out var node) && node.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(node.GetString()) ? node.GetString()!.Trim() : null;
        var type = Text(actor, "type");
        var isKind = type is null || type.Equals("Player", StringComparison.OrdinalIgnoreCase) || type.Equals("NPC", StringComparison.OrdinalIgnoreCase) || type.Equals("Pet", StringComparison.OrdinalIgnoreCase);
        return (isKind ? Text(actor, "subType") : type) ?? string.Empty;
    }

    private static (int id, string name, string subType, string className) ResolveActor(JsonReport report, int? sourceId, string? playerName)
    {
        if (!report.element.TryGetProperty("masterData", out var masterData) ||
            !masterData.TryGetProperty("actors", out var actors) ||
            actors.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("No actors found in report metadata.");
        }

        var allActors = actors.EnumerateArray()
            .Where(actor => actor.TryGetProperty("id", out _) && actor.TryGetProperty("name", out _))
            .Select(actor => new
            {
                Id = actor.GetProperty("id").GetInt32(),
                Name = actor.GetProperty("name").GetString() ?? string.Empty,
                SubType = actor.TryGetProperty("subType", out var subTypeNode) ? subTypeNode.GetString() ?? "Unknown" : "Unknown",
                // Warcraft Logs gives a player's class as subType (type is "Player"); some payloads give it as type
                ClassName = ActorClass(actor)
            })
            .ToList();

        if (sourceId.HasValue)
        {
            var byId = allActors.FirstOrDefault(actor => actor.Id == sourceId.Value);
            if (byId is null)
            {
                throw new InvalidOperationException($"Player sourceId {sourceId.Value} not found in this report.");
            }

            return (byId.Id, byId.Name, byId.SubType, byId.ClassName);
        }

        if (!string.IsNullOrWhiteSpace(playerName))
        {
            var byName = allActors.FirstOrDefault(actor => string.Equals(actor.Name, playerName, StringComparison.OrdinalIgnoreCase));
            if (byName is null)
            {
                throw new InvalidOperationException($"Player '{playerName}' not found in this report.");
            }

            return (byName.Id, byName.Name, byName.SubType, byName.ClassName);
        }

        var fallback = allActors.FirstOrDefault();
        if (fallback is null)
        {
            throw new InvalidOperationException("No players found in this report.");
        }

        return (fallback.Id, fallback.Name, fallback.SubType, fallback.ClassName);
    }

    private static (int id, string name, long startTime, long endTime, IReadOnlyList<TimelinePhase> phases) ResolveFight(JsonReport report, int? fightId)
    {
        if (!report.element.TryGetProperty("fights", out var fights) || fights.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("No fights found in report metadata.");
        }

        var list = fights.EnumerateArray()
            .Where(fight => fight.TryGetProperty("id", out _) && fight.TryGetProperty("name", out _))
            .Select(fight => new
            {
                Id = fight.GetProperty("id").GetInt32(),
                Name = fight.GetProperty("name").GetString() ?? "Unknown",
                Start = fight.GetProperty("startTime").GetInt64(),
                End = fight.GetProperty("endTime").GetInt64(),
                Kill = fight.TryGetProperty("kill", out var killNode) &&
                    (killNode.ValueKind == JsonValueKind.True || killNode.ValueKind == JsonValueKind.False) &&
                    killNode.GetBoolean(),
                Phases = TimelineCorrections.ShownPhases(ObservedPhases(fight))
            })
            .Where(fight => fight.End > fight.Start)
            .ToList();

        if (list.Count == 0)
        {
            throw new InvalidOperationException("No valid fights found in report.");
        }

        if (fightId.HasValue)
        {
            var explicitFight = list.FirstOrDefault(fight => fight.Id == fightId.Value);
            if (explicitFight is null)
            {
                throw new InvalidOperationException($"Fight id {fightId.Value} not found in this report.");
            }

            return (explicitFight.Id, explicitFight.Name, explicitFight.Start, explicitFight.End, explicitFight.Phases);
        }

        // Prefer a kill attempt; fallback to the longest pull.
        var kill = list.Where(fight => fight.Kill).OrderByDescending(fight => fight.End - fight.Start).FirstOrDefault();
        var selected = kill ?? list.OrderByDescending(fight => fight.End - fight.Start).First();
        return (selected.Id, selected.Name, selected.Start, selected.End, selected.Phases);
    }

    private static IReadOnlyList<TimelinePhase> ObservedPhases(JsonElement fight)
    {
        if (!fight.TryGetProperty("phaseTransitions", out var transitions) || transitions.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var start = fight.TryGetProperty("startTime", out var startTimeNode) && startTimeNode.ValueKind == JsonValueKind.Number
            ? startTimeNode.GetDouble()
            : 0;
        var end = fight.TryGetProperty("endTime", out var endTimeNode) && endTimeNode.ValueKind == JsonValueKind.Number
            ? endTimeNode.GetDouble()
            : start;
        if (end <= start)
        {
            return [];
        }

        return transitions.EnumerateArray()
            .Where(item =>
                item.TryGetProperty("id", out var idNode) &&
                idNode.ValueKind == JsonValueKind.Number &&
                item.TryGetProperty("startTime", out var transitionNode) &&
                transitionNode.ValueKind == JsonValueKind.Number &&
                transitionNode.GetDouble() >= start &&
                transitionNode.GetDouble() <= end)
            .Select(item => new TimelinePhase(
                checked((int)item.GetProperty("id").GetDouble()),
                item.GetProperty("startTime").GetDouble() - start))
            .OrderBy(phase => phase.Timestamp)
            .ToArray();
    }

    private static bool TryGetReport(JsonElement metadata, out JsonReport report)
    {
        report = default;

        if (!metadata.TryGetProperty("reportData", out var reportData) ||
            !reportData.TryGetProperty("report", out var reportElement) ||
            reportElement.ValueKind == JsonValueKind.Null)
        {
            return false;
        }

        report = new JsonReport(reportElement);
        return true;
    }

    private static string SanitizeForLog(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
    }

    private readonly record struct JsonReport(JsonElement element);
    private readonly record struct RotationEventPage(List<RotationEventPoint> Events, double? NextPageTimestamp);
    private readonly record struct RotationDamagePage(List<RotationDamagePoint> Events, double? NextPageTimestamp);
    private readonly record struct RotationDamagePoint(long Timestamp, string Ability, int SpellId, double Amount, int HitType = 0);
}
