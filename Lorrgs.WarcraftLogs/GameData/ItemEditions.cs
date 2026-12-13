namespace Lorrgs.WarcraftLogs.GameData;

/// <summary>Which game's item tables an edition or log expansion uses. Forever is its own game, not Classic.</summary>
internal enum ItemEdition { None, Classic, BurningCrusade, Forever }

internal static class ItemEditions
{
    public static ItemEdition For(string? editionOrExpansion) =>
        new string((editionOrExpansion ?? "").Where(char.IsLetter).ToArray()).ToLowerInvariant() switch
        {
            "forever" => ItemEdition.Forever,
            "era" or "classic" or "classicera" or "vanilla" or "sod" or "classicsod" or "hardcore" => ItemEdition.Classic,
            "anniversary" or "tbc" or "burningcrusade" or "fresh" => ItemEdition.BurningCrusade,
            _ => ItemEdition.None
        };
}
