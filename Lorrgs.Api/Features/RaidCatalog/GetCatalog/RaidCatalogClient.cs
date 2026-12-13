using Lorrgs.Api.Features.WorldData;
using Lorrgs.Api.Features.WorldData.Models;
using Microsoft.Extensions.Options;

namespace Lorrgs.Api.Features.RaidCatalog.GetCatalog;

public class RaidCatalogClient(
    ILogger<RaidCatalogClient> logger,
    IOptions<RaidCatalogOptions> raidCatalogOptions)
{
    private static readonly Lazy<Dictionary<string, RaidBoss>> BossByName = new(() =>
        WorldDataService.Instance.Bosses
            .Where(b => !string.IsNullOrWhiteSpace(b.Name) && !string.IsNullOrWhiteSpace(b.NameSlug))
            .GroupBy(b => NormalizeLookupKey(b.Name))
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase));

    private readonly ILogger<RaidCatalogClient> _logger = logger;
    private readonly RaidCatalogOptions _options = raidCatalogOptions.Value;

    public Task<RaidCatalog> GetCatalogAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _logger.LogInformation("Building raid catalog from local world data");

        var catalog = BuildCatalog();

        return Task.FromResult(catalog);
    }

    private RaidCatalog BuildCatalog()
    {
        var visibleEditions = _options.Editions.Where(edition => !edition.Hidden).ToList();

        var editions = visibleEditions
            .Select(edition => new RaidEdition
            {
                Slug = edition.Slug,
                Name = edition.Name,
                ApiSlug = edition.ApiSlug,
                Icon = edition.Icon,
                Order = edition.Order,
                ActivePhase = edition.ActivePhase,
                ClassIds = edition.ClassIds,
                Difficulties = edition.Difficulties
                    .Select(difficulty => new RaidDifficulty { Id = difficulty.Id, Name = difficulty.Name })
                    .ToList(),
                DefaultDifficultyId = edition.DefaultDifficultyId
            })
            .OrderBy(edition => edition.Order)
            .ToList();

        var instances = new Dictionary<string, List<RaidInstance>>(StringComparer.OrdinalIgnoreCase);

        foreach (var edition in editions)
        {
            instances[edition.Slug] = [];
        }

        foreach (var edition in visibleEditions)
        {
            var editionSlug = edition.Slug;
            var configuredRaids = new List<RaidInstance>();

            foreach (var raid in edition.Raids)
            {
                configuredRaids.Add(new RaidInstance
                {
                    ZoneId = raid.ZoneId,
                    RaidSize = raid.RaidSize,
                    Slug = raid.Slug,
                    Name = raid.Name,
                    Edition = editionSlug,
                    Phase = raid.Phase,
                    Bosses = MapBosses(raid.Bosses, raid.EncounterIds),
                    IsAvailable = raid.Phase <= edition.ActivePhase,
                    Difficulties = raid.Difficulties.Count > 0
                        ? raid.Difficulties.Select(difficulty => new RaidDifficulty { Id = difficulty.Id, Name = difficulty.Name }).ToList()
                        : null
                });
            }

            instances[editionSlug] = configuredRaids;
        }

        return new RaidCatalog
        {
            Editions = editions,
            Instances = instances
        };
    }

    private static List<RaidBossOption> MapBosses(string[] bossNames, int[] encounterIds)
    {
        var bossByName = BossByName.Value;
        var results = new List<RaidBossOption>();

        for (var index = 0; index < bossNames.Length; index++)
        {
            var bossName = bossNames[index];
            if (string.IsNullOrWhiteSpace(bossName))
            {
                continue;
            }

            var encounterId = index < encounterIds.Length ? encounterIds[index] : 0;
            var key = NormalizeLookupKey(bossName);
            var mapped = bossByName.TryGetValue(key, out var boss) && !string.IsNullOrWhiteSpace(boss?.NameSlug);

            results.Add(new RaidBossOption
            {
                Id = encounterId > 0 ? encounterId : mapped ? boss!.Id : 0,
                Name = bossName,
                Slug = mapped ? boss!.NameSlug : SlugifyBossName(bossName),
                Mapped = mapped
            });
        }

        return results;
    }

    /// <summary>
    /// Slug for bosses without a world-data entry (e.g. Forever encounters). Mirrors the frontend's
    /// slugifyBossName so the slug the frontend sends back matches the catalog.
    /// </summary>
    internal static string SlugifyBossName(string name)
    {
        var raw = name.Replace("'", string.Empty).Replace("’", string.Empty).ToLowerInvariant();
        var chars = raw.Select(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') ? c : ' ').ToArray();
        return string.Join('-', new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string NormalizeLookupKey(string? value)
    {
        var raw = value ?? string.Empty;
        raw = raw.Replace("'", string.Empty).Replace("’", string.Empty);
        var chars = raw
            .ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) ? c : ' ')
            .ToArray();
        return string.Join(' ', new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}