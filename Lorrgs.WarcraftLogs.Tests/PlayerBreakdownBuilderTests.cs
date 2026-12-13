using System.Text.Json;
using Lorrgs.WarcraftLogs.GameData;
using Lorrgs.WarcraftLogs.Models;
using Lorrgs.WarcraftLogs.Services;
using Lorrgs.WarcraftLogs.Services.Breakdown;

namespace Lorrgs.WarcraftLogs.Tests;

public sealed class PlayerBreakdownBuilderTests
{
    private const long Start = 10_000;
    private const long End = 70_000; // a 60 second fight
    private const int Player = 7;

    [Fact]
    public void PairsCastBarsAndCountsOnlyCompletedCasts()
    {
        var result = Build(casts:
        [
            Cast(11_000, 100, "Aimed Shot", "begincast"), Cast(13_500, 100, "Aimed Shot"),
            Cast(20_000, 200, "Arcane Shot"),
            Cast(30_000, 100, "Aimed Shot") // no begin-cast logged
        ]);

        Assert.Equal(3, result.Activity.Casts);
        Assert.Equal(3, result.Activity.CastsPerMinute);
        Assert.Equal([new(3.5, 100, 2.5), new(10, 200, null), new(20, 100, null)], result.Casts);
        var aimed = Assert.Single(result.Abilities, ability => ability.Ability == "Aimed Shot");
        Assert.Equal(2, aimed.Casts);
        Assert.Equal(16.5, aimed.MedianGapSeconds);
    }

    [Fact]
    public void ActiveTimeCountsCastBarsAndGlobalCooldownsOnceAndIgnoresAutoAttacksAndConsumables()
    {
        var result = Build(casts:
        [
            Cast(10_000, 101, "Strike"), Cast(11_000, 101, "Strike"),       // overlapping: 10.0-12.5
            Cast(20_000, 2, "Bolt", "begincast"), Cast(23_000, 2, "Bolt"),  // 3 s cast bar
            Cast(40_000, 75, "Auto Shot"), Cast(50_000, 9, "Major Mana Potion")
        ]);

        Assert.Equal(5.5 / 60 * 100, result.Activity.ActiveTimePercent, 1);
        Assert.Equal(54.5, result.Activity.DowntimeSeconds);
    }

    [Fact]
    public void AbilitiesMergeRanksByNameWithDamageShareCritsAndAverages()
    {
        var result = Build(
            casts: [Cast(11_000, 13555, "Serpent Sting"), Cast(26_000, 1978, "Serpent Sting")],
            hits:
            [
                Hit(12_000, 13555, "Serpent Sting", 100), Hit(15_000, 13555, "Serpent Sting", 300, crit: true),
                Hit(27_000, 1978, "Serpent Sting", 200), Hit(30_000, 1, "Melee", 400)
            ],
            spells: [Spell(13555, "Serpent Sting", "sting.jpg")]);

        var sting = result.Abilities[0];
        Assert.Equal("Serpent Sting", sting.Ability);
        Assert.Equal([13555, 1978], sting.SpellIds);
        Assert.Equal("sting.jpg", sting.Icon);
        Assert.Equal(2, sting.Casts);
        Assert.Equal(600, sting.Amount);
        Assert.Equal(60, sting.SharePercent);
        Assert.Equal(3, sting.Hits);
        Assert.Equal(33.3, sting.CritPercent);
        Assert.Equal(200, sting.AverageHit);
        var melee = result.Abilities[1];
        Assert.Equal(0, melee.Casts);
        Assert.Null(melee.MedianGapSeconds);
        Assert.Equal(40, melee.SharePercent);
    }

