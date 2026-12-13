using Lorrgs.WarcraftLogs.Services.Breakdown;

namespace Lorrgs.WarcraftLogs.Tests;

public sealed class BreakdownRulesTests
{
    [Theory]
    [InlineData("Flask of the Shattered Sun", "Flask")]
    [InlineData("Elixir of the Mongoose", "Elixir")]
    [InlineData("Well Fed", "Food")]
    [InlineData("Hearty Well Fed", "Food")]
    [InlineData("Major Mana Potion", "Potion")]
    [InlineData("Restore Mana", "Potion")]
    [InlineData("Light's Potential", "Potion")]
    [InlineData("Dark Rune", "Rune")]
    [InlineData("Ez-Thro Dynamite", "Explosive")]
    [InlineData("Goblin Sapper Charge", "Explosive")]
    [InlineData("Healthstone", "Healthstone")]
    [InlineData("Juju Power", "Scroll")]
    [InlineData("Scroll of Agility", "Scroll")]
    [InlineData("Brilliant Wizard Oil", "Weapon")]
    [InlineData("Dense Sharpening Stone", "Weapon")]
    [InlineData("Explosive Shot", null)]
    [InlineData("Rune Strike", null)]
    [InlineData("Runic Empowerment", null)]
    [InlineData("Bombard", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ClassifiesConsumablesByName(string? name, string? category) =>
        Assert.Equal(category, ConsumableClassifier.Classify(name));

    [Theory]
    [InlineData("midnight", true)]
    [InlineData("The War Within", true)]
    [InlineData("dragonflight", true)]
    [InlineData("forever", false)]
    [InlineData("classic", false)]
    [InlineData(null, false)]
    public void RecognisesRetailExpansions(string? expansion, bool retail) => Assert.Equal(retail, GearSlots.IsRetail(expansion));

    [Theory]
    [InlineData(0, false, null, null, true)]      // classic head
    [InlineData(0, true, null, null, false)]      // retail head
    [InlineData(10, true, null, null, true)]      // retail ring
    [InlineData(10, false, null, null, false)]    // classic ring
    [InlineData(16, false, null, "inv_sword_01.jpg", true)]
    [InlineData(16, false, null, "inv_shield_05.jpg", false)]
    [InlineData(16, true, null, "inv_offhand_1h_01.jpg", false)]
    [InlineData(16, false, null, "inv_misc_book_09.jpg", false)]
    [InlineData(17, false, "Hunter", null, true)]
    [InlineData(17, false, "Warrior", null, false)]
    [InlineData(17, true, "Hunter", null, false)]
    public void KnowsWhichSlotsTakeEnchants(int slot, bool retail, string? className, string? icon, bool enchantable) =>
        Assert.Equal(enchantable, GearSlots.IsEnchantable(slot, retail, className, icon));

    [Theory]
    [InlineData(0, "Head")]
    [InlineData(15, "Main hand")]
    [InlineData(18, "Tabard")]
    [InlineData(19, "Slot 19")]
    [InlineData(-1, "Slot -1")]
    public void NamesSlots(int slot, string name) => Assert.Equal(name, GearSlots.Name(slot));
}
