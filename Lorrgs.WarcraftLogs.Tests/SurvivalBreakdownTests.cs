using System.Text.Json;
using Lorrgs.WarcraftLogs.GameData;
using Lorrgs.WarcraftLogs.Models;
using Lorrgs.WarcraftLogs.Services.Breakdown;

namespace Lorrgs.WarcraftLogs.Tests;

public sealed class SurvivalBreakdownTests
{
    private const int Me = 7;
    private const int Healer = 8;
    private const int Boss = 100;

    private static readonly Dictionary<int, RotationSpellMetadata> Spells = new()
    {
        [1] = new() { SpellId = 1, Name = "Melee" }, [2] = new() { SpellId = 2, Name = "Deep Breath" }, [3] = new() { SpellId = 3, Name = "Flame Breath" },
        [4] = new() { SpellId = 4, Name = "Blessing of Sacrifice" }, [5] = new() { SpellId = 5, Name = "Flash of Light" }, [6] = new() { SpellId = 6, Name = "Master Healthstone" },
        [7] = new() { SpellId = 7, Name = "Divine Shield" }, [8] = new() { SpellId = 8, Name = "Power Infusion" }, [9] = new() { SpellId = 9, Name = "Pain Suppression" },
        [10] = new() { SpellId = 10, Name = "Hurtful Strike" }
    };

    [Fact]
    public void DamageTakenIsGroupedByAbilityAndSourceWithTheEncountersRules()
    {
        var survival = Build(
            [
                Damage(1000, 1, Boss, 500), Damage(2000, 1, Boss, 300), Damage(3000, 2, Boss, 2000, absorbed: 100),
                Damage(4000, 3, Boss, 800), Damage(5000, 4, Healer, 400), Damage(5500, 10, Boss, 250), Damage(6000, 1, 0, 50),
                Damage(6500, 1, Boss, 99, target: Healer), Heal(7000, 5, Healer, 600)
            ],
            encounter: "Onyxia", role: "dps");

        Assert.Equal(4300, survival.DamageTaken);
        Assert.Equal(600, survival.HealingReceived);
        var melee = survival.DamageTakenByAbility.Single(row => row.Ability == "Melee" && row.Source == "Onyxia");
        Assert.Equal((2, 800.0, (string?)null), (melee.Hits, melee.Amount, melee.Rule));
        Assert.Equal("Environment", survival.DamageTakenByAbility.Single(row => row.Amount == 50).Source);
        var breath = survival.DamageTakenByAbility[0];
        Assert.Equal(("Deep Breath", "avoidable", 100.0), (breath.Ability, breath.Rule, breath.Absorbed));
        Assert.Contains("deep breath", breath.Tip);
        Assert.Equal("avoidable-unless-role", survival.DamageTakenByAbility.Single(row => row.Ability == "Flame Breath").Rule);
        Assert.Equal((2, 2900.0), (survival.AvoidableHits, survival.AvoidableDamage));
        Assert.Equal(400, survival.DamageTakenForOthers); // Hurtful Strike is a Gruul soak, not Onyxia's

        var tank = Build([Damage(4000, 3, Boss, 800), Damage(5500, 10, Boss, 250)], encounter: "Gruul the Dragonkiller", role: "tank");
        Assert.Equal(250, tank.DamageTakenForOthers);
        Assert.Equal(0, tank.AvoidableHits);
        var onyxiaTank = Build([Damage(4000, 3, Boss, 800)], encounter: "Onyxia", role: "tank");
        Assert.Null(onyxiaTank.DamageTakenByAbility.Single().Rule);
    }

