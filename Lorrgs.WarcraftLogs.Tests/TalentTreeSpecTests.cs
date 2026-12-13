using Lorrgs.WarcraftLogs.GameData;

namespace Lorrgs.WarcraftLogs.Tests;

/// <summary>
/// Finding a player's talent tree: logs and rankings give spec ids of their own (Warcraft Logs' Forever 1485, lorrgs-net's
/// 104 for Marksmanship), which aren't the trees' ids and collide with them (the trees' 104 is Guardian Druid). Trees
/// are found by spec slug or by the talents themselves, only among the edition's own trees.
/// </summary>
public sealed class TalentTreeSpecTests
{
    /// <summary>A real WoW Forever hunter's talents (31 Beast Mastery, 20 Marksmanship), from a Forever log.</summary>
    private static readonly Dictionary<int, int> ForeverHunter = new()
    {
        [129621] = 5, [129622] = 1, [129623] = 5, [129624] = 2, [129625] = 1, [129627] = 1, [129628] = 5, [129630] = 5,
        [129631] = 1, [129636] = 2, [129637] = 3, [129666] = 4, [129668] = 1, [129672] = 5, [129673] = 2, [129675] = 5,
        [137868] = 3
    };

    [Theory]
    [InlineData("forever", "marksmanship-hunter", 254)]
    [InlineData("Forever", "beast-mastery-hunter", 253)]
    [InlineData("retail", "marksmanship-hunter", 254)]
    [InlineData("retail", "guardian-druid", 104)]
    [InlineData("forever", "no-such-spec", null)]
    [InlineData("anniversary", "marksmanship-hunter", null)] // no trees in Anniversary
    [InlineData("forever", null, null)]
    public void SpecSlugsResolveThroughTheEditionsOwnData(string edition, string? slug, int? specId) =>
        Assert.Equal(specId, TalentTrees.SpecIdForSlug(edition, slug));

    [Fact]
    public void AForeverPlayersTreeIsTheTabWithTheMostPoints()
    {
        Assert.Equal(253, TalentTrees.SpecIdForTalents("forever", ForeverHunter));
        // The same talents, mostly Marksmanship now, are a Marksmanship tree.
        var marksman = new Dictionary<int, int>(ForeverHunter) { [129621] = 0, [129622] = 0, [129623] = 0, [129624] = 0, [129628] = 0, [129630] = 0 };
        foreach (var (entry, rank) in marksman.Where(pair => pair.Value == 0).ToList()) marksman.Remove(entry);
        Assert.Equal(254, TalentTrees.SpecIdForTalents("forever", marksman));
    }

    [Fact]
    public void TalentsOnlyResolveInTheirOwnEdition()
    {
        // Forever's talent ids aren't in Retail's trees, and editions without trees resolve nothing.
        Assert.Null(TalentTrees.SpecIdForTalents("retail", ForeverHunter));
        Assert.Null(TalentTrees.SpecIdForTalents("anniversary", ForeverHunter));
        Assert.Null(TalentTrees.SpecIdForTalents("forever", new Dictionary<int, int>()));
        Assert.Null(TalentTrees.SpecIdForTalents("forever", new Dictionary<int, int> { [1] = 1 }));
    }

    [Fact]
    public void ARetailPlayersTreeIsTheSpecTreeHoldingTheirTalents()
    {
        // Two class talents every Hunter tree shares, and three only Marksmanship's has.
        var talents = new Dictionary<int, int> { [126443] = 1, [126444] = 1, [128367] = 1, [128370] = 1, [128372] = 1 };
        Assert.Equal(254, TalentTrees.SpecIdForTalents("retail", talents));
    }
}
