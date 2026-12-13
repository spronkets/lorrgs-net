using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Lorrgs.WarcraftLogs.Services;

/// <summary>Item and enchant names by id. Logs give a player's items and enchants as ids only.</summary>
public interface IItemNameService
{
    /// <summary>
    /// Names for the items and enchants of the lookups, each an item with an enchant on it (or none). Anything that
    /// couldn't be looked up is left out.
    /// </summary>
    Task<ItemNames> NamesAsync(string? edition, IReadOnlyCollection<ItemNameLookup> lookups, CancellationToken cancellationToken);
}

/// <summary>An item, and an enchant on it to name (Wowhead names an enchant in the tooltip of an item it is on).</summary>
public sealed record ItemNameLookup(int ItemId, int? EnchantId = null);

public sealed record ItemNames(IReadOnlyDictionary<int, string> Items, IReadOnlyDictionary<int, string> Enchants)
{
    public static readonly ItemNames None = new(new Dictionary<int, string>(), new Dictionary<int, string>());
}

/// <summary>
/// Reads item and enchant names from Wowhead's item tooltips for the edition's section, kept in memory and on disk
/// (<c>Data/cache/item-names</c>) since they don't change. One tooltip, of the item with the enchant on it, names both.
/// </summary>
public sealed partial class WowheadItemNameService(
    HttpClient httpClient,
    ILogger<WowheadItemNameService> logger,
    IHostEnvironment hostEnvironment) : IItemNameService
{
    private const int MaxParallel = 6;
    private static readonly ConcurrentDictionary<string, Cache> Known = new(StringComparer.Ordinal);
    private static readonly SemaphoreSlim FileLock = new(1, 1);
    private readonly string _directory = Path.Combine(hostEnvironment.ContentRootPath, "Data", "cache", "item-names");

    private sealed record Cache(ConcurrentDictionary<int, string> Items, ConcurrentDictionary<int, string> Enchants);
    private sealed record Stored(Dictionary<int, string>? Items, Dictionary<int, string>? Enchants);

    /// <summary>
    /// Wowhead's tooltip path prefix for an edition: Retail, The Burning Crusade, Mists, WoW Forever (whose new items
    /// only its own section has), or Classic for the rest.
    /// </summary>
    public static string Section(string? edition) =>
        new string((edition ?? "").Where(char.IsLetter).ToArray()).ToLowerInvariant() switch
        {
            "retail" or "midnight" or "thewarwithin" or "dragonflight" => "",
            "anniversary" or "tbc" or "burningcrusade" or "fresh" => "tbc/",
            "mop" or "mists" or "mistsofpandaria" or "classicmop" => "mop-classic/",
            "forever" => "forever/",
            _ => "classic/"
        };

    /// <summary>The item's name and the enchant's name in a Wowhead item tooltip response.</summary>
    public static (string? Item, string? Enchant) Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var item = root.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String ? name.GetString() : null;
        var tooltip = root.TryGetProperty("tooltip", out var html) && html.ValueKind == JsonValueKind.String ? html.GetString() ?? "" : "";
        var enchant = EnchantName().Match(tooltip) is { Success: true } match ? WebUtility.HtmlDecode(match.Groups[1].Value).Trim() : null;
        return (string.IsNullOrWhiteSpace(item) ? null : item, string.IsNullOrWhiteSpace(enchant) ? null : enchant);
    }

    public async Task<ItemNames> NamesAsync(string? edition, IReadOnlyCollection<ItemNameLookup> lookups, CancellationToken cancellationToken)
    {
        var section = Section(edition);
        var known = await LoadAsync(section, cancellationToken);
        var missing = lookups
            .Where(lookup => lookup.ItemId > 0)
            .Select(lookup => lookup with { EnchantId = lookup.EnchantId is > 0 ? lookup.EnchantId : null })
            .Where(lookup => !known.Items.ContainsKey(lookup.ItemId) || (lookup.EnchantId is { } id && !known.Enchants.ContainsKey(id)))
            .Distinct()
            .ToList();
        if (missing.Count > 0)
        {
            await Parallel.ForEachAsync(missing, new ParallelOptions { MaxDegreeOfParallelism = MaxParallel, CancellationToken = cancellationToken },
                async (lookup, token) =>
                {
                    var (item, enchant) = await FetchAsync(section, lookup, token);
                    if (item is not null)
                        known.Items[lookup.ItemId] = item;
                    if (enchant is not null && lookup.EnchantId is { } enchantId)
                        known.Enchants[enchantId] = enchant;
                });
            await SaveAsync(section, known, cancellationToken);
        }
        return new ItemNames(
            lookups.Select(lookup => lookup.ItemId).Distinct().Where(known.Items.ContainsKey).ToDictionary(id => id, id => known.Items[id]),
            lookups.Select(lookup => lookup.EnchantId ?? 0).Distinct().Where(known.Enchants.ContainsKey).ToDictionary(id => id, id => known.Enchants[id]));
    }

    private async Task<(string? Item, string? Enchant)> FetchAsync(string section, ItemNameLookup lookup, CancellationToken cancellationToken)
    {
        var query = lookup.EnchantId is { } enchant ? $"?ench={enchant}" : "";
        try
        {
            using var response = await httpClient.GetAsync($"https://nether.wowhead.com/{section}tooltip/item/{lookup.ItemId}{query}", cancellationToken);
            return response.IsSuccessStatusCode ? Parse(await response.Content.ReadAsStringAsync(cancellationToken)) : (null, null);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Name of item {ItemId} could not be read: {Message}", lookup.ItemId, exception.Message);
            return (null, null);
        }
    }

    private async Task<Cache> LoadAsync(string section, CancellationToken cancellationToken)
    {
        if (Known.TryGetValue(section, out var cached))
            return cached;
        var known = new Cache(new ConcurrentDictionary<int, string>(), new ConcurrentDictionary<int, string>());
        var file = FilePath(section);
        if (File.Exists(file))
        {
            try
            {
                var stored = JsonSerializer.Deserialize<Stored>(await File.ReadAllTextAsync(file, cancellationToken));
                foreach (var (id, name) in stored?.Items ?? [])
                    known.Items[id] = name;
                foreach (var (id, name) in stored?.Enchants ?? [])
                    known.Enchants[id] = name;
            }
            catch (JsonException)
            {
                logger.LogWarning("Ignoring an unreadable item name cache {File}", file);
            }
        }
        return Known.GetOrAdd(section, known);
    }

    private async Task SaveAsync(string section, Cache known, CancellationToken cancellationToken)
    {
        await FileLock.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(_directory);
            var stored = new Stored(
                known.Items.OrderBy(pair => pair.Key).ToDictionary(),
                known.Enchants.OrderBy(pair => pair.Key).ToDictionary());
            await File.WriteAllTextAsync(FilePath(section), JsonSerializer.Serialize(stored), cancellationToken);
        }
        catch (IOException exception)
        {
            logger.LogWarning("Item name cache could not be saved: {Message}", exception.Message);
        }
        finally
        {
            FileLock.Release();
        }
    }

    private string FilePath(string section) => Path.Combine(_directory, $"{(section.Length == 0 ? "retail" : section.TrimEnd('/'))}.json");

    /// <summary>Clears the in-memory cache (tests).</summary>
    internal static void Reset() => Known.Clear();

    /// <summary>Wowhead marks the enchant line of an item tooltip with an <c>&lt;!--ee…--&gt;</c> comment.</summary>
    [GeneratedRegex("<!--ee[0-9:]*-->([^<]+)", RegexOptions.CultureInvariant)]
    private static partial Regex EnchantName();
}
