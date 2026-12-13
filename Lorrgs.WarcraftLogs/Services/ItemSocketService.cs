using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Lorrgs.WarcraftLogs.Services;

/// <summary>How many gem sockets items have. Logs list the gems a player socketed, but not the item's sockets.</summary>
public interface IItemSocketService
{
    /// <summary>
    /// Socket counts by item key (<see cref="ItemSocketKey"/>) for an edition with gems; null when the edition has none
    /// (Classic Era, Season of Discovery). Items that couldn't be looked up are left out.
    /// </summary>
    Task<IReadOnlyDictionary<string, int>?> SocketCountsAsync(string? edition, IReadOnlyCollection<string> itemKeys, CancellationToken cancellationToken);
}

/// <summary>
/// Identifies an item version for a socket lookup: its id, plus its bonus ids where the log has them (Retail adds
/// sockets through bonus ids, for example on crafted gear and with socket upgrades).
/// </summary>
public static class ItemSocketKey
{
    /// <summary>"id" or "id:bonus:bonus…".</summary>
    public static string For(int itemId, IEnumerable<int>? bonusIds = null)
    {
        var bonuses = bonusIds?.Where(id => id > 0).ToList() ?? [];
        return bonuses.Count == 0 ? itemId.ToString(System.Globalization.CultureInfo.InvariantCulture) : $"{itemId}:{string.Join(':', bonuses)}";
    }

    /// <summary>The key of a CombatantInfo gear entry, or null for an empty slot.</summary>
    public static string? Of(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.Number || !id.TryGetInt32(out var itemId) || itemId <= 0)
            return null;
        var bonuses = item.TryGetProperty("bonusIDs", out var node) && node.ValueKind == JsonValueKind.Array
            ? node.EnumerateArray().Where(bonus => bonus.ValueKind == JsonValueKind.Number && bonus.TryGetInt32(out _)).Select(bonus => bonus.GetInt32())
            : null;
        return For(itemId, bonuses);
    }

    /// <summary>Wowhead's tooltip path for a key: the item, with its bonus ids as a query.</summary>
    internal static string TooltipPath(string key)
    {
        var parts = key.Split(':', 2);
        return parts.Length == 1 ? parts[0] : $"{parts[0]}?bonus={parts[1]}";
    }
}

/// <summary>
/// Reads socket counts from Wowhead's item tooltips for the edition's section, kept in memory and on disk
/// (<c>Data/cache/item-sockets</c>) since items don't change.
/// </summary>
public sealed partial class WowheadItemSocketService(
    HttpClient httpClient,
    ILogger<WowheadItemSocketService> logger,
    IHostEnvironment hostEnvironment) : IItemSocketService
{
    private const int MaxParallel = 6;
    private static readonly ConcurrentDictionary<string, ConcurrentDictionary<string, int>> Known = new(StringComparer.Ordinal);
    private static readonly SemaphoreSlim FileLock = new(1, 1);
    private readonly string _directory = Path.Combine(hostEnvironment.ContentRootPath, "Data", "cache", "item-sockets");

    /// <summary>Wowhead's tooltip section for an edition, or null when the edition has no gems.</summary>
    public static string? Section(string? edition) =>
        new string((edition ?? "").Where(char.IsLetter).ToArray()).ToLowerInvariant() switch
        {
            "retail" or "midnight" or "thewarwithin" or "dragonflight" => "retail",
            "anniversary" or "tbc" or "burningcrusade" or "fresh" => "tbc",
            "mop" or "mists" or "mistsofpandaria" or "classicmop" => "mop-classic",
            _ => null
        };

    /// <summary>The number of sockets in a Wowhead tooltip's HTML.</summary>
    public static int CountSockets(string tooltipHtml) => SocketClass().Count(tooltipHtml);

    public async Task<IReadOnlyDictionary<string, int>?> SocketCountsAsync(
        string? edition, IReadOnlyCollection<string> itemKeys, CancellationToken cancellationToken)
    {
        if (Section(edition) is not { } section)
            return null;
        var known = await LoadAsync(section, cancellationToken);
        var missing = itemKeys.Where(key => ValidKey().IsMatch(key) && !known.ContainsKey(key)).Distinct().ToList();
        if (missing.Count > 0)
        {
            await Parallel.ForEachAsync(missing, new ParallelOptions { MaxDegreeOfParallelism = MaxParallel, CancellationToken = cancellationToken },
                async (id, token) =>
                {
                    if (await FetchAsync(section, id, token) is { } sockets)
                        known[id] = sockets;
                });
            await SaveAsync(section, known, cancellationToken);
        }
        return itemKeys.Where(known.ContainsKey).Distinct().ToDictionary(key => key, key => known[key]);
    }

    private async Task<int?> FetchAsync(string section, string itemKey, CancellationToken cancellationToken)
    {
        var path = section == "retail" ? "" : $"{section}/";
        try
        {
            using var response = await httpClient.GetAsync($"https://nether.wowhead.com/{path}tooltip/item/{ItemSocketKey.TooltipPath(itemKey)}", cancellationToken);
            if (!response.IsSuccessStatusCode)
                return null;
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            return document.RootElement.TryGetProperty("tooltip", out var tooltip) && tooltip.ValueKind == JsonValueKind.String
                ? CountSockets(tooltip.GetString()!)
                : null;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Socket count for item {ItemKey} could not be read: {Message}", itemKey, exception.Message);
            return null;
        }
    }

    private async Task<ConcurrentDictionary<string, int>> LoadAsync(string section, CancellationToken cancellationToken)
    {
        if (Known.TryGetValue(section, out var cached))
            return cached;
        var known = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
        var file = FilePath(section);
        if (File.Exists(file))
        {
            try
            {
                var stored = JsonSerializer.Deserialize<Dictionary<string, int>>(await File.ReadAllTextAsync(file, cancellationToken));
                foreach (var (id, sockets) in stored ?? [])
                    known[id] = sockets;
            }
            catch (JsonException)
            {
                logger.LogWarning("Ignoring an unreadable socket cache {File}", file);
            }
        }
        return Known.GetOrAdd(section, known);
    }

    private async Task SaveAsync(string section, ConcurrentDictionary<string, int> known, CancellationToken cancellationToken)
    {
        await FileLock.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(_directory);
            await File.WriteAllTextAsync(FilePath(section), JsonSerializer.Serialize(known.OrderBy(pair => pair.Key, StringComparer.Ordinal).ToDictionary()), cancellationToken);
        }
        catch (IOException exception)
        {
            logger.LogWarning("Socket cache could not be saved: {Message}", exception.Message);
        }
        finally
        {
            FileLock.Release();
        }
    }

    private string FilePath(string section) => Path.Combine(_directory, $"{section}.json");

    /// <summary>Clears the in-memory cache (tests).</summary>
    internal static void Reset() => Known.Clear();

    [GeneratedRegex("class=\"socket-[a-z]+", RegexOptions.CultureInvariant)]
    private static partial Regex SocketClass();

    [GeneratedRegex("^[1-9][0-9]*(:[0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex ValidKey();
}
