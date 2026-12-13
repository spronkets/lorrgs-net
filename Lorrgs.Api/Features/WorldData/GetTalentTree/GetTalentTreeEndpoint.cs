using Lorrgs.Api.Shared.Responses;
using Lorrgs.WarcraftLogs.GameData;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Lorrgs.Api.Features.WorldData.GetTalentTree;

/// <summary>
/// A spec's talent tree (ported from lorrgs): nodes with their entries, positions and kinds, the edges between them,
/// and for WoW Forever's three-tab trees the spec of each tab. Sent as stored. Asked for by the tree's spec id or by
/// a spec slug ("marksmanship-hunter"), resolved through the edition's own game data: spec ids from lorrgs-net's world
/// data or Warcraft Logs are not the trees' ids.
/// </summary>
public static class GetTalentTreeEndpoint
{
    public static RouteHandlerBuilder MapGetTalentTree(this RouteGroupBuilder group) =>
        group.MapGet("talent-tree", Handle)
            .WithName("GetTalentTree")
            .Produces<System.Text.Json.JsonElement>(StatusCodes.Status200OK, "application/json")
            .WithSummary("Get a spec's talent tree for an edition with talent trees (Retail, WoW Forever)");

    public static Results<ContentHttpResult, NotFound<ApiErrorResponse>> Handle(
        [FromQuery(Name = "edition")] string? edition, [FromQuery(Name = "specId")] int? specId,
        [FromQuery(Name = "spec")] string? specSlug = null)
    {
        var id = specSlug is { Length: > 0 } ? TalentTrees.SpecIdForSlug(edition, specSlug) : specId;
        var tree = id is { } found ? TalentTrees.TreeJson(edition, found) : null;
        return tree is null
            ? TypedResults.NotFound(new ApiErrorResponse("No talent tree for this spec and edition."))
            : TypedResults.Text(tree, "application/json");
    }
}
