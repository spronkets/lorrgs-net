using System.Net;
using System.Text.Json;
using Lorrgs.WarcraftLogs.GameData;
using Lorrgs.WarcraftLogs.Services;
using Lorrgs.WarcraftLogs.Services.Breakdown;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace Lorrgs.WarcraftLogs.Tests;

public sealed class RaidMechanicsTests
{
    private const int Tank = 1, Mage = 2, Priest = 3, Boss = 100;

    private static readonly Dictionary<int, string> Abilities = new()
    {
        [10] = "Rain of Fire", [11] = "War Stomp", [12] = "Melee", [28507] = "Haste", [20] = "Haste", [21] = "Master Healthstone",
        [22] = "Create Healthstone", [23] = "Super Mana Potion", [24] = "Dark Rune"
    };

    private static JsonElement Event(object value) => JsonSerializer.SerializeToElement(value);

    private static Lorrgs.WarcraftLogs.Models.Breakdown.RaidMechanics Build(IReadOnlyList<JsonElement>? events, string encounter = "Azgalor") =>
        RaidMechanicsBuilder.Build(new BreakdownInput
        {
            FightStart = 1000,
            FightEnd = 121000,
            SourceId = Mage,
            EncounterName = encounter,
            RaidEvents = events,
            RaidTanks = new HashSet<int> { Tank },
            AbilityNames = Abilities,
            Players = new Dictionary<int, (string Name, string? ClassName)>
            {
                [Tank] = ("Tanky", "Warrior"), [Mage] = ("Mage", "Mage"), [Priest] = ("Priest", "Priest")
            }
        })!;

    [Fact]
    public void RuleHitsAreCountedPerPlayerAndTanksAreExemptFromTankOnlyRules()
    {
        var mechanics = Build([
            Event(new { timestamp = 3000L, type = "damage", sourceID = Boss, targetID = Mage, abilityGameID = 10, amount = 1500.0, absorbed = 100.0 }),
            Event(new { timestamp = 4000L, type = "damage", sourceID = Boss, targetID = Mage, abilityGameID = 11, amount = 1200.0 }),
            Event(new { timestamp = 4000L, type = "damage", sourceID = Boss, targetID = Tank, abilityGameID = 11, amount = 1200.0 }),
            Event(new { timestamp = 4500L, type = "damage", sourceID = Boss, targetID = Mage, abilityGameID = 12, amount = 99.0 }),
            Event(new { timestamp = 5000L, type = "damage", sourceID = Boss, targetID = Boss, abilityGameID = 10, amount = 1.0 })
        ]);

        var rain = mechanics.Rules.Single(rule => rule.Ability == "Rain of Fire");
        Assert.Equal(("avoidable", 2.0, "Mage", 1600.0), (rain.Kind, Assert.Single(rain.Hits).Seconds, rain.Hits[0].Player, rain.Hits[0].Amount));
        var stomp = mechanics.Rules.Single(rule => rule.Ability == "War Stomp");
        Assert.Equal(("tank", "Mage"), (stomp.Role, Assert.Single(stomp.Hits).Player));
        Assert.Equal(["Tanky"], mechanics.Tanks);
    }

    [Fact]
    public void DeathsAndConsumablesAreListedOncePerUse()
    {
        var mechanics = Build([
            Event(new { timestamp = 61000L, type = "death", targetID = Priest, killingAbilityGameID = 10 }),
            Event(new { timestamp = 62000L, type = "death", targetID = Tank, feign = true }),
            Event(new { timestamp = 63000L, type = "death", targetID = Boss }),
            Event(new { timestamp = 64000L, type = "death", targetID = Mage }),
            Event(new { timestamp = 11000L, type = "cast", sourceID = Mage, abilityGameID = 28507 }),
            Event(new { timestamp = 21000L, type = "cast", sourceID = Mage, abilityGameID = 21 }),
            Event(new { timestamp = 21000L, type = "heal", sourceID = Mage, targetID = Mage, abilityGameID = 21, amount = 2500.0 }),
            Event(new { timestamp = 22000L, type = "cast", sourceID = Mage, abilityGameID = 22 }),
            Event(new { timestamp = 31000L, type = "cast", sourceID = Priest, abilityGameID = 23 }),
            Event(new { timestamp = 41000L, type = "cast", sourceID = Priest, abilityGameID = 24 }),
            Event(new { timestamp = 51000L, type = "cast", sourceID = Boss, abilityGameID = 20 })
        ]);

        Assert.Equal([("Priest", (string?)"Rain of Fire", 60.0), ("Mage", null, 63.0)], mechanics.Deaths.Select(death => (death.Player, death.KillingAbility, death.Seconds)));
        Assert.Equal(
            [("Mage", "Haste", "Potion"), ("Mage", "Master Healthstone", "Healthstone"), ("Priest", "Super Mana Potion", "Potion"), ("Priest", "Dark Rune", "Rune")],
            mechanics.Consumables.Select(use => (use.Player, use.Ability, use.Kind)));
    }

    [Fact]
    public void TheFilterAsksForDeathsTheEncountersRulesAndTheReportsConsumables()
    {
        var ids = RaidMechanicsBuilder.ConsumableIds(Abilities, null);
        Assert.Equal([21, 23, 24, 28507], ids);
        Assert.Equal(
            "type = 'death' or (type = 'damage' and ability.name in ('Rain of Fire', 'War Stomp')) or (type in ('cast', 'heal') and ability.id in (21, 23, 24, 28507))",
            RaidMechanicsBuilder.Filter("Azgalor", ids));
        Assert.Equal("type = 'death'", RaidMechanicsBuilder.Filter("Some Retail Boss", []));
        Assert.Null(RaidMechanicsBuilder.KindOf(1, null, null));
        Assert.Null(RaidMechanicsBuilder.KindOf(1, "Flask of Supreme Power", null));
    }

