using Lorrgs.Api.Features.RaidCatalog;
using Lorrgs.Api.Features.RaidCatalog.GetCatalog;
using Lorrgs.Api.Features.WorldData;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Lorrgs.Api.Tests;

public sealed class RaidCatalogClientTests
{
    [Fact]
    public async Task AnniversarySunwellIsUnavailable()
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
            .Build();
        var options = new RaidCatalogOptions();
        configuration.Bind(options);
        var client = new RaidCatalogClient(NullLogger<RaidCatalogClient>.Instance, Options.Create(options));
        var catalog = await client.GetCatalogAsync();
        var sunwell = Assert.Single(catalog.Instances["anniversary"], raid => raid.Slug == "sunwellplateau");
        Assert.False(sunwell.IsAvailable);
        Assert.Equal(4, Assert.Single(catalog.Editions, edition => edition.Slug == "anniversary").ActivePhase);
        Assert.All(catalog.Instances["anniversary"].Where(raid => raid.Phase <= 4),
            raid => Assert.True(raid.IsAvailable));
        Assert.All(catalog.Instances.Where(entry => entry.Key != "anniversary").SelectMany(entry => entry.Value),
            raid => Assert.True(raid.IsAvailable));
    }

    [Fact]
    public async Task TheMythicPlusSeasonHasItsOwnDifficultyAndDungeonEncounters()
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
            .Build();
        var options = new RaidCatalogOptions();
        configuration.Bind(options);
        var catalog = await new RaidCatalogClient(NullLogger<RaidCatalogClient>.Instance, Options.Create(options)).GetCatalogAsync();
        var season = Assert.Single(catalog.Instances["retail"], raid => raid.Slug == "mythic-plus-season-2");
        Assert.Equal((10, "Mythic+"), (Assert.Single(season.Difficulties!).Id, season.Difficulties![0].Name));
        Assert.Equal(12993, season.Bosses[0].Id);
        Assert.Null(Assert.Single(catalog.Instances["retail"], raid => raid.Slug == "midnight-season-2").Difficulties);
        Assert.Equal([47, 45, 43, 39], catalog.Instances["retail"].Where(raid => raid.Difficulties is not null && raid.Slug != season.Slug).Select(raid => raid.ZoneId));
        var palace = Assert.Single(catalog.Instances["retail"], raid => raid.Slug == "nerubar-palace");
        Assert.All(palace.Bosses, boss => Assert.True(boss.Mapped));
        Assert.Equal((2902, "ulgrax-the-devourer"), (palace.Bosses[0].Id, palace.Bosses[0].Slug));
        Assert.Equal(33, Assert.Single(catalog.Instances["retail"], raid => raid.Slug == "aberrus").ZoneId);
    }

    [Fact]
    public async Task AnniversaryZulAmanUsesClassicFreshZoneAndOriginalFinalBoss()
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
            .Build();
        var options = new RaidCatalogOptions();
        configuration.Bind(options);
        var client = new RaidCatalogClient(NullLogger<RaidCatalogClient>.Instance, Options.Create(options));

        var catalog = await client.GetCatalogAsync();
        var raid = Assert.Single(catalog.Instances["anniversary"], raid => raid.Slug == "zulaman");

        Assert.Equal(1062, raid.ZoneId);
        Assert.Equal(
            ["Nalorakk", "Akil'zon", "Jan'alai", "Halazzi", "Hex Lord Malacrass", "Zul'jin"],
            raid.Bosses.Select(boss => boss.Name));
        Assert.Equal([101190, 101189, 101191, 101192, 101193, 101194],
            raid.Bosses.Select(boss => boss.Id));
        Assert.Equal(["nalorakk", "akilzon", "janalai", "halazzi", "hex-lord-malacrass", "zuljin"],
            raid.Bosses.Select(boss => boss.Slug));
        Assert.All(raid.Bosses, boss => Assert.True(boss.Mapped));
        foreach (var slug in new[] { "akilzon", "nalorakk", "janalai", "halazzi", "hex-lord-malacrass" })
        {
            var boss = Assert.Single(WorldDataService.Instance.Bosses, boss => boss.NameSlug == slug);
            Assert.Equal($"ui-ej-boss-{slug}.png", boss.Icon);
        }
        Assert.Equal("achievement_boss_zuljin.jpg",
            Assert.Single(WorldDataService.Instance.Bosses, boss => boss.NameSlug == "zuljin").Icon);
    }

    [Fact]
    public async Task ForeverRaidsUseWarcraftLogsZonesAndEncounterIds()
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
            .Build();
        var options = new RaidCatalogOptions();
        configuration.Bind(options);
        var client = new RaidCatalogClient(NullLogger<RaidCatalogClient>.Instance, Options.Create(options));

        var catalog = await client.GetCatalogAsync();

        Assert.Equal("Forever", Assert.Single(catalog.Editions, edition => edition.Slug == "forever").Name);
        var raids = catalog.Instances["forever"];
        Assert.Equal([(3001, "onyxia", "Onyxia"), (3002, "hyjalsummit", "Hyjal Summit"), (3003, "barrowdeeps", "Barrow Deeps")],
            raids.Select(raid => (raid.ZoneId, raid.Slug, raid.Name)));
        Assert.All(raids, raid => Assert.True(raid.IsAvailable));
        var onyxia = Assert.Single(raids[0].Bosses);
        Assert.Equal(251084, onyxia.Id);
        Assert.Equal("Onyxia", onyxia.Name);
        Assert.Equal(13, raids[1].Bosses.Count);
        Assert.Equal(3349, Assert.Single(raids[1].Bosses, boss => boss.Name == "The Wild King").Id);
        Assert.Equal([3489, 3486, 3491, 3483, 3485, 3487, 3484, 3490], raids[2].Bosses.Select(boss => boss.Id));
        Assert.Equal("onyxia", onyxia.Slug);
        Assert.Equal("the-wild-king", Assert.Single(raids[1].Bosses, boss => boss.Name == "The Wild King").Slug);
        Assert.Equal("dellynar-songwood", Assert.Single(raids[2].Bosses, boss => boss.Name == "Del'lynar Songwood").Slug);
        Assert.All(raids.SelectMany(raid => raid.Bosses), boss => Assert.False(string.IsNullOrWhiteSpace(boss.Slug)));
    }

    [Fact]
    public async Task ConfiguredEditionsProvideFrontendMetadataInDisplayOrder()
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
            .Build();
        var options = new RaidCatalogOptions();
        configuration.Bind(options);
        var client = new RaidCatalogClient(NullLogger<RaidCatalogClient>.Instance, Options.Create(options));

        var catalog = await client.GetCatalogAsync();

        Assert.Equal(
            [("forever", "Forever", "forever"), ("anniversary", "Anniversary", "anniversary"),
             ("mop", "Mists of Pandaria", "mop"), ("classic", "Era", "era"),
             ("classic_sod", "Season of Discovery", "classic_sod"), ("retail", "Retail", "retail")],
            catalog.Editions.Select(edition => (edition.Slug, edition.Name, edition.ApiSlug)));
        Assert.DoesNotContain("cata", catalog.Instances.Keys);
        Assert.All(catalog.Editions, edition =>
        {
            Assert.False(string.IsNullOrWhiteSpace(edition.Icon));
            Assert.NotEmpty(edition.ClassIds);
            Assert.Contains(edition.Difficulties, difficulty => difficulty.Id == edition.DefaultDifficultyId);
        });
        var retail = Assert.Single(catalog.Editions, edition => edition.Slug == "retail");
        Assert.Equal(["LFR", "Normal", "Heroic", "Mythic"], retail.Difficulties.Select(difficulty => difficulty.Name));
        Assert.Equal(5, retail.DefaultDifficultyId);
        Assert.Equal(13, retail.ClassIds.Length);
    }

    [Fact]
    public async Task EveryCatalogEditionApiSlugIsAcceptedByTheApi()
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
            .Build();
        var options = new RaidCatalogOptions();
        configuration.Bind(options);
        var client = new RaidCatalogClient(NullLogger<RaidCatalogClient>.Instance, Options.Create(options));

        var catalog = await client.GetCatalogAsync();

        Assert.All(catalog.Editions, edition =>
            Assert.True(Lorrgs.Api.Shared.WorldDataEditions.NormalizeEdition(edition.ApiSlug) is not null,
                $"{edition.Name} ApiSlug '{edition.ApiSlug}' is not a supported API edition"));
    }

    [Fact]
    public async Task HiddenEditionsAreLeftOutOfTheCatalog()
    {
        var options = new RaidCatalogOptions
        {
            Editions =
            [
                new() { Slug = "shown", Name = "Shown", Order = 1 },
                new() { Slug = "hidden", Name = "Hidden", Order = 2, Hidden = true, Raids = [new() { Slug = "raid", Name = "Raid" }] }
            ]
        };
        var client = new RaidCatalogClient(NullLogger<RaidCatalogClient>.Instance, Options.Create(options));

        var catalog = await client.GetCatalogAsync();

        Assert.Equal(["shown"], catalog.Editions.Select(edition => edition.Slug));
        Assert.Equal(["shown"], catalog.Instances.Keys);
    }

    [Fact]
    public async Task ConfiguredEncounterIdsOverrideWorldDataIdsAndSkipBlankBosses()
    {
        var options = new RaidCatalogOptions
        {
            Editions =
            [
                new()
                {
                    Slug = "forever", Name = "Forever", ActivePhase = 1,
                    Raids = [new()
                    {
                        Slug = "onyxia", Name = "Onyxia", ZoneId = 3001, Phase = 1,
                        Bosses = [" ", "QUEEN ANSUREK", "Unknown Boss"], EncounterIds = [1, 251084]
                    }]
                }
            ]
        };
        var client = new RaidCatalogClient(NullLogger<RaidCatalogClient>.Instance, Options.Create(options));

        var bosses = Assert.Single((await client.GetCatalogAsync()).Instances["forever"]).Bosses;

        Assert.Equal([("QUEEN ANSUREK", 251084, true), ("Unknown Boss", 0, false)],
            bosses.Select(boss => (boss.Name, boss.Id, boss.Mapped)));
        Assert.Equal("unknown-boss", bosses[1].Slug);
    }

    [Fact]
    public async Task GetCatalogOrdersEditionsMapsNormalizedBossNamesAndPreservesConfiguration()
    {
        var options = new RaidCatalogOptions
        {
            Editions =
            [
                new() { Slug = "retail", Name = "Retail", Order = 2 },
                new()
                {
                    Slug = "anniversary", Name = "Anniversary", Order = 1, ActivePhase = 1,
                    Raids = [new()
                    {
                        Slug = "zulaman", Name = "Zul'Aman", ZoneId = 1, Phase = 2,
                        Bosses = ["QUEEN ANSUREK", "Unknown Boss", " "]
                    }]
                }
            ]
        };
        var client = new RaidCatalogClient(NullLogger<RaidCatalogClient>.Instance, Options.Create(options));

        var catalog = await client.GetCatalogAsync();

        Assert.Equal(["anniversary", "retail"], catalog.Editions.Select(edition => edition.Slug));
        Assert.Empty(catalog.Instances["RETAIL"]);
        var raid = Assert.Single(catalog.Instances["ANNIVERSARY"]);
        Assert.Equal("anniversary", raid.Edition);
        Assert.Equal("zulaman", raid.Slug);
        Assert.Equal("Zul'Aman", raid.Name);
        Assert.Equal(1, raid.ZoneId);
        Assert.Equal(2, raid.Phase);
        Assert.False(raid.IsAvailable);
        Assert.Equal(2, raid.Bosses.Count);
        Assert.True(raid.Bosses[0].Mapped);
        Assert.True(raid.Bosses[0].Id > 0);
        Assert.Equal("queen-ansurek", raid.Bosses[0].Slug);
        Assert.Equal("QUEEN ANSUREK", raid.Bosses[0].Name);
        Assert.False(raid.Bosses[1].Mapped);
        Assert.Equal(0, raid.Bosses[1].Id);
        Assert.Equal("unknown-boss", raid.Bosses[1].Slug);
        var nextCatalog = await client.GetCatalogAsync();
        Assert.NotSame(catalog, nextCatalog);
        Assert.Equal(catalog.Editions.Select(edition => edition.Slug),
            nextCatalog.Editions.Select(edition => edition.Slug));
    }

    [Fact]
    public async Task EmptyConfigurationProducesEmptyCatalog()
    {
        var client = new RaidCatalogClient(NullLogger<RaidCatalogClient>.Instance,
            Options.Create(new RaidCatalogOptions()));
        var catalog = await client.GetCatalogAsync();
        Assert.Empty(catalog.Editions);
        Assert.Empty(catalog.Instances);
    }

    [Theory]
    [InlineData(0, false, false, false)]
    [InlineData(3, true, false, false)]
    [InlineData(4, true, true, false)]
    [InlineData(5, true, true, true)]
    public async Task ActivePhaseDeterminesRaidAvailability(int activePhase, bool earlier, bool current, bool future)
    {
        var client = new RaidCatalogClient(NullLogger<RaidCatalogClient>.Instance,
            Options.Create(new RaidCatalogOptions
            {
                Editions = [new()
                {
                    Slug = "anniversary", ActivePhase = activePhase,
                    Raids = [new() { Phase = 3 }, new() { Phase = 4 }, new() { Phase = 5 }]
                }]
            }));

        var catalog = await client.GetCatalogAsync();

        Assert.Equal(activePhase, Assert.Single(catalog.Editions).ActivePhase);
        Assert.Equal([earlier, current, future],
            catalog.Instances["anniversary"].Select(raid => raid.IsAvailable));
    }
}
