using Game.Config;
using Game.Contracts;
using Game.Server.Arena;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Drops;
using Game.Server.Equipment;
using Game.Server.Growth;
using Game.Server.Progress;
using Game.Server.Ranks;
using Game.Server.Shops;
using Game.Server.Social;
using Game.Server.Summon;
using Game.Server.Wallet;
using Game.Server.WeeklyRaid;

namespace Game.Economy;

public enum How { Alone, Host, Guest }

/// <summary>
/// One account in memory: what the services of the server keep in the database. Each method does what the service of that name does in one change,
/// in the same order, and asks the same rules. What to do next is decided by the <see cref="Bot"/>.
/// </summary>
public sealed partial class Player
{
    private const string Crystals = WalletItems.Crystals, Gold = WalletItems.Gold;

    private readonly Rules _rules;
    private readonly Dice _dice;
    private readonly Func<string, long> _held;
    private readonly DateTimeOffset _madeAt;
    private readonly Guid _me;

    private EnergyState _energy;
    private LoginState _logins = new();
    private MissionState _missions = MissionState.Empty;
    private readonly Dictionary<string, int> _counted = new(StringComparer.Ordinal);
    private RankState _rank = new(1, 0);
    private ProgressState _progress = ProgressState.New;
    private readonly Dictionary<Feature, (ProgressState Progress, PlayerFacts Facts)> _closed = [];
    private readonly Dictionary<string, int> _withoutMain = new(StringComparer.Ordinal);
    private readonly List<Bought> _bought = [];
    private readonly Dictionary<string, DateTimeOffset> _soldOutUntil = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateOnly> _lookedAt = new(StringComparer.Ordinal);
    private readonly Dictionary<(BannerKind, string?), SummonCounters> _pulls = [];
    private MetPlayers _met = new(1, new HashSet<long>(), 0);
    private long _strangers = 1;
    private bool _hasMetAll;
    private RaidState? _raid;
    private RaidWeek? _week;
    private IReadOnlyList<Place> _levels = [];
    private readonly IReadOnlyList<IIncome> _incomes;
    private ArenaState? _arena;
    private Guild? _guild;

    public Player(Rules rules, Dice dice, DateTimeOffset madeAt, int months)
    {
        (_rules, _dice, _madeAt, Now, _me) = (rules, dice, madeAt, madeAt, dice.Id());
        Purse = new(months);
        _held = Purse.Held;
        _incomes = [.. rules.Incomes.Select(make => make(rules))];
        _energy = rules.Daily.Energy.Start(_rank.Rank, madeAt);
    }

    public DateTimeOffset Now { get; set; }

    public Purse Purse { get; }

    public int Rank => _rank.Rank;

    public ProgressState Progress => _progress;

    public StoryState Story => _progress.Story;

    /// <summary>The first time that something was done, by the moment.</summary>
    public Dictionary<string, DateTimeOffset> First { get; } = new(StringComparer.Ordinal);

    public int UnitsPulled { get; private set; }

    public int EquipmentPulled { get; private set; }

    private PlayerFacts Facts => new(Rank, _units.Exists(unit => unit.State.Tier >= UnitTier.Awakened), _units.Exists(unit => IsAscendedAtCap(unit)));

    private bool IsAscendedAtCap(BoxUnit unit) => _rules.Growth.Owned(unit).Kind.Type == UnitTier.Ascended && unit.State.Level >= _rules.Growth.Rules.LevelCapOf(unit.State.Tier);

    private void Note(string what) => First.TryAdd(what, Now);

    private void Do(ProgressAnswer<ProgressChange> answer, string from)
    {
        if (answer.Change is not { } done) throw new InvalidOperationException($"{from}: the server would refuse with {answer.Refused}");
        Do(done, from);
    }

    private void Do(ProgressChange done, string from)
    {
        _progress = done.After;
        foreach (var gain in done.Gets) Purse.Get(gain.Item, gain.Count, from);
        foreach (var unit in done.Units) AddUnit(unit, _rules.Luck.Start(_dice.Below));
        foreach (var feature in done.Opened) Note($"open {feature}");
    }