    [Fact]
    public void DeathsRecapTheLastSecondsTheKillingBlowAndTheDefensivesLeft()
    {
        var survival = Build(
            [
                Damage(2000, 1, Boss, 100, hp: 90),
                Damage(15000, 1, Boss, 400, hp: 50), Heal(16000, 5, Healer, 200, hp: 70), Damage(20000, 2, Boss, 900, hp: 0),
                Death(20000, killer: Boss, ability: 2)
            ],
            casts: [Cast(5000, 7, "Divine Shield")],
            buffs: [Buff(18000, "applybuff", 9, Healer), Buff(19000, "applybuff", 4, Healer), Buff(19500, "removebuff", 4, Healer)],
            className: "Paladin");

        var death = Assert.Single(survival.Deaths);
        Assert.Equal((19.0, "Deep Breath", "Onyxia"), (death.Seconds, death.KillingAbility, death.Killer));
        Assert.Equal(["damage", "heal", "damage"], death.Events.Select(item => item.Kind));
        Assert.Equal([50.0, 70.0, 0.0], death.Events.Select(item => item.HealthPercent!.Value));
        Assert.Equal("Healer", death.Events[1].Source);
        // Divine Shield was used 15 s before, on a 300 s cooldown
        Assert.DoesNotContain("Divine Shield", death.DefensivesAvailable);
        Assert.Contains("Divine Protection", death.DefensivesAvailable);
        Assert.Contains("Lay on Hands", death.DefensivesAvailable);
        Assert.Equal(["Pain Suppression"], death.ExternalsActive);
        Assert.Equal(["Pain Suppression", "Blessing of Sacrifice"], survival.ExternalsReceived.Select(use => use.Ability));
        Assert.Equal("Healer", survival.ExternalsReceived[0].Player);
        Assert.Equal(["Divine Shield"], survival.Defensives.Select(use => use.Ability));
    }

    [Fact]
    public void DeathsWithoutKillerFallBackToTheLastHit()
    {
        var survival = Build([Damage(5000, 1, Boss, 400, hp: 0), Death(5000)]);
        var death = Assert.Single(survival.Deaths);
        Assert.Equal(("Melee", "Onyxia"), (death.KillingAbility, death.Killer));
        Assert.Empty(death.DefensivesAvailable); // no class, no catalog spells

        var feigned = Build([Damage(4000, 1, Boss, 400), JsonSerializer.SerializeToElement(new { timestamp = 5000L, type = "death", targetID = Me, feign = true })]);
        Assert.Empty(feigned.Deaths);

        var nothing = Build([Death(5000)]);
        Assert.Null(Assert.Single(nothing.Deaths).KillingAbility);
    }

    [Fact]
    public void ExternalsGivenHealingItemsAndSelfCastsAreListed()
    {
        var survival = Build(
            [Heal(30000, 6, Me, 1200, hp: 80), Heal(30100, 5, Healer, 50)],
            casts:
            [
                Cast(10000, 8, "Power Infusion", target: Healer), Cast(12000, 9, "Pain Suppression", target: Me),
                Cast(13000, 9, "Pain Suppression", target: 99), Cast(30000, 6, "Master Healthstone"),
                Cast(31000, 6, "Master Healthstone", type: "begincast"), Cast(40000, 11, "Super Healing Potion")
            ]);

        Assert.Equal(["Healer", "#99"], survival.ExternalsGiven.Select(use => use.Player));
        Assert.Equal(["Pain Suppression"], survival.Defensives.Select(use => use.Ability));
        var stone = survival.HealingItems[0];
        Assert.Equal(("Healthstone", 1200.0), (stone.Kind, stone.Healed));
        Assert.Equal(0, stone.HealthPercentBefore); // 80 of 100 after healing 1200
        var potion = survival.HealingItems[1];
        Assert.Equal(("Healing potion", 0.0, (double?)null), (potion.Kind, potion.Healed, potion.HealthPercentBefore));
    }

    [Fact]
    public void NoIncomingDataMeansNoSurvivalTab()
    {
        Assert.Null(PlayerBreakdownBuilder.Build(Input([])).Survival);
        Assert.NotNull(PlayerBreakdownBuilder.Build(Input([], buffs: [Buff(1000, "applybuff", 9, Healer)])).Survival);
    }

