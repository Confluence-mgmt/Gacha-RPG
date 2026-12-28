using System.Runtime.CompilerServices;
using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Equipment;
using Game.Server.Growth;

namespace Game.Server.Arena;

/// <summary>What one point of a stat adds to the power of a team, in 1/10,000.</summary>
public sealed record PowerRules(int HealthBp, int AttackBp, int DefenseBp)
{
    /// <summary>A sum over the units, so more units are never weaker. Never below 1.</summary>
    public long Of(IEnumerable<BattleUnit> team) => Math.Max(1, team.Sum(unit => Of(unit.MaxHealth, unit.Attack, unit.Defense)) / ArenaRules.Whole);

    internal long Of(long health, long attack, long defense) => (health * HealthBp) + (attack * AttackBp) + (defense * DefenseBp);
}

/// <summary>A team of ours, with its numbers written out. The player sees it marked as one.</summary>
/// <param name="Units">Id 0, PlayerSlot 0, UnitSlot from 0 on.</param>
public sealed record HouseRow(string Id, IReadOnlyList<BattleUnit> Units);

/// <summary>What /config says about the Arena.</summary>
public sealed record ArenaTerms
{
    public required ArenaRules Rules { get; init; }

    public required PowerRules Power { get; init; }

    /// <summary>From weak ones up to the strongest players, or the strongest have nobody to fight but prey.</summary>
    public required IReadOnlyList<HouseRow> House { get; init; }

    /// <summary>What is left of all damage in a fight, and of all healing. 60% and 80% in the spec.</summary>
    public required int DamageBp { get; init; }

    public required int HealingBp { get; init; }

    // Working out the house teams takes a while, and every call asks.
    private static readonly ConditionalWeakTable<GameConfig, ArenaPlan> Plans = [];

    /// <summary>All of it stands in arena.json, the rank in the unlocks, the hour in missions.json. A version from before that has no Arena.</summary>
    public static ArenaPlan From(GameConfig config) => Plans.GetValue(config, Make);

    private static ArenaPlan Make(GameConfig config)
    {
        var rank = config.Story?.Unlocks.FirstOrDefault(line => line.Feature == UnlockFeature.Arena)?.Rank;
        List<string> missing = [];
        if (config.Arena is null) missing.Add("arena.json: all of its numbers");
        if (config.Arena is { House.Count: 0 }) missing.Add("arena.json: house teams");
        if (rank is null) missing.Add("stages.json: the rank from which the arena is open");
        if (config.Daily is null) missing.Add("missions.json: the hour at which a day begins");
        if (missing.Count > 0) return new(null, missing);

        var (arena, rules) = (config.Arena!, config.Arena!.Rules);
        return new(new()
        {
            Rules = new()
            {
                UnlockRank = rank!.Value,
                TeamSize = rules.TeamSize,
                StoredTries = rules.StoredTries,
                TryRegenMs = rules.TryRegenMs,
                FightMs = rules.FightMs,
                BeginnerWins = rules.BeginnerWins,
                Ranks = [.. arena.Ranks.Select(line => new RankLine(line.Id, line.Badges, Gives(line.First), Gives(line.Season)))],
                StartRating = rules.StartRating,
                LowestRating = rules.LowestRating,
                RatingStep = rules.RatingStep,
                Expected = [.. arena.Expected.Select(line => new ExpectedLine(line.From, line.WinsBp))],
                ListSize = rules.ListSize,
                ListRestMs = rules.ListRestMs,
                SameOpponentRestMs = rules.SameOpponentRestMs,
                MostIdleDays = rules.MostIdleDays,
                MostLostDefenses = rules.MostLostDefenses,
                LostDefenseRestMs = rules.LostDefenseRestMs,
                LowestPowerBp = rules.LowestPowerBp,
                HighestPowerBp = rules.HighestPowerBp,
                RatingRange = rules.RatingRange,
                BeginnerWinReward = Gives(arena.Wins.Beginner),
                FighterWinReward = Gives(arena.Wins.Fighter),
                MasterWinReward = Gives(arena.Wins.Master),
                HouseWinReward = Gives(arena.Wins.House),
                WeakWinReward = Gives(arena.Wins.Weak),
                FirstMasterReward = Gives(arena.FirstMaster),
                SeasonMinWins = rules.SeasonMinWins,
                BeginnerSeasonReward = Gives(arena.BeginnerSeason),
                Places = [.. arena.Places.Select(line => new PlaceLine(line.UpTo ?? int.MaxValue, line.MinRating, Gives(line.Gives)))],
                RanksLostPerSeason = rules.RanksLostPerSeason,
                RatingKeptBp = rules.RatingKeptBp,
                DayStartsAtUtcHour = config.Daily!.Rules.DayStartsAtUtcHour,
                WeekStartsOn = Enum.Parse<DayOfWeek>(config.Daily.Rules.WeekStartsOn.ToString()),
            },
            Power = new(rules.Power.HpBp, rules.Power.AtkBp, rules.Power.DefBp),
            House = [.. arena.House.Select(team => new HouseRow(team.Id, [.. team.Units.Select((unit, slot) => Fighter(config, unit, slot))]))],
            DamageBp = rules.DamageBp,
            HealingBp = rules.HealingBp,
        }, []);

        static ItemAmount[] Gives(IReadOnlyList<Cost> gives) => [.. gives.Select(good => new ItemAmount(good.Id, good.Count))];
    }