    /// <summary>Whether the feature is open, with the rules of its unlock.</summary>
    public bool CanUse(Feature feature)
    {
        if (_progress.Features.Contains(feature)) return true;
        // Asked before every fight: the answer stays no as long as nothing changed that it depends on.
        var facts = Facts;
        if (_closed.TryGetValue(feature, out var asked) && ReferenceEquals(asked.Progress, _progress) && asked.Facts == facts) return false;
        if (_rules.Story.Use(_progress, facts, feature).Change is not { } open)
        {
            _closed[feature] = (_progress, facts);
            return false;
        }
        Do(open, "unlock");
        return true;
    }

    // ---- The first session (section 2) ----

    /// <param name="allUnits">Draws again as long as one is missing and a redraw is left.</param>
    public void Begin(bool allUnits)
    {
        foreach (var step in new[] { FirstStep.AgeQuestion, FirstStep.OpeningFight, FirstStep.StoryScene }) Do(_rules.Story.Pass(_progress, Facts, step), "first session");
        var starters = _rules.Progress.Session!.Starters;
        var starter = starters[_dice.Below(starters.Count)];
        Do(_rules.Story.ChooseStarter(_progress, Facts, starter), "first session");
        var all = _rules.Config.Tables.UnitTable.All.Count;
        do Do(_rules.Story.Draw(_progress, Facts, _progress.Session.Summon.Number, _dice.Below), "first session");
        while (allUnits && _progress.Session.Summon.Drawn.Select(unit => unit.Id).Append(starter).Distinct().Count() < all && _rules.Progress.Session.Summon.RedrawsLeft(_progress.Session.Summon) > 0);
        var before = _units.Count;
        Do(_rules.Story.Keep(_progress, Facts, _progress.Session.Summon.Number), "first session");
        Count(MissionKinds.Summoned, _units.Count - before);
    }

    public void PassHome()
    {
        if (_progress.Session.Next == FirstStep.Home) Do(_rules.Story.Pass(_progress, Facts, FirstStep.Home), "first session");
    }

    // ---- Every day (sections 11 and 12) ----

    /// <summary>The app opens: the login reward, if it is a new day, and what waits for the player.</summary>
    public void ComeIn()
    {
        _stagesLeft = null;
        if (_rules.Daily.Logins.Claim(_logins, Now).Change is { } claimed)
        {
            _logins = claimed.After;
            foreach (var gain in claimed.Gets) Purse.Get(gain.Item, gain.Count, "login");
            Count(MissionKinds.Login, 1);
        }
        foreach (var income in _incomes)
            foreach (var (item, count) in income.Visit(this)) Purse.Get(item, count, income.Name);
        foreach (var left in _rules.Shops.Shops.TurnLeftovers(_held, Now))
        {
            Purse.Pay(left.Takes.Item, left.Takes.Count, "event over");
            Purse.Get(left.Gives.Item, left.Gives.Count, "event over");
        }
    }

    /// <summary>Kept until <see cref="ClaimMissions"/>, at the latest at the end of the visit: a sum counts like one by one.</summary>
    private void Count(string kind, int count)
    {
        if (count <= 0) return;
        _counted[kind] = _counted.GetValueOrDefault(kind) + count;
        foreach (var income in _incomes) income.Counted(kind, count);
    }

    public void ClaimMissions()
    {
        foreach (var (kind, count) in _counted)
            _missions = _rules.Daily.Missions.Record(_missions, new("visit", kind, count, Now), NothingCounted, Now).Change!.After;
        _counted.Clear();
        _stagesLeft = null;
        if (!CanUse(Feature.DailyMissions) || _rules.Daily.Missions.ClaimAll(_missions, Now).Change is not { } claimed) return;
        _missions = claimed.After;
        foreach (var gain in claimed.Gets) Purse.Get(gain.Item, gain.Count, "missions");
    }

