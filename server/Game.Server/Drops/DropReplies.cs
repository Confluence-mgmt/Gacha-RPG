using Game.Config;
using Game.Contracts;

namespace Game.Server.Drops;

/// <summary>Turns what the rules show into what is sent. It copies and works nothing out, so the page stays the one of the rules.</summary>
internal static class DropReplies
{
    /// <param name="rules">Null: the stage gives nothing.</param>
    public static StageDropsPage Page(GameConfig config, Stage stage, StageDrops<Reward>? rules, DropTerms terms, ClearCounter counter)
    {
        if (rules is null) return new() { StageId = stage.Id, ConfigVersion = config.FightVersion };
        var shown = rules.Show();
        return new()
        {
            StageId = stage.Id,
            Tables = [.. shown.Tables.Select(Table)],
            Luck = Table(shown.Luck),
            Slots = new()
            {
                Steps = [.. shown.Slots.Steps.OrderBy(step => step.Luck).Select(step => new LuckSlotStep { Luck = step.Luck, Slots = step.Slots })],
                PercentForEachLuck = DropTable.Percent(shown.Slots.ChancePerLuckBp),
                SureFrom = shown.Slots.SureFrom ?? 0,
                HostCounts = shown.Slots.HostCounts,
                GuestCounts = shown.Slots.GuestCounts,
                Most = shown.Slots.RoomSlots,
            },
            MainAfterClears = shown.MainAfterClears ?? 0,
            ClearsWithoutMain = counter.WithoutMain,
            NextIsSure = rules.IsSure(counter.WithoutMain),
            NewUnitLuckFrom = shown.Slots.StartLowest,
            NewUnitLuckTo = shown.Slots.StartHighest,
            HalvedKeepsPercent = DropTable.Percent(terms.HalvedKeepsBp),
            ConfigVersion = config.FightVersion,
        };
    }

    /// <summary>Without what gave nothing.</summary>
    public static DropThing[] Loot(IEnumerable<Reward> rewards) => [.. rewards.Where(reward => reward.Kind != RewardKind.Nothing).Select(Thing)];

    private static ShownDrops Table(ShownTable<Reward> table) => new()
    {
        Lines = [.. table.Lines.Select(line => new ShownDrop { Thing = Thing(line.Reward), ChanceBp = line.ChanceBp, Percent = line.Percent, Main = line.Main })],
    };

    private static DropThing Thing(Reward reward) => new()
    {
        Kind = reward.Kind switch
        {
            RewardKind.Nothing => DropKind.Nothing,
            RewardKind.Unit => DropKind.Unit,
            RewardKind.Equipment => DropKind.Equipment,
            RewardKind.Material => DropKind.Material,
            RewardKind.Currency => DropKind.Currency,
            _ => throw new ArgumentOutOfRangeException(nameof(reward), reward.Kind, "the contract has no such kind"),
        },
        Id = reward.Id ?? "",
        Count = reward.Count,
    };
}