    [Fact]
    public void ResourcesTrackSpendGainsWasteAndTheLevelAroundEachCast()
    {
        var result = Build(
            casts:
            [
                Cast(11_000, 1, "Bolt", resources: [new(0, 1000, 1000, 300)]),
                Cast(21_000, 1, "Bolt", resources: [new(0, 800, 1000, 300)]),
                Cast(31_000, 2, "Shield", resources: [new(0, 500, 1000, 0)])
            ],
            resources:
            [
                Change(15_000, 50, 0, 100, 0, 1000),
                Change(25_000, 60, 0, 200, 50, 1000),
                Change(26_000, 60, 0, 0, 0, 1000) // no gain: ignored
            ],
            spells: [Spell(50, "Judgement of Wisdom"), Spell(60, "Major Mana Potion")]);

        var mana = Assert.Single(result.Resources);
        Assert.Equal("Mana", mana.Name);
        Assert.Equal((1000, 1000, 500, 500), (mana.Max, mana.Start, mana.Lowest, mana.Ending));
        Assert.Equal(600, mana.Spent);
        Assert.Equal(250, mana.Gained);
        Assert.Equal(50, mana.Wasted);
        Assert.Equal([new(1, 1000), new(1, 700), new(11, 800), new(11, 500), new(21, 500)], mana.Samples);
        Assert.Equal([new("Bolt", 1, 2, 600)], mana.SpentByAbility);
        Assert.Equal([new("Major Mana Potion", 60, 1, 150, 50), new("Judgement of Wisdom", 50, 1, 100, 0)], mana.GainsBySource);
    }

    [Fact]
    public void RageLikeResourcesLoggedInTenthsAreScaledToGameUnits()
    {
        var result = Build(
            casts: [Cast(11_000, 1, "Frost Strike", resources: [new(6, 900, 1000, 350)])],
            resources: [Change(12_000, 2, 6, 20, 5, 1000), Change(13_000, 3, 99, 4, 0, 0)]);

        var runicPower = result.Resources[0];
        Assert.Equal(("Runic Power", 100.0, 90.0, 35.0, 55.0), (runicPower.Name, runicPower.Max, runicPower.Start, runicPower.Spent, runicPower.Ending));
        Assert.Equal(15, runicPower.Gained);
        Assert.Equal(("Resource 99", 0.0), (result.Resources[1].Name, result.Resources[1].Max));
    }

    [Fact]
    public void ResourceSamplesAreThinnedForLongFights()
    {
        var casts = Enumerable.Range(0, 1500).Select(i => Cast(Start + i * 40, 1, "Bolt", resources: [new(0, 500, 1000, 10)])).ToList();
        var mana = Build(casts: casts).Resources[0];
        Assert.InRange(mana.Samples.Count, 1000, 2000);
        Assert.Equal(490, mana.Samples[^1].Amount);
    }

    [Fact]
    public void BuffsBuildUptimeWindowsAndCategoriseBySourceAndCasts()
    {
        var result = Build(
            casts: [Cast(20_000, 3045, "Rapid Fire")],
            buffs:
            [
                Buff(20_000, "applybuff", 3045), Buff(35_000, "removebuff", 3045),     // cooldown: 15 s
                Buff(30_000, "removebuff", 500),                                      // proc up at the pull
                Buff(40_000, "refreshbuff", 501),                                     // proc never applied or removed
                Buff(50_000, "applybuff", 502, source: 99), Buff(56_000, "removebuff", 502, source: 99),
                Buff(60_000, "applybuff", 17531), Buff(60_000, "applybuffstack", 503), // a stack change first: up since the pull
                Buff(65_000, "removebuff", 503), Buff(66_000, "applybuff", 503)
            ],
            spells:
            [
                Spell(3045, "Rapid Fire", "rf.jpg"), Spell(500, "Quick Shots"), Spell(502, "Power Infusion"),
                Spell(17531, "Restore Mana"), Spell(503, "Crusader")
            ]);

        Assert.Equal(["Rapid Fire", "Spell #501", "Crusader", "Quick Shots", "Restore Mana", "Power Infusion"],
            result.Buffs.Select(buff => buff.Ability));
        var rapidFire = result.Buffs[0];
        Assert.Equal(("Cooldown", 25.0, 1, "rf.jpg"), (rapidFire.Category, rapidFire.UptimePercent, rapidFire.Applications, rapidFire.Icon));
        Assert.Equal([new(10, 25)], rapidFire.Windows);
        Assert.Equal([new(0, 20)], result.Buffs[3].Windows);
        Assert.Equal(("Proc", 100.0), (result.Buffs[1].Category, result.Buffs[1].UptimePercent));
        Assert.Equal([new(0, 55), new(56, 60)], result.Buffs[2].Windows);
        Assert.Equal(2, result.Buffs[2].Applications);
        Assert.Equal("Consumable", result.Buffs[4].Category);
        Assert.Equal(("External", 10.0), (result.Buffs[5].Category, result.Buffs[5].UptimePercent));
    }