    /// <summary>With the numbers that a player's unit would have.</summary>
    private static BattleUnit Fighter(GameConfig config, HouseUnit unit, int slot)
    {
        var state = new GrowthState((UnitTier)unit.Tier, unit.Level, 0, unit.Breaks, 1, new(0, 0, 0));
        var worn = unit.Items.Select((item, at) => item is null ? null : new OwnedItem(0, item.Id, new(item.Level, item.Breaks), Worn: new(0, at))).OfType<OwnedItem>();
        return new Fighters(new GrowthNumbers(), new EquipmentNumbers()).Make(config, new(0, unit.Unit, state), worn, null, 0, slot);
    }

    /// <exception cref="ArgumentException">The server must not start with these.</exception>
    internal void Check(GameConfig config)
    {
        _ = new ArenaBook(Rules);
        Need(Rules.TeamSize <= config.Combat.Battle.UnitsPerParty, "a team of the Arena is larger than one of a battle");
        Need(Rules.FightMs >= config.Combat.Battle.TimeLimitMs + LeastSpareMs, $"a fight has {Rules.FightMs} ms, but it can last {config.Combat.Battle.TimeLimitMs} ms and needs {LeastSpareMs} more to be sent");
        Need(Power is { HealthBp: >= 0, AttackBp: >= 0, DefenseBp: >= 0 } && Power != new PowerRules(0, 0, 0), "a stat takes power away, or none adds any");
        Need(DamageBp is >= 1 and <= ArenaRules.Whole && HealingBp is >= 0 and <= ArenaRules.Whole, "damage and healing are not between none and all");
        Need(config.Tables.StageTable.Count > 0, "there is no stage from which a fight takes its field");
        Need(House.Count >= Rules.ListSize, "with few players the list cannot be filled with house teams");
        Need(House.DistinctBy(team => team.Id, StringComparer.Ordinal).Count() == House.Count, "a house team is there twice");
        ArenaReward.Check(config, Rules);
        foreach (var team in House)
        {
            Need(!string.IsNullOrWhiteSpace(team.Id) && team.Units.Count >= 1 && team.Units.Count <= Rules.TeamSize, $"house team {team.Id} has no name, no units or too many");
            Need(team.Units.DistinctBy(unit => unit.Unit, StringComparer.Ordinal).Count() == team.Units.Count, $"house team {team.Id} has a unit twice");
            // Against itself. Whatever the sim cannot play fails here, and not when somebody fights it.
            try
            {
                _ = ArenaFight.Begin(config, team.Units, ArenaFight.Shown(config, team.Units), DamageBp, HealingBp, 1).Create();
            }
            catch (Exception e)
            {
                throw new ArgumentException($"house team {team.Id} cannot fight: {e.Message}", e);
            }
        }

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException($"The Arena: {problem}");
        }
    }

    /// <summary>To load, to send the taps, to wait for a busy server, and two clocks that are each a minute off (R47).</summary>
    internal const int LeastSpareMs = 180_000;
}

/// <summary>What the config gives: the terms, or why there are none.</summary>
public sealed record ArenaPlan(ArenaTerms? Terms, IReadOnlyList<string> Missing);
