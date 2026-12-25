using Game.Config;
using Game.Server.Wallet;

namespace Game.Server.Daily;

/// <summary>What /config will say about days, energy, logins and missions.</summary>
public sealed record DailyRules
{
    public required int DayStartsAtUtcHour { get; init; }

    public required DayOfWeek WeekStartsOn { get; init; }

    public required EnergyRules Energy { get; init; }

    public required IReadOnlyList<LoginTrack> LoginTracks { get; init; }

    /// <summary>In the order of the screen. Never take one out: say that it is retired.</summary>
    public required IReadOnlyList<Mission> Missions { get; init; }

    /// <summary>For so many more days, or weeks, a finished mission can still be claimed.</summary>
    public required int ClaimableAfter { get; init; }

    /// <summary>
    /// The one place to change when the config has these numbers (T-055). Energy, 30 crystals at the end of the first seven
    /// logins, 8 a week from logins, 1 a day and 5 a week from missions: spec 5.3, 11.2 and 11.3. Four o'clock: section 23.
    /// One more day to claim: ruling R43. The goals and the gold are start values of ours.
    /// </summary>
    /// <exception cref="InvalidOperationException">The config has missions, which nobody reads yet.</exception>
    public static DailyRules From(GameConfig config) => config.Tables.MissionTable.Count > 0
        ? throw new InvalidOperationException("missions.json has rows, but the server does not read them yet: DailyRules.From, ticket T-055")
        : new()
        {
            DayStartsAtUtcHour = 4,
            WeekStartsOn = DayOfWeek.Monday,
            Energy = new()
            {
                RegenMs = config.Energy.RegenMs ?? 180_000, // said in the log at the start
                CapAtRankOne = 60,
                CapPerRank = 1,
                HighestCap = 160,
                RefillPoints = 60,
                RefillPrice = [new(WalletItems.Crystals, 3)],
                RefillsPerDay = 3,
                FreeStoryDays = 7,
            },
            LoginTracks =
        [
            new("start", false, [.. Enumerable.Range(1, 7).Select(day => (ItemAmount[])[day == 7 ? new(WalletItems.Crystals, 30) : new(WalletItems.Gold, 100 * day)])]),
            new("week", true, [.. Enumerable.Range(1, 7).Select(day => (ItemAmount[])[new(WalletItems.Crystals, day == 7 ? 2 : 1)])]),
        ],
            Missions =
        [
            new("first_stages", MissionPeriod.Once, MissionKinds.StageWon, 3, [new(WalletItems.Gold, 500)]),
            new("first_summon", MissionPeriod.Once, MissionKinds.Summoned, 1, [new(WalletItems.Gold, 500)]),
            new("first_growth", MissionPeriod.Once, MissionKinds.UnitGrown, 1, [new(WalletItems.Gold, 500)]),
            new("first_return", MissionPeriod.Once, MissionKinds.Login, 2, [new(WalletItems.Gold, 500)]), // the ticket is a reason to come on day 2
            .. TheTicket(config),
            new("day_login", MissionPeriod.Daily, MissionKinds.Login, 1, [new(WalletItems.Gold, 500)]),
            new("day_stages", MissionPeriod.Daily, MissionKinds.StageWon, 3, [new(WalletItems.Crystals, 1)]),
            new("week_login", MissionPeriod.Weekly, MissionKinds.Login, 5, [new(WalletItems.Crystals, 2)]),
            new("week_stages", MissionPeriod.Weekly, MissionKinds.StageWon, 20, [new(WalletItems.Crystals, 3)]),
        ],
            ClaimableAfter = 1,
        };

    /// <summary>For the whole list of the first day (spec 5.3), as soon as the config knows the ticket.</summary>
    private static IEnumerable<Mission> TheTicket(GameConfig config) => WalletItems.IsKnown(config, "star5_choice_ticket")
        ? [Mission.ForList("first_all", ["first_stages", "first_summon", "first_growth", "first_return"], [new("star5_choice_ticket", 1)])]
        : [];
}
