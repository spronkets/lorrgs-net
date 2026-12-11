using Lorrgs.WarcraftLogs.Rankings;

namespace Lorrgs.WarcraftLogs.Tests;

public sealed class RankingsWclNameTests
{
    [Theory]
    [InlineData("Beast Mastery", "BeastMastery")]
    [InlineData("Death Knight", "DeathKnight")]
    [InlineData("Demon Hunter", "DemonHunter")]
    [InlineData("Hunter", "Hunter")]
    [InlineData("BeastMastery", "BeastMastery")]
    public void ToWclNameStripsWhitespace(string input, string expected)
    {
        Assert.Equal(expected, RankingsDataService.ToWclName(input));
    }
}
