using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

public class ConfigValidatorTests
{
    private static IReadOnlyList<ConfigProblem> Check(ConfigFiles files) => new ConfigValidator().Check(files);

    [Fact]
    public void ShippedConfigIsValid()
    {
        Assert.Equal(20, ConfigFiles.Names.Count);
        Assert.Equal(ConfigFiles.Names.Order(), Sample.Shipped.Present.Order());
        foreach (var name in ConfigFiles.Names)
        {
            Assert.True(File.Exists(Path.Combine(Sample.Root, "config", "schemas", name + ".schema.json")), name + " has no schema");
            Assert.Equal($"schemas/{name}.schema.json", (string?)ConfigLoader.Parse(Sample.Shipped, name)["$schema"]);
        }
        Assert.Empty(Check(Sample.Shipped));
    }

    [Fact]
    public void SpecExamplesLoad()
    {
        Assert.Empty(Check(Sample.Full));
        var tables = ConfigLoader.Load(Sample.Full).Tables;

        var unit = tables.UnitTable.FindById("u_fire_attacker_01");
        Assert.Equal((5, Tier.Ascended, Element.Fire, Race.Human, DamageType.Physical, Role.Attacker, Movement.Dash),
            (unit.Stars, unit.Tier, unit.Element, unit.Race, unit.DamageType, unit.Role, unit.Movement));
        Assert.Equal(new Stats { Hp = 6000, Atk = 3100, Def = 2200 }, unit.Stats90);
        Assert.Equal(new[] { (SlotType.Physical, 5, 5), (SlotType.Support, 3, 5), (SlotType.Defense, 2, 4) }, unit.Slots.Select(s => (s.Type, s.Start, s.Max)));
        Assert.Equal(("s_f01", "a_f01", "t_f01", "x_f01"), (unit.Skill, unit.Arts, unit.TrueArts, unit.SuperArts));
        Assert.Equal(new[] { "p_f01a", "p_f01b", "p_f01c" }, unit.Passives);
        Assert.Null(unit.Gauge);

        var banner = tables.BannerTable.FindById("banner_launch_limited");
        Assert.Equal(new TierRates { Ascended = 160, Star5 = 540, Star4 = 9300 }, banner.RatesBp);
        Assert.Equal((BannerKind.Limited, "u_fire_attacker_01", "limited_units", Tier.Star5), (banner.Kind, banner.Featured, banner.CarryGroup, banner.MultiFloor));
        Assert.Equal((60, 600, 70, 5000), (banner.SoftFrom, banner.SoftStepBp, banner.HardAt, banner.FeaturedShareBp));
        Assert.Equal((5, 50, 11), (banner.CrystalsSingle, banner.CrystalsMulti, banner.MultiCount));
    }

    private sealed record Broken(string File, string Id, string Reason, ConfigFiles Files);

    private static Broken Case(string file, string id, string reason, Action<JObject> change) => new(file, id, reason, Sample.Changed(file, change));

    private static Broken Row(string file, string id, string reason, Action<JObject> change) =>
        Case(file, id, reason, root => change(root.Properties().Select(p => p.Value).OfType<JArray>().SelectMany(a => a.OfType<JObject>()).Single(r => (string?)r["id"] == id)));