    [Fact]
    public void BuffsSkipStaticTalentsAndRaidBuffsButKeepTalentsThatChange()
    {
        var result = Build(
            combatantInfo: Info(auras:
            [
                Aura(900, "Lone Wolf"), Aura(901, "Rapid Recuperation"), Aura(902, "Battle Shout", source: 3),
                Aura(903, "Elixir of the Mongoose")
            ]),
            buffs: [Buff(30_000, "removebuff", 901), Buff(31_000, "applybuff", 901), Buff(20_000, "applybuff", 905, source: 3), Buff(25_000, "removebuff", 905, source: 3)]);

        Assert.Equal(["Rapid Recuperation", "Elixir of the Mongoose", "Spell #905"], result.Buffs.Select(buff => buff.Ability));
        Assert.Equal(2, result.Buffs[0].Applications);
        Assert.Equal(100, result.Buffs[1].UptimePercent);
        Assert.Equal("Consumable", result.Buffs[1].Category);
        Assert.Equal("External", result.Buffs[2].Category);
    }

    [Fact]
    public void CooldownsAreRareCastsAndConsumablesWithNoGuessedCooldowns()
    {
        var result = Build(
            casts:
            [
                Cast(10_000, 3045, "Rapid Fire"), Cast(40_000, 3045, "Rapid Fire"),   // 30 s gap
                Cast(15_000, 1, "Strike"), Cast(17_000, 1, "Strike"),                  // rotation, not a cooldown
                Cast(12_000, 10, "Trinket"), Cast(62_000, 10, "Trinket"),              // 50 s gap
                Cast(11_000, 20, "Berserk"), Cast(71_000, 20, "Berserk"),              // 60 s gap: still no guess
                Cast(30_000, 17531, "Restore Mana"),
                Cast(25_000, 30, "Aspect of the Cheetah"),                             // movement
                Cast(26_000, 31, "Aspect of the Hawk"),                                // one use, buff all fight
                Cast(27_000, 75, "Auto Shot"), Cast(57_000, 75, "Auto Shot")
            ],
            buffs: [Buff(25_000, "applybuff", 30), Buff(28_000, "removebuff", 30), Buff(10_000, "applybuff", 31)],
            spells: [Spell(30, "Aspect of the Cheetah"), Spell(31, "Aspect of the Hawk")]);

        Assert.Equal(["Rapid Fire", "Berserk", "Trinket", "Aspect of the Cheetah", "Restore Mana"], result.Cooldowns.Select(cooldown => cooldown.Ability));
        Assert.Equal((30.0, (int?)null), (result.Cooldowns[0].ShortestGapSeconds, result.Cooldowns[0].PossibleUses));
        Assert.Equal([1, 61], result.Cooldowns[1].UseSeconds);
        Assert.Equal(((int?)null, (double?)null), (result.Cooldowns[1].PossibleUses, result.Cooldowns[1].CooldownSeconds));
        Assert.Null(result.Cooldowns[2].PossibleUses);
        Assert.Equal(("Movement", (double?)null, (int?)null), (result.Cooldowns[3].Category, result.Cooldowns[3].ShortestGapSeconds, result.Cooldowns[3].PossibleUses));
        Assert.Equal("Consumable", result.Cooldowns[4].Category);
        Assert.Null(result.Cooldowns[4].PossibleUses);
    }

