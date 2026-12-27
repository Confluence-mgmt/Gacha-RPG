using Game.Sim.FromConfig;

namespace Game.Config.Validator;

/// <summary>arena.json.</summary>
internal sealed partial class LinkCheck
{
    /// <summary>To load, to send the taps, to wait for a busy server, and two clocks that are each a minute off (R47).</summary>
    private const int ArenaSpareMs = 180_000;

    /// <summary>All that the Arena gives, each with where it stands.</summary>
    private IEnumerable<(string Id, IReadOnlyList<Cost> Gives)> ArenaGives => config.Arena is not { } arena ? [] : arena.Ranks
        .SelectMany(rank => new[] { ($"ranks.{rank.Id}.first", rank.First), ($"ranks.{rank.Id}.season", rank.Season) })
        .Concat(arena.Places.Select(place => ("places", place.Gives)))
        .Concat(
        [
            ("wins.beginner", arena.Wins.Beginner), ("wins.fighter", arena.Wins.Fighter), ("wins.master", arena.Wins.Master),
            ("wins.house", arena.Wins.House), ("wins.weak", arena.Wins.Weak), ("firstMaster", arena.FirstMaster), ("beginnerSeason", arena.BeginnerSeason),
        ]);

    [Check]
    private void Arena()
    {
        var arena = config.Arena!;
        var (rules, battle) = (arena.Rules, config.Combat.Battle);
        if (rules.TeamSize > battle.UnitsPerParty) Bad("arena", "rules", $"teamSize {rules.TeamSize} is more than the {battle.UnitsPerParty} units of a battle");
        if (rules.FightMs < battle.TimeLimitMs + ArenaSpareMs) Bad("arena", "rules", $"fightMs {rules.FightMs}: a fight can last {battle.TimeLimitMs} and needs {ArenaSpareMs} more to load and to be sent");
        if (rules.LowestRating >= rules.StartRating) Bad("arena", "rules", $"startRating {rules.StartRating} is not above lowestRating {rules.LowestRating}");
        if (tables.StageTable.TryFindById(ArenaSetup.StageId, out _)) Bad("stages", ArenaSetup.StageId, "is what a fight of the Arena is called, so no stage can have this id");
        if (rules.Power is { HpBp: 0, AtkBp: 0, DefBp: 0 }) Bad("arena", "rules", "power: no stat counts");
        if (config.Story is { } story && !story.Unlocks.Any(line => line.Feature == UnlockFeature.Arena && line.Rank != null)) Bad("arena", "rules", "no line of \"unlocks\" in stages.json says from which rank the arena is open");

        foreach (var (id, gives) in ArenaGives)
        {
            foreach (var good in gives) Need("arena", id, Exists(good.Kind, good.Id), $"{Name(good.Kind)} \"{good.Id}\"");
            if (id is not ("firstMaster" or "beginnerSeason")) Once("arena", id, gives.Select(good => good.Id)); // these two are lists of the file: ConfigValidator
        }
        foreach (var (before, after) in arena.Ranks.Zip(arena.Ranks.Skip(1)))
        {
            if (after.Badges < before.Badges) Bad("arena", after.Id, $"asks for {after.Badges} badges, less than the {before.Badges} of the rank before it: the lowest rank comes first");
            foreach (var good in Less(before.First, after.First).Concat(Less(before.Season, after.Season)).Distinct()) Bad("arena", after.Id, $"gives less \"{good}\" than the rank before it: the lowest rank comes first");
        }
        foreach (var weak in arena.Wins.Weak)
        {
            foreach (var (name, win) in new[] { ("beginner", arena.Wins.Beginner), ("fighter", arena.Wins.Fighter), ("master", arena.Wins.Master), ("house", arena.Wins.House) })
                if (win.Where(good => good.Id == weak.Id).Sum(good => good.Count) < weak.Count) Bad("arena", "wins", $"a win that is too easy gives more \"{weak.Id}\" than one of {name}");
        }

        foreach (var (before, after) in arena.Places.Zip(arena.Places.Skip(1)))
            if ((after.UpTo ?? int.MaxValue) < (before.UpTo ?? int.MaxValue) || after.MinRating > before.MinRating || (after.UpTo, after.MinRating) == (before.UpTo, before.MinRating))
                Bad("arena", "places", $"the line after place {before.UpTo} is not for a worse place");
        // Else a Master could come after the last line and get nothing for the season.
        if (arena.Places.Count == 0 || arena.Places[^1] is not { UpTo: null } last || last.MinRating > rules.LowestRating) Bad("arena", "places", "the last line is not for everybody who is left: it has no upTo, and no minRating above lowestRating");
        if (arena.Expected[0] is not { From: 0, WinsBp: Whole / 2 }) Bad("arena", "expected", "the first line is not 5000 for equals");
        foreach (var (before, after) in arena.Expected.Zip(arena.Expected.Skip(1)))
            if (after.From <= before.From || after.WinsBp <= before.WinsBp) Bad("arena", "expected", $"the line from {after.From} is not above the one before it");

        // Without a unit or a stage there is nobody to fight with, and nowhere.
        if (arena.House.Count < rules.ListSize && tables is { UnitTable.Count: > 0, StageTable.Count: > 0 }) Bad("arena", "house", $"{arena.House.Count} teams cannot fill a list of {rules.ListSize}");
        foreach (var team in arena.House)
        {
            if (team.Units.Count > rules.TeamSize) Bad("arena", team.Id, $"has {team.Units.Count} units, more than teamSize {rules.TeamSize}");
            Once("arena", team.Id, team.Units.Select(unit => unit.Unit));
            foreach (var unit in team.Units) CheckHouseUnit(team.Id, unit);
        }

        static IEnumerable<string> Less(IReadOnlyList<Cost> before, IReadOnlyList<Cost> after) =>
            before.Where(good => after.Where(other => other.Id == good.Id).Sum(other => (long)other.Count) < good.Count).Select(good => good.Id);
    }

