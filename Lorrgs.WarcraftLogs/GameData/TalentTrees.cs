using System.Collections.Concurrent;
using System.Reflection;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Lorrgs.WarcraftLogs.GameData;

/// <summary>
/// Talent trees per spec, ported from lorrgs (MIT): <c>lorgs/data/{retail,forever}/talent_trees.json</c>, generated there
/// from the game's DB2 tables. Logs name a player's talents by node entry id, which these trees resolve.
/// Only Retail and WoW Forever logs carry those ids; the other editions have no trees.
/// </summary>
public static class TalentTrees
{
    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<int, string>> Cache = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, IReadOnlyList<TreeEntries>> Entries = new(StringComparer.Ordinal);

    /// <summary>A tree's entry ids, each with the index of its tab (three-tab trees) or 0.</summary>
    private sealed record TreeEntries(int SpecId, IReadOnlyList<int> Tabs, IReadOnlyDictionary<int, int> TabByEntry);

    /// <summary>"retail" or "forever" for editions with talent trees, otherwise null.</summary>
    public static string? VersionFor(string? edition)
    {
        var key = new string((edition ?? "").Where(char.IsLetter).ToArray()).ToLowerInvariant();
        return key switch
        {
            "retail" or "midnight" or "thewarwithin" or "dragonflight" => "retail",
            "forever" => "forever",
            _ => null
        };
    }

    public static bool HasTalents(string? edition) => VersionFor(edition) is not null;

    /// <summary>The spec's tree as its JSON text (spec ids are only unique within a version), or null.</summary>
    public static string? TreeJson(string? edition, int specId)
    {
        var version = VersionFor(edition);
        return version is null ? null : Cache.GetOrAdd(version, Load).GetValueOrDefault(specId);
    }

    /// <summary>
    /// The tree's spec id for a spec slug such as "marksmanship-hunter", from the edition's own game data. Spec ids
    /// differ between lorrgs-net's world data, Warcraft Logs and the trees (Blizzard's), and collide (104 is
    /// Marksmanship in one and Guardian in another), so callers that only know a spec by name use this.
    /// </summary>
    public static int? SpecIdForSlug(string? edition, string? specSlug)
    {
        var version = VersionFor(edition);
        var slug = Slug(specSlug);
        if (version is null || slug.Length == 0) return null;
        var trees = Cache.GetOrAdd(version, Load);
        return (GameCatalogs.For(version)?.Classes ?? [])
            .SelectMany(wowClass => wowClass.Specs.Select(spec => (wowClass, spec)))
            .Where(pair => pair.spec.Id is { } id && trees.ContainsKey(id) && Slug($"{pair.spec.Name} {pair.wowClass.Name}") == slug)
            .Select(pair => pair.spec.Id)
            .FirstOrDefault();
    }

    /// <summary>
    /// The tree's spec id for a player's talents, among the edition's own trees: the tree holding the most of them,
    /// and in a three-tab tree (WoW Forever) the tab with the most points, which is the player's spec. Logs give spec
    /// ids of their own (Forever's 1485 for a Hunter), which the trees don't use; the talents always resolve.
    /// </summary>
    public static int? SpecIdForTalents(string? edition, IReadOnlyDictionary<int, int> talents)
    {
        var version = VersionFor(edition);
        if (version is null || talents.Count == 0) return null;
        var best = Entries.GetOrAdd(version, LoadEntries)
            .Select(tree => (tree, matched: talents.Keys.Count(tree.TabByEntry.ContainsKey)))
            .Where(candidate => candidate.matched > 0)
            .OrderByDescending(candidate => candidate.matched)
            .ThenBy(candidate => candidate.tree.SpecId)
            .Select(candidate => candidate.tree)
            .FirstOrDefault();
        if (best is null) return null;
        if (best.Tabs.Count == 0) return best.SpecId;
        var points = new int[best.Tabs.Count];
        foreach (var (entry, rank) in talents)
            if (best.TabByEntry.TryGetValue(entry, out var tab) && tab >= 0 && tab < points.Length)
                points[tab] += rank;
        return best.Tabs[Array.IndexOf(points, points.Max())];
    }