    [Theory]
    [InlineData("Lay on Hands", null)]
    [InlineData("Master Healthstone", "Healthstone")]
    [InlineData("Major Rejuvenation Potion", "Healing potion")]
    [InlineData("Algari Healing Draught", "Healing potion")]
    [InlineData("Healing Injector", "Healing potion")]
    [InlineData("Demonic Rune", "Rune")]
    [InlineData("Dark Rune", "Rune")]
    [InlineData(" ", null)]
    public void HealingItemsAreKnownByName(string name, string? kind) =>
        Assert.Equal(kind, DefensiveSpells.HealingItemKind(name));

    [Fact]
    public void EncounterRulesMatchByNameWithFightWideRulesLast()
    {
        Assert.Equal("avoidable", EncounterRules.Find("onyxia", "deep breath")!.Kind);
        Assert.Equal("tank", EncounterRules.Find("Nightbane", "Smoldering Breath")!.Role);
        Assert.Equal("avoidable", EncounterRules.Find("Any Boss", "Falling")!.Kind);
        Assert.Null(EncounterRules.Find("Any Boss", "Deep Breath"));
        Assert.Null(EncounterRules.Find(null, null));
    }

    [Fact]
    public void RaidAuditListsEachPlayersPreparation()
    {
        var input = Input([], edition: "forever") with
        {
            RaidCombatantInfo =
            [
                Info(Me, gear: [Item(0, 100, enchant: 1), Item(4, 110), Item(15, 120, icon: "inv_sword_1", temporary: 5), Item(16, 120, icon: "inv_axe_2")],
                    auras: [Aura(17628, "Flask of Supreme Power", Me), Aura(33077, "Agility", Me), Aura(1, "Mark of the Wild", Healer), Aura(24799, "Well Fed", Me)]),
                Info(Healer, gear: [Item(15, 100, icon: "inv_mace_1"), Item(16, 100, icon: "inv_shield_1")], auras: []),
                Info(Healer, gear: [], auras: []),
                Info(55, gear: [], auras: [Aura(11348, "Greater Armor", 55), Aura(999, "Something", null)]),
                Info(0, gear: [], auras: [])
            ]
        };
        var audit = PlayerBreakdownBuilder.Build(input).RaidAudit;

        Assert.Equal(["#55", "Me", "Healer"], audit.Select(row => row.Name)); // no class first, then by class
        var me = audit.Single(row => row.Name == "Me");
        Assert.Equal(112.5, me.AverageItemLevel);
        Assert.Equal(["Chest", "Main hand", "Off hand"], me.MissingEnchantSlots);
        Assert.Equal(["Off hand"], me.MissingWeaponEnhancements);
        Assert.Equal((1, 1, 1, 1), (me.Flasks.Count, me.Scrolls.Count, me.Food.Count, me.RaidBuffs));
        Assert.Equal("Scroll of Agility", me.Scrolls[0]);
        var healer = audit.Single(row => row.Name == "Healer");
        Assert.Equal(["Main hand"], healer.MissingWeaponEnhancements);
        Assert.Single(audit.Single(row => row.Name == "#55").Elixirs);

        var hunter = PlayerBreakdownBuilder.Build(input with
        {
            Players = new Dictionary<int, (string, string?)> { [Me] = ("Me", "Hunter") }
        }).RaidAudit.Single(row => row.Name == "Me");
        Assert.Null(hunter.MissingWeaponEnhancements);
        var retail = PlayerBreakdownBuilder.Build(input with { Edition = "retail", Catalog = GameCatalogs.For("retail") }).RaidAudit;
        Assert.All(retail, row => Assert.Null(row.MissingWeaponEnhancements));
    }

    private static Lorrgs.WarcraftLogs.Models.Breakdown.SurvivalBreakdown Build(JsonElement[] incoming, BreakdownCast[]? casts = null, JsonElement[]? buffs = null,
        string encounter = "Onyxia", string? role = null, string? className = null) =>
        PlayerBreakdownBuilder.Build(Input(incoming, casts, buffs, encounter, role, className)).Survival!;

