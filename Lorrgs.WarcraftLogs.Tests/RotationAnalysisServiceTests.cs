using System.Text.Json;
using Lorrgs.Tests.TestSupport;
using Lorrgs.WarcraftLogs.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace Lorrgs.WarcraftLogs.Tests;

public sealed class RotationAnalysisServiceTests : IDisposable
{
    private readonly TestClientFixture fixture = new();
    public void Dispose() => fixture.Dispose();

    [Fact]
    public async Task AnalyzePaginatesSortsAndSummarizesCastsWithMedianIntervals()
    {
        using var handler = new QueueHandler(Metadata(), Page([
            Event(7000, 1, "Strike"), Event(1000, 1, "Strike"), Event(4000, 2, "Heal")
        ], 8000.2), Page([Event(16000, 1, "Strike"), Event(11000, 1, "Strike")]), Page([]));
        var result = await Service(handler).AnalyzeAsync(new() { ReportCode = "  report  ", SourceId = 7 });

        Assert.Equal("report", result.ReportCode);
        Assert.Equal(1, result.FightId);
        Assert.Equal("Boss", result.FightName);
        Assert.Equal("Player", result.PlayerName);
        Assert.Equal(7, result.SourceId);
        Assert.Equal("Retribution", result.SpecHint);
        Assert.Equal("dps", result.RoleHint);
        Assert.Equal("Expansion", result.GameExpansionHint);
        Assert.Equal(60, result.FightDurationSeconds);
        Assert.Equal(5, result.CastsPerMinute);
        Assert.Equal(new long[] { 1000, 4000, 7000, 11000, 16000 }, result.RotationTimeline.Select(point => point.Timestamp));
        var strike = Assert.Single(result.AbilitySummary, ability => ability.SpellId == 1);
        Assert.Equal(4, strike.CastCount);
        Assert.Equal(80, strike.SharePercent);
        Assert.Equal(5, strike.MedianIntervalSeconds);
        Assert.Null(Assert.Single(result.AbilitySummary, ability => ability.SpellId == 2).MedianIntervalSeconds);
        var request = handler.Requests[2].GetProperty("variables");
        Assert.Equal(8001, request.GetProperty("startTime").GetInt64());
        Assert.Equal(61000, request.GetProperty("endTime").GetInt64());
        Assert.Equal(7, request.GetProperty("sourceId").GetInt32());
        Assert.Equal(1, request.GetProperty("fightIds")[0].GetInt32());
    }