    /// <summary>The name of the spec a tree belongs to ("Beast Mastery"), from the edition's own game data; null if unknown.</summary>
    public static string? SpecName(string? edition, int? specId)
    {
        var version = VersionFor(edition);
        if (version is null || specId is not > 0) return null;
        return (GameCatalogs.For(version)?.Classes ?? [])
            .SelectMany(wowClass => wowClass.Specs)
            .FirstOrDefault(spec => spec.Id == specId)?.Name;
    }

    private static string Slug(string? text) =>
        string.Join("-", new string((text ?? "").ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static IReadOnlyList<TreeEntries> LoadEntries(string version) =>
        Cache.GetOrAdd(version, Load).Select(pair =>
        {
            using var document = JsonDocument.Parse(pair.Value);
            var root = document.RootElement;
            var tabs = root.TryGetProperty("tabs", out var tabList) && tabList.ValueKind == JsonValueKind.Array
                ? tabList.EnumerateArray().Select(tab => tab.GetInt32()).ToList() : [];
            var byEntry = new Dictionary<int, int>();
            foreach (var node in root.GetProperty("nodes").EnumerateArray())
            {
                var tab = node.TryGetProperty("tab", out var index) && index.ValueKind == JsonValueKind.Number ? index.GetInt32() : 0;
                foreach (var entry in node.GetProperty("entries").EnumerateArray())
                    byEntry[entry.GetProperty("id").GetInt32()] = tab;
            }
            return new TreeEntries(pair.Key, tabs, byEntry);
        }).ToList();

    /// <summary>A player's talents (node entry id to rank) from a CombatantInfo event's <c>talentTree</c>; empty without one.</summary>
    public static Dictionary<int, int> FromCombatantInfo(JsonElement info)
    {
        var talents = new Dictionary<int, int>();
        if (info.ValueKind != JsonValueKind.Object || !info.TryGetProperty("talentTree", out var tree) ||
            tree.ValueKind != JsonValueKind.Array) return talents;
        foreach (var node in tree.EnumerateArray())
        {
            if (node.ValueKind == JsonValueKind.Object && node.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.Number && id.TryGetInt32(out var entry) &&
                node.TryGetProperty("rank", out var rank) && rank.ValueKind == JsonValueKind.Number && rank.TryGetInt32(out var points) && entry > 0 && points > 0)
                talents[entry] = Math.Max(talents.GetValueOrDefault(entry), points);
        }
        return talents;
    }

    /// <summary>
    /// The trees of a version, each with <c>class_name</c>, <c>spec_name</c> and (three-tab trees) <c>tab_names</c>
    /// added from the version's game catalog, for the labels of the drawn trees.
    /// </summary>
    private static IReadOnlyDictionary<int, string> Load(string version)
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream($"Lorrgs.WarcraftLogs.GameData.Talents.{version}.json");
        if (stream is null) return new Dictionary<int, string>();
        var specs = (GameCatalogs.For(version)?.Classes ?? [])
            .SelectMany(wowClass => wowClass.Specs.Where(spec => spec.Id is not null).Select(spec => (wowClass, spec)))
            .GroupBy(pair => pair.spec.Id!.Value).ToDictionary(group => group.Key, group => group.First());
        var trees = new Dictionary<int, string>();
        foreach (var (key, value) in JsonNode.Parse(stream)!.AsObject())
        {
            if (!int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var specId) || value is not JsonObject tree) continue;
            if (specs.TryGetValue(specId, out var names))
            {
                tree["class_name"] = names.wowClass.Name;
                tree["spec_name"] = names.spec.Name;
            }
            if (tree["tabs"] is JsonArray tabs)
                tree["tab_names"] = new JsonArray(tabs.Select((tab, index) => (JsonNode?)(tab is not null &&
                    specs.TryGetValue(tab.GetValue<int>(), out var tabSpec) ? tabSpec.spec.Name : $"Tab {index + 1}")).ToArray());
            trees[specId] = tree.ToJsonString();
        }
        return trees;
    }
}
