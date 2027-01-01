using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Net.Tests;
using GameConfig = Game.Config.GameConfig;

namespace Game.RaidScreens.Tests
{
    /// <summary>The raid of the week as the real server tells it, with made-up players. A test changes what it needs.</summary>
    public sealed class RaidCalls
    {
        public RaidCalls(FakePlayer player, GameConfig config)
        {
            var boss = config.WeeklyRaid!.Bosses[0];
            Info = new WeeklyRaidInfo
            {
                Boss = boss.Id,
                EndsAtMs = player.Server.TimeMs + 3 * 86_400_000L + 60_000,
                Rules = boss.Rules.ToArray(),
                Levels = boss.Levels.Select((raid, i) => new WeeklyRaidLevel
                {
                    Raid = raid,
                    Always = new[] { new ItemCount { Item = "gold", Count = 2000 + 500 * i } },
                    Full = new[] { new ItemCount { Item = "raid_core", Count = 1 + i } },
                    Crystals = 10 + 10 * i,
                    Frame = i == boss.Levels.Count - 1 ? "frame_" + boss.Id : null,
                }).ToArray(),
                FullWinsLeft = 3,
                FullWinsPerWeek = 5,
                Wins = 2,
                Crystals = 20,
                CrystalsPerWeek = 100,
            };
            Wins = Of(boss.Id, 30, 1);
            Damage = Of(boss.Id, 100, 100_000);
            player.Server.Read("IWeeklyRaidService/GetWeeklyRaid", () =>
                {
                    InfoAsked++;
                    return Info;
                })
                .Read<GetWeeklyRaidRankingRequest, WeeklyRaidRanking>("IWeeklyRaidService/GetWeeklyRaidRanking", r =>
                {
                    Asked.Add((r.By, r.LastWeek));
                    return r.LastWeek ? Last : r.By == WeeklyRaidRankingBy.Wins ? Wins : Damage;
                });
        }

        public WeeklyRaidInfo Info { get; set; }
        public int InfoAsked { get; private set; }
        public WeeklyRaidRanking Wins { get; set; }
        public WeeklyRaidRanking Damage { get; set; }
        public WeeklyRaidRanking Last { get; set; } = new WeeklyRaidRanking { Boss = "hollow_mountain", Me = new WeeklyRaidPlace { Place = 12, Tag = 111_111, Value = 7, IsMe = true } };
        public List<(WeeklyRaidRankingBy By, bool Last)> Asked { get; } = new List<(WeeklyRaidRankingBy, bool)>();

        private static readonly string[] Heroes = { "u10", "u02", "u03", "u15", "u07", "u05", "u08", "u04" };

        /// <summary>The fourth is not shown, the fifth is a friend. The player himself stands far below.</summary>
        private WeeklyRaidRanking Of(string boss, int count, long one)
        {
            var me = new WeeklyRaidPlace { Place = 1204, Tag = 111_111, Value = 2 * one, IsMe = true, Leader = "u01" };
            var top = Enumerable.Range(1, count).Select(i => new WeeklyRaidPlace { Place = i, Tag = i == 4 ? 0 : 200_000 + i, Value = (count + 5 - i) * one, IsFriend = i == 5, Leader = i == 4 ? "" : Heroes[i % Heroes.Length] }).ToArray();
            return new WeeklyRaidRanking
            {
                Boss = boss,
                EndsAtMs = Info.EndsAtMs,
                Top = top,
                Me = me,
                Friends = new[] { new WeeklyRaidPlace { Place = 1, Tag = 200_005, Value = count * one, IsFriend = true, Leader = "u05" }, new WeeklyRaidPlace { Place = 2, Tag = 111_111, Value = 2 * one, IsMe = true, Leader = "u01" } },
            };
        }
    }
}
