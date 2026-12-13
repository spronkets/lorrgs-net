using Lorrgs.Api.Shared.Responses;
using Lorrgs.WarcraftLogs.GameData;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Lorrgs.Api.Features.WorldData.GetGameData;

/// <summary>The edition's game data catalog: spells with cooldowns per class and spec, racials, externals and consumables.</summary>
public static class GetGameDataEndpoint
{
    public static RouteHandlerBuilder MapGetGameData(this RouteGroupBuilder group) =>
        group.MapGet("game-data", Handle)
            .WithName("GetGameData")
            .WithSummary("Get spell cooldowns, racials, externals, potions, foods and flasks for an edition");

    public static Results<Ok<GameCatalog>, NotFound<ApiErrorResponse>> Handle(
        [FromQuery(Name = "edition")] string? edition, ILoggerFactory loggerFactory)
    {
        var catalog = GameCatalogs.For(edition);
        if (catalog is null)
        {
            loggerFactory.CreateLogger("GetGameData").LogInformation("No game data for edition {Edition}", edition);
            return TypedResults.NotFound(new ApiErrorResponse("This edition has no game data."));
        }
        return TypedResults.Ok(catalog);
    }
}
