using Game.Config;
using Game.Contracts;
using Game.Quests;
using Game.Server.Arena;
using Game.Server.Tests;
using Game.Server.Tests.Battles;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.Client.ServerTests;

/// <summary>A fight of the Arena is put together once by the server and once by the phone, each from the same copies of the units.</summary>
public sealed class ArenaStartTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ServerAndPhoneBeginTheSameFight(bool shipped)
    {
        var config = shipped ? ConfigLoader.Load(TestConfig.Shipped) : BattleSamples.Load(BattleSamples.Content);
        var (mine, theirs) = shipped ? (Team(config, 0, 4), Team(config, 4, 4)) : (Team(config, 0, 3), Team(config, 1, 3));
        var server = ArenaFight.Begin(config, mine, theirs, 6_100, 8_300, 7);
        var (rules, setup) = ArenaSetup.Make(config, [.. mine.Select(QuestFight.ToSim)], [.. theirs.Select(QuestFight.ToSim)], 6_100, 8_300);
        Assert.Equal(server.Fingerprint, BattleFingerprint.Of(rules, setup, 7));

        // And it is these units: with one thing changed it is another fight.
        mine[0].Defense++;
        var (_, other) = ArenaSetup.Make(config, [.. mine.Select(QuestFight.ToSim)], [.. theirs.Select(QuestFight.ToSim)], 6_100, 8_300);
        Assert.NotEqual(server.Fingerprint, BattleFingerprint.Of(rules, other, 7));
    }

    /// <summary>Units with everything that a copy can say: tiers, items and what they are worth, every way of the auto settings.</summary>
    private static BattleUnit[] Team(GameConfig config, int first, int count) => [.. config.Tables.UnitTable.All.Skip(first).Take(count).Select((unit, place) => new BattleUnit
    {
        Unit = unit.Id,
        Tier = Math.Min((int)unit.Tier, 2 + (place + first) % 3),
        MaxHealth = 40_000 + 1_000 * place,
        Attack = 5_000 + first,
        Defense = 2_000,
        UnitSlot = place,
        Items = [Item(config, place), null, Item(config, place + 1)],
        Worn = [new() { StrengthBp = 5_300, PowerBp = 200 * place, CooldownMs = 17_000 }, null, null],
        Auto = (place % 3) switch
        {
            0 => null,
            1 => new() { Arts = place % 2, Modes = [(int)AutoMode.BossOnly, (int)AutoMode.Off] },
            _ => new() { Arts = 1, Rules = [new() { Condition = (int)Sim.AutoCondition.OwnHealthUnder, Value = 3_000, Action = (int)ActionSlot.Skill }] },
        },
    })];

    private static string Item(GameConfig config, int index) => config.Tables.EquipmentTable.All[index % config.Tables.EquipmentTable.Count].Id;
}