    private static readonly Dictionary<string, Func<Broken>> Cases = new()
    {
        // The four the ticket names.
        ["broken link"] = () => Row("units", "u_fire_attacker_01", "skill \"s_gone\", which does not exist", r => r["skill"] = "s_gone"),
        ["drop chances do not add up"] = () => Row("drops", "dr_01", "add up to 9999, not 10000", r => r["entries"]![0]!.Parent!.Last!["chanceBp"] = 6999),
        ["banner rates do not add up"] = () => Row("banners", "banner_launch_limited", "add up to 10001, not 10000", r => r["ratesBp"]!["star4"] = 9301),
        ["nobody can earn the item"] = () => Case("stages", "-", "", r => r["stages"]![0]!["drops"] = new JArray()) with { File = "equipment", Id = "eq_01", Reason = "nobody can earn it" },
        ["nobody can earn the unit"] = () => Case("banners", "-", "", r => r["banners"] = new JArray()) with { File = "units", Id = "u_fire_attacker_01", Reason = "nobody can earn it" },
        ["action without art"] = () => Row("skills", "s_f01", "no art", r => r.Remove("art")),

        ["drop chances above the whole"] = () => Row("drops", "dr_01", "add up to 10001, not 10000", r => r["entries"]!.Last!["chanceBp"] = 7001),
        ["banner rates below the whole"] = () => Row("banners", "banner_launch_limited", "add up to 9999, not 10000", r => r["ratesBp"]!["star4"] = 9299),
        ["featured with a share of 0"] = () => Row("banners", "banner_launch_limited", "", r => r["featuredShareBp"] = 0) with { File = "units", Id = "u_fire_attacker_01", Reason = "nobody can earn it" },
        ["pool of a tier with rate 0"] = () => Row("banners", "ba_02", "", r => r["ratesBp"] = new JObject { ["star5"] = 0, ["star4"] = 10000 }) with { File = "units", Id = "u_gen", Reason = "nobody can earn it" },
        ["nobody can earn the material"] = () => Case("growth", "ma_02", "nobody can earn it", r => ((JArray)r["materials"]!).Add(new JObject { ["id"] = "ma_02" })),

        // Every other kind of link.
        ["passive"] = () => Row("units", "u_fire_attacker_01", "passive \"p_gone\"", r => r["passives"]![0] = "p_gone"),
        ["skill of the wrong kind"] = () => Row("units", "u_fire_attacker_01", "it must be Skill", r => r["skill"] = "a_f01"),
        ["effect"] = () => Row("skills", "s_f01", "effect \"ef_gone\"", r => r["effects"]![0]!["effect"] = "ef_gone"),
        ["equipment skill"] = () => Row("equipment", "eq_01", "skill \"q_gone\"", r => r["skill"] = "q_gone"),
        ["enemy skill"] = () => Row("enemies", "en_01", "skill \"n_gone\"", r => r["skills"]![0] = "n_gone"),
        ["boss enemy"] = () => Row("bosses", "bo_01", "enemy \"en_gone\"", r => r["enemy"] = "en_gone"),
        ["boss big attack"] = () => Row("bosses", "bo_01", "bigAttack \"n_gone\"", r => r["bigAttack"] = "n_gone"),
        ["stage enemy"] = () => Row("stages", "st_01", "enemy \"en_gone\"", r => r["waves"]![0]!["enemies"]![0]!["enemy"] = "en_gone"),
        ["stage boss"] = () => Row("stages", "st_01", "boss \"bo_gone\"", r => r["waves"]![1]!["enemies"]![0]!["boss"] = "bo_gone"),
        ["stage drop"] = () => Row("stages", "st_01", "drop \"dr_gone\"", r => r["drops"] = new JArray("dr_01", "dr_gone")),
        ["banner featured"] = () => Row("banners", "banner_launch_limited", "unit \"u_gone\"", r => r["featured"] = "u_gone"),
        ["banner pool"] = () => Row("banners", "banner_launch_limited", "unit \"u_gone\"", r => r["pool"] = new JArray("u_gone")),
        ["drop reward"] = () => Row("drops", "dr_01", "equipment \"eq_gone\"", r => r["entries"]![0]!["reward"]!["id"] = "eq_gone"),
        ["growth cost"] = () => Row("growth", "gr_01", "material \"ma_gone\"", r => r["costs"]![0]!["id"] = "ma_gone"),
        ["shop price"] = () => Row("shop", "sh_01", "currency \"gold\"", r => r["price"]!["id"] = "gold"),
        ["shop reward"] = () => Row("shop", "sh_01", "material \"ma_gone\"", r => r["reward"]!["id"] = "ma_gone"),
        ["mission reward"] = () => Row("missions", "mi_01", "currency \"gold\"", r => r["rewards"]![0]!["id"] = "gold"),
        ["arena reward"] = () => Row("arena", "ar_01", "currency \"gold\"", r => r["rewards"]![0]!["id"] = "gold"),
        ["event stage"] = () => Row("events", "ev_01", "stage \"st_gone\"", r => r["stages"]![0] = "st_gone"),
        ["raid stage"] = () => Row("raids", "ra_01", "stage \"st_gone\"", r => r["stage"] = "st_gone"),

        // Rows that do not make sense.
        ["hit shares"] = () => Row("skills", "s_f01", "add up to 9999", r => r["hits"]![0]!["shareBp"] = 3999),
        ["power outside its span"] = () => Row("skills", "s_f01", "powerBp 350001 is outside 180000 to 350000", r => r["powerBp"] = 350001),
        ["cooldown outside its span"] = () => Row("skills", "s_f01", "cooldownMs 9900", r => r["cooldownMs"] = 9900),
        ["break outside its span"] = () => Row("skills", "a_f01", "breakValue 3001", r => r["breakValue"] = 3001),
        ["ascended without its last action"] = () => Row("units", "u_fire_attacker_01", "needs trueArts and superArts", r => r.Remove("superArts")),
        ["awakened without trueArts"] = () => Row("units", "u_fire_attacker_01", "an awakened unit needs trueArts", r => { r["tier"] = "awakened"; r.Remove("trueArts"); }),
        ["stars against tier"] = () => Row("units", "u_fire_attacker_01", "do not fit the tier", r => r["stars"] = 4),
        ["generator without category"] = () => Row("effects", "ef_gauge", "category is missing", r => r.Remove("category")),
        ["enemy outside the field"] = () => Row("stages", "st_01", "outside the field", r => r["waves"]![0]!["enemies"]![0]!["xMilli"] = 20001),
        ["too many waves"] = () => Row("stages", "st_01", "has 6 waves", r => { while (((JArray)r["waves"]!).Count < 6) ((JArray)r["waves"]!).Add(r["waves"]![0]!.DeepClone()); }),
        ["min above max"] = () => Case("combat", "actions.skill.powerBp", "is above max", r => r["rules"]!["actions"]!["skill"]!["powerBp"]!["min"] = 350001),

        ["place with enemy and boss"] = () => Row("stages", "st_01", "either enemy or boss", r => r["waves"]![0]!["enemies"]![0]!["boss"] = "bo_01"),
        ["place with nobody"] = () => Row("stages", "st_01", "either enemy or boss", r => ((JObject)r["waves"]![0]!["enemies"]![0]!).Remove("enemy")),
        ["hits without element"] = () => Row("skills", "a_f01", "element is missing", r => r.Remove("element")),
        ["hits without damageType"] = () => Row("skills", "a_f01", "damageType is missing", r => r.Remove("damageType")),
        ["hits without powerBp"] = () => Row("skills", "a_f01", "powerBp is missing", r => r.Remove("powerBp")),
        ["power without hits"] = () => Row("skills", "s_f01", "power but no hits", r => r.Remove("hits")),
        ["hits without area"] = () => Row("skills", "s_f01", "hits but no area", r => r.Remove("area")),
        ["box without width"] = () => Row("skills", "s_f01", "needs widthMilli and depthMilli", r => r["area"] = new JObject { ["type"] = "box", ["depthMilli"] = 1 }),
        ["box without depth"] = () => Row("skills", "s_f01", "needs widthMilli and depthMilli", r => r["area"] = new JObject { ["type"] = "box", ["widthMilli"] = 1 }),
        ["action without duration"] = () => Row("skills", "q_01", "durationTicks is missing", r => r.Remove("durationTicks")),
        ["hit after the end"] = () => Row("skills", "s_f01", "after the action has ended", r => r["durationTicks"] = 14),
        ["passive that hits"] = () => Row("skills", "p_f01b", "a passive cannot hit", r => r["powerBp"] = 1),
        ["art with id and placeholder"] = () => Row("skills", "x_f01", "can only be one", r => r["art"]!["placeholder"] = true),
        ["barrier without amountBp"] = () => Row("effects", "ef_barrier", "amountBp is missing", r => r.Remove("amountBp")),
        ["buff without amountBp"] = () => Row("effects", "ef_burn", "amountBp is missing", r => { r["kind"] = "atk_up"; r.Remove("status"); }),
        ["bleed without level"] = () => Row("effects", "ef_burn", "level is missing", r => r["status"] = "bleed"),
        ["bleed above its levels"] = () => Row("effects", "ef_burn", "level 4 is above the 3 levels", r => { r["status"] = "bleed"; r["level"] = 4; }),
        ["soft start after the hard end"] = () => Row("banners", "banner_launch_limited", "softFrom 71 comes after hardAt 70", r => r["softFrom"] = 71),
        ["slot starts above its max"] = () => Row("units", "u_fire_attacker_01", "above its max 4", r => r["slots"]![0]!["max"] = 4),
        ["arts cost above the gauge"] = () => Case("combat", "actions.arts.gaugeCost", "above gauge.max", r => r["rules"]!["actions"]!["arts"]!["gaugeCost"] = 101),
        ["trueArts cost above the gauge"] = () => Case("combat", "actions.trueArts.gaugeCost", "above gauge.maxAwakened", r => r["rules"]!["actions"]!["trueArts"]!["gaugeCost"] = 201),
        ["superArts cost above the gauge"] = () => Case("combat", "actions.superArts.gaugeCost", "above gauge.maxAscended", r => r["rules"]!["actions"]!["superArts"]!["gaugeCost"] = 301),
        ["gauge summary of another category"] = () => Row("units", "u_gen", "gauge says A, its effects say NoAilment", r => r["gauge"] = "a"),
        ["gauge summary missing"] = () => Row("units", "u_gen", "gauge says none, its effects say NoAilment", r => r.Remove("gauge")),
        ["gauge summary without an effect"] = () => Row("units", "u_fire_attacker_01", "gauge says Fire, its effects say none", r => r["gauge"] = "fire"),
        ["poison without maxHealthPerSecondBp"] = () => Row("status", "poison", "maxHealthPerSecondBp is missing", r => r.Remove("maxHealthPerSecondBp")),
        ["poison without bossCasterAttackPerSecondBp"] = () => Row("status", "poison", "bossCasterAttackPerSecondBp is missing", r => r.Remove("bossCasterAttackPerSecondBp")),
        ["burn without casterAttackPerSecondBp"] = () => Row("status", "burn", "casterAttackPerSecondBp is missing", r => r.Remove("casterAttackPerSecondBp")),
        ["blind without missBp"] = () => Row("status", "blind", "missBp is missing", r => r.Remove("missBp")),
        ["disease without healingReceivedBp"] = () => Row("status", "disease", "healingReceivedBp is missing", r => r.Remove("healingReceivedBp")),
        ["bleed without damageTakenByLevelBp"] = () => Row("status", "bleed", "damageTakenByLevelBp is missing", r => r.Remove("damageTakenByLevelBp")),
        ["paralysis that blocks nothing"] = () => Row("status", "paralysis", "must block Act", r => r.Remove("blocks")),
        ["freeze that blocks nothing"] = () => Row("status", "freeze", "must block Act", r => r.Remove("blocks")),
        ["faint that blocks nothing"] = () => Row("status", "faint", "must block Act", r => r.Remove("blocks")),
        ["seal that blocks nothing"] = () => Row("status", "seal", "must block Skill", r => r.Remove("blocks")),
        ["curse that blocks nothing"] = () => Row("status", "curse", "must block Equipment", r => r.Remove("blocks")),
        ["freeze for ever"] = () => Row("status", "freeze", "durationMs is missing", r => r["durationMs"] = null),

        // What the schema catches.
        ["critical chance under the old name"] = () => Row("units", "u_gen", "no such key", r => r["criticalBp"] = 1),
        ["same id twice"] = () => Case("drops", "dr_01", "stands 2 times", r => ((JArray)r["drops"]!).Add(r["drops"]![0]!.DeepClone())),
        ["missing key"] = () => Row("units", "u_fire_attacker_01", "stats90.atk: is missing", r => ((JObject)r["stats90"]!).Remove("atk")),
        ["missing combat number"] = () => Case("combat", "-", "criticalBp: is missing", r => ((JObject)r["rules"]!["damage"]!).Remove("criticalBp")),
        ["unknown key"] = () => Row("units", "u_fire_attacker_01", "no such key", r => r["atack"] = 1),
        ["half a number"] = () => Row("units", "u_fire_attacker_01", "whole number", r => r["stats90"]!["atk"] = 0.5),
        ["negative number"] = () => Row("drops", "dr_01", "too small", r => r["entries"]![0]!["chanceBp"] = -1),
        ["unknown word"] = () => Row("units", "u_fire_attacker_01", "allowed values (is \"plasma\")", r => r["element"] = "plasma"),
        ["number above int"] = () => Row("units", "u_fire_attacker_01", "units[0].stats90.atk: 3000000000 is too big", r => r["stats90"]!["atk"] = 3_000_000_000),
        ["number above long"] = () => Row("units", "u_fire_attacker_01", "units[0].stats90.atk: 99999999999999999999 is too big", r => r["stats90"]!["atk"] = new JValue((object)System.Numerics.BigInteger.Parse("99999999999999999999"))),
        ["a list of nothing"] = () => Case("units", "units[0]", "object expected", r => r["units"] = new JArray(JValue.CreateNull())),

        // Files as a whole.
        ["missing file"] = () => new("flags", "-", "missing", Sample.Full.With("flags", null)),
        ["unknown file"] = () => new("flagz", "-", "no such config file", Sample.Full.With("flagz", "{}")),
        ["not JSON"] = () => new("flags", "-", "not readable", Sample.Full.With("flags", "{ \"flags\": [")),
        ["empty file"] = () => new("flags", "-", "not readable", Sample.Full.With("flags", "")),
        ["leading zero"] = () => Text("combat", "\"unitsPerParty\": 4", "\"unitsPerParty\": 04"),
        ["hex"] = () => Text("combat", "\"unitsPerParty\": 4", "\"unitsPerParty\": 0x4"),
        ["single quotes"] = () => Text("combat", "\"unitsPerParty\"", "'unitsPerParty'"),
        ["comma at the end"] = () => Text("combat", "\"timeLimitMs\": 600000", "\"timeLimitMs\": 600000,"),
        ["broken letters"] = () => Text("shop", "crystals", "\ud800"),
        ["same key twice"] = () => new("flags", "-", "not readable", Sample.Full.With("flags", "{ \"flags\": [], \"flags\": [] }")),
        ["text after the end"] = () => new("flags", "-", "after", Sample.Full.With("flags", "{ \"flags\": [] } {}")),
    };

