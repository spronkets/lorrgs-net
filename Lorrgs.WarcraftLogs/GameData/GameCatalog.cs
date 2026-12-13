using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;

namespace Lorrgs.WarcraftLogs.GameData;

/// <summary>
/// Spells, racials, externals and consumables of one game version, ported from the original lorrgs app
/// (https://github.com/gitarrg/lorrgs, MIT) by scripts/port-lorrgs-gamedata.mjs.
/// </summary>
public sealed record GameCatalog
{
    public required string Version { get; init; }
    public string Source { get; init; } = "";
    public IReadOnlyList<GameClass> Classes { get; init; } = [];
    public IReadOnlyList<GameSpell> Racials { get; init; } = [];
    public IReadOnlyList<GameSpell> Externals { get; init; } = [];
    public IReadOnlyList<GamePotion> Potions { get; init; } = [];
    public IReadOnlyList<GameFood> Foods { get; init; } = [];
    public IReadOnlyList<GameFlask> Flasks { get; init; } = [];

    private Dictionary<int, GameSpell>? _spells;
    private Dictionary<int, GameConsumable>? _consumables;

    /// <summary>Every class, spec, racial and external spell, by its id and by each variation's id.</summary>
    public IReadOnlyDictionary<int, GameSpell> SpellsById => _spells ??= IndexSpells();

    /// <summary>Potions, foods, flasks, elixirs and augment runes, by buff or cast id.</summary>
    public IReadOnlyDictionary<int, GameConsumable> ConsumablesById => _consumables ??= IndexConsumables();

    public GameSpell? FindSpell(int spellId) => SpellsById.GetValueOrDefault(spellId);

    public GameConsumable? FindConsumable(int spellId) => ConsumablesById.GetValueOrDefault(spellId);

    public GameClass? FindClass(string? className) =>
        Classes.FirstOrDefault(wowClass => GameCatalogs.SameName(wowClass.Name, className));

    public GameSpec? FindSpec(string? className, string? specName) =>
        FindClass(className)?.Specs.FirstOrDefault(spec => GameCatalogs.SameName(spec.Name, specName));

    /// <summary>
    /// The spells a player of this spec can use: class, spec, racials, and externals and potions for its role.
    /// Without a known spec: every spec of the class, and every external and potion.
    /// </summary>
    public IReadOnlyList<GameSpell> SpellsFor(string? className, string? specName)
    {
        var wowClass = FindClass(className);
        if (wowClass is null) return [];
        var spec = wowClass.Specs.FirstOrDefault(candidate => GameCatalogs.SameName(candidate.Name, specName));
        var role = spec?.Role;
        return wowClass.Spells
            .Concat(spec?.Spells ?? wowClass.Specs.SelectMany(candidate => candidate.Spells))
            .Concat(Racials)
            .Concat(Externals.Where(external => role is null || external.Roles.Count == 0 || external.Roles.Contains(role)))
            .Concat(Potions.Where(potion => role is null || potion.Roles.Contains(role)).Select(potion => potion.AsSpell()))
            .DistinctBy(spell => spell.Id)
            .ToList();
    }

    private Dictionary<int, GameSpell> IndexSpells()
    {
        var index = new Dictionary<int, GameSpell>();
        var all = Classes.SelectMany(wowClass => wowClass.Spells.Concat(wowClass.Specs.SelectMany(spec => spec.Spells)))
            .Concat(Racials).Concat(Externals).Concat(Potions.Select(potion => potion.AsSpell()));
        foreach (var spell in all)
        {
            index.TryAdd(spell.Id, spell);
            foreach (var variation in spell.Variations) index.TryAdd(variation, spell);
        }
        return index;
    }

    private Dictionary<int, GameConsumable> IndexConsumables()
    {
        var index = new Dictionary<int, GameConsumable>();
        foreach (var potion in Potions)
        {
            foreach (var id in potion.Variations.Prepend(potion.Id))
                index.TryAdd(id, new GameConsumable(potion.Id, potion.Name, "Potion", potion.Icon, potion.Cooldown));
        }
        foreach (var food in Foods) index.TryAdd(food.Id, new GameConsumable(food.Id, food.Name, "Food", null, null));
        foreach (var flask in Flasks)
        {
            var category = flask.Kind switch { "elixir" => "Elixir", "rune" => "Rune", "scroll" => "Scroll", _ => "Flask" };
            index.TryAdd(flask.Id, new GameConsumable(flask.Id, flask.Name, category, null, null));
        }
        return index;
    }
}

