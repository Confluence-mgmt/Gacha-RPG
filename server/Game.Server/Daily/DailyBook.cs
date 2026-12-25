using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Wallet;

namespace Game.Server.Daily;

/// <summary>The three books with the rules of this moment, and what they say as the app reads it. No database in here.</summary>
public sealed class DailyBook
{
    /// <summary>For one reward, so that all that can wait together still fits into one change.</summary>
    private const int MostPieces = 5;

    private readonly DailyRules rules;
    private readonly GameConfig config;
    private readonly GameCalendar calendar;

    /// <exception cref="ArgumentException">The rules make no sense.</exception>
    public DailyBook(DailyRules rules, GameConfig config)
    {
        (this.rules, this.config) = (rules, config);
        calendar = new(rules.DayStartsAtUtcHour, rules.WeekStartsOn);
        Energy = new(rules.Energy, calendar);
        Logins = new(rules.LoginTracks, calendar);
        Missions = new(rules.Missions, MissionKinds.All, rules.ClaimableAfter, calendar);
    }

    public EnergyBook Energy { get; }

    public LoginBook Logins { get; }

    public MissionBook Missions { get; }

    internal IReadOnlyList<Amount> RefillPrice => [.. rules.Energy.RefillPrice.Select(line => new Amount(line.Item, line.Count))];

    /// <summary>What a refill gives and costs. The app sends it back, so it changes when one of them does.</summary>
    internal string Offer => $"{rules.Energy.RefillPoints}|{string.Join('|', rules.Energy.RefillPrice.Select(line => $"{line.Item}={line.Count}"))}";

    /// <summary>Whether a report of this kind can move anything on.</summary>
    internal bool Waits(string kind) => rules.Missions.Any(mission => !mission.Retired && mission.Counts == kind);

    /// <summary>Goods go to the wallet, equipment into the box or the mail.</summary>
    internal Gift[] Gifts(IEnumerable<ItemAmount> gets) =>
        [.. gets.Select(line => IsGoods(line.Item) ? Gift.Goods(line.Item, line.Count) : Gift.Item(line.Item, checked((int)line.Count)))];

    /// <exception cref="InvalidOperationException">A reward that could not be given, or a price that nobody could pay.</exception>
    internal void Check()
    {
        foreach (var line in rules.Energy.RefillPrice)
            if (!IsGoods(line.Item)) throw new InvalidOperationException($"A refill costs \"{line.Item}\", which is no currency or material");
        var rewards = rules.Missions.Select(mission => (mission.Id, mission.Gets))
            .Concat(rules.LoginTracks.SelectMany(track => track.Days.Select(day => (track.Id, day))));
        foreach (var (where, gets) in rewards)
        {
            foreach (var line in gets)
                if (IsGoods(line.Item) == config.Tables.EquipmentTable.TryFindById(line.Item, out _))
                    throw new InvalidOperationException($"{where}: the reward \"{line.Item}\" must be a currency, a material or a piece of equipment, and only one of them");
            if (gets.Where(line => !IsGoods(line.Item)).Sum(line => line.Count) > MostPieces)
                throw new InvalidOperationException($"{where}: more than {MostPieces} pieces of equipment");
        }
    }

    internal DailyInfo ToInfo(DailyState state) => new()
    {
        ServerTimeMs = state.Now.ToUnixTimeMilliseconds(),
        DayEndsAtMs = Ms(calendar.StartOf(calendar.DayOf(state.Now).AddDays(1))),
        Energy = EnergyInfo(state),
        Login = LoginInfo(Logins.Look(state.Login, state.Now)),
        Missions = [.. Missions.Look(state.Missions, state.Now).Select(MissionInfo)],
    };

    internal EnergyInfo EnergyInfo(DailyState state)
    {
        var energy = EnergyOf(state);
        var now = Energy.Look(energy, state.Rank, state.Now);
        return new()
        {
            Points = now.Points,
            Cap = now.Cap,
            NextPointAtMs = Ms(now.NextPointAt),
            MsForOnePoint = energy.RegenMs,
            RefillPoints = rules.Energy.RefillPoints,
            RefillPrice = Items(rules.Energy.RefillPrice),
            RefillsLeft = now.RefillsLeft,
            Offer = Offer,
            StoryFreeUntilMs = Ms(Energy.StoryFreeUntil(state.MadeAt)),
        };
    }

    /// <summary>Who has no row yet never spent anything.</summary>
    internal EnergyState EnergyOf(DailyState state) => state.Energy ?? Energy.Start(state.Rank, state.Now);

    private static LoginInfo LoginInfo(LoginNow now) => new()
    {
        CanClaim = now.NextAt is null,
        NextAtMs = Ms(now.NextAt),
        Tracks = [.. now.Tracks.Select(line => new LoginTrackInfo
        {
            Id = line.Track.Id,
            Days = [.. line.Track.Days.Select(day => new LoginDayInfo { Rewards = Items(day) })],
            Claimed = line.Claimed,
            Repeats = line.Track.Repeats,
        })],
    };

    private static MissionInfo MissionInfo(MissionLine line) => new()
    {
        Id = line.Mission.Id,
        Repeat = line.Mission.Period switch { MissionPeriod.Daily => MissionRepeat.Daily, MissionPeriod.Weekly => MissionRepeat.Weekly, _ => MissionRepeat.Once },
        State = line.Claimed ? MissionProgress.Claimed : line.Finished ? MissionProgress.Ready : MissionProgress.Open,
        Done = line.Done,
        Goal = line.Mission.Goal,
        Rewards = Items(line.Mission.Gets),
        EndsAtMs = Ms(line.EndsAt),
        ClaimUntilMs = Ms(line.ClaimUntil),
    };

    private static ItemCount[] Items(IEnumerable<ItemAmount> lines) => [.. Amounts.Merge(lines).Select(line => new ItemCount { Item = line.Item, Count = line.Count })];

    /// <summary>Rounded up: when the app has counted down to it, it is true here too.</summary>
    private static long Ms(DateTimeOffset? time) =>
        time is not { } at ? 0 : at.ToUnixTimeMilliseconds() + (at.Ticks % TimeSpan.TicksPerMillisecond > 0 ? 1 : 0);

    private bool IsGoods(string item) => WalletItems.IsKnown(config, item);
}