    /// <summary>Text that is not strict JSON, though many readers let it pass.</summary>
    private static Broken Text(string file, string from, string to)
    {
        var text = Sample.Full.Text(file)!;
        Assert.Contains(from, text);
        return new(file, "-", "not readable as JSON", Sample.Full.With(file, text.Replace(from, to)));
    }

    public static TheoryData<string> CaseNames => new(Cases.Keys);

    [Theory, MemberData(nameof(CaseNames))]
    public void RefusesEachBrokenCase(string name)
    {
        var broken = Cases[name]();
        var problems = Check(broken.Files);
        Assert.Contains(problems, p => p.File == broken.File && p.Id == broken.Id && p.Reason.Contains(broken.Reason));
        Assert.All(problems, p => Assert.NotEmpty(p.Reason));
    }

    [Fact]
    public void AUnitThatLeftTheBannersStaysWithAReason()
    {
        var files = Sample.Change(Sample.Changed("banners", r => r["banners"] = new JArray()), "units", r => { foreach (var u in r["units"]!) u["unearnable"] = "left the banners"; });
        Assert.Empty(Check(files));
        Assert.True(ConfigLoader.Load(files).Tables.UnitTable.TryFindById("u_fire_attacker_01", out _));
    }

    [Fact]
    public void FinalArtRefusesPlaceholders()
    {
        var problems = new ConfigValidator(finalArt: true).Check(Sample.Full);
        Assert.Equal(["a_f01", "n_01", "q_01", "s_f01", "t_f01"], problems.Select(p => p.Id));
        Assert.All(problems, p => Assert.Contains("placeholder", p.Reason));
    }

