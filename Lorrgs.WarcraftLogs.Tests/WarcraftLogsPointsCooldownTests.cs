using System.Net;
using Lorrgs.Tests.TestSupport;

namespace Lorrgs.WarcraftLogs.Tests;

public sealed class WarcraftLogsPointsCooldownTests : IDisposable
{
    private const string RankingsQuery = "query { worldData { encounter(id: 1) { characterRankings(page: 1) } } }";
    private const string ReportQuery = "query { reportData { report(code: \"A\") { title } } }";
    private const string DatabaseExhausted =
        """{"errors":[{"message":"no database points remaining","path":["worldData","encounter","characterRankings"]}],"data":{"worldData":{"encounter":{"characterRankings":null}}}}""";
    private const string ApiExhausted =
        """{"errors":[{"message":"no points remaining"}],"data":null}""";
    private const string ResetIn120 = """{"data":{"rateLimitData":{"pointsResetIn":120}}}""";
    private const string Report = """{"data":{"reportData":{"report":{"title":"Raid"}}}}""";
    private const string Rankings = """{"data":{"worldData":{"encounter":{"characterRankings":{"rankings":[{"name":"A"}]}}}}}""";

    private readonly TestClientFixture fixture = new();
    public void Dispose() => fixture.Dispose();

    [Fact]
    public async Task ExhaustedDatabasePointsPauseOnlyRankingsLookups()
    {
        using var handler = new QueueHandler(DatabaseExhausted, ResetIn120, Report);
        var client = fixture.CreateClient(handler);

        var first = await Assert.ThrowsAsync<HttpRequestException>(() => client.QueryGraphQLAsync(RankingsQuery));
        Assert.Equal(HttpStatusCode.TooManyRequests, first.StatusCode);
        Assert.Contains("rateLimitData", handler.Requests[1].GetProperty("query").GetString());

        // A different rankings lookup fails fast without spending another upstream call.
        var second = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.QueryGraphQLAsync(RankingsQuery, new { page = 2 }));
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Equal(2, handler.GraphQlRequests);

        // Report and timeline queries do not use database points and keep working.
        var report = await client.QueryGraphQLAsync(ReportQuery);
        Assert.Equal("Raid", report.GetProperty("reportData").GetProperty("report").GetProperty("title").GetString());
        Assert.Equal(3, handler.GraphQlRequests);
    }

    [Fact]
    public async Task CachedRankingsAreStillServedWhileDatabasePointsCoolDown()
    {
        using var handler = new QueueHandler(Rankings, DatabaseExhausted, ResetIn120);
        var client = fixture.CreateClient(handler);
        await client.QueryGraphQLAsync(RankingsQuery);
        await Assert.ThrowsAsync<HttpRequestException>(() => client.QueryGraphQLAsync(RankingsQuery, new { page = 2 }));

        var cached = await client.QueryGraphQLAsync(RankingsQuery);

        Assert.Equal(JsonValueKindObject, cached.ValueKind);
        Assert.Equal(3, handler.GraphQlRequests);
    }

    [Fact]
    public async Task ExhaustedApiPointsPauseEveryQueryOnThatHost()
    {
        using var handler = new QueueHandler(ApiExhausted, ResetIn120);
        var client = fixture.CreateClient(handler);

        var first = await Assert.ThrowsAsync<HttpRequestException>(() => client.QueryGraphQLAsync(ReportQuery));
        Assert.Equal(HttpStatusCode.TooManyRequests, first.StatusCode);
        var second = await Assert.ThrowsAsync<HttpRequestException>(() => client.QueryGraphQLAsync(ReportQuery, new { other = 1 }));

        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Equal(2, handler.GraphQlRequests);
    }

    [Fact]
    public async Task UnreadableResetTimeFallsBackToADefaultCooldown()
    {
        using var handler = new QueueHandler(DatabaseExhausted, """{"data":null}""");
        var client = fixture.CreateClient(handler);

        await Assert.ThrowsAsync<HttpRequestException>(() => client.QueryGraphQLAsync(RankingsQuery));
        await Assert.ThrowsAsync<HttpRequestException>(() => client.QueryGraphQLAsync(RankingsQuery, new { page = 2 }));

        Assert.Equal(2, handler.GraphQlRequests);
    }

    [Fact]
    public async Task OtherGraphQlErrorsDoNotStartACooldown()
    {
        using var handler = new QueueHandler(
            """{"errors":[{"message":"Invalid encounter"}],"data":null}""", Rankings);
        var client = fixture.CreateClient(handler);

        await Assert.ThrowsAsync<WarcraftLogsGraphQlException>(() => client.QueryGraphQLAsync(RankingsQuery));
        await client.QueryGraphQLAsync(RankingsQuery, new { page = 2 });

        Assert.Equal(2, handler.GraphQlRequests);
    }

    [Theory]
    [InlineData("query { worldData { encounter(id: 1) { characterRankings(page: 1) } } }", true)]
    [InlineData("query { worldData { encounter(id: 1) { fightRankings(page: 1) } } }", true)]
    [InlineData("query { reportData { r0: report(code: \"A\") { rankings(fightIDs: [1]) } } }", true)]
    [InlineData("query { reportData { report(code: \"A\") { damageRankings: rankings(fightIDs: [1]) } } }", true)]
    [InlineData("query { reportData { report(code: \"A\") { events(fightIDs: [1]) { data } } } }", false)]
    [InlineData("query { characterData { c0: character(name: \"A\") { name } } }", false)]
    public void RecognisesQueriesThatSpendDatabasePoints(string query, bool expected) =>
        Assert.Equal(expected, WarcraftLogsClient.UsesDatabasePoints(query));

    private const System.Text.Json.JsonValueKind JsonValueKindObject = System.Text.Json.JsonValueKind.Object;
}