    /// <summary>A player could have it.</summary>
    private void CheckHouseUnit(string team, HouseUnit owned)
    {
        if (!tables.UnitTable.TryFindById(owned.Unit, out var unit))
        {
            Need("arena", team, false, $"unit \"{owned.Unit}\"");
            return;
        }
        if (owned.Tier > unit.Tier || (unit.Tier >= Tier.Star5 && owned.Tier < Tier.Star5)) Bad("arena", team, $"{unit.Id} is never {owned.Tier}");
        else if (config.Growth?.Tiers.FirstOrDefault(line => line.Tier == owned.Tier) is { } line && (owned.Level > line.LevelCap || owned.Breaks > line.MaxBreaks))
            Bad("arena", team, $"{unit.Id} has level {owned.Level} and {owned.Breaks} breaks, but {owned.Tier} ends at {line.LevelCap} and {line.MaxBreaks}");
        if (owned.Items.Count != unit.Slots.Count)
        {
            Bad("arena", team, $"{unit.Id} has {unit.Slots.Count} slots, not {owned.Items.Count}");
            return;
        }
        Once("arena", team, owned.Items.Where(item => item != null).Select(item => item!.Id));
        foreach (var (slot, item) in unit.Slots.Zip(owned.Items).Where(both => both.Second != null))
        {
            if (!tables.EquipmentTable.TryFindById(item!.Id, out var kind)) Need("arena", team, false, $"equipment \"{item.Id}\"");
            else if (kind.Type != slot.Type || kind.Stars > slot.Max) Bad("arena", team, $"{unit.Id} cannot wear \"{kind.Id}\" there");
            else if (config.Equipment is { } rules && (item.Level > rules.Stars.FirstOrDefault(line => line.Stars == kind.Stars)?.Levels.Count || item.Breaks > rules.MaxBreaks)) Bad("arena", team, $"\"{kind.Id}\" cannot have level {item.Level} and {item.Breaks} breaks");
        }
    }
}
