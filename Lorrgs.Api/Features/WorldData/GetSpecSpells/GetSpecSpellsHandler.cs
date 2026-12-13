using Lorrgs.Api.Features.WorldData.Models;
using Lorrgs.Api.Shared.Responses;
using Lorrgs.WarcraftLogs.GameData;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Lorrgs.Api.Features.WorldData.GetSpecSpells;

public static class GetSpecSpellsHandler
{
    public static Results<Ok<GetSpecSpellsResponse>, NotFound<ApiErrorResponse>> Handle(
        WorldDataService data, ILoggerFactory loggerFactory,
        [AsParameters] GetSpecSpellsRequest request, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("GetSpecSpells");
        var spec = data.GetSpec(request.SpecSlug);
        if (spec == null)
        {
            logger.LogWarning("Spec not found");
            return TypedResults.NotFound(new ApiErrorResponse($"Spec not found: {request.SpecSlug}"));
        }

        // Class, spec, racial, external and potion spells from the edition's game data (ported from lorrgs).
        var catalog = GameCatalogs.For(request.Edition);
        var spells = catalog?.SpellsFor(data.GetClass(spec.ClassId)?.Name, spec.Name)
            .Select(spell => ToWowSpell(spell, catalog))
            .ToArray() ?? [];
        logger.LogInformation("Found {SpellCount} spells for spec: {SpecId} {SpecName}",
            spells.Length, spec.Id, spec.FullName);
        return TypedResults.Ok(new GetSpecSpellsResponse(spells));
    }

    internal static WowSpell ToWowSpell(GameSpell spell, GameCatalog catalog) => new()
    {
        Id = spell.Id,
        Name = spell.Name,
        Icon = spell.Icon,
        Type = SpellType(spell, catalog),
        Cooldown = spell.Cooldown,
        Duration = spell.Duration,
        Color = spell.Color,
        Show = spell.Show,
        Event = spell.Event,
        Variations = spell.Variations,
        Tags = spell.Tags
    };

    /// <summary>racial, external, potion, or the class slug for class and spec spells.</summary>
    private static string SpellType(GameSpell spell, GameCatalog catalog)
    {
        if (catalog.Racials.Any(racial => racial.Id == spell.Id)) return "racial";
        if (catalog.Externals.Any(external => external.Id == spell.Id)) return "external";
        if (catalog.Potions.Any(potion => potion.Id == spell.Id)) return "potion";
        var owner = catalog.Classes.FirstOrDefault(wowClass =>
            wowClass.Spells.Concat(wowClass.Specs.SelectMany(spec => spec.Spells)).Any(candidate => candidate.Id == spell.Id));
        return owner is null ? "" : owner.Name.ToLowerInvariant().Replace(' ', '-');
    }
}
