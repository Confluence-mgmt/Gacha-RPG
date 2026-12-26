using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Progress;
using Game.Server.Wallet;
using MagicOnion;
using Npgsql;

namespace Game.Server.WeeklyRaid;

[AsksNobody("only the player's own week", nameof(GetWeeklyRaid))]
public sealed class WeeklyRaidService(ChangeHandler changes, NpgsqlDataSource database, RaidBooks books, GameConfig config, IPlayerUnlocks unlocks, TimeProvider clock)
    : PlayerServiceBase<IWeeklyRaidService>(changes), IWeeklyRaidService
{
    public async UnaryResult<WeeklyRaidInfo> GetWeeklyRaid()
    {
        var answer = books.Of(config).WeekOf(clock.GetUtcNow());
        if (answer.Refused is { } reason) return new() { Refused = RaidBooks.CodeOf(reason) };
        var (me, week, terms) = (PlayerId, answer.Value!, books.PlanOf(config).Terms!);
        await using var connection = await database.OpenConnectionAsync(Cancel);
        var state = await RaidStore.LoadAsync(Command, me, week.Week, Cancel);
        return new()
        {
            Refused = await unlocks.WhyClosedAsync(Command, Progress.Feature.WeeklyRaid, Cancel),
            Boss = week.Boss,
            EndsAtMs = week.EndsAt.ToUnixTimeMilliseconds(),
            Rules = [.. week.Rules.Select(rule => rule.Id)],
            Levels =
            [
                .. week.Levels.Select(level => new WeeklyRaidLevel { Raid = level.Raid, Always = Show(level.Always), Full = Show(level.Full), Crystals = (int)level.Crystals, Frame = level.Frame }),
            ],
            FullWinsLeft = Math.Max(0, terms.FullWinsPerWeek - state.Wins),
            FullWinsPerWeek = terms.FullWinsPerWeek,
            Wins = state.Wins,
            Crystals = (int)state.Crystals,
            CrystalsPerWeek = (int)terms.CrystalsPerWeek,
            Frames = [.. state.Frames],
        };

        NpgsqlCommand Command(string sql)
        {
            var command = new NpgsqlCommand(sql, connection);
            command.Parameters.AddWithValue("me", me);
            return command;
        }

        static ItemCount[] Show(IReadOnlyList<Amount> lines) => [.. lines.Select(line => new ItemCount { Item = line.Item, Count = line.Count })];
    }
}
