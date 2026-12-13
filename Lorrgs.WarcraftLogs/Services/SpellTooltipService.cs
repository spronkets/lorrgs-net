using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Lorrgs.WarcraftLogs.Services;

/// <summary>A spell as Wowhead's tooltip gives it: its name, icon, what it does, and its cooldown if it has one.</summary>
public sealed record SpellTooltip(string Name, string? Icon, string? Description, string? Cooldown);

/// <summary>Spell names, icons and descriptions by id, in an edition.</summary>
public interface ISpellTooltipService
{
    /// <summary>The tooltips of the spells; any that couldn't be looked up are left out.</summary>
    Task<IReadOnlyDictionary<int, SpellTooltip>> TooltipsAsync(string? edition, IReadOnlyCollection<int> spellIds, CancellationToken cancellationToken);
}

/// <summary>
/// Reads spell tooltips from Wowhead for the edition's section, kept in memory and on disk
/// (<c>Data/cache/spell-tooltips</c>) since they rarely change.
/// </summary>
public sealed partial class WowheadSpellTooltipService(
    HttpClient httpClient,
    ILogger<WowheadSpellTooltipService> logger,
    IHostEnvironment hostEnvironment) : ISpellTooltipService
{
    private const int MaxParallel = 6;
    private static readonly ConcurrentDictionary<string, ConcurrentDictionary<int, SpellTooltip>> Known = new(StringComparer.Ordinal);
    private static readonly SemaphoreSlim FileLock = new(1, 1);
    private readonly string _directory = Path.Combine(hostEnvironment.ContentRootPath, "Data", "cache", "spell-tooltips");

    /// <summary>The spell in a Wowhead spell tooltip response: the description is its <c>&lt;div class="q"&gt;</c> text.</summary>
    public static SpellTooltip? Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var name = root.TryGetProperty("name", out var nameNode) && nameNode.ValueKind == JsonValueKind.String ? nameNode.GetString() : null;
        if (string.IsNullOrWhiteSpace(name)) return null;
        var icon = root.TryGetProperty("icon", out var iconNode) && iconNode.ValueKind == JsonValueKind.String ? iconNode.GetString() : null;
        var html = root.TryGetProperty("tooltip", out var tooltip) && tooltip.ValueKind == JsonValueKind.String ? tooltip.GetString() ?? "" : "";
        var description = Description().Match(html) is { Success: true } match ? Text(match.Groups[1].Value) : null;
        var cooldown = Cooldown().Match(html) is { Success: true } found ? Text(found.Groups[1].Value) : null;
        return new SpellTooltip(name.Trim(), string.IsNullOrWhiteSpace(icon) ? null : icon,
            string.IsNullOrWhiteSpace(description) ? null : description, string.IsNullOrWhiteSpace(cooldown) ? null : cooldown);
    }

    public async Task<IReadOnlyDictionary<int, SpellTooltip>> TooltipsAsync(
        string? edition, IReadOnlyCollection<int> spellIds, CancellationToken cancellationToken)
    {
        var section = WowheadItemNameService.Section(edition);
        var known = await LoadAsync(section, cancellationToken);
        var missing = spellIds.Where(id => id > 0 && !known.ContainsKey(id)).Distinct().ToList();
        if (missing.Count > 0)
        {
            await Parallel.ForEachAsync(missing, new ParallelOptions { MaxDegreeOfParallelism = MaxParallel, CancellationToken = cancellationToken },
                async (id, token) =>
                {
                    if (await FetchAsync(section, id, token) is { } spell) known[id] = spell;
                });
            await SaveAsync(section, known, cancellationToken);
        }
        return spellIds.Distinct().Where(known.ContainsKey).ToDictionary(id => id, id => known[id]);
    }

    private async Task<SpellTooltip?> FetchAsync(string section, int spellId, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClient.GetAsync($"https://nether.wowhead.com/{section}tooltip/spell/{spellId}", cancellationToken);
            return response.IsSuccessStatusCode ? Parse(await response.Content.ReadAsStringAsync(cancellationToken)) : null;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Tooltip of spell {SpellId} could not be read: {Message}", spellId, exception.Message);
            return null;
        }
    }

    private async Task<ConcurrentDictionary<int, SpellTooltip>> LoadAsync(string section, CancellationToken cancellationToken)
    {
        if (Known.TryGetValue(section, out var cached)) return cached;
        var known = new ConcurrentDictionary<int, SpellTooltip>();
        var file = FilePath(section);
        if (File.Exists(file))
        {
            try
            {
                foreach (var (id, spell) in JsonSerializer.Deserialize<Dictionary<int, SpellTooltip>>(await File.ReadAllTextAsync(file, cancellationToken)) ?? [])
                    known[id] = spell;
            }
            catch (JsonException)
            {
                logger.LogWarning("Ignoring an unreadable spell tooltip cache {File}", file);
            }
        }
        return Known.GetOrAdd(section, known);
    }

    private async Task SaveAsync(string section, ConcurrentDictionary<int, SpellTooltip> known, CancellationToken cancellationToken)
    {
        await FileLock.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(_directory);
            await File.WriteAllTextAsync(FilePath(section), JsonSerializer.Serialize(known.OrderBy(pair => pair.Key).ToDictionary()), cancellationToken);
        }
        catch (IOException exception)
        {
            logger.LogWarning("Spell tooltip cache could not be saved: {Message}", exception.Message);
        }
        finally
        {
            FileLock.Release();
        }
    }

    private string FilePath(string section) => Path.Combine(_directory, $"{(section.Length == 0 ? "retail" : section.TrimEnd('/'))}.json");

    /// <summary>Clears the in-memory cache (tests).</summary>
    internal static void Reset() => Known.Clear();

    private static string Text(string html) =>
        Whitespace().Replace(WebUtility.HtmlDecode(Tags().Replace(LineBreak().Replace(html, " "), "")), " ").Trim();

    [GeneratedRegex("<div class=\"q\">(.*?)</div>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex Description();

    [GeneratedRegex("<!--cooldownText-->(.*?)<!--cooldownText-->", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex Cooldown();

    [GeneratedRegex("<br\\s*/?>", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex LineBreak();

    [GeneratedRegex("<[^>]+>", RegexOptions.CultureInvariant)]
    private static partial Regex Tags();

    [GeneratedRegex("\\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();
}
