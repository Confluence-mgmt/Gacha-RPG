namespace Game.Config.Validator;

/// <summary>The story, the first session, what opens later and the daily stages: stages.json, and the ages in regions.json.</summary>
internal sealed partial class LinkCheck
{
    [Check]
    private void Progress()
    {
        var story = tables.StageTable.All.Where(stage => stage.Story != null).ToList();
        var daily = tables.StageTable.All.Where(stage => stage.Daily != null).ToList();
        foreach (var stage in tables.StageTable.All) CheckLoot(stage);
        CheckAges(story.Count > 0);
        CheckPlaces(story);
        foreach (var stage in story.Concat(daily))
        {
            if (stage is { Story: { }, Daily: { } }) Bad("stages", stage.Id, "is of the story and a daily stage, it can be only one");
            // Those have times. The next goal of a player could be a stage that is not out yet.
            if (tables.GameEventTable.All.FirstOrDefault(e => e.Has(stage.Id)) is { } its) Bad("stages", stage.Id, $"is of the story or a daily stage, and of the event {its.Id}");
            if (tables.RaidTable.All.FirstOrDefault(raid => raid.Stage == stage.Id) is { } raid) Bad("stages", stage.Id, $"is of the story or a daily stage, and of the raid {raid.Id}");
        }

        if (config.Story is not { } rules)
        {
            if (story.Count + daily.Count > 0) Bad("stages", "rules", "is missing, but there are stages of the story or daily ones");
            return;
        }
        if (story.Count == 0) Bad("stages", "rules", "has nothing to open: no stage has a \"story\"");
        CheckUnlocks(rules, story);
        CheckFirstSession(rules.FirstSession, story);
        CheckWeek(rules.Week, daily);
    }

    private void CheckAges(bool needed)
    {
        if (config.Ages is not { } ages)
        {
            if (needed) Bad("regions", "ages", "is missing. Without it nobody can answer the age question, so no new player gets to the story");
            return;
        }
        // Lower ones would let in whom the law keeps out. A country can only be stricter (spec 18.4).
        if (ages.YoungTeenFrom < 13 || ages.OldTeenFrom < 16 || ages.AdultFrom < 18) Bad("regions", "ages", $"{ages.YoungTeenFrom}, {ages.OldTeenFrom} and {ages.AdultFrom} are below 13, 16 and 18, the lowest of section 18.4");
        if (ages.YoungTeenFrom >= ages.OldTeenFrom || ages.OldTeenFrom >= ages.AdultFrom || ages.AdultFrom >= ages.Oldest) Bad("regions", "ages", "do not rise from band to band");
    }