    private static BreakdownInput Input(JsonElement[] incoming, BreakdownCast[]? casts = null, JsonElement[]? buffs = null,
        string encounter = "Onyxia", string? role = null, string? className = null, string edition = "forever") => new()
    {
        FightStart = 1000,
        FightEnd = 61000,
        SourceId = Me,
        ClassName = className,
        Casts = casts ?? [],
        BuffEvents = buffs ?? [],
        IncomingEvents = incoming,
        Spells = Spells,
        Catalog = GameCatalogs.For(edition),
        ActorNames = new Dictionary<int, string> { [Me] = "Me", [Healer] = "Healer", [Boss] = "Onyxia" },
        Players = new Dictionary<int, (string, string?)> { [Me] = ("Me", "Paladin"), [Healer] = ("Healer", "Priest") },
        EncounterName = encounter,
        Role = role,
        Edition = edition
    };

    private static JsonElement Damage(long timestamp, int spell, int source, double amount, double absorbed = 0, double? hp = null, int target = Me) =>
        JsonSerializer.SerializeToElement(new Dictionary<string, object?>
        {
            ["timestamp"] = timestamp, ["type"] = "damage", ["sourceID"] = source, ["targetID"] = target, ["abilityGameID"] = spell,
            ["amount"] = amount, ["absorbed"] = absorbed, ["hitPoints"] = hp, ["maxHitPoints"] = hp is null ? null : 100
        });

    [Fact]
    public void HealthIsOnlyReadFromTheTargetsResources()
    {
        JsonElement Hit(int resourceActor, int source) => JsonSerializer.SerializeToElement(new
        {
            timestamp = 5000L, type = "damage", sourceID = source, targetID = Me, abilityGameID = 1, amount = 10.0,
            hitPoints = 40, maxHitPoints = 100, resourceActor
        });
        var survival = Build([Hit(1, Boss), Hit(1, Me), Hit(2, Boss), Death(5000)]);
        Assert.Equal([null, 40.0, 40.0], survival.Deaths[0].Events.Select(item => item.HealthPercent));
    }

    private static JsonElement Heal(long timestamp, int spell, int source, double amount, double? hp = null) =>
        JsonSerializer.SerializeToElement(new Dictionary<string, object?>
        {
            ["timestamp"] = timestamp, ["type"] = "heal", ["sourceID"] = source, ["targetID"] = Me, ["abilityGameID"] = spell,
            ["amount"] = amount, ["hitPoints"] = hp, ["maxHitPoints"] = hp is null ? null : 100
        });

    private static JsonElement Death(long timestamp, int? killer = null, int? ability = null) =>
        JsonSerializer.SerializeToElement(new Dictionary<string, object?>
        {
            ["timestamp"] = timestamp, ["type"] = "death", ["targetID"] = Me, ["killerID"] = killer, ["killingAbilityGameID"] = ability
        });

    private static JsonElement Buff(long timestamp, string type, int spell, int source) =>
        JsonSerializer.SerializeToElement(new { timestamp, type, abilityGameID = spell, sourceID = source, targetID = Me });

    private static BreakdownCast Cast(long timestamp, int spell, string ability, int? target = null, string type = "cast") =>
        new(timestamp, spell, ability, type, []) { TargetId = target };

    private static JsonElement Info(int source, object[] gear, object[] auras) =>
        JsonSerializer.SerializeToElement(new { sourceID = source, type = "combatantinfo", expansion = "tbc", gear = Slots(gear), auras });

    private static object[] Slots(object[] items)
    {
        var slots = new List<object>();
        foreach (Dictionary<string, object?> item in items)
        {
            while (slots.Count < (int)item["slot"]!) slots.Add(new { id = 0, itemLevel = 0 });
            slots.Add(item.Where(pair => pair.Key != "slot").ToDictionary());
        }
        return [.. slots];
    }

    private static Dictionary<string, object?> Item(int slot, int itemLevel, int? enchant = null, string icon = "inv_misc_1", int? temporary = null) =>
        new() { ["slot"] = slot, ["id"] = 1000 + slot, ["itemLevel"] = itemLevel, ["icon"] = icon, ["permanentEnchant"] = enchant, ["temporaryEnchant"] = temporary };

    private static object Aura(int ability, string name, int? source) => new { ability, name, source };
}
