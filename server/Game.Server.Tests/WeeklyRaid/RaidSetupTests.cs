using Game.Config;
using Game.Server.WeeklyRaid;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.Server.Tests.WeeklyRaid;

/// <summary>Phone and server each make the fight of the week from their own copy of the config, with one piece of code.</summary>
public sealed class RaidSetupTests
{
    /// <summary>
    /// Every boss of /config at every level: the server takes the rules out of its book, the phone gets their names (RoomFightInfo.Rules)
    /// and looks them up. The same fingerprint of the start, and the same state in every tick of a minute.
    /// </summary>
    [Fact]
    public void SameHash()
    {
        var (server, phone) = (ConfigLoader.Load(TestConfig.Shipped), ConfigLoader.Load(TestConfig.Shipped));
        var terms = RaidTerms.From(server).Terms!;
        const ulong Seed = 0xC0FF_EE11_D00D_F00D;
        Assert.NotEmpty(terms.Bosses);
        foreach (var boss in terms.Bosses)
        {
            var rules = boss.Rules.Select(id => terms.Rules.Single(rule => rule.Id == id)).ToArray();
            string[] names = [.. rules.Select(rule => rule.Id)];
            foreach (var level in boss.Levels)
            {
                var stage = server.Tables.RaidTable.FindById(level.Raid).Stage;
                var (serverRules, ours) = (RulesFromConfig.Make(server), RaidSetup.With(Plain(server, stage), rules));
                var (phoneRules, theirs) = (RulesFromConfig.Make(phone), RaidSetup.With(Plain(phone, stage), [.. names.Select(name => RaidSetup.RuleOf(phone, name))]));
                var start = BattleFingerprint.Of(serverRules, ours, Seed);
                Assert.Equal(start, BattleFingerprint.Of(phoneRules, theirs, Seed));
                // The hash knows the rules: without one of them, or in another order, it is another one.
                Assert.NotEqual(start, BattleFingerprint.Of(phoneRules, RaidSetup.With(Plain(phone, stage), [.. names[1..].Select(name => RaidSetup.RuleOf(phone, name))]), Seed));
                Assert.NotEqual(start, BattleFingerprint.Of(phoneRules, Plain(phone, stage), Seed));

                var (one, other) = (Battle.Create(serverRules, ours, Seed), Battle.Create(phoneRules, theirs, Seed));
                for (var tick = 0; tick < 60 * SimInfo.TicksPerSecond && one.State.Outcome == BattleOutcome.Running; tick++)
                {
                    one.Step();
                    other.Step();
                    Assert.Equal(one.StateHash(), other.StateHash());
                }
                Assert.True(one.State.Tick > SimInfo.TicksPerSecond);
            }
        }
    }

    private static BattleSetup Plain(GameConfig config, string stage) => SetupFromConfig.Make(config, stage,
    [
        .. Enumerable.Range(0, 4).Select(seat => new PlayerUnit
        {
            UnitId = "u01", MaxHealth = 90_000, Attack = 5_000, Defense = 900, PlayerSlot = seat,
            StartX = 2_000, StartY = 1_000 + 1_000 * seat, Auto = new() { Modes = [.. Enumerable.Repeat(AutoMode.On, AutoState.Slots)] },
        }),
    ]);
}
