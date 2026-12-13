using Lorrgs.WarcraftLogs.GameData;

namespace Lorrgs.WarcraftLogs.Tests;

public class GameCatalogTests
{
    [Theory]
    [InlineData("retail", "retail")]
    [InlineData("Midnight", "retail")]
    [InlineData("dragonflight", "retail")]
    [InlineData("mop", "mists")]
    [InlineData("Mists of Pandaria", "mists")]
    [InlineData("forever", "forever")]
    [InlineData("Forever", "forever")]
    [InlineData("classic", null)]   // Forever's data is Forever's own game, not Classic's
    [InlineData("era", null)]
    [InlineData("classic_sod", null)]
    [InlineData("anniversary", null)]
    [InlineData("cata", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void EditionsAndExpansionsMapToTheCatalogsLorrgsHas(string? edition, string? version)
    {
        Assert.Equal(version, GameCatalogs.VersionFor(edition));
        Assert.Equal(version, GameCatalogs.For(edition)?.Version);
    }

    [Theory]
    [InlineData("forever", true)]
    [InlineData("era", true)]
    [InlineData("anniversary", true)]
    [InlineData("classic_sod", true)]
    [InlineData("mop", false)]
    [InlineData("retail", false)]
    [InlineData(null, false)]
    public void WeaponOilsAndStonesAreCheckedBeforeCataclysm(string? edition, bool expected) =>
        Assert.Equal(expected, GameCatalogs.HasWeaponEnhancements(edition));
    [Fact]
    public void EveryCatalogLoadsWithClassesSpecsAndCooldowns()
    {
        foreach (var version in new[] { "retail", "mists", "forever" })
        {
            var catalog = GameCatalogs.For(version)!;
            Assert.Contains("gitarrg/lorrgs", catalog.Source);
            Assert.NotEmpty(catalog.Classes);
            Assert.All(catalog.Classes, wowClass => Assert.NotEmpty(wowClass.Specs));
            Assert.All(catalog.Classes.SelectMany(wowClass => wowClass.Specs), spec => Assert.Contains(spec.Role, new[] { "tank", "heal", "mdps", "rdps" }));
            Assert.Contains(catalog.SpellsById.Values, spell => spell.Cooldown > 0);
            Assert.NotEmpty(catalog.Foods);
            Assert.NotEmpty(catalog.Flasks);
        }
        Assert.Same(GameCatalogs.For("retail"), GameCatalogs.For("midnight"));
    }

    [Fact]
    public void SpellsAreFoundByIdOrVariationAndSpecSpellsIncludeClassRacialExternalAndPotionSpells()
    {
        var retail = GameCatalogs.For("retail")!;
        Assert.Equal("Bloodlust", retail.FindSpell(80354)?.Name); // Temporal Displacement, a Bloodlust variation
        Assert.Null(retail.FindSpell(-1));

        var hunter = retail.SpellsFor("Hunter", "Marksmanship").Select(spell => spell.Name).ToList();
        Assert.Contains("Trueshot", hunter);          // spec
        Assert.Contains("Exhilaration", hunter);      // class
        Assert.Contains("Berserking", hunter);        // racial
        Assert.Contains("Power Infusion", hunter);    // external
        Assert.Contains("Light's Potential", hunter); // potion for damage dealers
        Assert.DoesNotContain("Lightfused Mana Potion", hunter); // a healer potion
        Assert.DoesNotContain("Bestial Wrath", hunter);
        Assert.Equal(hunter.Count, hunter.Distinct().Count());

        Assert.Empty(retail.SpellsFor("Tinker", null));
        Assert.Contains("Bestial Wrath", retail.SpellsFor("hunter", null).Select(spell => spell.Name));
        Assert.Equal(253, retail.FindSpec("Hunter", "BeastMastery")?.Id);
    }

    [Fact]
    public void ForeverGivesInnervateToHealersOnly()
    {
        var forever = GameCatalogs.For("forever")!;
        Assert.Contains("Innervate", forever.SpellsFor("Priest", "Holy").Select(spell => spell.Name));
        Assert.DoesNotContain("Innervate", forever.SpellsFor("Warrior", "Arms").Select(spell => spell.Name));
    }

    [Theory]
    [InlineData(1236648, "Potion")]  // Lightfused Mana Potion
    [InlineData(1262857, "Potion")]  // a Silvermoon Health Potion variation
    [InlineData(1285644, "Food")]
    [InlineData(1235111, "Flask")]
    [InlineData(1295329, "Rune")]
    public void RetailConsumablesAreFoundById(int spellId, string category)
    {
        Assert.Equal(category, GameCatalogs.For("retail")!.FindConsumable(spellId)?.Category);
    }

    [Fact]
    public void ForeverElixirsArentFlasksAndPotionsKeepTheirCooldown()
    {
        var forever = GameCatalogs.For("forever")!;
        Assert.Equal("Elixir", forever.FindConsumable(17538)?.Category);
        Assert.Equal(120, forever.FindConsumable(1251940)?.Cooldown);
        Assert.Null(forever.FindConsumable(3045));
    }
}