    /// <summary>Numbers without a gap, and every stage can be reached and won from the start.</summary>
    private void CheckPlaces(List<Stage> story)
    {
        var all = story.ToDictionary(stage => stage.Id, stage => stage.Story!, StringComparer.Ordinal);
        foreach (var twice in story.GroupBy(s => (s.Story!.Chapter, s.Story.Number, s.Story.HardOf != null)).Where(g => g.Count() > 1))
            Bad("stages", twice.Last().Id, $"is one more stage {twice.Key.Chapter}-{twice.Key.Number}");
        foreach (var chapter in story.GroupBy(s => (s.Story!.Chapter, Hard: s.Story.HardOf != null)))
            if (chapter.Max(s => s.Story!.Number) is var last && last != chapter.Select(s => s.Story!.Number).Distinct().Count())
                Bad("stages", chapter.MaxBy(s => s.Story!.Number)!.Id, $"is number {last} of chapter {chapter.Key.Chapter}, but there is a hole before it");
        var chapters = story.Where(s => s.Story!.HardOf == null).Select(s => s.Story!.Chapter).Distinct().Order().ToList();
        if (chapters.Count > 0 && chapters[^1] != chapters.Count) Bad("stages", story.First(s => s.Story is { HardOf: null } place && place.Chapter == chapters[^1]).Id, $"is in chapter {chapters[^1]}, but the story has {chapters.Count} chapters");

        foreach (var stage in story)
        {
            var place = stage.Story!;
            Once("stages", stage.Id, place.After);
            foreach (var id in place.After)
            {
                if (!all.TryGetValue(id, out var before)) Need("stages", stage.Id, false, $"the stage of the story \"{id}\"");
                else if (place.HardOf == null && before.HardOf != null) Bad("stages", stage.Id, $"is a Normal stage and waits for the Hard stage {id}");
                // The server and the map take them in this order, so a later one can open nothing.
                else if (Order(before).CompareTo(Order(place)) >= 0) Bad("stages", stage.Id, $"waits for {id}, which comes after it in the story");
            }
            if (place.HardOf is { } normal)
            {
                if (!all.TryGetValue(normal, out var its)) Need("stages", stage.Id, false, $"hardOf \"{normal}\", a stage of the story");
                else if (its.HardOf != null) Bad("stages", stage.Id, $"is the Hard one of {normal}, which is a Hard one itself");
                else if ((its.Chapter, its.Number) != (place.Chapter, place.Number)) Bad("stages", stage.Id, $"is the Hard one of {normal} and has another chapter or number");
                else if (!Before(stage.Id).Contains(normal)) Bad("stages", stage.Id, $"opens without its Normal stage {normal}");
            }
            foreach (var gets in place.First) CheckReward("stages", stage.Id, gets);
            foreach (var twice in place.Goals.GroupBy(goal => goal.Id).Where(g => g.Count() > 1)) Bad("stages", stage.Id, $"has {twice.Count()} goals with the id {twice.Key}");
            foreach (var goal in place.Goals)
            {
                foreach (var gets in goal.Gets) CheckReward("stages", stage.Id, gets);
                if (goal is { Count: BonusCount.Units, Most: 0 } or { Count: BonusCount.TimeMs, Most: 0 }) Bad("stages", stage.Id, $"nobody can meet the goal {goal.Id}");
                if (goal.Count == BonusCount.Units && goal.Most >= config.Combat.Battle.UnitsPerParty) Bad("stages", stage.Id, $"everybody meets the goal {goal.Id}, a team has {config.Combat.Battle.UnitsPerParty} units");
            }
        }

        var won = new HashSet<string>(StringComparer.Ordinal);
        while (story.Where(s => !won.Contains(s.Id) && s.Story!.After.All(won.Contains)).ToList() is { Count: > 0 } open) won.UnionWith(open.Select(s => s.Id));
        foreach (var stage in story.Where(s => !won.Contains(s.Id))) Bad("stages", stage.Id, "nobody can reach it: what it waits for is never won before it");

        static (bool, int, int) Order(StoryPlace place) => (place.HardOf != null, place.Chapter, place.Number);

        HashSet<string> Before(string id)
        {
            var (found, look) = (new HashSet<string>(StringComparer.Ordinal), new Stack<string>([id]));
            while (look.TryPop(out var next))
                if (all.TryGetValue(next, out var place))
                    foreach (var before in place.After.Where(found.Add)) look.Push(before);
            return found;
        }
    }

    /// <summary>The highest tier is in the tables, and nobody can get there yet (ruling R79).</summary>
    private bool AscensionIsClosed => config.Story?.Unlocks.Any(row => row is { Feature: UnlockFeature.Ascension, Closed: not null }) == true;