    [Fact]
    public void MovementAbilitiesListTheEncounterMechanicsThatHitNearEachUse()
    {
        var result = Build(
            casts:
            [
                Cast(20_000, 5118, "Aspect of the Cheetah"), Cast(80_000, 5118, "Aspect of the Cheetah"),
                Cast(50_000, 13165, "Aspect of the Hawk"), Cast(110_000, 13165, "Aspect of the Hawk")    // cast rarely, but no cooldown to count
            ],
            encounterName: "Onyxia",
            raidEvents:
            [
                Damage(25_000, 18435, 7), Damage(26_000, 18435, 8),      // Deep Breath on two players: the closer one counts
                Damage(14_000, 68867, 7),                                 // Tail Sweep, 6 s before
                Damage(40_000, 18435, 7),                                 // too late for the first use
                Damage(85_000, 999, 7)                                    // not one of the encounter's rules
            ],
            incoming: [Damage(78_000, 68867, Player)],                   // the player's own hit counts too
            abilityNames: new Dictionary<int, string> { [18435] = "Deep Breath", [68867] = "Tail Sweep", [999] = "Melee" });

        Assert.Equal(["Aspect of the Hawk", "Aspect of the Cheetah"], result.Cooldowns.Select(cooldown => cooldown.Ability));
        var hawk = result.Cooldowns[0];
        Assert.Equal(("Cooldown", (int?)null, 0), (hawk.Category, hawk.PossibleUses, hawk.NearbyMechanics.Count));
        var cheetah = result.Cooldowns[1];
        Assert.Equal(("Movement", (int?)null), (cheetah.Category, cheetah.PossibleUses));
        Assert.Equal(
            [
                new Models.Breakdown.NearbyMechanic(10, "Tail Sweep", 4),
                new Models.Breakdown.NearbyMechanic(10, "Deep Breath", 15),
                new Models.Breakdown.NearbyMechanic(70, "Tail Sweep", 68)
            ],
            cheetah.NearbyMechanics);
    }

    [Fact]
    public void GameDataGivesRealCooldownsNamesIconsAndConsumablesById()
    {
        var result = Build(
            casts:
            [
                Cast(10_000, 3045, "Rapid Fire"), Cast(40_000, 3045, "Rapid Fire"),    // 5 minute cooldown in the game data
                Cast(20_000, 19574, "Bestial Wrath"),                                     // used once, 2 minute cooldown
                Cast(30_000, 1251940, "Mystery Draught")                                 // Major Frenzy Potion, by id
            ],
            buffs: [Buff(5_000, "removebuff", 1248420)],                                 // a Forever food, by id
            combatantInfo: Info(auras: [Aura(17626, "Odd Name")]),                       // Flask of the Titans, by id
            catalog: GameCatalogs.For("forever"),
            end: Start + 600_000);

        var rapidFire = result.Cooldowns.Single(cooldown => cooldown.Ability == "Rapid Fire");
        Assert.Equal((300.0, 3), (rapidFire.CooldownSeconds, rapidFire.PossibleUses));
        Assert.Equal("ability_hunter_runningshot.jpg", rapidFire.Icon);
        var bestialWrath = result.Cooldowns.Single(cooldown => cooldown.Ability == "Bestial Wrath");
        Assert.Equal((120.0, 6), (bestialWrath.CooldownSeconds, bestialWrath.PossibleUses));
        Assert.Equal(["Potion"], result.Consumables.InFight.Select(use => use.Category));
        Assert.Equal(["Flask", "Food"], result.Consumables.Prepull.Select(use => use.Category));
        Assert.DoesNotContain(result.Consumables.Missing, missing => missing != "Weapon enhancement");
    }