    [Fact]
    public void AHitMayStateThatItHasNoPower() =>
        Assert.Empty(Check(Sample.Changed("skills", r => { r["skills"]![0]!["powerBp"] = 0; r["skills"]![0]!["breakValue"] = 0; })));

    /// <summary>Typed in from the spec by hand. A changed number is changed here too, on purpose.</summary>
    private static readonly Dictionary<string, object?> SpecNumbers = new()
    {
        // 6.1
        ["combat.battle.unitsPerParty"] = 4,
        ["combat.battle.wavesUsual"] = 3,
        ["combat.battle.wavesMin"] = 1,
        ["combat.battle.wavesMax"] = 5,
        ["combat.battle.skillsReadyAtWaveStart"] = true,
        ["combat.battle.continueCostCrystals"] = 5,
        ["combat.battle.continueCostStepCrystals"] = 0,
        ["combat.battle.continueHealBp"] = 10000,
        ["combat.battle.continueFailsBonusGoals"] = true,
        // 6.2
        ["combat.movement.fieldWidthMilli"] = 20000,
        ["combat.movement.fieldDepthMilli"] = 4000,
        ["combat.movement.depthMatters"] = true,
        ["combat.movement.rangedHoldMinMilli"] = 8000,
        ["combat.movement.rangedHoldMaxMilli"] = 12000,
        ["combat.movement.lineAreaDepthMilli"] = 1000,
        ["combat.movement.floatIgnoresGroundAreas"] = true,
        ["combat.movement.pushRecoverMs"] = 1000,
        // 6.3, and the break values of 6.7
        ["combat.actions.basicPowerBp"] = 10000,
        ["combat.actions.skillCancelsBasic"] = true,
        ["combat.actions.skill.gaugeCost"] = 0,
        ["combat.actions.skill.cooldownMs.min"] = 10000,
        ["combat.actions.skill.cooldownMs.max"] = 18000,
        ["combat.actions.skill.powerBp.min"] = 180000,
        ["combat.actions.skill.powerBp.max"] = 350000,
        ["combat.actions.skill.breakValue.min"] = 600,
        ["combat.actions.skill.breakValue.max"] = 1800,
        ["combat.actions.arts.gaugeCost"] = 100,
        ["combat.actions.arts.powerBp.min"] = 1500000,
        ["combat.actions.arts.powerBp.max"] = 3000000,
        ["combat.actions.arts.breakValue.min"] = 1000,
        ["combat.actions.arts.breakValue.max"] = 3000,
        ["combat.actions.trueArts.gaugeCost"] = 200,
        ["combat.actions.trueArts.powerBp.min"] = 3000000,
        ["combat.actions.trueArts.powerBp.max"] = 10000000,
        ["combat.actions.trueArts.breakValue.min"] = 2000,
        ["combat.actions.trueArts.breakValue.max"] = 4000,
        ["combat.actions.superArts.gaugeCost"] = 300,
        ["combat.actions.superArts.powerBp.min"] = 10000000,
        ["combat.actions.superArts.powerBp.max"] = 18000000,
        ["combat.actions.equipment.gaugeCost"] = 0,
        ["combat.actions.equipment.cooldownMs.min"] = 20000,
        ["combat.actions.equipment.cooldownMs.max"] = 60000,
        ["combat.actions.equipment.breakValue.min"] = 0,
        ["combat.actions.equipment.breakValue.max"] = 1500,
        ["combat.cutIn.artsMs"] = 800,
        ["combat.cutIn.trueArtsMs"] = 1200,
        ["combat.cutIn.superArtsMs"] = 2000,
        ["combat.cutIn.pausesSolo"] = true,
        ["combat.cutIn.pausesCoop"] = false,
        ["combat.cutIn.coopOnlyCasterSeesFull"] = true,
        // 6.4
        ["combat.gauge.max"] = 100,
        ["combat.gauge.maxAwakened"] = 200,
        ["combat.gauge.maxAscended"] = 300,
        ["combat.gauge.hp50ThresholdBp"] = 5000,
        ["combat.gauge.targetMilliPerSecond.newTeam.min"] = 1000,
        ["combat.gauge.targetMilliPerSecond.newTeam.max"] = 2000,
        ["combat.gauge.targetMilliPerSecond.endOfStory.min"] = 3000,
        ["combat.gauge.targetMilliPerSecond.endOfStory.max"] = 4000,
        ["combat.gauge.targetMilliPerSecond.raidReady.min"] = 6000,
        ["combat.gauge.targetMilliPerSecond.raidReady.max"] = 8000,
        ["combat.ether.gaugePerOrb"] = 10,
        ["combat.ether.powerPerOrbBp"] = 66000,
        ["combat.ether.maxOrbsPerAction"] = 5,
        ["combat.ether.brokenTargetsDrop"] = false,
        // 6.5
        ["combat.damage.attackScale"] = 700,
        ["combat.damage.attackHalf"] = 3500,
        ["combat.damage.defenseHalf"] = 5000,
        ["combat.damage.minimumDamage"] = 1,
        ["combat.damage.criticalBp"] = 12500,
        ["combat.damage.superCriticalBp"] = 30000,
        ["combat.damage.criticalIgnoresDefense"] = true,
        ["combat.damage.criticalChanceMinBp"] = 0,
        ["combat.damage.criticalChanceMaxBp"] = 10000,
        ["combat.damage.criticalDamageUpAdds"] = true,
        ["combat.damage.killerBucket"] = "damage_dealt",
        ["combat.damage.brokenBp"] = 12500,
        ["combat.elements.advantageBp"] = 12000,
        ["combat.elements.disadvantageBp"] = 8000,
        ["combat.elements.neutralBp"] = 10000,
        // 6.6
        ["combat.elements.beats"] = "fire>earth earth>water water>fire light>dark dark>light",
        // 6.7
        ["bosses.brokenMs"] = 10000,
        ["bosses.orbsToCast"] = 5,
        ["bosses.orbMs"] = 5000,
        ["bosses.bigAttackWarningMs"] = 2000,
        ["bosses.castCancelledBy"] = "broken paralysis freeze faint",
        // 6.8
        ["status.stuns"] = "paralysis freeze faint",
        ["status.bossSameStunResistBp"] = 5000,
        ["status.bossSameStunResistMs"] = 20000,
        ["status.poison.durationMs"] = 10000,
        ["status.poison.maxHealthPerSecondBp"] = 100,
        ["status.poison.bossCasterAttackPerSecondBp"] = 20000,
        ["status.burn.durationMs"] = 10000,
        ["status.burn.casterAttackPerSecondBp"] = 15000,
        ["status.paralysis.durationMs"] = 5000,
        ["status.paralysis.blocks"] = "act",
        ["status.freeze.durationMs"] = 5000,
        ["status.freeze.blocks"] = "act",
        ["status.faint.durationMs"] = 4000,
        ["status.faint.blocks"] = "act",
        ["status.seal.durationMs"] = 10000,
        ["status.seal.blocks"] = "skill",
        ["status.curse.durationMs"] = 10000,
        ["status.curse.blocks"] = "equipment",
        ["status.blind.durationMs"] = 10000,
        ["status.blind.missBp"] = 3000,
        ["status.disease.durationMs"] = 15000,
        ["status.disease.healingReceivedBp"] = 5000,
        ["status.bleed.durationMs"] = null,
        ["status.bleed.damageTakenByLevelBp"] = "300 600 900",
        ["status.poison.unitsCanResist"] = true,
        ["status.burn.unitsCanResist"] = true,
        ["status.paralysis.unitsCanResist"] = true,
        ["status.freeze.unitsCanResist"] = true,
        ["status.faint.unitsCanResist"] = false,
        ["status.seal.unitsCanResist"] = true,
        ["status.curse.unitsCanResist"] = true,
        ["status.blind.unitsCanResist"] = true,
        ["status.disease.unitsCanResist"] = true,
        ["status.bleed.unitsCanResist"] = true,
        // 6.9
        ["combat.auto.maxRulesPerUnit"] = 5,
        ["combat.auto.newUnitSetting"] = "boss_only",
        ["combat.auto.soloSpeeds"] = "1 2",
        ["combat.auto.coopSpeeds"] = "1",
        ["combat.auto.conditions"] = "enemy_broken orbs_at_least own_health_under any_ally_health_under own_gauge_at_least wave_number enemy_count",
    };