    [Fact]
    public void NoEventsMeansNoMechanicsAndAFightWithoutRulesHasNone()
    {
        Assert.Null(RaidMechanicsBuilder.Build(new BreakdownInput { FightStart = 0, FightEnd = 1, SourceId = 1 }));
        Assert.Empty(Build([], "Some Retail Boss").Rules);
        Assert.True(EncounterRules.HasRules("Azgalor"));
        Assert.True(EncounterRules.HasRules("The Illidari Council"));
        Assert.False(EncounterRules.HasRules("Some Retail Boss"));
        Assert.True(EncounterRules.HasRules("Garrosh Hellscream"));
        Assert.Equal("soak", EncounterRules.Find("Kor'kron Dark Shaman", "Falling Ash")!.Kind);
        Assert.Equal("tank", EncounterRules.Find("Sszorak", "Ravage")!.Role);
        Assert.Equal("avoidable", EncounterRules.Find("Queen Ansurek", "Acid")!.Kind);
        Assert.Null(EncounterRules.Find("Altar of Fangs", "Acid"));
        Assert.Equal(2, EncounterRules.For("Azgalor").Count);
    }

    [Theory]
    [InlineData("anniversary", "tbc")]
    [InlineData("TBC", "tbc")]
    [InlineData("mop", "mop-classic")]
    [InlineData("retail", "retail")]
    [InlineData("The War Within", "retail")]
    [InlineData("era", null)]
    [InlineData("classic_sod", null)]
    [InlineData("forever", null)]
    [InlineData(null, null)]
    public void SocketsAreOnlyCheckedInEditionsWithGems(string? edition, string? section) =>
        Assert.Equal(section, WowheadItemSocketService.Section(edition));

    [Fact]
    public void SocketsAreCountedFromTheTooltip() =>
        Assert.Equal(2, WowheadItemSocketService.CountSockets("""<a class="socket-meta q0">Meta Socket</a><br><a class="socket-yellow q0">Yellow Socket</a>"""));

    [Fact]
    public void ItemSocketKeysCarryBonusIds()
    {
        using var document = JsonDocument.Parse("""[{"id":7,"bonusIDs":[6652,0,10397]},{"id":8},{"id":0},{"id":"x"},5]""");
        var items = document.RootElement.EnumerateArray().ToList();
        Assert.Equal(["7:6652:10397", "8", null, null, null], items.Select(ItemSocketKey.Of));
        Assert.Equal("7?bonus=6652:10397", ItemSocketKey.TooltipPath("7:6652:10397"));
        Assert.Equal("7", ItemSocketKey.TooltipPath("7"));
    }

    [Fact]
    public async Task SocketCountsAreFetchedOnceAndKeptOnDisk()
    {
        WowheadItemSocketService.Reset();
        var root = Directory.CreateTempSubdirectory("sockets").FullName;
        try
        {
            var requests = new List<string>();
            var service = new WowheadItemSocketService(new HttpClient(new StubHandler(requests)), NullLogger<WowheadItemSocketService>.Instance, new Host(root));

            Assert.Null(await service.SocketCountsAsync("era", ["1"], CancellationToken.None));
            var counts = await service.SocketCountsAsync("anniversary", ["30166", "404", "500", "0", "x"], CancellationToken.None);
            Assert.Equal(new Dictionary<string, int> { ["30166"] = 2 }, counts);
            Assert.Contains("https://nether.wowhead.com/tbc/tooltip/item/30166", requests);
            Assert.Equal(3, requests.Count);

            WowheadItemSocketService.Reset();
            requests.Clear();
            var again = new WowheadItemSocketService(new HttpClient(new StubHandler(requests)), NullLogger<WowheadItemSocketService>.Instance, new Host(root));
            Assert.Equal(2, (await again.SocketCountsAsync("tbc", ["30166"], CancellationToken.None))!["30166"]);
            Assert.Empty(requests);

            Assert.Equal(new Dictionary<string, int> { ["7"] = 0, ["7:6652:10397"] = 0 }, await again.SocketCountsAsync("retail", ["7", "7:6652:10397"], CancellationToken.None));
            Assert.Contains("https://nether.wowhead.com/tooltip/item/7", requests);
            Assert.Contains("https://nether.wowhead.com/tooltip/item/7?bonus=6652:10397", requests);

            await File.WriteAllTextAsync(Path.Combine(root, "Data", "cache", "item-sockets", "mop-classic.json"), "not json");
            Assert.Empty((await again.SocketCountsAsync("mop", ["500"], CancellationToken.None))!);
        }
        finally
        {
            WowheadItemSocketService.Reset();
            Directory.Delete(root, true);
        }
    }

    private sealed class StubHandler(List<string> requests) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            lock (requests) requests.Add(url);
            if (url.EndsWith("/404", StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            if (url.EndsWith("/500", StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>") });
            var tooltip = url.EndsWith("/30166", StringComparison.Ordinal)
                ? """<a class="socket-meta q0">Meta</a><a class="socket-yellow q0">Yellow</a>"""
                : "No sockets";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(new { tooltip })) });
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