public sealed record GameClass
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public string Color { get; init; } = "";
    public IReadOnlyList<GameSpell> Spells { get; init; } = [];
    public IReadOnlyList<GameSpec> Specs { get; init; } = [];
}

/// <summary>Role is tank, heal, mdps or rdps.</summary>
public sealed record GameSpec
{
    public int? Id { get; init; }
    public required string Name { get; init; }
    public string Role { get; init; } = "";
    public IReadOnlyList<GameSpell> Spells { get; init; } = [];
}

/// <summary>Cooldown and duration in seconds; Event is cast, applybuff or applydebuff. Roles limit externals.</summary>
public sealed record GameSpell
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string Icon { get; init; } = "";
    public double Cooldown { get; init; }
    public double Duration { get; init; }
    public string Color { get; init; } = "";
    public bool Show { get; init; } = true;
    public IReadOnlyList<int> Variations { get; init; } = [];
    public IReadOnlyList<string> Tags { get; init; } = [];
    public string Event { get; init; } = "cast";
    public IReadOnlyList<string> Roles { get; init; } = [];
}

public sealed record GamePotion
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public string Icon { get; init; } = "";
    public int? Item { get; init; }
    public double Cooldown { get; init; } = 300;
    public double Duration { get; init; }
    public string Color { get; init; } = "";
    public IReadOnlyList<int> Variations { get; init; } = [];
    public IReadOnlyList<string> Roles { get; init; } = [];

    public GameSpell AsSpell() => new()
    {
        Id = Id, Name = Name, Icon = Icon, Cooldown = Cooldown, Duration = Duration, Color = Color,
        Show = false, Variations = Variations, Tags = ["potion"], Roles = Roles
    };
}

public sealed record GameFood(int Id, string Name);

/// <summary>Kind is flask, elixir or rune.</summary>
public sealed record GameFlask(int Id, string Name, string Kind);

/// <summary>Category: Potion, Food, Flask, Elixir, Rune or Scroll. Cooldown is known for potions.</summary>
public sealed record GameConsumable(int Id, string Name, string Category, string? Icon, double? Cooldown);

/// <summary>Loads the embedded catalogs and picks the one for an edition.</summary>
public static class GameCatalogs
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private static readonly ConcurrentDictionary<string, GameCatalog?> Cache = new(StringComparer.Ordinal);

    /// <summary>
    /// The catalog for a lorrgs-net edition slug or a Warcraft Logs expansion name: Retail, Mists or WoW Forever.
    /// Forever's catalog is Forever's own game, so Era, Season of Discovery, Anniversary and Cataclysm have none.
    /// </summary>
    public static GameCatalog? For(string? editionOrExpansion)
    {
        var version = VersionFor(editionOrExpansion);
        return version is null ? null : Cache.GetOrAdd(version, Load);
    }

    public static string? VersionFor(string? editionOrExpansion)
    {
        var key = new string((editionOrExpansion ?? "").Where(char.IsLetter).ToArray()).ToLowerInvariant();
        return key switch
        {
            "" => null,
            "retail" or "midnight" or "thewarwithin" or "dragonflight" => "retail",
            "mop" or "mists" or "mistsofpandaria" or "classicmop" => "mists",
            "forever" => "forever",
            _ => null
        };
    }

    /// <summary>Whether the edition has weapon oils and stones: the games before Cataclysm.</summary>
    public static bool HasWeaponEnhancements(string? editionOrExpansion) =>
        new string((editionOrExpansion ?? "").Where(char.IsLetter).ToArray()).ToLowerInvariant() is
            "forever" or "classic" or "era" or "classicera" or "classicsod" or "sod" or "anniversary" or "vanilla"
            or "tbc" or "burningcrusade" or "fresh" or "hardcore";

    internal static bool SameName(string? left, string? right) =>
        Normalize(left) == Normalize(right) && Normalize(left).Length > 0;

    private static string Normalize(string? name) => new string((name ?? "").Where(char.IsLetter).ToArray()).ToLowerInvariant();

    private static GameCatalog? Load(string version)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Lorrgs.WarcraftLogs.GameData.{version}.json");
        return stream is null ? null : JsonSerializer.Deserialize<GameCatalog>(stream, Json);
    }
}