    /// <summary>Whether a mission waits for won stages and gives crystals.</summary>
    public bool WantsStagesForMissions()
    {
        if (!CanUse(Feature.DailyMissions)) return false;
        _stagesLeft ??= _rules.Daily.Missions.Look(_missions, Now)
            .Where(line => line.Mission.Counts == MissionKinds.StageWon && !line.Finished && line.Mission.Gets.Any(gain => gain.Item == Crystals)).Select(line => line.Mission.Goal - line.Done).DefaultIfEmpty().Max();
        return _counted.GetValueOrDefault(MissionKinds.StageWon) < _stagesLeft;
    }

    /// <summary>At the start of the visit. Null: not looked at yet.</summary>
    private int? _stagesLeft;

    private static readonly HashSet<CountedEvent> NothingCounted = [];

    public int Energy => _rules.Daily.Energy.Look(_energy, Rank, Now).Points;

    public bool Refill()
    {
        if (_rules.Daily.Energy.Refill(_energy, Rank, _held, Now).Change is not { } filled) return false;
        foreach (var cost in filled.Costs) Purse.Pay(cost.Item, cost.Count, "energy");
        _energy = filled.After;
        return true;
    }

    // ---- Fights ----

    public int CostOf(Place place, How how) =>
        _rules.Daily.Energy.CostOf(how == How.Guest ? EnergyUse.JoinRoom : place.Kind == PlaceKind.Story ? EnergyUse.Story : EnergyUse.Battle, place.Stage.Energy, _madeAt, Now);

    /// <summary>Whether the door of the stage is open: StageEntry of the server.</summary>
    public bool CanEnter(Place place, How how) => place.Kind switch
    {
        PlaceKind.Story or PlaceKind.Daily => how == How.Alone && _rules.Story.CanEnter(_progress, place.Id, Now),
        PlaceKind.Giant => how != How.Alone && CanUse(Feature.Coop) && CanUse(Feature.GiantBosses),
        PlaceKind.WeeklyRaid => how != How.Alone && CanUse(Feature.Coop) && CanUse(_rules.RaidTerms.Gate.Feature),
        _ => false,
    };

    /// <summary>One fight from the first tap to the rewards. The time that it takes has to be added before.</summary>
    /// <param name="goals">Which bonus goals it met, if it is won.</param>
    /// <returns>False: the energy was not enough, nothing happened.</returns>
    public bool Fight(Place place, How how, bool won, IReadOnlyCollection<string> goals)
    {
        if (!CanEnter(place, how)) throw new InvalidOperationException($"{place.Id} is not open for this player");
        var paid = CostOf(place, how);
        if (_rules.Daily.Energy.Spend(_energy, Rank, paid, Now).Change is not { } spent) return false;
        _energy = spent.After;
        if (won) Win(place, how, paid, goals);
        // A failed co-op battle refunds the host.
        else if (how == How.Host) _energy = _rules.Daily.Energy.Give(_energy, Rank, paid, Now).Change!.After;
        if (how != How.Alone) MeetOthers();
        return true;
    }