    [Fact]
    public void ConsumablesListPrepullInFightWeaponEnhancementsAndWhatIsMissing()
    {
        var result = Build(
            casts: [Cast(30_000, 17531, "Restore Mana"), Cast(50_000, 17531, "Restore Mana"), Cast(40_000, 23000, "Ez-Thro Dynamite")],
            buffs:
            [
                Buff(12_000, "removebuff", 28507), // pre-potion
                Buff(20_000, "applybuff", 17538)   // already listed from the pull auras
            ],
            combatantInfo: Info(
                gear: [Item(15, 100, id: 19019, permanentEnchant: 2646, temporaryEnchant: 2629)],
                auras: [Aura(17538, "Elixir of the Mongoose"), Aura(1248420, "Well Fed")]),
            spells: [Spell(28507, "Haste Potion"), Spell(17538, "Elixir of the Mongoose"), Spell(17531, "Restore Mana", "temp.jpg")],
            itemNames: new ItemNames(
                new Dictionary<int, string> { [19019] = "Thunderfury" },
                new Dictionary<int, string> { [2646] = "Agility +25", [2629] = "Wowhead's name" }));

        Assert.Equal(["Elixir", "Food", "Potion"], result.Consumables.Prepull.Select(use => use.Category));
        Assert.Equal(["Restore Mana", "Ez-Thro Dynamite"], result.Consumables.InFight.Select(use => use.Ability));
        Assert.Equal(["Major Mana Potion", null], result.Consumables.InFight.Select(use => use.Item));
        Assert.Equal("inv_potion_76.jpg", result.Consumables.InFight[0].Icon); // the log's placeholder icon is replaced
        Assert.Equal([20, 40], result.Consumables.InFight[0].UseSeconds);
        Assert.Equal([new("Main hand", 2629, "Brilliant Mana Oil", "inv_potion_100.jpg")], result.Consumables.WeaponEnhancements);
        var weapon = Assert.Single(result.Character!.Gear);
        Assert.Equal(("Thunderfury", "Agility +25", "Brilliant Mana Oil"), (weapon.Name, weapon.PermanentEnchantName, weapon.TemporaryEnchantName));
        Assert.Empty(result.Consumables.Missing);
        Assert.Equal(3, result.Consumables.PotionsUsed); // the pre-potion and both Restore Mana
        Assert.Null(result.Consumables.PotionsPossible); // classic potion cooldowns differ by potion
    }

    [Theory]
    // The log's own game decides which items a potion spell and an oil or stone enchant stand for.
    [InlineData("forever", 440, "Lesser Healing Potion", "inv_potion_50.jpg", 2625, "Lesser Mana Oil", "inv_potion_99.jpg")]
    [InlineData("forever", 1244863, "Minor Discolored Healing Potion", "inv_potion_35.jpg", 1643, "Dense Sharpening Stone", "inv_stone_sharpeningstone_05.jpg")]
    [InlineData("forever", 28495, null, null, 2713, null, null)] // Burning Crusade items aren't in Forever
    [InlineData("classic", 440, "Lesser Healing Potion or Discolored Healing Potion", "inv_potion_50.jpg", 1643, "Dense Sharpening Stone", "inv_stone_sharpeningstone_05.jpg")]
    [InlineData("classic", 1244863, null, null, 2713, null, null)] // Forever's own spell isn't Classic's
    [InlineData("anniversary", 28495, "Super Healing Potion or Healing Potion Injector or Auchenai Healing Potion or Crystal Healing Potion", "inv_potion_131.jpg",
        2713, "Adamantite Sharpening Stone", "inv_stone_sharpeningstone_07.jpg")]
    [InlineData("midnight", 17531, null, null, 2625, null, null)] // Retail has neither table
    public void PotionsAndWeaponEnhancementsUseTheLogsOwnGame(string expansion, int potionSpell, string? potion, string? potionIcon,
        int enchant, string? enhancement, string? enhancementIcon)
    {
        var result = Build(
            casts: [Cast(Start + 5_000, potionSpell, "Healing Potion")],
            combatantInfo: Info(expansion: expansion, gear: [Item(15, 60, id: 19019, temporaryEnchant: enchant)]),
            spells: [Spell(potionSpell, "Healing Potion", "temp.jpg")]); // the log's placeholder icon

        var use = Assert.Single(result.Consumables.InFight);
        Assert.Equal((potion, potionIcon), (use.Item, use.Icon));
        Assert.Equal([new("Main hand", enchant, enhancement, enhancementIcon)], result.Consumables.WeaponEnhancements);
        Assert.Equal(enhancement, Assert.Single(result.Character!.Gear).TemporaryEnchantName);
    }

