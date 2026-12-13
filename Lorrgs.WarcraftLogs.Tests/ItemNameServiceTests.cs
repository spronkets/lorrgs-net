using System.Net;
using System.Text.Json;
using Lorrgs.WarcraftLogs.GameData;
using Lorrgs.WarcraftLogs.Services;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace Lorrgs.WarcraftLogs.Tests;

public sealed class ItemNameServiceTests
{
    [Theory]
    [InlineData("forever", "forever/")]
    [InlineData("era", "classic/")]
    [InlineData(null, "classic/")]
    [InlineData("anniversary", "tbc/")]
    [InlineData("mop", "mop-classic/")]
    [InlineData("retail", "")]
    public void SectionsFollowTheEdition(string? edition, string section) =>
        Assert.Equal(section, WowheadItemNameService.Section(edition));

    [Fact]
    public void ParsesTheItemAndTheEnchantMarkedInTheTooltip()
    {
        var json = JsonSerializer.Serialize(new
        {
            name = "Thunderfury, Blessed Blade of the Windseeker",
            tooltip = """<span class="q2"><!--ee0:0:0:0:0:0-->Lesser Mana Oil</span><br>Item Level 80"""
        });
        Assert.Equal(("Thunderfury, Blessed Blade of the Windseeker", "Lesser Mana Oil"), WowheadItemNameService.Parse(json));
        Assert.Equal(("Authority of the Depths", "Authority & Might"),
            WowheadItemNameService.Parse(JsonSerializer.Serialize(new { name = "Authority of the Depths", tooltip = "<!--ee0:0:70:0:0:0-->Authority &amp; Might <br>" })));
        Assert.Equal(("Plain", (string?)null), WowheadItemNameService.Parse(JsonSerializer.Serialize(new { name = "Plain", tooltip = "no enchant" })));
    }

    [Fact]
    public async Task NamesAreFetchedOnceAndKeptOnDisk()
    {
        WowheadItemNameService.Reset();
        var root = Directory.CreateTempSubdirectory("item-names").FullName;
        try
        {
            var requests = new List<string>();
            var service = new WowheadItemNameService(new HttpClient(new StubHandler(requests)), NullLogger<WowheadItemNameService>.Instance, new Host(root));

            var names = await service.NamesAsync("forever", [new(19019, 2646), new(19019, 2625), new(404), new(0, 5)], CancellationToken.None);
            Assert.Equal(new Dictionary<int, string> { [19019] = "Thunderfury" }, names.Items);
            Assert.Equal(new Dictionary<int, string> { [2646] = "Enchant 2646", [2625] = "Enchant 2625" }, names.Enchants);
            Assert.Contains("https://nether.wowhead.com/forever/tooltip/item/19019?ench=2625", requests);
            Assert.Equal(3, requests.Count);

            WowheadItemNameService.Reset();
            requests.Clear();
            var again = new WowheadItemNameService(new HttpClient(new StubHandler(requests)), NullLogger<WowheadItemNameService>.Instance, new Host(root));
            Assert.Equal("Enchant 2625", (await again.NamesAsync("forever", [new(19019, 2625)], CancellationToken.None)).Enchants[2625]);
            Assert.Empty(requests);

            Assert.Equal("Thunderfury", (await again.NamesAsync("retail", [new(19019)], CancellationToken.None)).Items[19019]);
            Assert.Equal(["https://nether.wowhead.com/tooltip/item/19019"], requests);
            Assert.True(File.Exists(Path.Combine(root, "Data", "cache", "item-names", "retail.json")));

            await File.WriteAllTextAsync(Path.Combine(root, "Data", "cache", "item-names", "tbc.json"), "not json");
            WowheadItemNameService.Reset();
            Assert.Empty((await again.NamesAsync("tbc", [new(404)], CancellationToken.None)).Items);
        }
        finally
        {
            WowheadItemNameService.Reset();
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void PotionSpellsNameEveryItemThatSharesThem()
    {
        Assert.Equal("Major Mana Potion", PotionItems.Name("forever", 17531));
        Assert.Equal("Superior Mana Potion or Combat Mana Potion", PotionItems.Name("era", 17530));
        Assert.Equal("Major Healing Potion", PotionItems.Name("anniversary", 17534));
        Assert.Null(PotionItems.Name("forever", 1));
        Assert.Equal(("inv_potion_76.jpg", (string?)null), (PotionItems.Icon("forever", 17531), PotionItems.Icon("forever", 1)));
        Assert.Equal(["Super Healing Potion", "Healing Potion Injector", "Auchenai Healing Potion", "Crystal Healing Potion"], PotionItems.For("anniversary", 28495).Select(item => item.Name));
        Assert.Empty(PotionItems.For("forever", 1));
    }

    [Fact]
    public void EachEditionHasItsOwnPotions()
    {
        // WoW Forever has the Classic potions under its own names, and none of the Burning Crusade's.
        Assert.Equal("Lesser Healing Potion", PotionItems.Name("forever", 440));
        Assert.Equal("Minor Discolored Healing Potion", PotionItems.Name("forever", 1244863)); // its own spell in Forever
        Assert.Null(PotionItems.Name("era", 1244863));
        Assert.Equal("Lesser Healing Potion or Discolored Healing Potion", PotionItems.Name("era", 440));
        Assert.Empty(PotionItems.For("forever", 28495));
        Assert.Empty(PotionItems.For("era", 28495));
        Assert.Empty(PotionItems.For("retail", 17531));
        Assert.Empty(PotionItems.For(null, 17531));
    }

    [Fact]
    public void WeaponEnhancementsNameTheirOilOrStone()
    {
        Assert.Equal(new GameItem(20747, "Lesser Mana Oil", "inv_potion_99.jpg"), WeaponEnhancementItems.For("forever", 2625));
        Assert.Equal("Dense Sharpening Stone", WeaponEnhancementItems.For("era", 1643)!.Name);
        Assert.Equal("Adamantite Sharpening Stone", WeaponEnhancementItems.For("anniversary", 2713)!.Name);
        Assert.Null(WeaponEnhancementItems.For("forever", 2713)); // a Burning Crusade stone, not in Forever
        Assert.Null(WeaponEnhancementItems.For("retail", 2625));
        Assert.Null(WeaponEnhancementItems.For("forever", 1));
    }

    private sealed class StubHandler(List<string> requests) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            lock (requests) requests.Add(url);
            if (url.Contains("/404", StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            var enchant = request.RequestUri.Query.StartsWith("?ench=", StringComparison.Ordinal) ? request.RequestUri.Query[6..] : null;
            var tooltip = enchant is null ? "Item Level 80" : $"<!--ee0:0:0:0:0:0-->Enchant {enchant}<br>";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { name = "Thunderfury", tooltip }))
            });
        }
    }

    private sealed class Host(string root) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Test";
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