    private void CheckUnlocks(StoryRules rules, List<Stage> story)
    {
        foreach (var feature in Enum.GetValues<UnlockFeature>())
            if (rules.Unlocks.Count(row => row.Feature == feature) is not 1 and var count) Bad("stages", "rules.unlocks", $"has {count} rows for {feature}, it needs one");
        // Whoever can be grown so far, from what a player gets.
        var last = tables.UnitTable.All.Select(unit => config.Growth?.Types.FirstOrDefault(line => line.Type == unit.Tier)?.Last ?? unit.Tier).DefaultIfEmpty(Tier.Star3).Max();
        // A table with a fault of its own is named by PlayerRanks(), and where it ends is not known then.
        var ranks = config.Ranks is { } table && table.Problems().Count == 0 ? table.Stretches[^1].To : (int?)null;
        foreach (var row in rules.Unlocks)
        {
            if (row.Rank > ranks) Bad("stages", "rules.unlocks", $"{row.Feature} never opens: it needs rank {row.Rank}, and player_ranks.json ends at rank {ranks}");
            if (row is { Stage: null, Chapter: null, Rank: null, Unit: null }) Bad("stages", "rules.unlocks", $"{row.Feature} needs nothing");
            if (row.Stage is { } stage && story.All(s => s.Id != stage)) Need("stages", "rules.unlocks", false, $"{row.Feature}: the stage of the story \"{stage}\"");
            if (row.Chapter is { } chapter && !story.Any(s => s.Story is { HardOf: null } place && place.Chapter == chapter)) Bad("stages", "rules.unlocks", $"{row.Feature} never opens: the story has no chapter {chapter}");
            // The other features do not all ask Progress/, so a line that is shut there would leave them open.
            if (row is { Closed: not null, Feature: not UnlockFeature.Ascension }) Bad("stages", "rules.unlocks", $"{row.Feature} may not be closed, only Ascension: not every feature asks for its line");
            // Social/ reads the stage and nothing else.
            if (row is { Feature: UnlockFeature.Friends } and not { Stage: { }, Chapter: null, Rank: null, Unit: null, Closed: null }) Bad("stages", "rules.unlocks", "Friends has to name a stage and nothing else, the friends of the server read only that");
            if (row is { Feature: UnlockFeature.Awakening, Unit: UnlockUnit.AwakenedUnit }) Bad("stages", "rules.unlocks", "Awakening never opens: it needs an awakened unit, and nobody can awaken one before it");
            if (row is { Closed: null, Unit: { } unit } && last < (unit == UnlockUnit.AwakenedUnit ? Tier.Awakened : Tier.Ascended)) Bad("stages", "rules.unlocks", $"{row.Feature} never opens: no unit of the config gets so far");
        }
    }

    private void CheckFirstSession(FirstSession session, List<Stage> story)
    {
        const string Id = "rules.firstSession";
        var won = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in session.FirstStages.Concat(session.LaterStages))
        {
            if (story.FirstOrDefault(s => s.Id == id) is not { } stage) Need("stages", Id, false, $"the stage of the story \"{id}\"");
            else if (!stage.Story!.After.All(won.Contains)) Bad("stages", Id, $"{id} is not open when it is its turn");
            if (!won.Add(id)) Bad("stages", Id, $"names {id} twice");
        }

        var starters = tables.UnitTable.All.Where(unit => unit.Starter).ToList();
        if (starters.Count < 2) Bad("stages", Id, $"{starters.Count} units are marked as starter, a choice needs two");
        // The next step is to make a unit stronger and to put something on. A player who has nothing for it stands there for ever.
        var sure = session.FirstStages.Select(id => tables.StageTable.TryFindById(id, out var stage) ? stage : null).OfType<Stage>().SelectMany(stage => stage.Drops)
            .Select(id => tables.DropTable.TryFindById(id, out var drop) ? drop.Entries.Where(line => line.ChanceBp > 0).Select(line => line.Reward).ToList() : []).Where(rewards => rewards.Count > 0).ToList();
        if (!sure.Any(all => all.All(r => r.Id is { } id && r.Kind == RewardKind.Material && tables.MaterialTable.TryFindById(id, out var item) && item.Kind == MaterialKind.Xp)))
            Bad("stages", Id, "no table of the first stages gives an XP item for sure, and the next step needs one");
        foreach (var unit in starters.Where(unit => !sure.Any(all => all.All(r => r is { Kind: RewardKind.Equipment, Id: { } id } && tables.EquipmentTable.TryFindById(id, out var item)
            && unit.Slots.Any(slot => slot.Type == item.Type && slot.Start >= item.Stars)))))
            Bad("stages", Id, $"no table of the first stages gives for sure what the starter {unit.Id} can wear, and the next step needs it");