    [Theory]
    [InlineData(24, 1)]
    [InlineData(324, 1)]
    [InlineData(325, 2)]
    [InlineData(342, 2)]
    [InlineData(625, 3)]
    public void RetailAllowsOnePotionPlusOnePerFullFiveMinutesAfterTheFirst25Seconds(int fightSeconds, int possible)
    {
        var result = Build(
            casts: [Cast(Start + 60_000, 431932, "Tempered Potion")],
            combatantInfo: Info(expansion: "midnight"),
            spells: [Spell(431932, "Tempered Potion")],
            end: Start + fightSeconds * 1000L);

        Assert.Equal(1, result.Consumables.PotionsUsed);
        Assert.Equal(possible, result.Consumables.PotionsPossible);
    }

    [Theory]
    [InlineData("Warrior", new[] { "Flask or elixir", "Food buff", "Weapon enhancement" })]
    [InlineData("Hunter", new[] { "Flask or elixir", "Food buff" })]
    public void ConsumablesReportMissingFlaskFoodAndWeaponEnhancement(string className, string[] missing)
    {
        var result = Build(combatantInfo: Info(gear: [Item(15, 100)]), className: className);
        Assert.Equal(missing, result.Consumables.Missing);
    }

    [Fact]
    public void WithoutCombatantInfoThereIsNoCharacterAndNothingIsReportedMissing()
    {
        var result = Build();
        Assert.Null(result.Character);
        Assert.Empty(result.Consumables.Missing);
        Assert.Empty(result.Consumables.Prepull);
    }

    [Fact]
    public void CharacterListsGearEnchantsGemsStatsTalentsAndRaidBuffs()
    {
        var result = Build(
            combatantInfo: Info(
                expansion: "forever",
                gear:
                [
                    Item(0, 60, permanentEnchant: 2543), Item(1, 63), Item(2, 61), Item(3, 1, icon: "shirt.jpg"),
                    Item(15, 62, permanentEnchant: 1900, gems: [new { id = 5, itemLevel = 70, icon = "gem.jpg" }]),
                    Item(16, 60, icon: "inv_shield_01.jpg"), Item(17, 64), Item(18, 0, id: 0)
                ],
                auras: [Aura(900, "Lone Wolf"), Aura(902, "Battle Shout", source: 3), Aura(902, "Battle Shout", source: 4), Aura(903, "Well Fed")],
                stats: new Dictionary<string, double> { ["agility"] = 541, ["critMelee"] = 90, ["critSpell"] = 98, ["mastery"] = 0 }),
            className: "Hunter");

        var character = result.Character!;
        Assert.Equal("forever", character.Expansion);
        Assert.Equal(61.7, character.AverageItemLevel); // shirt and empty slots are ignored
        Assert.Equal(["Head", "Neck", "Shoulder", "Shirt", "Main hand", "Off hand", "Ranged"], character.Gear.Select(item => item.SlotName));
        Assert.Equal(["Shoulder", "Ranged"], character.MissingEnchantSlots);
        Assert.False(character.Gear.Single(item => item.SlotName == "Off hand").Enchantable);
        var mainHand = character.Gear.Single(item => item.SlotName == "Main hand");
        Assert.Equal((1900, (int?)null), (mainHand.PermanentEnchant, mainHand.TemporaryEnchant));
        Assert.Equal([new(5, 70, "gem.jpg")], mainHand.Gems);
        Assert.Equal([new("Agility", 541), new("Critical strike", 98)], character.Stats);
        Assert.Equal(["Lone Wolf"], character.Talents.Select(aura => aura.Name));
        Assert.Equal(["Battle Shout"], character.RaidBuffs.Select(aura => aura.Name));
    }

