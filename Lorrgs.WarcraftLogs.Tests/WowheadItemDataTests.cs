using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Lorrgs.WarcraftLogs.GameData;
using Lorrgs.WarcraftLogs.Services;

namespace Lorrgs.WarcraftLogs.Tests;

/// <summary>
/// Checks the potion and oil/stone tables against Wowhead, each edition against its own Wowhead section (WoW Forever
/// against Forever's, never Classic's): every item exists there, with the table's name and icon; every potion's
/// "Use:" is the spell it is listed under; every enchant is the oil's name or the stone's effect. These call Wowhead,
/// so they only run when LORRGS_LIVE_WOWHEAD=1:
/// <c>$env:LORRGS_LIVE_WOWHEAD=1; dotnet test --filter WowheadItemDataTests</c>
/// </summary>
public sealed class WowheadItemDataTests
{
    /// <summary>A weapon to carry an enchant id, so Wowhead's tooltip names the enchant.</summary>
    private const int EnchantCarrier = 19019;

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private static readonly SemaphoreSlim Gate = new(6);

    [LiveWowheadTheory]
    [InlineData("forever")]
    [InlineData("era")]
    [InlineData("anniversary")]
    public async Task PotionItemsMatchTheEditionsWowheadSection(string edition)
    {
        var section = WowheadItemNameService.Section(edition);
        var entries = PotionItems.Entries(edition).ToList();
        Assert.NotEmpty(entries);

        var problems = await Task.WhenAll(entries.Select(async entry =>
        {
            var item = await TooltipAsync($"{section}tooltip/item/{entry.Item.Id}");
            if (item is null) return $"{entry.Item.Id} {entry.Item.Name}: not in Wowhead's {section} section";
            var found = new List<string>();
            if (item.Name != entry.Item.Name) found.Add($"name is \"{item.Name}\"");
            if (item.Icon != entry.Item.Icon) found.Add($"icon is {item.Icon}, not {entry.Item.Icon}");
            var spells = Regex.Matches(item.Html, @"spell=(\d+)").Select(match => int.Parse(match.Groups[1].Value)).ToList();
            if (!spells.Contains(entry.Spell)) found.Add($"Use: is spell {string.Join("/", spells)}, not {entry.Spell}");
            return found.Count == 0 ? null : $"{entry.Item.Id} {entry.Item.Name} ({section}): {string.Join("; ", found)}";
        }));

        Assert.Empty(problems.OfType<string>());
    }

    [LiveWowheadTheory]
    [InlineData("forever")]
    [InlineData("era")]
    [InlineData("anniversary")]
    public async Task WeaponEnhancementItemsMatchTheEditionsWowheadSection(string edition)
    {
        var section = WowheadItemNameService.Section(edition);
        var entries = WeaponEnhancementItems.Entries(edition).ToList();
        Assert.NotEmpty(entries);

        var problems = await Task.WhenAll(entries.Select(async entry =>
        {
            var item = await TooltipAsync($"{section}tooltip/item/{entry.Item.Id}");
            if (item is null) return $"{entry.Item.Id} {entry.Item.Name}: not in Wowhead's {section} section";
            var carrier = await TooltipAsync($"{section}tooltip/item/{EnchantCarrier}?ench={entry.Enchant}");
            var enchant = carrier is null ? null : WowheadItemNameService.Parse(carrier.Json).Enchant;
            var found = new List<string>();
            if (item.Name != entry.Item.Name) found.Add($"name is \"{item.Name}\"");
            if (item.Icon != entry.Item.Icon) found.Add($"icon is {item.Icon}, not {entry.Item.Icon}");
            if (enchant is null) found.Add($"enchant {entry.Enchant} has no name");
            else if (!EnchantIsItem(enchant, item)) found.Add($"enchant {entry.Enchant} is \"{enchant}\", not this item");
            return found.Count == 0 ? null : $"{entry.Item.Id} {entry.Item.Name} ({section}): {string.Join("; ", found)}";
        }));

        Assert.Empty(problems.OfType<string>());
    }

    [Fact]
    public void EnchantsMatchOilsByNameAndStonesByEffect()
    {
        Assert.True(EnchantIsItem("Lesser Mana Oil", new("Lesser Mana Oil", "", "Use: restores 8 mana", "")));
        Assert.True(EnchantIsItem("Sharpened +8", new("Dense Sharpening Stone", "", "Use: Increase sharp weapon damage by 8 for 30 minutes.", "")));
        Assert.True(EnchantIsItem("Weighted (+8 Damage)", new("Dense Weightstone", "", "Use: Increase the damage of a blunt weapon by 8", "")));
        Assert.False(EnchantIsItem("Sharpened +8", new("Dense Weightstone", "", "Use: Increase the damage of a blunt weapon by 8", "")));
        Assert.False(EnchantIsItem("Weighted +6", new("Dense Weightstone", "", "Use: Increase the damage of a blunt weapon by 8", "")));
        Assert.False(EnchantIsItem("Brilliant Mana Oil", new("Lesser Mana Oil", "", "Use: restores 8 mana", "")));
    }

    /// <summary>
    /// An oil's enchant has the oil's name. Stones (and the anti-undead items) are named by their effect: the kind
    /// must match the item (Sharpened, Weighted) and every number of the effect must be in the item's "Use:" text.
    /// </summary>
    private static bool EnchantIsItem(string enchant, Tooltip item)
    {
        if (enchant == item.Name) return true;
        if (enchant.Contains("Sharpened") && !item.Name.Contains("Sharpening")) return false;
        if (enchant.Contains("Weighted") && !item.Name.Contains("Weightstone")) return false;
        if (!enchant.Contains("Sharpened") && !enchant.Contains("Weighted") && !enchant.Contains("Critical") && !enchant.Contains("Undead")) return false;
        var use = Regex.Match(Regex.Replace(item.Html, "<[^>]+>", " "), @"Use:(.*)", RegexOptions.Singleline).Groups[1].Value;
        var numbers = Regex.Matches(enchant, @"\d+").Select(match => match.Value).ToList();
        return numbers.Count > 0 && numbers.All(number => Regex.IsMatch(use, $@"\b{number}\b"));
    }

    private sealed record Tooltip(string Name, string Icon, string Html, string Json);

    private static async Task<Tooltip?> TooltipAsync(string path)
    {
        await Gate.WaitAsync();
        try
        {
            using var response = await Http.GetAsync($"https://nether.wowhead.com/{path}");
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync();
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            return new Tooltip(root.GetProperty("name").GetString() ?? "", root.GetProperty("icon").GetString() + ".jpg",
                root.GetProperty("tooltip").GetString() ?? "", json);
        }
        finally
        {
            Gate.Release();
        }
    }
}

/// <summary>A theory that calls Wowhead: skipped unless LORRGS_LIVE_WOWHEAD=1, so normal runs and CI stay offline.</summary>
public sealed class LiveWowheadTheoryAttribute : TheoryAttribute
{
    public LiveWowheadTheoryAttribute()
    {
        if (Environment.GetEnvironmentVariable("LORRGS_LIVE_WOWHEAD") != "1")
            Skip = "Calls Wowhead: set LORRGS_LIVE_WOWHEAD=1 to run.";
    }
}