    /// <summary>Numbers that sections 6.1 to 6.9 do not give. config/README.md says why each is there.</summary>
    private static readonly string[] NotInThoseSections =
    [
        "combat.battle.timeLimitMs", "combat.damage.contentBp",
        "combat.auto.newUnitArts",
        "combat.movement.meleeReachMilli", "combat.movement.walkMilliPerSecond", "combat.movement.dashMilliPerSecond",
    ];

    [Fact]
    public void CombatNumbersMatchSpec()
    {
        var found = new Dictionary<string, object?>();
        Flatten("combat", ConfigLoader.Parse(Sample.Shipped, "combat")["rules"]!, found);
        Flatten("bosses", ConfigLoader.Parse(Sample.Shipped, "bosses")["rules"]!, found);
        var status = ConfigLoader.Parse(Sample.Shipped, "status");
        Flatten("status", status["rules"]!, found);
        foreach (var effect in status["effects"]!.Cast<JObject>())
        {
            var id = (string)effect["id"]!;
            effect.Remove("id");
            Flatten("status." + id, effect, found);
        }

        foreach (var (key, value) in SpecNumbers)
        {
            Assert.True(found.TryGetValue(key, out var actual), key + " is missing");
            Assert.True(Equals(value is int i ? (long)i : value, actual), $"{key} is {actual}, the spec says {value}");
        }
        // And nothing slipped in that no section explains.
        Assert.Equal(NotInThoseSections.Order(), found.Keys.Except(SpecNumbers.Keys).Order());
    }