        CheckFreeSummon(session.FreeSummon);
    }

    private void CheckFreeSummon(FreeSummon free)
    {
        const string Id = "rules.firstSession.freeSummon";
        var rates = new Dictionary<Tier, int> { [Tier.Ascended] = free.RatesBp.Ascended, [Tier.Star5] = free.RatesBp.Star5, [Tier.Star4] = free.RatesBp.Star4, [Tier.Star3] = free.RatesBp.Star3 };
        if (rates.Values.Sum() is not Whole and var sum) Bad("stages", Id, $"rates add up to {sum}, not {Whole}");
        if (rates.GetValueOrDefault(free.MultiFloor) == 0) Bad("stages", Id, $"promises {free.MultiFloor}, which has no chance");
        if (tables.BannerTable.TryFindById(free.Id, out _)) Bad("stages", Id, $"has the id of the banner {free.Id}");
        Once("stages", Id, free.Pool);
        foreach (var id in free.Pool)
        {
            if (!tables.UnitTable.TryFindById(id, out var unit)) Need("stages", Id, false, $"unit \"{id}\"");
            else if (rates.GetValueOrDefault(PulledAs(unit)) == 0) Bad("stages", Id, $"{id} is in the pool, but {PulledAs(unit)} has no chance");
        }
        var there = free.Pool.Select(id => tables.UnitTable.TryFindById(id, out var unit) ? unit : null).OfType<Unit>().Select(PulledAs).ToHashSet();
        foreach (var (tier, rate) in rates)
            if (rate > 0 && !there.Contains(tier)) Bad("stages", Id, $"{tier} has a chance of {rate}, but no unit in the pool");
    }

    private void CheckWeek(ElementsOfWeek week, List<Stage> daily)
    {
        var elements = daily.Select(stage => stage.Daily!.Element).OfType<Element>().ToHashSet();
        var days = week.All();
        foreach (var element in elements.Where(element => !days.Any(day => day.Contains(element)))) Bad("stages", daily.First(s => s.Daily!.Element == element).Id, $"never opens: no day of rules.week has {element}");
        foreach (var element in days.SelectMany(day => day).Distinct().Where(element => !elements.Contains(element))) Bad("stages", "rules.week", $"has {element}, but no daily stage does");
        if (daily.All(stage => stage.Daily!.Element != null) && days.Any(day => day.Count == 0)) Bad("stages", "rules.week", "has a day without any open stage");
    }

    /// <summary>Section 10: drops, Luck slots, and the one item that comes for sure after enough clears.</summary>
    private void CheckLoot(Stage stage)
    {
        if (stage.LuckTable is { } luck) Need("stages", stage.Id, tables.DropTable.TryFindById(luck, out _), $"luckTable \"{luck}\"");
        if (stage.Drops.Count > 0 && stage.LuckTable == null) Bad("stages", stage.Id, "has drops, but no luckTable that its Luck slots roll");
        if (stage.Drops.Count == 0 && (stage.LuckTable ?? stage.MainItem) != null) Bad("stages", stage.Id, "has a luckTable or a mainItem, but no drops");
        if (stage.Drops.Count > 0 && stage.MainItem is { } main
            && stage.Drops.Select(id => tables.DropTable.TryFindById(id, out var drop) ? drop.Entries.Count(line => line.Reward.Id == main) : 0).Sum() is not 1 and var lines)
            Bad("stages", stage.Id, $"mainItem \"{main}\" is on {lines} lines of its drops, it must be on one");
    }
}