    [Fact]
    public void CharacterHandlesMissingGearAndAuraLists()
    {
        var result = Build(combatantInfo: JsonSerializer.SerializeToElement(new { expansion = "midnight", gear = "none" }));
        Assert.Empty(result.Character!.Gear);
        Assert.Equal(0, result.Character.AverageItemLevel);
        Assert.Empty(result.Character.Talents);
        Assert.Empty(result.Character.TalentTree);
        Assert.Null(result.Character.SpecId);
    }

    [Fact]
    public void CharacterCarriesTheSpecAndTalentTreeChoices()
    {
        var result = Build(combatantInfo: JsonSerializer.SerializeToElement(new
        {
            expansion = "midnight",
            specID = 254,
            talentTree = new[] { new { id = 1001, rank = 2, nodeID = 5 }, new { id = 1002, rank = 1, nodeID = 6 } }
        }));
        Assert.Equal(254, result.Character!.SpecId);
        Assert.Equal(new Dictionary<int, int> { [1001] = 2, [1002] = 1 }, result.Character.TalentTree);
        Assert.Null(result.Character.TalentSpecId); // talents that are in none of the edition's trees
    }

    [Fact]
    public void AForeverCharactersTreeComesFromTheirTalentsNotTheLogsSpecId()
    {
        // Warcraft Logs gives Forever's own spec id (1485), which no tree has; the talents (mostly Beast Mastery) do.
        var result = Build(combatantInfo: JsonSerializer.SerializeToElement(new
        {
            expansion = "forever",
            specID = 1485,
            talentTree = new[] { new { id = 129621, rank = 5 }, new { id = 129623, rank = 5 }, new { id = 129672, rank = 5 } }
        }));
        Assert.Equal((1485, 253), (result.Character!.SpecId, result.Character.TalentSpecId));
    }

    [Fact]
    public void ThroughputIsBucketedIntoFiveSecondSlicesWithAShorterLastSlice()
    {
        var result = Build(
            hits: [Hit(10_500, 1, "Strike", 100), Hit(14_999, 1, "Strike", 400), Hit(71_000, 1, "Strike", 30), Hit(80_000, 1, "Strike", 999)],
            end: 72_000);

        Assert.Equal(13, result.Throughput.Count);
        Assert.Equal(new ThroughputBucketValue(0, 500, 100), Value(result.Throughput[0]));
        Assert.Equal(new ThroughputBucketValue(60, 30, 15), Value(result.Throughput[12]));
    }

    [Fact]
    public void EventsWithoutIdsOrTimestampsAreIgnored()
    {
        var result = Build(
            buffs: [JsonSerializer.SerializeToElement(new { timestamp = 20_000, type = "applybuff" }), JsonSerializer.SerializeToElement(new { abilityGameID = 5, type = "applybuff" })],
            resources: [JsonSerializer.SerializeToElement(new { resourceChange = 10 })]);
        Assert.Empty(result.Buffs);
        Assert.Empty(result.Resources);
    }

    private readonly record struct ThroughputBucketValue(double Start, double Amount, double PerSecond);

    private static ThroughputBucketValue Value(Models.Breakdown.ThroughputBucket bucket) => new(bucket.StartSeconds, bucket.Amount, bucket.PerSecond);

