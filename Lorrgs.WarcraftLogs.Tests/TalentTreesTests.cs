using System.Text.Json;
using Lorrgs.Tests.TestSupport;
using Lorrgs.WarcraftLogs.GameData;
using Lorrgs.WarcraftLogs.Models;
using Lorrgs.WarcraftLogs.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace Lorrgs.WarcraftLogs.Tests;

public sealed class TalentTreesTests : IDisposable
{
    private readonly TestClientFixture fixture = new();
    public void Dispose() => fixture.Dispose();

    [Theory]
    [InlineData("retail", "retail")]
    [InlineData(" The War Within ", "retail")]
    [InlineData("Forever", "forever")]
    [InlineData("anniversary", null)]
    [InlineData("classic", null)]
    [InlineData("mists", null)]
    [InlineData(null, null)]
    public void OnlyRetailAndForeverHaveTalentTrees(string? edition, string? version)
    {
        Assert.Equal(version, TalentTrees.VersionFor(edition));
        Assert.Equal(version is not null, TalentTrees.HasTalents(edition));
    }

    [Fact]
    public void TreesAreServedPerVersionAndSpec()
    {
        using var arcane = JsonDocument.Parse(TalentTrees.TreeJson("retail", 62)!);
        Assert.Equal(62, arcane.RootElement.GetProperty("spec_id").GetInt32());
        Assert.Contains(arcane.RootElement.GetProperty("nodes").EnumerateArray(),
            node => node.GetProperty("hero_tree").ValueKind == JsonValueKind.String);
        Assert.NotEmpty(arcane.RootElement.GetProperty("node_order").EnumerateArray());

        using var forever = JsonDocument.Parse(TalentTrees.TreeJson("forever", 62)!);
        Assert.Equal([62, 63, 64], forever.RootElement.GetProperty("tabs").EnumerateArray().Select(tab => tab.GetInt32()));
        Assert.Equal(["Arcane", "Fire", "Frost"], forever.RootElement.GetProperty("tab_names").EnumerateArray().Select(tab => tab.GetString()));
        Assert.Equal(("Mage", "Arcane"), (arcane.RootElement.GetProperty("class_name").GetString(), arcane.RootElement.GetProperty("spec_name").GetString()));
        Assert.False(arcane.RootElement.TryGetProperty("tab_names", out _));

        Assert.Null(TalentTrees.TreeJson("retail", 999999));
        Assert.Null(TalentTrees.TreeJson("anniversary", 62));
    }

    [Fact]
    public void TalentsComeFromTheCombatantInfoTalentTreeAtTheirHighestRank()
    {
        using var info = JsonDocument.Parse("""
            {"talentTree":[{"id":10,"rank":2,"nodeID":1},{"id":10,"rank":1,"nodeID":1},{"id":11,"rank":0},{"id":0,"rank":1},{"id":"x"},{"id":12,"rank":"2"},3]}
            """);
        Assert.Equal(new Dictionary<int, int> { [10] = 2 }, TalentTrees.FromCombatantInfo(info.RootElement));
        using var none = JsonDocument.Parse("""[{"talents":[]}, "row"]""");
        Assert.Empty(TalentTrees.FromCombatantInfo(none.RootElement));
        Assert.Empty(TalentTrees.FromCombatantInfo(none.RootElement[0]));
    }

    [Fact]
    public async Task RankedPlayersGetTheirTalentsFromOneBatchedQuery()
    {
        using var handler = new QueueHandler("""
            {"data":{"reportData":{
              "r0":{"p0_0":{"data":[{"talentTree":[{"id":101,"rank":1}]}]},"p0_1":{"data":[]}},
              "r1":null}}}
            """);
        var service = new ReportTimelineService(fixture.CreateClient(handler), NullLogger<ReportTimelineService>.Instance);
        var known = new Dictionary<int, int> { [5] = 1 };
        var first = Report("A", 3, Player("Quote\"Me"), Player("Empty"));
        var second = Report("B", 7, Player("Private"));
        var loaded = Report("C", 2, Player("Known", known));
        var unnamed = Report("D", 4, Player(" "));
        var noFight = Report("E", 0, Player("NoFight"));
        await service.PopulateTalentsAsync([first, second, loaded, unnamed, noFight], "retail", default);

        Assert.Equal(new Dictionary<int, int> { [101] = 1 }, first.Players[0].Talents);
        Assert.Empty(first.Players[1].Talents!);
        Assert.Null(second.Players[0].Talents);
        Assert.Same(known, loaded.Players[0].Talents);
        Assert.Null(unnamed.Players[0].Talents);
        Assert.Null(noFight.Players[0].Talents);

        var request = Assert.Single(handler.Requests);
        var query = request.GetProperty("query").GetString()!;
        Assert.Contains("p0_1: events(fightIDs: $fightp0_1, dataType: CombatantInfo, filterExpression: $filterp0_1, limit: 1)", query);
        Assert.DoesNotContain("r2:", query);
        var variables = request.GetProperty("variables");
        Assert.Equal("A", variables.GetProperty("code0").GetString());
        Assert.Equal("source.name = \"Quote\\\"Me\"", variables.GetProperty("filterp0_0").GetString());
        Assert.Equal(7, variables.GetProperty("fightp1_0")[0].GetInt32());
    }

    [Fact]
    public async Task TalentsAreSkippedWithoutTreesAndLeftUnloadedWhenTheQueryFails()
    {
        using var unused = new QueueHandler();
        var report = Report("A", 3, Player("Player"));
        await new ReportTimelineService(fixture.CreateClient(unused), NullLogger<ReportTimelineService>.Instance)
            .PopulateTalentsAsync([report], "anniversary", default);
        Assert.Equal(0, unused.GraphQlRequests);

        using var failing = new QueueHandler("""{"errors":[{"message":"Internal error"}],"data":null}""");
        await new ReportTimelineService(fixture.CreateClient(failing), NullLogger<ReportTimelineService>.Instance)
            .PopulateTalentsAsync([report], "forever", default);
        Assert.Null(report.Players[0].Talents);

        using var partial = new QueueHandler("""
            {"errors":[{"message":"This report is private","path":["reportData","r1"]}],
             "data":{"reportData":{"r0":{"p0_0":{"data":[{"talentTree":[{"id":9,"rank":3}]}]}},"r1":null}}}
            """);
        var other = Report("B", 1, Player("Other"));
        await new ReportTimelineService(fixture.CreateClient(partial), NullLogger<ReportTimelineService>.Instance)
            .PopulateTalentsAsync([report, other], "retail", default);
        Assert.Equal(new Dictionary<int, int> { [9] = 3 }, report.Players[0].Talents);
        Assert.Null(other.Players[0].Talents);

        using var empty = new QueueHandler("""{"data":{"reportData":null}}""", """{"data":{"reportData":{"r0":{"p0_0":null}}}}""");
        var service = new ReportTimelineService(fixture.CreateClient(empty), NullLogger<ReportTimelineService>.Instance);
        var third = Report("C", 1, Player("Third"));
        await service.PopulateTalentsAsync([third], "retail", default);
        await service.PopulateTalentsAsync([third], "retail", default);
        Assert.Null(third.Players[0].Talents);
    }

    private static RankingPlayer Player(string name, Dictionary<int, int>? talents = null) =>
        new() { Name = name, SpecSlug = "arcane-mage", Talents = talents };

    private static RankingReport Report(string code, int fightId, params RankingPlayer[] players) => new()
    {
        ReportId = code, Title = code,
        Fights = fightId > 0 ? [new RankingFight { FightId = fightId, Name = "Boss" }] : [],
        Players = [.. players]
    };
}