    /// <summary>The order of BattleRewards and RoomEnder: drops, XP of the units, reports, gifts, rank, and in a room the guild and the raid.</summary>
    private void Win(Place place, How how, int paid, IReadOnlyCollection<string> goals)
    {
        var stage = place.Stage;
        var inARoom = how != How.Alone;
        // In a full room everybody brings an equal part of the units.
        BoxUnit[] fought = inARoom ? [.. Team.Take(_rules.Rooms.UnitsOf(_rules.Rooms.Units, how == How.Host))] : [.. Team];
        if (place.Drops is { } drops)
        {
            var luck = LuckRules.Highest([.. fought.Select(unit => unit.State.Luck)]);
            var shared = drops.RollLuck(_dice.Below, luck, inARoom ? [.. Enumerable.Repeat(luck, _rules.Rooms.Units - 1)] : []);
            var without = _withoutMain.GetValueOrDefault(place.Id);
            Reward[] all = [.. drops.RollOwn(_dice.Below, without).Normal, .. shared.Rewards];
            if (drops.HasMain) _withoutMain[place.Id] = Array.Exists(all, drops.IsMain) ? 0 : without + 1;
            foreach (var gift in Gift.Of(all, () => _rules.Luck.Start(_dice.Below))) Take(gift, "stages");
        }
        AddBattleXp(fought, BattleTerms.UnitXpOf(_rules.Config, stage));

        Count(inARoom ? MissionKinds.BossWon : MissionKinds.StageWon, 1);
        if (inARoom) Count(MissionKinds.CoopWon, 1);
        var wonBefore = place.Kind == PlaceKind.Story ? Story.Won.Contains(stage.Id) : First.ContainsKey($"won {stage.Id}");
        // A story stage that was won before and meets no new goal changes nothing any more, and asking takes the most time of all.
        if (place.Kind == PlaceKind.Story && (!wonBefore || goals.Any(goal => !Story.Goals.Contains(new(stage.Id, goal))))) Do(_rules.Story.Win(_progress, Facts, stage.Id, goals, Now), "story goals");
        Note($"won {stage.Id}");

        var counts = !wonBefore || inARoom ? stage.Energy : paid;
        if (EventRuns)
            foreach (var earning in _rules.Shops.Events.Enter(stage.Id, Now, inARoom ? null : paid).Earns.Where(earning => !earning.OnlyFirstWin || !wonBefore))
                Purse.Get(earning.Gives.Item, earning.Gives.Count, "event");

        var rank = _rules.Ranks.Earn(_rank, _rules.Ranks.XpFor(counts, RankBook.Whole));
        if (rank.Rank > Rank)
        {
            _energy = _rules.Daily.Energy.RankUp(_energy, Rank, rank.Rank, Now);
            _rank = rank;
            Do(_rules.Story.Settle(_progress, Facts), "rank");
        }
        _rank = rank;
        if (inARoom) WinForGuild();
        if (place.Kind == PlaceKind.WeeklyRaid) EndRaid(stage.Id);
    }

    /// <summary>Set once for each visit.</summary>
    public bool EventRuns { get; set; }

    /// <summary>The others of a room are people never met before: there are many more players than places.</summary>
    private void MeetOthers()
    {
        if (_hasMetAll) return;
        var met = _rules.Met.After(_met, [.. Enumerable.Range(1, _rules.Rooms.Units - 1).Select(_ => ++_strangers)]);
        _met = met.After;
        _hasMetAll = met.Gives.Count == 0; // three new people and nothing for it: the most was reached
        foreach (var gain in met.Gives) Purse.Get(gain.Item, gain.Count, "first battle together");
    }

    // ---- Weekly Raid (section 13) ----

    /// <summary>Full wins that are left this week, 0 while it is locked, and the levels of the boss of the week.</summary>
    public (int Left, IReadOnlyList<Place> Levels) WeeklyRaid()
    {
        if (!CanUse(_rules.RaidTerms.Gate.Feature)) return (0, []);
        if (_week is not { } known || Now >= known.EndsAt)
        {
            if (_rules.Raids.WeekOf(Now).Value is not { } week) return (0, []);
            _week = week;
            _levels = [.. week.Levels.Select(level => _rules.Places[_rules.Config.Tables.RaidTable.FindById(level.Raid).Stage])];
            _raid = RaidState.New(_me, week.Week) with { Frames = _raid?.Frames ?? new HashSet<string>() };
        }
        return (_rules.RaidTerms.FullWinsPerWeek - _raid!.Wins, _levels);
    }

    private void EndRaid(string stage)
    {
        var raid = _rules.Config.Tables.RaidTable.All.First(row => row.Stage == stage).Id;
        var begun = _rules.Raids.Begin(_dice.Id(), raid, [_me], Now).Value!;
        var end = _rules.Raids.End(_raid!, begun.Entries[0], new(RaidOutcome.Won, Left: false, Acted: true, IdleWinsToday: 0), _dice.Below).Value!;
        _raid = end.After;
        foreach (var gain in end.Gives) Purse.Get(gain.Item, gain.Count, "Weekly Raid");
        Note("won a Weekly Raid");
    }

    // ---- Guild (section 12.4) ----

    private const long Self = 1, Others = 2;

