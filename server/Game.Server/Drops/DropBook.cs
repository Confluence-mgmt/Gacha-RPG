using Game.Config;
using Game.Server.Box;

namespace Game.Server.Drops;

/// <summary>
/// Makes a stage of a config into the rules that roll and show. The page and the roll both come through here, so both read the
/// same tables. No database in here.
/// </summary>
public sealed class DropBook(DropTermsOf terms, IStageRelease release, ILogger<DropBook> log)
{
    /// <summary>Null when the stage gives nothing.</summary>
    /// <exception cref="ArgumentException">The stage must never be played like this. The message names it.</exception>
    public StageDrops<Reward>? RulesOf(GameConfig config, Stage stage)
    {
        var all = terms.Config(config);
        var its = all.Of(stage);
        if (stage.Drops.Count == 0)
            return its is { LuckTable: null, MainItem: null } ? null : throw new ArgumentException($"{stage.Id}: a Luck table or a main item, but no drops");
        if (its.LuckTable is null) throw new ArgumentException($"{stage.Id}: has drops, but the config does not say which table its Luck slots roll");

        var rows = stage.Drops.Select(Row).ToArray();
        // One line, or the page would have to say which of several comes for sure.
        var mains = its.MainItem is null ? [] : rows.SelectMany(row => row.Entries).Select(entry => entry.Reward).Where(reward => reward.Id == its.MainItem).ToArray();
        if (its.MainItem is not null && mains.Length != 1) throw new ArgumentException($"{stage.Id}: its main item {its.MainItem} is on {mains.Length} lines of its drops, not on one");
        return new(rows.Select(Table), Table(Row(its.LuckTable)), all.Luck, all.MainAfterClears);

        Drop Row(string id) => config.Tables.DropTable.TryFindById(id, out var row) ? row : throw new ArgumentException($"{stage.Id}: there is no drop table {id}");

        DropTable<Reward> Table(Drop row) => new(row.Id, row.Entries.Select(entry =>
            new DropLine<Reward>(entry.Reward, entry.ChanceBp, Array.Exists(mains, main => (main.Kind, main.Id) == (entry.Reward.Kind, entry.Reward.Id)))));
    }

    public DropTerms TermsOf(GameConfig config) => terms.Config(config);

    /// <summary>Everything that is wrong, once, at the start of the server.</summary>
    /// <exception cref="InvalidOperationException">Names every stage and table that does not fit.</exception>
    public void Check(GameConfig config)
    {
        var (problems, read, its) = (new List<string>(), new HashSet<string>(StringComparer.Ordinal), terms.Config(config));
        foreach (var stage in config.Tables.StageTable.All)
        {
            read.UnionWith(stage.Drops);
            var term = its.Of(stage);
            if (term.LuckTable is { } lucky) read.Add(lucky);
            if (stage.Drops.Count > 0 && release.OutFrom(config, stage) is null && !IsOfClosedEvents(config, stage))
                problems.Add($"{stage.Id}: has drops, but nothing says from when on players may know it, so nobody could see their chances");
            try
            {
                if (RulesOf(config, stage) is not { } rules) continue;
                if (MostThings(rules.Show()) is > PlayerBox.MostThings and var things)
                    problems.Add($"{stage.Id}: a win can give {things} units and pieces of equipment, more than the {PlayerBox.MostThings} that the box takes at once");
                // A level of the Weekly Raid gives its goods with every full win, so nobody waits for one.
                if (!rules.HasMain && !config.Tables.RaidTable.All.Any(raid => raid.Stage == stage.Id && raid.Full is not null) && stage.Waves.Any(wave => wave.Enemies.Any(spawn => spawn.Boss is not null)))
                    log.LogWarning("{Stage} has a boss, but the config names no main item: no number of clears makes one sure", stage.Id);
            }
            catch (ArgumentException e)
            {
                problems.Add(e.Message);
            }
        }
        problems.AddRange(config.Tables.DropTable.All.Where(drop => !read.Contains(drop.Id)).Select(drop => $"{drop.Id}: a drop table that no stage rolls"));
        if (problems.Count > 0) throw new InvalidOperationException($"The drops of the config do not fit together:\n  {string.Join("\n  ", problems)}");
    }

    /// <summary>Nobody can see or enter it, and the config says why. What it drops is checked like all the rest, for the day it opens.</summary>
    private static bool IsOfClosedEvents(GameConfig config, Stage stage)
    {
        var owners = config.Tables.GameEventTable.All.Where(e => e.Has(stage.Id)).ToArray();
        return owners.Length > 0 && Array.TrueForAll(owners, e => e.Closed != null);
    }

    private static long MostThings(ShownStage<Reward> shown)
    {
        return shown.Tables.Sum(Most) + shown.Slots.RoomSlots * Most(shown.Luck);

        // At least one, because the box also counts how long the list is.
        static long Most(ShownTable<Reward> table) =>
            table.Lines.Max(line => line.Reward.Kind is RewardKind.Unit or RewardKind.Equipment ? line.Reward.Count : 1L);
    }
}
