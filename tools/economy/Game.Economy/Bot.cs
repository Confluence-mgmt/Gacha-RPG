using Game.Config;
using Game.Contracts;
using Game.Server.Progress;
using Game.Server.Wallet;

namespace Game.Economy;

/// <summary>
/// Decides like a sensible player: first what gives something only once, then what the units need next. Nothing in here knows a number of the
/// game. How often and how long somebody plays stands in players.json.
/// </summary>
public sealed class Bot(Rules rules, Habits habits, Player player, Dice dice, int secondsBetweenFights)
{
    private readonly BalanceLimits _limits = rules.Config.Combat.Difficulty!.Limits;
    private DateTimeOffset _end;
    private int _joins, _arena, _refills;
    private int _rooms, _sinceGrown;

    /// <summary>Stuck in the story, a player looks after the units again after so many fights. Ours: more often changes the results by hours, not by days.</summary>
    private const int FightsBetweenGrowing = 5;

    private StoryState? _story;
    private string? _nextToWin, _nextGoals;
    private List<Place>? _open;
    private readonly Dictionary<string, Place?> _farms = new(StringComparer.Ordinal);

    /// <summary>With which units the player first came to a boss. <see cref="RealFights"/> plays with them.</summary>
    public Dictionary<string, BattleUnit[]> Teams { get; } = new(StringComparer.Ordinal);

    /// <param name="dayStart">Of the game.</param>
    /// <param name="day">Counted from 1.</param>
    public void PlayDay(DateTimeOffset dayStart, int day)
    {
        // Paid for in the store, also when nobody plays. What comes each day has to be fetched.
        var plays = day == 1 || dice.Percent(habits.PlaysPercent);
        foreach (var bought in habits.Buys.Where(buy => buy.IsOn(day) && (plays || buy.Every != 1))) player.Purse.Get(WalletItems.Crystals, bought.Crystals, Purse.Bought);
        if (!plays) return;
        (_joins, _arena, _refills) = (0, 0, 0);
        for (var visit = 0; visit < habits.SessionHours.Count; visit++)
        {
            // The account is made with the first tap, not hours before.
            player.Now = day == 1 && visit == 0 ? player.Now : dayStart.AddHours(habits.SessionHours[visit]);
            Visit(isLast: visit == habits.SessionHours.Count - 1, shops: visit == 0 && (day % 7 == 0));
        }
    }

    private void Visit(bool isLast, bool shops)
    {
        _end = player.Now.AddMinutes(habits.SessionMinutes);
        player.EventRuns = rules.Shops.Events.Pages(player.Now).Any(page => page.Earning);
        if (player.Progress.Session.Next == FirstStep.AgeQuestion) player.Begin(habits.RedrawsForAllUnits);
        player.ComeIn();
        player.VisitExpedition();
        player.VisitGuild(habits.GuildWinsOfOthers);
        if (shops) player.Shop();
        player.Pull();
        Grow();

        while (player.Now < _end && Next() is { } next)
        {
            if (!Play(next.Place, next.How)) break;
            player.PassHome();
        }
        // What is left of the energy waits for the next visit, or it can be bought.
        while (player.Now < _end && _joins < habits.CoopJoinsPerDay && Strongest(rules.Giants, How.Guest) is { } giant)
        {
            _joins++;
            Play(giant, How.Guest);
        }
        while (player.Now < _end && Free() is { } free && Play(free, How.Alone)) { }
        var tries = isLast ? habits.ArenaFightsPerDay : habits.ArenaFightsPerDay / habits.SessionHours.Count * (_arena == 0 ? 1 : 2);
        while (_arena < tries && player.FightInArena(dice.Percent(habits.ArenaWinPercent), habits.SeasonPlace)) _arena++;

        // The shop of an event closes, so its currency is looked at after every visit.
        if (rules.Shops.Events.Pages(player.Now).Count > 0) player.Shop();
        player.ClaimMissions();
        // Somebody who just won the way to a new place sends heroes there before the phone goes away.
        player.VisitExpedition();
        // Otherwise the next visit begins with it.
        if (isLast) Grow();
    }

    private void Grow()
    {
        player.Grow();
        LookAgain();
        _sinceGrown = 0;
    }

    /// <summary>What to play next with the energy that is there. Null: nothing that it is enough for.</summary>
    private (Place Place, How How)? Next()
    {
        if (Choose() is not { } wanted) return null;
        while (player.CostOf(wanted.Place, wanted.How) > player.Energy)
        {
            if (_refills >= habits.RefillsPerDay || !player.Refill()) return null;
            _refills++;
        }
        return wanted;
    }