    [Fact]
    public async Task AnalyzeBuildsPhaseAwareRotationSummariesFromPhaseTransitions()
    {
        const string fights = """
            [{"id":1,"name":"Boss","startTime":1000,"endTime":61000,"kill":true,
              "phaseTransitions":[{"id":2,"startTime":21000},{"id":3,"startTime":41000}]}]
            """;
        using var handler = new QueueHandler(
            Metadata(fights),
            Page([
                Event(2000, 101, "Strike"),
                Event(5000, 102, "Judgment"),
                Event(23000, 201, "Crusader Strike"),
                Event(26000, 202, "Consecration"),
                Event(43000, 301, "Avenging Wrath"),
                Event(45000, 302, "Potion")
            ]),
            Page([]));

        var result = await Service(handler).AnalyzeAsync(new() { ReportCode = "report", FightId = 1 });

        Assert.Equal(new[] { 1, 2, 3 }, result.Phases.Select(phase => (int)phase.Id).ToArray());
        Assert.Equal(3, result.PhaseSummaries.Count);
        Assert.Contains(result.Notes, note => note.Contains("Phase-aware rotation summary"));
        Assert.Equal(1, result.PhaseSummaries[0].PhaseId);
        Assert.Equal(2, result.PhaseSummaries[1].PhaseId);
        Assert.Equal(3, result.PhaseSummaries[2].PhaseId);
        Assert.Contains("spell #101", result.PhaseSummaries[0].RotationPattern);
        Assert.Contains("spell #201", result.PhaseSummaries[1].RotationPattern);
        Assert.Contains("spell #301", result.PhaseSummaries[2].RotationPattern);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(20000, 10000)]
    public async Task AnalyzeClampsUpstreamEventLimit(int requested, int expected)
    {
        using var handler = new QueueHandler(Metadata(), Page([]), Page([]));
        await Service(handler).AnalyzeAsync(new() { ReportCode = "report", EventLimit = requested });
        Assert.Equal(expected, handler.Requests[1].GetProperty("variables").GetProperty("limit").GetInt32());
        Assert.Equal(3, handler.GraphQlRequests);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1000)]
    public async Task AnalyzeStopsWhenPaginationFailsToAdvance(double nextTimestamp)
    {
        using var handler = new QueueHandler(Metadata(), Page([Event(1000, 1, "Strike")], nextTimestamp), Page([]));
        var result = await Service(handler).AnalyzeAsync(new() { ReportCode = "report" });
        Assert.Single(result.RotationTimeline);
        Assert.Equal(3, handler.GraphQlRequests);
    }

    [Fact]
    public async Task AnalyzeStopsAtEventLimitAndBoundsResponseTimelineAndAbilitySummary()
    {
        using var handler = new QueueHandler(Metadata(),
            Page(Enumerable.Range(0, 240).Select(i => Event(i + 1000, i % 30, $"Spell {i % 30}")), 2000),
            Page([]));
        var result = await Service(handler).AnalyzeAsync(new() { ReportCode = "report", EventLimit = 100 });
        Assert.Equal(200, result.RotationTimeline.Count);
        Assert.Equal(20, result.AbilitySummary.Count);
        Assert.Equal(240, result.CastsPerMinute);
        Assert.Equal(3, handler.GraphQlRequests);
    }

    [Theory]
    [InlineData(30, 8, 85, 490, 98, "optimal")]
    [InlineData(18, 4, 60, null, 60, "needs_improvement")]
    [InlineData(10, 3, 40, 530, 40, "needs_improvement")]
    [InlineData(0, 0, null, null, 40, "needs_context")]
    [InlineData(25, 4, 70, 499, 78, "optimal")]
    public async Task AnalyzeScoresActivityAbilityBreadthParseAndGear(
        int casts, int abilities, int? percentile, int? itemLevel, int score, string verdict)
    {
        using var handler = new QueueHandler(Metadata(),
            Page(Enumerable.Range(0, casts).Select(i => Event(i * 1000 + 1000, i % abilities, $"Spell {i % abilities}"))),
            Page([]));
        var result = await Service(handler).AnalyzeAsync(new()
        {
            ReportCode = "report", ParsePercentile = percentile, ItemLevel = itemLevel
        });
        Assert.Equal(score, result.Score);
        Assert.Equal(verdict, result.Verdict);
        Assert.Equal(percentile, result.ParsePercentile);
        Assert.Equal(itemLevel, result.ItemLevel);
        Assert.NotEmpty(result.Notes);
        if (percentile is null) Assert.Contains(result.Notes, note => note.Contains("heuristic-only and capped"));
        if (itemLevel >= 520) Assert.Contains(result.Notes, note => note.Contains("High-ilvl underperformance warning"));
    }

    [Theory]
    [InlineData("Holy", "healer")]
    [InlineData("Restoration", "healer")]
    [InlineData("Discipline", "healer")]
    [InlineData("Mistweaver", "healer")]
    [InlineData("Preservation", "healer")]
    [InlineData("Protection", "tank")]
    [InlineData("Blood", "tank")]
    [InlineData("Guardian", "tank")]
    [InlineData("Vengeance", "tank")]
    [InlineData("Brewmaster", "tank")]
    [InlineData("Retribution", "dps")]
    public async Task AnalyzeInfersRoleFromSelectedActor(string spec, string role)
    {
        using var handler = new QueueHandler(Metadata(actors: $$"""[{"id":7,"name":"Player","subType":"{{spec}}"}]"""), Page([]), Page([]));
        var result = await Service(handler).AnalyzeAsync(new() { ReportCode = "report", PlayerName = "pLaYeR" });
        Assert.Equal(spec, result.SpecHint);
        Assert.Equal(role, result.RoleHint);
    }

    [Theory]
    [InlineData("Holy", "dataType: Healing")]
    [InlineData("Retribution", "dataType: DamageDone")]
    public async Task AnalyzeUsesRoleAppropriateThroughputQuery(string spec, string expectedDataType)
    {
        using var handler = new QueueHandler(
            Metadata(actors: $$"""[{"id":7,"name":"Player","subType":"{{spec}}"}]"""),
            Page([]),
            Page([]));

        await Service(handler).AnalyzeAsync(new() { ReportCode = "report" });

        var throughputQuery = handler.Requests[2].GetProperty("query").GetString();
        Assert.Contains(expectedDataType, throughputQuery);
    }

    [Fact]
    public async Task AnalyzeInfersHealerRoleFromThroughputWhenSpecIsClassOnly()
    {
        using var handler = new QueueHandler(
            Metadata(actors: """[{"id":7,"name":"Player","subType":"Shaman"}]"""),
            Page([Event(1000, 101, "Spell 101")]),
            Page([ThroughputEvent(2000, 1064, "Chain Heal", 12000)]),
            Page([ThroughputEvent(2500, 403, "Lightning Bolt", 2000)]));

        var result = await Service(handler).AnalyzeAsync(new() { ReportCode = "report" });

        Assert.Equal("healer", result.RoleHint);
        Assert.Contains(result.Notes, note => note.Contains("Detected healer playstyle"));
        Assert.Equal(4, handler.GraphQlRequests);
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(1, 1)]
    public async Task AnalyzePrefersLongestKillUnlessFightIsExplicit(int? requestedFight, int expectedFight)
    {
        const string fights = """
            [{"id":1,"name":"Long wipe","startTime":0,"endTime":120000,"kill":false},
             {"id":2,"name":"Long kill","startTime":1000,"endTime":61000,"kill":true},
             {"id":3,"name":"Short kill","startTime":0,"endTime":10000,"kill":true},
             {"id":4,"name":"Invalid","startTime":5,"endTime":4}]
            """;
        using var handler = new QueueHandler(Metadata(fights), Page([]), Page([]));
        var result = await Service(handler).AnalyzeAsync(new() { ReportCode = "report", FightId = requestedFight });
        Assert.Equal(expectedFight, result.FightId);
    }

    [Fact]
    public async Task AnalyzeWithoutKillsChoosesLongestPullAndUsesFallbackMetadata()
    {
        using var handler = new QueueHandler(Metadata(
            """[{"id":1,"name":"Short","startTime":0,"endTime":100},{"id":2,"name":null,"startTime":0,"endTime":500}]""",
            """[{"ignored":true},{"id":8,"name":null}]""", zone: "{}"), Page([]), Page([]));
        var result = await Service(handler).AnalyzeAsync(new() { ReportCode = "report" });
        Assert.Equal(2, result.FightId);
        Assert.Equal("Unknown", result.FightName);
        Assert.Equal("", result.PlayerName);
        Assert.Equal("Unknown", result.SpecHint);
        Assert.Null(result.GameExpansionHint);
        Assert.Equal(1, result.FightDurationSeconds);
    }

    [Fact]
    public async Task AnalyzeSkipsIncompleteEventsAndProvidesAbilityAndTypeFallbacks()
    {
        using var handler = new QueueHandler(Metadata(), """
            {"data":{"reportData":{"report":{"events":{"data":[
              {"timestamp":1},{"abilityGameID":"bad","timestamp":2},{"abilityGameID":7},
              {"abilityGameID":8,"timestamp":1000},
              {"abilityGameID":9,"timestamp":2000,"ability":{"name":null},"type":"cast"}
            ]}}}}}
            """, Page([]));
        var result = await Service(handler).AnalyzeAsync(new() { ReportCode = "report" });
        Assert.Equal(2, result.RotationTimeline.Count);
        Assert.Equal("Spell:8", result.RotationTimeline[0].Ability);
        Assert.Equal("cast", result.RotationTimeline[0].EventType);
        Assert.Equal("Unknown", result.RotationTimeline[1].Ability);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"reportData\":{}}")]
    [InlineData("{\"reportData\":{\"report\":{}}}")]
    [InlineData("{\"reportData\":{\"report\":{\"events\":{}}}}")]
    [InlineData("{\"reportData\":{\"report\":{\"events\":{\"data\":{}}}}}")]
    public async Task AnalyzeMissingEventCollectionsProduceEmptyAnalysis(string payload)
    {
        using var handler = new QueueHandler(Metadata(), $$"""{"data":{{payload}}}""", Page([]));
        var result = await Service(handler).AnalyzeAsync(new() { ReportCode = "report" });
        Assert.Empty(result.RotationTimeline);
        Assert.Empty(result.AbilitySummary);
        Assert.Equal(0, result.CastsPerMinute);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task AnalyzeRejectsBlankReportCodesWithoutNetworkRequests(string reportCode)
    {
        using var handler = new QueueHandler();
        await Assert.ThrowsAsync<ArgumentException>(() => Service(handler).AnalyzeAsync(new() { ReportCode = reportCode }));
        Assert.Equal(0, handler.GraphQlRequests);
    }

    [Theory]
    [InlineData("{}", "Report not found")]
    [InlineData("{\"reportData\":{}}", "Report not found")]
    [InlineData("{\"reportData\":{\"report\":null}}", "Report not found")]
    [InlineData("{\"reportData\":{\"report\":{}}}", "No fights found")]
    [InlineData("{\"reportData\":{\"report\":{\"fights\":[]}}}", "No valid fights")]
    [InlineData("{\"reportData\":{\"report\":{\"fights\":[{\"id\":1,\"name\":\"Bad\",\"startTime\":5,\"endTime\":4}]}}}", "No valid fights")]
    [InlineData("{\"reportData\":{\"report\":{\"fights\":[{\"id\":1,\"name\":\"Boss\",\"startTime\":0,\"endTime\":10}]}}}", "No actors found")]
    [InlineData("{\"reportData\":{\"report\":{\"fights\":[{\"id\":1,\"name\":\"Boss\",\"startTime\":0,\"endTime\":10}],\"masterData\":{\"actors\":[]}}}}", "No players found")]
    public async Task AnalyzeSurfacesMissingMetadataErrors(string metadata, string expectedMessage)
    {
        using var handler = new QueueHandler($$"""{"data":{{metadata}}}""");
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Service(handler).AnalyzeAsync(new() { ReportCode = "report" }));
        Assert.Contains(expectedMessage, failure.Message);
        Assert.Equal(1, handler.GraphQlRequests);
    }

    [Theory]
    [InlineData(99, null, null, "Fight id 99")]
    [InlineData(null, 99, null, "sourceId 99")]
    [InlineData(null, null, "Missing", "Player 'Missing'")]
    public async Task AnalyzeSurfacesExplicitSelectionErrors(int? fightId, int? sourceId, string? name, string message)
    {
        using var handler = new QueueHandler(Metadata());
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => Service(handler).AnalyzeAsync(
            new() { ReportCode = "report", FightId = fightId, SourceId = sourceId, PlayerName = name }));
        Assert.Contains(message, failure.Message);
        Assert.Equal(1, handler.GraphQlRequests);
    }

    [Fact]
    public async Task AnalyzeCountsCastBarSpellsOnceAndLeavesTheBreakdownOutUnlessAsked()
    {
        using var handler = new QueueHandler(Metadata(), Page([
            new { timestamp = 2000L, abilityGameID = 5, ability = new { name = "Bolt" }, type = "begincast" },
            new { timestamp = 4000L, abilityGameID = 5, ability = new { name = "Bolt" }, type = "cast" }
        ]), Page([]));

        var result = await Service(handler).AnalyzeAsync(new() { ReportCode = "report" });

        Assert.Equal(1, Assert.Single(result.AbilitySummary).CastCount);
        Assert.Equal(1, result.CastsPerMinute);
        Assert.Equal("cast", Assert.Single(result.RotationTimeline).EventType);
        Assert.Null(result.Breakdown);
        Assert.Equal(3, handler.GraphQlRequests);
    }

    [Fact]
    public async Task AnalyzeBuildsTheBreakdownFromCombatantInfoBuffsResourcesAndHits()
    {
        const string fights = """[{"id":1,"name":"Boss","startTime":1000,"endTime":61000,"kill":true}]""";
        const string actors = """[{"id":7,"name":"Player","subType":"Hunter","type":"Hunter"}]""";
        using var handler = new QueueHandler(
            Metadata(fights, actors),
            Page([
                new { timestamp = 2000L, abilityGameID = 5, ability = new { name = "Aimed Shot" }, type = "begincast" },
                new
                {
                    timestamp = 5000L, abilityGameID = 5, ability = new { name = "Aimed Shot" }, type = "cast",
                    classResources = new object[] { new { amount = 1000, max = 2000, type = 0, cost = 300 }, new { amount = 5 } }
                },
                new { timestamp = 6000L, abilityGameID = 0, ability = new { name = "Unknown" }, type = "cast" },
                new { timestamp = 7000L, abilityGameID = 20572, ability = new { name = "Blood Fury" }, type = "cast" }
            ]),
            Page([]), // a Hunter's role is unknown, so healing is checked first
            Page([
                new { timestamp = 5100L, abilityGameID = 5, ability = new { name = "Aimed Shot" }, amount = 900.0, hitType = 2, type = "damage" },
                new { timestamp = 9000L, abilityGameID = 5, ability = new { name = "Aimed Shot" }, amount = 100.0, hitType = 1, type = "damage" }
            ]),
            Page([new { timestamp = 1000L, type = "combatantinfo", expansion = "forever", gear = new object[] { new { id = 10, itemLevel = 60, icon = "helm.jpg", permanentEnchant = 2583, temporaryEnchant = 2625 } }, auras = Array.Empty<object>() }]),
            Page([new { timestamp = 3000L, type = "applybuff", abilityGameID = 3045, sourceID = 7 }], 3000.4),
            Page([new { timestamp = 4000L, type = "removebuff", abilityGameID = 3045, sourceID = 7 }]),
            Page([new { timestamp = 7000L, type = "resourcechange", abilityGameID = 60, resourceChangeType = 0, resourceChange = 500, waste = 0, maxResourceAmount = 2000 }]),
            Page([
                new { timestamp = 20000L, type = "damage", sourceID = 7, targetID = 7, abilityGameID = 5, amount = 300.0, hitPoints = 70, maxHitPoints = 100 },
                new { timestamp = 21000L, type = "death", sourceID = 7, targetID = 7, abilityGameID = 5, amount = 0.0, hitPoints = 0, maxHitPoints = 100 }
            ]),
            Page([new { sourceID = 7, type = "combatantinfo", gear = new object[] { new { id = 10, itemLevel = 60, icon = "helm.jpg" } }, auras = Array.Empty<object>() }]),
            JsonSerializer.Serialize(new
            {
                data = new
                {
                    reportData = new
                    {
                        report = new
                        {
                            playerDetails = new { data = new { playerDetails = new { tanks = new[] { new { id = 7, name = "Player", specs = new[] { new { spec = "Marksmanship" } } } } } } },
                            masterData = new { abilities = new object[] { new { gameID = 5, name = "Aimed Shot" }, new { gameID = 28507, name = "Haste" }, new { gameID = 27230, name = "Create Healthstone" } } }
                        }
                    }
                }
            }),
            // the player's server and the guild's faction and region, then their character's faction
            JsonSerializer.Serialize(new
            {
                data = new
                {
                    reportData = new
                    {
                        report = new
                        {
                            guild = new { faction = new { name = "Alliance" }, server = new { region = new { slug = "us" } } },
                            masterData = new { actors = new[] { new { id = 7, server = "Mal'Ganis" } } }
                        }
                    }
                }
            }),
            JsonSerializer.Serialize(new { data = new { characterData = new { character = new { faction = new { name = "Horde" } } } } }),
            Page([
                new { timestamp = 21000L, type = "death", sourceID = 7, targetID = 7, killingAbilityGameID = 5 },
                new { timestamp = 6000L, type = "cast", sourceID = 7, targetID = 7, abilityGameID = 28507 }
            ]));

        var sockets = new FakeSockets(new Dictionary<string, int> { ["10"] = 1 });
        var names = new FakeNames();
        var tooltips = new FakeTooltips();
        var result = await new RotationAnalysisService(NullLogger<RotationAnalysisService>.Instance, fixture.CreateClient(handler), sockets, names, tooltips).AnalyzeAsync(new() { ReportCode = "report", IncludeBreakdown = true, Edition = "era" });

        var breakdown = Assert.IsType<Lorrgs.WarcraftLogs.Models.Breakdown.PlayerBreakdown>(result.Breakdown);
        Assert.Equal([new(4, 5, 3), new(6, 20572, null)], breakdown.Casts);
        var aimed = Assert.Single(breakdown.Abilities, ability => ability.Ability == "Aimed Shot");
        Assert.Equal((1, 1000.0, 50.0), (aimed.Casts, aimed.Amount, aimed.CritPercent!.Value));
        var mana = Assert.Single(breakdown.Resources);
        Assert.Equal((300.0, 500.0, 700.0), (mana.Spent, mana.Gained, mana.Lowest));
        Assert.Equal("Head", Assert.Single(breakdown.Character!.Gear).SlotName);
        Assert.Equal([new(2, 3)], Assert.Single(breakdown.Buffs).Windows);
        Assert.Equal(14, handler.GraphQlRequests);
        Assert.Equal(["Head"], breakdown.Character!.EmptySocketSlots);
        Assert.Equal(["Head"], Assert.Single(breakdown.RaidAudit).EmptySocketSlots);
        // The page had Era selected, but the log was recorded in Forever: Forever's data is used.
        Assert.Equal("forever", sockets.Edition);
        Assert.Equal("forever", names.Edition);
        Assert.Equal([new(10, 2583), new(10, 2625)], names.Lookups);
        Assert.Equal(("Helm 10", "Enchant 2583", "Lesser Mana Oil"), (breakdown.Character.Gear[0].Name, breakdown.Character.Gear[0].PermanentEnchantName, breakdown.Character.Gear[0].TemporaryEnchantName));
        Assert.Equal("type = 'death' or (type in ('cast', 'heal') and ability.id in (28507))", handler.Requests[13].GetProperty("variables").GetProperty("filter").GetString());
        var mechanics = breakdown.RaidMechanics!;
        Assert.Equal(("Player", "Aimed Shot"), (Assert.Single(mechanics.Deaths).Player, mechanics.Deaths[0].KillingAbility));
        Assert.Equal(("Haste", "Potion", 5.0), (Assert.Single(mechanics.Consumables).Ability, mechanics.Consumables[0].Kind, mechanics.Consumables[0].Seconds));
        Assert.Equal(["Player"], mechanics.Tanks);
        var survival = breakdown.Survival!;
        Assert.Equal(300, survival.DamageTaken);
        Assert.Equal(20, Assert.Single(survival.Deaths).Seconds);
        Assert.Equal("Player", Assert.Single(breakdown.RaidAudit).Name);
        Assert.Equal("target.name = 'Player' and type in ('damage', 'heal', 'death')", handler.Requests[8].GetProperty("variables").GetProperty("filter").GetString());
        var buffsRequest = handler.Requests[5].GetProperty("query").GetString()!;
        Assert.Contains("targetID: $sourceId", buffsRequest);
        Assert.Contains("includeResources: true", handler.Requests[1].GetProperty("query").GetString()!);
        Assert.Equal(3001, handler.Requests[6].GetProperty("variables").GetProperty("startTime").GetInt64());
        Assert.Equal("Hunter", result.SpecHint);
        // No talents in this log: the spec is the one Warcraft Logs gives for the player
        Assert.Equal("Marksmanship", breakdown.Character.SpecName);
        // Blood Fury tells an Orc, and the Horde; the Forever Orc Hunter's racials come with Wowhead's descriptions
        Assert.Equal(("Orc", "Blood Fury", "Horde", "racial"),
            (breakdown.Character.Race, breakdown.Character.RaceAbility, breakdown.Character.Faction, breakdown.Character.FactionSource));
        Assert.Equal("forever", tooltips.Edition);
        Assert.Equal([20572, 20573, 20576, 1299026], breakdown.Character.RacialTraits.Select(trait => trait.SpellId));
        Assert.Equal(("Spell 20572", "Does 20572", 1), (breakdown.Character.RacialTraits[0].Name, breakdown.Character.RacialTraits[0].Description, breakdown.Character.RacialTraits[0].Casts));
        Assert.Equal(0, breakdown.Character.RacialTraits[1].Casts);
        var character = handler.Requests[12].GetProperty("variables");
        Assert.Equal(("Player", "malganis", "us"), (character.GetProperty("name").GetString(), character.GetProperty("serverSlug").GetString(), character.GetProperty("serverRegion").GetString()));
    }

    [Fact]
    public async Task TheFactionComesFromTheCharacterThenTheGuild()
    {
        const string fights = """[{"id":1,"name":"Boss","startTime":1000,"endTime":61000,"kill":true}]""";
        const string actors = """[{"id":7,"name":"Player","subType":"Hunter","type":"Hunter"}]""";
        string Report(string? server) => JsonSerializer.Serialize(new
        {
            data = new
            {
                reportData = new
                {
                    report = new
                    {
                        guild = new { faction = new { name = "Alliance" }, server = new { region = new { slug = "eu" } } },
                        masterData = new { actors = new[] { new { id = 7, server } } }
                    }
                }
            }
        });
        var character = JsonSerializer.Serialize(new { data = new { characterData = new { character = new { faction = new { name = "Horde" } } } } });
        var unknown = JsonSerializer.Serialize(new { data = new { characterData = new { character = (object?)null } } });

        async Task<Lorrgs.WarcraftLogs.Models.Breakdown.CharacterBreakdown?> Analyze(string code, params string[] faction)
        {
            using var handler = new QueueHandler([
                Metadata(fights, actors), Page([]), Page([]), Page([]),
                Page([new { timestamp = 1000L, type = "combatantinfo", gear = new object[] { new { id = 10, itemLevel = 60 } }, auras = Array.Empty<object>() }]),
                Page([]), Page([]), Page([]), Page([]), """{"data":{}}""", ..faction, Page([])]);
            return (await Service(handler).AnalyzeAsync(new() { ReportCode = code, IncludeBreakdown = true })).Breakdown!.Character;
        }

        var found = await Analyze("character", Report("Area 52"), character);
        Assert.Equal(("Horde", "character"), (found!.Faction, found.FactionSource));
        // (each case its own report and server: the client caches lookups)
        var guild = await Analyze("guild", Report("Stormrage"), unknown);
        Assert.Equal(("Alliance", "guild"), (guild!.Faction, guild.FactionSource));
        // without a server there is no character to look up
        var serverless = await Analyze("serverless", Report(null));
        Assert.Equal(("Alliance", "guild"), (serverless!.Faction, serverless.FactionSource));
        Assert.Null(serverless.Race);
        Assert.Empty(serverless.RacialTraits);
    }

    [Theory]
    [InlineData("""{"type":"Player","subType":"Hunter"}""", "Hunter")]
    [InlineData("""{"type":"Hunter","subType":"Hunter"}""", "Hunter")]
    [InlineData("""{"type":"Warlock"}""", "Warlock")]
    [InlineData("""{"subType":"Mage"}""", "Mage")]
    [InlineData("""{"type":"Player"}""", "")]
    public void TheActorsClassIsItsSubTypeNotPlayer(string actor, string className) =>
        Assert.Equal(className, RotationAnalysisService.ActorClass(JsonSerializer.Deserialize<System.Text.Json.JsonElement>(actor)));

    [Theory]
    [InlineData("Mal'Ganis", "malganis")]
    [InlineData("Burning Blade", "burning-blade")]
    [InlineData("Area 52", "area-52")]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void ServerSlugsAreWarcraftLogsOwn(string? server, string? slug) =>
        Assert.Equal(slug, RotationAnalysisService.ServerSlug(server));

    [Fact]
    public void PlayerDetailsSpecsAreNamesOrObjects()
    {
        static System.Text.Json.JsonElement Player(object value) => JsonSerializer.SerializeToElement(value);
        Assert.Equal("Survival", RotationAnalysisService.FirstSpec(Player(new { specs = new[] { "Survival" } })));
        Assert.Equal("BeastMastery", RotationAnalysisService.FirstSpec(Player(new { specs = new object[] { new { count = 1 }, new { spec = "BeastMastery" } } })));
        Assert.Null(RotationAnalysisService.FirstSpec(Player(new { specs = Array.Empty<string>() })));
        Assert.Null(RotationAnalysisService.FirstSpec(Player(new { name = "Player" })));
    }

    [Fact]
    public async Task AnalyzeBreakdownCopesWithMissingEventPayloads()
    {
        using var handler = new QueueHandler(Metadata(), Page([]), Page([]), """{"data":{}}""", Page([], 0), Page([]), Page([]), """{"data":{}}""", """{"data":{}}""", """{"data":{}}""", """{"data":{}}""");
        var result = await Service(handler).AnalyzeAsync(new() { ReportCode = "report", IncludeBreakdown = true });
        Assert.Null(result.Breakdown!.Character);
        Assert.Empty(result.Breakdown.Buffs);
        Assert.Null(result.Breakdown.Survival);
        Assert.Empty(result.Breakdown.RaidAudit);
        Assert.Empty(result.Breakdown.RaidMechanics!.Deaths);
        Assert.Equal(11, handler.GraphQlRequests);
    }

    [Fact]
    public void IncomingFilterEscapesTheName() =>
        Assert.Equal("target.name = 'O\\'Brien\\\\' and type in ('damage', 'heal', 'death')", RotationAnalysisService.IncomingFilter("O'Brien\\"));

    private sealed class FakeTooltips : ISpellTooltipService
    {
        public string? Edition { get; private set; }

        public Task<IReadOnlyDictionary<int, SpellTooltip>> TooltipsAsync(string? edition, IReadOnlyCollection<int> spellIds, CancellationToken cancellationToken)
        {
            Edition = edition;
            return Task.FromResult<IReadOnlyDictionary<int, SpellTooltip>>(
                spellIds.ToDictionary(id => id, id => new SpellTooltip($"Spell {id}", null, $"Does {id}", null)));
        }
    }

    private sealed class FakeSockets(IReadOnlyDictionary<string, int> counts) : IItemSocketService
    {
        public string? Edition { get; private set; }

        public Task<IReadOnlyDictionary<string, int>?> SocketCountsAsync(string? edition, IReadOnlyCollection<string> itemKeys, CancellationToken cancellationToken)
        {
            Edition = edition;
            return Task.FromResult<IReadOnlyDictionary<string, int>?>(counts);
        }
    }

    private sealed class FakeNames : IItemNameService
    {
        public string? Edition { get; private set; }
        public ItemNameLookup[] Lookups { get; private set; } = [];

        public Task<ItemNames> NamesAsync(string? edition, IReadOnlyCollection<ItemNameLookup> lookups, CancellationToken cancellationToken)
        {
            (Edition, Lookups) = (edition, lookups.ToArray());
            return Task.FromResult(new ItemNames(
                lookups.Select(lookup => lookup.ItemId).Distinct().ToDictionary(id => id, id => $"Helm {id}"),
                lookups.Where(lookup => lookup.EnchantId is not null).ToDictionary(lookup => lookup.EnchantId!.Value, lookup => $"Enchant {lookup.EnchantId}")));
        }
    }

    private RotationAnalysisService Service(QueueHandler handler) =>
        new(NullLogger<RotationAnalysisService>.Instance, fixture.CreateClient(handler));

    private static string Metadata(
        string fights = """[{"id":1,"name":"Boss","startTime":1000,"endTime":61000,"kill":true}]""",
        string actors = """[{"id":7,"name":"Player","subType":"Retribution"}]""",
        string zone = """{"name":"Expansion"}""") =>
        JsonSerializer.Serialize(new
        {
            data = new
            {
                reportData = new
                {
                    report = new
                    {
                        fights = JsonSerializer.Deserialize<JsonElement>(fights),
                        masterData = new { actors = JsonSerializer.Deserialize<JsonElement>(actors) },
                        zone = JsonSerializer.Deserialize<JsonElement>(zone)
                    }
                }
            }
        });

    private static object Event(long timestamp, int spell, string ability) =>
        new { timestamp, abilityGameID = spell, ability = new { name = ability }, type = "cast" };

    private static object ThroughputEvent(long timestamp, int spell, string ability, double amount) =>
        new { timestamp, abilityGameID = spell, ability = new { name = ability }, amount, type = "damage" };

    private static string Page(IEnumerable<object> events, double? next = null) =>
        JsonSerializer.Serialize(new { data = new { reportData = new { report = new { events = new { data = events, nextPageTimestamp = next } } } } });
}