    private static Models.Breakdown.PlayerBreakdown Build(
        IReadOnlyList<BreakdownCast>? casts = null,
        IReadOnlyList<BreakdownHit>? hits = null,
        IReadOnlyList<JsonElement>? buffs = null,
        IReadOnlyList<JsonElement>? resources = null,
        JsonElement? combatantInfo = null,
        IReadOnlyList<RotationSpellMetadata>? spells = null,
        string? className = "Warrior",
        long end = End,
        GameCatalog? catalog = null,
        string? encounterName = null,
        IReadOnlyList<JsonElement>? raidEvents = null,
        IReadOnlyList<JsonElement>? incoming = null,
        IReadOnlyDictionary<int, string>? abilityNames = null,
        ItemNames? itemNames = null) =>
        PlayerBreakdownBuilder.Build(new BreakdownInput
        {
            FightStart = Start,
            FightEnd = end,
            SourceId = Player,
            ClassName = className,
            Casts = casts ?? [],
            Hits = hits ?? [],
            BuffEvents = buffs ?? [],
            ResourceEvents = resources ?? [],
            CombatantInfo = combatantInfo,
            Spells = (spells ?? []).ToDictionary(spell => spell.SpellId),
            Catalog = catalog,
            EncounterName = encounterName,
            RaidEvents = raidEvents,
            IncomingEvents = incoming ?? [],
            AbilityNames = abilityNames ?? new Dictionary<int, string>(),
            ItemNames = itemNames
        });

    private static JsonElement Damage(long timestamp, int spellId, int target) =>
        JsonSerializer.SerializeToElement(new { timestamp, type = "damage", abilityGameID = spellId, targetID = target, amount = 1000 });

    private static BreakdownCast Cast(long timestamp, int spellId, string ability, string type = "cast", IReadOnlyList<ClassResource>? resources = null) =>
        new(timestamp, spellId, ability, type, resources ?? []);

    private static BreakdownHit Hit(long timestamp, int spellId, string ability, double amount, bool crit = false) =>
        new(timestamp, spellId, ability, amount, crit ? 2 : 1);

    private static JsonElement Buff(long timestamp, string type, int spellId, int source = Player) =>
        JsonSerializer.SerializeToElement(new { timestamp, type, abilityGameID = spellId, sourceID = source, targetID = Player });

    private static JsonElement Change(long timestamp, int spellId, int type, double change, double waste, double max) =>
        JsonSerializer.SerializeToElement(new
        {
            timestamp, type = "resourcechange", abilityGameID = spellId, resourceChangeType = type,
            resourceChange = change, waste, maxResourceAmount = max
        });

    private static RotationSpellMetadata Spell(int id, string name, string? icon = null) => new() { SpellId = id, Name = name, Icon = icon };

    private static object Aura(int spellId, string name, int source = Player) => new { source, ability = spellId, stacks = 1, icon = name + ".jpg", name };

    private static Dictionary<string, object?> Item(
        int slot, int itemLevel, int id = 1000, int? permanentEnchant = null, int? temporaryEnchant = null, string? icon = null, object[]? gems = null) =>
        new()
        {
            ["slot"] = slot, ["id"] = id == 1000 ? 1000 + slot : id, ["itemLevel"] = itemLevel, ["quality"] = 4,
            ["icon"] = icon ?? "inv_item.jpg", ["permanentEnchant"] = permanentEnchant, ["temporaryEnchant"] = temporaryEnchant, ["gems"] = gems
        };

    /// <summary>A combatant info event; gear is placed at each item's slot index, with empty slots between.</summary>
    private static JsonElement Info(
        string expansion = "forever", IReadOnlyList<Dictionary<string, object?>>? gear = null, object[]? auras = null, Dictionary<string, double>? stats = null)
    {
        var slots = new List<object>();
        foreach (var item in gear ?? [])
        {
            while (slots.Count < (int)item["slot"]!)
            {
                slots.Add(new { id = 0, itemLevel = 0, quality = 0, icon = "inv_empty.jpg" });
            }
            slots.Add(item.Where(pair => pair.Key != "slot" && pair.Value is not null).ToDictionary());
        }
        var info = new Dictionary<string, object> { ["expansion"] = expansion, ["gear"] = slots, ["auras"] = auras ?? [] };
        foreach (var (stat, value) in stats ?? [])
        {
            info[stat] = value;
        }
        return JsonSerializer.SerializeToElement(info);
    }
}