    /// <summary>The numbers must also arrive in the typed records, not only stand in the file.</summary>
    [Fact]
    public void CombatNumbersArriveInTheTables()
    {
        var before = ConfigLoader.Load(Sample.Shipped);
        Assert.Equal(700, before.Combat.Damage.AttackScale);
        Assert.Equal(DamageBucket.DamageDealt, before.Combat.Damage.KillerBucket);
        Assert.Equal([1, 2], before.Combat.Auto.SoloSpeeds);
        Assert.Equal([300, 600, 900], before.Tables.StatusEffectTable.FindById(StatusKind.Bleed).DamageTakenByLevelBp!);
        Assert.Equal(CastCanceller.Broken, before.Bosses.CastCancelledBy[0]);

        // Each number, raised by one, must change what is loaded.
        foreach (var file in new[] { "combat", "bosses", "status" })
        {
            var root = ConfigLoader.Parse(Sample.Shipped, file);
            foreach (var number in root.DescendantsAndSelf().OfType<JValue>().Where(v => v.Type == JTokenType.Integer).ToList())
            {
                var old = (long)number;
                number.Value = old + 1;
                var after = ConfigLoader.Load(Sample.Shipped.With(file, root.ToString()));
                Assert.False(Print(before) == Print(after), $"{file}: {number.Path} is never loaded");
                number.Value = old;
            }
        }
    }

    private static string Print(GameConfig c) =>
        Newtonsoft.Json.JsonConvert.SerializeObject(new object[] { c.Combat, c.Bosses, c.Status, c.Tables.StatusEffectTable.All });

    private static void Flatten(string path, JToken token, Dictionary<string, object?> into)
    {
        switch (token)
        {
            case JObject o:
                foreach (var p in o.Properties()) Flatten(path + "." + p.Name, p.Value, into);
                break;
            case JArray a:
                into.Add(path, string.Join(" ", a.Select(e => e is JObject o ? string.Join(">", o.Properties().Select(p => p.Value)) : e.ToString())));
                break;
            default:
                into.Add(path, ((JValue)token).Value);
                break;
        }
    }
}
