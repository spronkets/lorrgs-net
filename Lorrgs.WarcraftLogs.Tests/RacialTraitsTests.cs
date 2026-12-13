using System.Text.Json;
using Lorrgs.WarcraftLogs.GameData;
using Lorrgs.WarcraftLogs.Services;

namespace Lorrgs.WarcraftLogs.Tests;

public class RacialTraitsTests
{
    [Theory]
    [InlineData("Blood Fury", "Orc", "Horde")]
    [InlineData("stoneform", "Dwarf", "Alliance")]
    [InlineData("Shatter Curse", "Orc", "Horde")]
    [InlineData("Eureka!", "Gnome", "Alliance")]
    [InlineData("Quaking Palm", "Pandaren", null)]
    public void RacialsTellTheRaceAndFaction(string ability, string race, string? faction) =>
        Assert.Equal(new Racials.Racial(race, faction), Racials.ForAbility(ability));

    [Fact]
    public void OtherAbilitiesTellNothing()
    {
        Assert.Null(Racials.ForAbility("Aimed Shot"));
        Assert.Null(Racials.ForAbility(null));
        Assert.Null(Racials.FromAbilities(["Aimed Shot", null]));
        Assert.Equal(("Berserking", new Racials.Racial("Troll", "Horde")), Racials.FromAbilities(["Aimed Shot", " Berserking "]));
        Assert.Equal(("Horde", "Alliance", null), (Racials.FactionName(" horde "), Racials.FactionName("ALLIANCE"), Racials.FactionName("Neutral")));
    }

    [Fact]
    public void ForeverTraitsAreTheClasssOwn()
    {
        Assert.Equal([20572, 20573, 20576, 1299026], RacialTraits.For("forever", "Orc", "Hunter").Select(trait => trait.SpellId));
        Assert.Equal([20572, 20573, 20575, 1299026], RacialTraits.For("forever", "orc", "Warlock").Select(trait => trait.SpellId));
        // Command is only for pet classes
        Assert.Equal([20572, 20573, 1299026], RacialTraits.For("forever", "Orc", "Warrior").Select(trait => trait.SpellId));
        // one Expansive Mind and one Eureka! each, the class's own
        Assert.Equal([20589, 20593, 1259803, 1259812], RacialTraits.For("forever", "Gnome", "Rogue").Select(trait => trait.SpellId));
        Assert.Equal([20589, 20593, 20591, 1259817], RacialTraits.For("forever", "Gnome", "Mage").Select(trait => trait.SpellId));
        Assert.Equal(["Shadowmeld", "Quickness", "Wisp Spirit", "Elune's Light"], RacialTraits.For("forever", "Night Elf", "Rogue").Select(trait => trait.Name));
        Assert.DoesNotContain("Shadowmeld", RacialTraits.For("forever", "Night Elf", "Druid").Select(trait => trait.Name));
    }

    [Fact]
    public void OtherEditionsAndUnknownRacesHaveNoList()
    {
        Assert.Empty(RacialTraits.For("era", "Orc", "Hunter"));
        Assert.Empty(RacialTraits.For("retail", "Orc", "Hunter"));
        Assert.Empty(RacialTraits.For("forever", "Vulpera", "Hunter"));
        Assert.Empty(RacialTraits.For("forever", null, "Hunter"));
    }

    [Fact]
    public void SpellTooltipsGiveWhatASpellDoesAndItsCooldown()
    {
        var json = JsonSerializer.Serialize(new
        {
            name = "Blood Fury",
            icon = "racial_orc_berserkerstrength",
            tooltip = "<table><tr><td><b>Blood Fury</b><th><!--cooldownText-->2 min cooldown<!--cooldownText--></th></td></tr></table>" +
                "<table><tr><td><div class=\"q\">Increases Attack Power &amp; Spell Power<br />by 10% for 15 sec.</div></td></tr></table>"
        });
        Assert.Equal(new SpellTooltip("Blood Fury", "racial_orc_berserkerstrength", "Increases Attack Power & Spell Power by 10% for 15 sec.", "2 min cooldown"),
            WowheadSpellTooltipService.Parse(json));
        Assert.Equal(new SpellTooltip("Hardiness", null, null, null),
            WowheadSpellTooltipService.Parse(JsonSerializer.Serialize(new { name = "Hardiness", icon = "", tooltip = "<b>Hardiness</b>" })));
        Assert.Null(WowheadSpellTooltipService.Parse("{}"));
    }

    [Fact]
    public void TreesNameTheirSpecInTheirEdition()
    {
        Assert.Equal("Beast Mastery", TalentTrees.SpecName("forever", 253));
        Assert.Equal("Marksmanship", TalentTrees.SpecName("retail", 254));
        Assert.Null(TalentTrees.SpecName("era", 253));
        Assert.Null(TalentTrees.SpecName("forever", null));
        Assert.Null(TalentTrees.SpecName("forever", 999999));
    }
}