    private (Place Place, How How)? Choose()
    {
        // The Weekly Raid gives most and only three times a week.
        var (left, levels) = player.WeeklyRaid();
        if (left > 0 && Strongest(levels, RoomNow) is { } raid) return (raid, RoomNow);

        if (!ReferenceEquals(_story, player.Story))
        {
            _story = player.Story;
            _nextToWin = rules.Progress.Stages!.NextToWin(_story);
            _nextGoals = habits.ComesBackForGoals ? rules.Progress.Stages.NextWithGoals(_story) : null;
            LookAgain();
        }
        if (_nextToWin is { } story)
        {
            var place = rules.Places[story];
            if (_sinceGrown >= FightsBetweenGrowing && !player.IsStrongEnough(place)) Grow();
            if (Open(place)) return (place, How.Alone);
        }
        if (_nextGoals is { } goals && Open(rules.Places[goals])) return (rules.Places[goals], How.Alone);
        if (MissionStage() is { } mission) return (mission, How.Alone);
        return Farm("energy", place => player.CostOf(place, HowOf(place))) is { } farm ? (farm, HowOf(farm)) : null;
    }

    /// <summary>With his own energy a player opens the room of a Giant Boss himself.</summary>
    private static How HowOf(Place place) => place.Kind is PlaceKind.Story or PlaceKind.Daily ? How.Alone : How.Host;

    private How RoomNow => _rooms % habits.HostsOneRoomIn == 0 ? How.Host : How.Guest;

    private bool Open(Place place, How how = How.Alone) => player.CanEnter(place, how) && player.IsStrongEnough(place);

    private Place? Strongest(IEnumerable<Place> places, How how) => places.Where(place => Open(place, how)).MaxBy(place => place.Level);

    private void LookAgain()
    {
        _open = null;
        _farms.Clear();
    }

    /// <summary>The stage that gives the most of what is needed, for its energy.</summary>
    /// <param name="why">One name for one way to count the cost. One look at the map is enough until the units have grown or the story goes on.</param>
    private Place? Farm(string why, Func<Place, int> cost) => _farms.TryGetValue(why, out var known) ? known : _farms[why] = LookForFarm(cost);

    private Place? LookForFarm(Func<Place, int> cost)
    {
        _open ??= [.. rules.Places.Values.Where(place => place.Kind != PlaceKind.WeeklyRaid && Open(place, HowOf(place)))];
        foreach (var want in player.Wants)
            if (Best(place => rules.Worth(place, want) / cost(place)) is { } best) return best;
        // Needs nothing that a stage gives: then what is hardest.
        return Best(place => place.Level);

        Place? Best(Func<Place, double> good)
        {
            Place? best = null;
            var most = 0.0;
            foreach (var place in _open)
                if (cost(place) > 0 && good(place) is var worth && worth > most) (best, most) = (place, worth);
            return best;
        }
    }

    /// <summary>A mission that counts stages and gives crystals, and is not done: the story and daily stages count, bosses do not.</summary>
    private Place? MissionStage() => player.WantsStagesForMissions() ? Farm("missions", place => place.Kind == PlaceKind.Giant ? 0 : player.CostOf(place, How.Alone)) : null;

    /// <summary>In the free first week the story costs nothing (section 11.2), so the rest of the time goes into it.</summary>
    private Place? Free()
    {
        if (rules.Places.Values.FirstOrDefault(place => place.Kind == PlaceKind.Story) is not { } any || player.CostOf(any, How.Alone) > 0) return null;
        return Farm("free", place => place.Kind == PlaceKind.Story ? 1 : 0);
    }

    private bool Play(Place place, How how)
    {
        // Who is as strong as the stage asks for wins at least as often as tools/balance promises.
        var won = dice.Below(10_000) < (habits.ByHand ? _limits.CarefulWinBp : _limits.AutoWinBp);
        string[] goals = place.Kind == PlaceKind.Story ? [.. rules.Progress.Stages!.Find(place.Id)!.Goals.Where(_ => dice.Percent(habits.GoalPercent)).Select(goal => goal.Id)] : [];
        if (how != How.Alone && !Teams.ContainsKey(place.Id)) Teams[place.Id] = player.ForBattle();
        player.Now = player.Now.AddSeconds(place.Seconds + secondsBetweenFights);
        if (!player.Fight(place, how, won, goals)) return false;
        _sinceGrown++;
        if (how != How.Alone) _rooms++;
        return true;
    }
}
