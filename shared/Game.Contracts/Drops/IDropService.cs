using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>What a stage gives, with the real chances. Everything here is what the server will really roll: show it as it is.</summary>
    public interface IDropService : IService<IDropService>
    {
        /// <summary>
        /// The page of one stage. ErrorCodes.NotFound when there is no such stage or it is not out yet. Ask again after a win.
        /// </summary>
        UnaryResult<StageDropsPage> GetStageDrops(GetStageDropsRequest request);
    }

    [MessagePackObject]
    public sealed class GetStageDropsRequest
    {
        [Key(0)] public string StageId { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class StageDropsPage
    {
        [Key(0)] public string StageId { get; set; } = "";

        /// <summary>Each win gives one line of each of these tables. Empty: the stage gives nothing, and all the rest here means nothing.</summary>
        [Key(1)] public ShownDrops[] Tables { get; set; } = Array.Empty<ShownDrops>();

        /// <summary>Each Luck slot gives one line of this one. In a room everybody gets the same.</summary>
        [Key(2)] public ShownDrops Luck { get; set; } = new ShownDrops();

        [Key(3)] public LuckSlots Slots { get; set; } = new LuckSlots();

        /// <summary>After so many wins without the main item the next win gives it for sure. 0: this stage has no main item.</summary>
        [Key(4)] public int MainAfterClears { get; set; }

        /// <summary>
        /// This player's wins here since the main item last came, as in StageLoot. While MainAfterClears is 0 it stands still and
        /// waits for the item to come back.
        /// </summary>
        [Key(5)] public int ClearsWithoutMain { get; set; }

        /// <summary>The next win of this player gives the main item for sure, in place of a roll of the table that it is in.</summary>
        [Key(6)] public bool NextIsSure { get; set; }

        /// <summary>A unit that drops starts with this much Luck to NewUnitLuckTo, each as likely as the other.</summary>
        [Key(7)] public int NewUnitLuckFrom { get; set; }

        [Key(8)] public int NewUnitLuckTo { get; set; }

        /// <summary>When the reward of a win is halved (StageLoot.Halved): the chance of each drop to stay, such as "50.00".</summary>
        [Key(9)] public string HalvedKeepsPercent { get; set; } = "";

        /// <summary>
        /// The config that this page was made from: the first characters of its ContentHash in GetConfigVersionReply. When the hash
        /// of the newest config, or of a battle that began, starts otherwise, this page is old: load it again.
        /// </summary>
        [Key(10)] public string ConfigVersion { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class ShownDrops
    {
        /// <summary>Their chances add up to 10,000.</summary>
        [Key(0)] public ShownDrop[] Lines { get; set; } = Array.Empty<ShownDrop>();
    }

    [MessagePackObject]
    public sealed class ShownDrop
    {
        [Key(0)] public DropThing Thing { get; set; } = new DropThing();

        /// <summary>10,000 is always, 1 is 0.01%.</summary>
        [Key(1)] public int ChanceBp { get; set; }

        /// <summary>The same, exact, such as "2.50". Show this text.</summary>
        [Key(2)] public string Percent { get; set; } = "";

        [Key(3)] public bool Main { get; set; }
    }

    /// <summary>The same numbers as the kinds of reward in the config.</summary>
    public enum DropKind { Nothing = 0, Unit = 1, Equipment = 2, Material = 3, Currency = 4 }

    [MessagePackObject]
    public sealed class DropThing
    {
        [Key(0)] public DropKind Kind { get; set; }

        /// <summary>The id in the config. Empty for Nothing.</summary>
        [Key(1)] public string Id { get; set; } = "";

        [Key(2)] public int Count { get; set; }
    }

    /// <summary>
    /// How many Luck slots a win has. The highest Luck of a party counts. In a room the slots of all are added up.
    /// </summary>
    [MessagePackObject]
    public sealed class LuckSlots
    {
        /// <summary>From the lowest Luck to the highest. The last one that the Luck reaches counts.</summary>
        [Key(0)] public LuckSlotStep[] Steps { get; set; } = Array.Empty<LuckSlotStep>();

        /// <summary>Below the first step: the chance of one slot for each point of Luck, such as "1.00".</summary>
        [Key(1)] public string PercentForEachLuck { get; set; } = "";

        /// <summary>From this much Luck to the first step one slot is certain. 0: it stays a chance.</summary>
        [Key(2)] public int SureFrom { get; set; }

        /// <summary>So much of the host's Luck counts at most. A player alone is a host.</summary>
        [Key(3)] public int HostCounts { get; set; }

        /// <summary>So much of the Luck of each guest.</summary>
        [Key(4)] public int GuestCounts { get; set; }

        /// <summary>A win never has more slots than this, however many players there are.</summary>
        [Key(5)] public int Most { get; set; }
    }

    [MessagePackObject]
    public sealed class LuckSlotStep
    {
        [Key(0)] public int Luck { get; set; }

        [Key(1)] public int Slots { get; set; }
    }

    /// <summary>
    /// What a won fight gave this player, for the results screen. It is in the answer of the call that ends the fight. Where each
    /// thing is now (box, mail or tokens) is in the Received beside it.
    /// </summary>
    [MessagePackObject]
    public sealed class StageLoot
    {
        /// <summary>For this player alone. What gave nothing is left out.</summary>
        [Key(0)] public DropThing[] Own { get; set; } = Array.Empty<DropThing>();

        /// <summary>From Luck. Everybody in the room got the same, but for those whose reward was halved.</summary>
        [Key(1)] public DropThing[] Luck { get; set; } = Array.Empty<DropThing>();

        /// <summary>The main item is among them.</summary>
        [Key(2)] public bool GotMain { get; set; }

        /// <summary>After this win, as in StageDropsPage.</summary>
        [Key(3)] public int ClearsWithoutMain { get; set; }

        /// <summary>
        /// This player did nothing in the fight, and not for the first time today: each drop stayed only with the chance
        /// StageDropsPage.HalvedKeepsPercent, and the count to the main item stood still. Say so on the results screen.
        /// </summary>
        [Key(4)] public bool Halved { get; set; }
    }

    public static class DropsErrorCodes
    {
        /// <summary>The player already has the drops of this fight. Nothing changed. Ask for the state again.</summary>
        public const string AlreadyGiven = "drops_already_given";
    }
}