    /// <summary>In a guild from the first moment on that it is open. All other members are one, who wins as much as they do together.</summary>
    /// <param name="winsOfOthers">Theirs in a week, spread over its days.</param>
    public void VisitGuild(int winsOfOthers)
    {
        if (!CanUse(Feature.Guilds)) return;
        var time = _rules.GuildClock.At(Now);
        _guild ??= new(1, true, [new(Others, GuildRole.Leader, Now, Now), new(Self, GuildRole.Member, Now, Now)], [], [], [], null);
        var others = _guild.Members.Single(member => member.Player == Others).Week is { } week && week.Week == time.Week ? week.Wins : 0;
        for (var due = winsOfOthers * (time.Day.DayNumber - time.Week.DayNumber + 1) / 7; others < due; others++) WinForGuild(Others);
    }

    private void WinForGuild(long who = Self)
    {
        if (_guild == null) return;
        var done = _rules.Guilds.Win(_guild, who, _rules.GuildClock.At(Now)).Change ?? throw new InvalidOperationException("the guild refuses a win");
        _guild = done.After;
        foreach (var gain in done.Pays.Where(pay => pay.Player == Self).SelectMany(pay => pay.Gives)) Purse.Get(gain.Item, gain.Count, "guild");
    }

    // ---- Arena (section 12.1) ----

    /// <summary>One fight against somebody as strong and as far as this player is. False: locked, or no try is left.</summary>
    /// <param name="seasonPlace">In the table of the Masters, when a season ends.</param>
    public bool FightInArena(bool won, int seasonPlace)
    {
        if (!CanUse(Feature.Arena)) return false;
        var arena = _rules.Arena;
        _arena ??= arena.SetDefense(arena.Open(_me, Rank, Now).Change!.After, TeamIds, KindOf).Change!.After;
        if (arena.EndSeason(_arena, _arena.Class == ArenaClass.Master ? SeasonPlace.At(seasonPlace) : SeasonPlace.NotInTable, Now).Change is { } season)
        {
            _arena = season.After;
            foreach (var gain in season.Gives) Purse.Get(gain.Item, gain.Count, "Arena");
        }
        if (arena.WhyNoStart(_arena, Now) != null) return false;

        var power = Strength.Power;
        var rival = _arena with { Player = _dice.Id(), Offers = [], Met = [], Lost = null };
        var there = new Candidate(rival.Player, rival.Class, rival.Season, power, rival.Rating, Now, rival.DefenseCopy, null);
        if (arena.MakeList(_arena, power, [there], _rules.House, Now, _dice.Below).Change is not { } list) return false;
        var fight = _dice.Id();
        var begun = arena.Start(list.After, fight, Rival.OfPlayer(rival.Player), rival, TeamIds, KindOf, Now).Change ?? throw new InvalidOperationException("the Arena refuses a fight that it offered");
        var end = arena.Finish(begun.After, fight, won, rival, Now.AddMinutes(1)).Change!;
        _arena = end.After;
        foreach (var gain in end.Gives) Purse.Get(gain.Item, gain.Count, "Arena");
        Count(MissionKinds.ArenaPlayed, 1);
        return true;
    }

    // ---- Shops and banners ----

    /// <summary>
    /// Buys what the player can pay, line by line: first crystals, then what is there only a few times. While an event still gives its currency, the price of
    /// the crystals that are left stays in the purse, and what never runs out has to wait.
    /// </summary>
    public void Shop()
    {
        if (!CanUse(Feature.Shop)) return;
        var day = _rules.Calendar.StartOf(_rules.Calendar.DayOf(Now));
        var time = new ShopTime(Now, day, _rules.Calendar.StartOf(_rules.Calendar.WeekOf(Now)));
        var events = _rules.Shops.Events.Pages(Now);
        foreach (var shop in _rules.Shops.Shops.Open(Now))
        {
            var earning = events.Any(page => page.Earning && page.Event.Shop == shop.Id);
            var kept = new Dictionary<string, long>(StringComparer.Ordinal);
            long Free(string item) => Spare(item) - kept.GetValueOrDefault(item);
            // Showing a page takes long. Places in the box are not bought: nobody here fills one.
            // The counters that are always there are visited once a day, that of an event at every visit, because it is earned for all day. Showing a page takes the most time of all here.
            if (events.All(page => page.Event.Shop != shop.Id) && _lookedAt.GetValueOrDefault(shop.Id) == time.Day) continue;
            bool Wants(IReadOnlyList<Server.Shops.ItemAmount> price, IReadOnlyList<Server.Shops.ItemAmount> gives) =>
                price.All(cost => cost.Item != Crystals && Free(cost.Item) >= cost.Count) && gives.All(gain => _rules.IsThing(gain.Item) && Use(gain.Item) > 0);
            if (!shop.Lines.Any(line => Now >= _soldOutUntil.GetValueOrDefault(line.Id) && Wants(line.Price, line.Gives))) continue;
            _lookedAt[shop.Id] = time.Day;
            foreach (var line in _rules.Shops.Shops.Show(shop.Id, _bought, _held, time)!.Lines.OrderBy(line => line.Stock == null).ThenByDescending(line => line.Gives.Any(gain => gain.Item == Crystals)))
            {
                if (earning && line.Stock == null) continue;
                var before = _bought.Count;
                Buy(line);
                // The page says when there is more.
                if (line.Left is { } stock && stock == (_bought.Count > before ? _bought[^1].Count : 0)) _soldOutUntil[line.Id] = line.NewStock ?? DateTimeOffset.MaxValue;
                if (earning && line.Left is { } left && line.Gives.Any(gain => gain.Item == Crystals))
                    foreach (var cost in line.Price) kept[cost.Item] = kept.GetValueOrDefault(cost.Item) + (cost.Count * (left - (_bought.Count > before ? _bought[^1].Count : 0)));
            }

            void Buy(ShownLine line)
            {
                if (!Wants(line.Price, line.Gives)) return;
                // The last one may be a little more than fits.
                var count = Math.Min(line.Price.Min(cost => Free(cost.Item) / cost.Count), line.Gives.Min(gain => ((Use(gain.Item) - 1) / gain.Count) + 1));
                if (_rules.Shops.Shops.Buy(new(shop.Id, line.Id, (int)Math.Min(Math.Min(count, line.Left ?? count), _rules.MostAtOnce), line.Mark), _bought, _held, time).Change is not { } done) return;
                foreach (var cost in done.Costs) Purse.Pay(cost.Item, cost.Count, "shops");
                foreach (var gain in done.Gives)
                {
                    if (_rules.IsGood(gain.Item)) Purse.Get(gain.Item, gain.Count, "shops");
                    else for (var i = 0; i < gain.Count; i++) AddItem(gain.Item);
                }
                _bought.Add(done.Bought);
            }
        }
    }

    /// <summary>Pulls ten and one as long as the crystals last: on the banner of a limited hero while there is one, else on the first that is open.</summary>
    public void Pull()
    {
        var open = _rules.OpenBanners(Now);
        if (open.Count == 0) return;
        var banner = open.FirstOrDefault(one => one.Row.Kind == BannerKind.Limited) ?? open[0];
        var key = (banner.Row.Kind, banner.Row.CarryGroup);
        while (_held(Crystals) >= banner.Row.CrystalsMulti)
        {
            var result = banner.Rules.Pull(_pulls.GetValueOrDefault(key, SummonCounters.New), banner.Row.MultiCount, _dice.Below);
            Purse.Pay(Crystals, banner.Row.CrystalsMulti, "pulls");
            foreach (var pulled in result.Results)
            {
                var gift = _rules.Banners.GiftOf(banner, pulled.Id, new(_dice.Below));
                if (gift.Kind == GiftKind.Unit) UnitsPulled++;
                else EquipmentPulled++;
                Take(gift, "pulls");
            }
            _pulls[key] = result.After;
            Count(MissionKinds.Summoned, result.Results.Count);
        }
    }

    private void Take(Gift gift, string from)
    {
        if (gift.Kind == GiftKind.Goods) Purse.Get(gift.Id, gift.Count, from);
        else if (gift.Kind == GiftKind.Unit) AddUnit(gift.Id, gift.Luck);
        else for (var i = 0; i < gift.Count; i++) AddItem(gift.Id);
    }
}
