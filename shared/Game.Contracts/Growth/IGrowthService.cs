using System;
using Grpc.Core;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// Growing one unit, a step at a time. The app opens the screen with GetGrowth. From then on every answer brings the next
    /// screen with it, and every refusal brings GrowthRefused: what is missing and how things are now.
    /// Each step has a Get...Preview: it takes the request of the step and answers what the step would do, with the same rules.
    /// It changes nothing and does not look at RequestId and Seen. For the step itself put in the Seen of the preview.
    /// </summary>
    public interface IGrowthService : IService<IGrowthService>
    {
        UnaryResult<GrowthInfo> GetGrowth(GetGrowthRequest request);

        /// <summary>With XP items. No more are used than fit, and what the last one gives too much comes back as items.</summary>
        UnaryResult<GrowthReply> LevelUp(LevelUpRequest request);

        /// <summary>One more star.</summary>
        UnaryResult<GrowthReply> Evolve(EvolveRequest request);

        UnaryResult<GrowthReply> Awaken(AwakenRequest request);

        UnaryResult<GrowthReply> Ascend(AscendRequest request);

        /// <summary>
        /// With stones, duplicates or both, one break for each: as many as GrowthInfo.MostAtOnce says, all of them or none. Also turns
        /// duplicates that no copy can use any more into tokens.
        /// </summary>
        UnaryResult<GrowthReply> LimitBreak(LimitBreakRequest request);

        /// <summary>With boost items of one kind. No more are used than still help.</summary>
        UnaryResult<GrowthReply> Boost(BoostRequest request);

        UnaryResult<GrowthPreview> GetLevelUpPreview(LevelUpRequest request);
        UnaryResult<GrowthPreview> GetEvolvePreview(EvolveRequest request);
        UnaryResult<GrowthPreview> GetAwakenPreview(AwakenRequest request);
        UnaryResult<GrowthPreview> GetAscendPreview(AscendRequest request);

        /// <summary>With a duplicate it has to come before the step: only here the player sees what is used up and lost.</summary>
        UnaryResult<GrowthPreview> GetLimitBreakPreview(LimitBreakRequest request);
        UnaryResult<GrowthPreview> GetBoostPreview(BoostRequest request);
    }

    /// <summary>What all steps have in common.</summary>
    public interface IGrowthRequest : IChangeRequest
    {
        /// <summary>The one that grows.</summary>
        long UnitId { get; }

        /// <summary>
        /// GrowthPreview.Seen, or GrowthInfo.Seen, of what was on the screen when the player tapped. If the unit, the duplicate
        /// or a price is another one by now, the step is refused with GrowthErrorCodes.Changed. So a second tap never takes a
        /// second step, and nobody pays a price or loses a unit that they did not see. GrowthInfo.Seen knows of no duplicate, so
        /// a step that uses one up needs that of its preview.
        /// </summary>
        string Seen { get; }
    }

    [MessagePackObject]
    public sealed class GetGrowthRequest
    {
        [Key(0)] public long UnitId { get; set; }
    }

    [MessagePackObject]
    public sealed class LevelUpRequest : IGrowthRequest
    {
        public const int MostLines = 20;

        [Key(0)] public Guid RequestId { get; set; }
        [Key(1)] public long UnitId { get; set; }
        [Key(2)] public string Seen { get; set; } = "";

        /// <summary>1 to 20 lines, used in this order. Those of GrowthInfo.XpItems.</summary>
        [Key(3)] public ItemCount[] Items { get; set; } = Array.Empty<ItemCount>();
    }

    [MessagePackObject]
    public sealed class EvolveRequest : IGrowthRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
        [Key(1)] public long UnitId { get; set; }
        [Key(2)] public string Seen { get; set; } = "";

        /// <summary>Which of the prices in TierStep.Ways, from 0.</summary>
        [Key(3)] public int Way { get; set; }
    }

    [MessagePackObject]
    public sealed class AwakenRequest : IGrowthRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
        [Key(1)] public long UnitId { get; set; }
        [Key(2)] public string Seen { get; set; } = "";

        /// <summary>Which of the prices in TierStep.Ways, from 0.</summary>
        [Key(3)] public int Way { get; set; }
    }

    [MessagePackObject]
    public sealed class AscendRequest : IGrowthRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
        [Key(1)] public long UnitId { get; set; }
        [Key(2)] public string Seen { get; set; } = "";

        /// <summary>Which of the prices in TierStep.Ways, from 0.</summary>
        [Key(3)] public int Way { get; set; }
    }

    public enum BreakWith
    {
        /// <summary>So that a request that forgot it does not use up anything.</summary>
        Nothing,
        Stone,
        /// <summary>
        /// Each duplicate is gone afterwards. Its Luck is added, up to the cap right after its break, whatever else it had is lost.
        /// Breaks with stones can come along, see LimitBreakRequest.Stones.
        /// </summary>
        Duplicate,
        /// <summary>No break: the unit has all it can ever have, and each duplicate becomes GrowthInfo.TokensForDuplicate.</summary>
        DuplicateForTokens,
    }

    [MessagePackObject]
    public sealed class LimitBreakRequest : IGrowthRequest
    {
        /// <summary>Only so that no message is endless. How many the game allows is in GrowthInfo.MostAtOnce, and is less.</summary>
        public const int MostLines = 20;

        [Key(0)] public Guid RequestId { get; set; }
        [Key(1)] public long UnitId { get; set; }
        [Key(2)] public string Seen { get; set; } = "";
        [Key(3)] public BreakWith With { get; set; }

        /// <summary>The unit that is used up. 0 with a stone, or when Duplicates names them.</summary>
        [Key(4)] public long DuplicateId { get; set; }

        /// <summary>Instead of DuplicateId: the units that are used up, in this order. If one of them may not be used, none is.</summary>
        [Key(5)] public long[] Duplicates { get; set; } = Array.Empty<long>();

        /// <summary>So many breaks with stones: alone with BreakWith.Stone, where 0 means one, or after those of BreakWith.Duplicate.</summary>
        [Key(6)] public int Stones { get; set; }
    }

    [MessagePackObject]
    public sealed class BoostRequest : IGrowthRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
        [Key(1)] public long UnitId { get; set; }
        [Key(2)] public string Seen { get; set; } = "";

        /// <summary>One of GrowthInfo.BoostItems.</summary>
        [Key(3)] public string Item { get; set; } = "";
        [Key(4)] public int Count { get; set; }
    }

    [MessagePackObject]
    public sealed class StatsInfo
    {
        [Key(0)] public int Hp { get; set; }
        [Key(1)] public int Atk { get; set; }
        [Key(2)] public int Def { get; set; }
    }

    /// <summary>One line of a price.</summary>
    [MessagePackObject]
    public sealed class NeedInfo
    {
        [Key(0)] public string Item { get; set; } = "";
        [Key(1)] public long Count { get; set; }

        /// <summary>How much of it the player has.</summary>
        [Key(2)] public long Have { get; set; }

        /// <summary>0: enough.</summary>
        [Key(3)] public long Missing { get; set; }
    }

    [MessagePackObject]
    public sealed class PriceInfo
    {
        [Key(0)] public NeedInfo[] Needs { get; set; } = Array.Empty<NeedInfo>();

        /// <summary>What the step makes of the unit.</summary>
        [Key(1)] public StatsInfo StatsAfter { get; set; } = new StatsInfo();
    }

    public enum TierCall { Evolve, Awaken, Ascend }

    [MessagePackObject]
    public sealed class TierStep
    {
        /// <summary>The call that takes this step.</summary>
        [Key(0)] public TierCall Call { get; set; }

        /// <summary>The unit must have reached this level first. The prices are shown before that too, with the stats as they would be then.</summary>
        [Key(1)] public int Level { get; set; }

        /// <summary>The player picks one, by its place from 0.</summary>
        [Key(2)] public PriceInfo[] Ways { get; set; } = Array.Empty<PriceInfo>();
    }

    [MessagePackObject]
    public sealed class XpItemInfo
    {
        [Key(0)] public string Item { get; set; } = "";

        /// <summary>What one of it gives to this unit. More if both are of the same element.</summary>
        [Key(1)] public long Xp { get; set; }
        [Key(2)] public long Have { get; set; }
    }

    [MessagePackObject]
    public sealed class BoostItemInfo
    {
        [Key(0)] public string Item { get; set; } = "";
        [Key(1)] public StatsInfo Adds { get; set; } = new StatsInfo();
        [Key(2)] public long Have { get; set; }
    }

    /// <summary>All that the screen of one unit needs: how it is now, and what each next step needs.</summary>
    [MessagePackObject]
    public sealed class GrowthInfo
    {
        [Key(0)] public UnitInfo Unit { get; set; } = new UnitInfo();

        /// <summary>Stands for exactly this unit and these prices. Send it back with a step that uses up no duplicate, as it is.</summary>
        [Key(1)] public string Seen { get; set; } = "";

        /// <summary>What the unit has in a battle, before equipment.</summary>
        [Key(2)] public StatsInfo Stats { get; set; } = new StatsInfo();

        /// <summary>Of its tier now.</summary>
        [Key(3)] public int LevelCap { get; set; }

        /// <summary>0: it is at its cap.</summary>
        [Key(4)] public int XpToNextLevel { get; set; }

        /// <summary>How much XP it can still take from items in its tier. 0 while XpToNextLevel is more: only battles help now.</summary>
        [Key(5)] public int XpFromItems { get; set; }

        /// <summary>Of its tier now.</summary>
        [Key(6)] public int MaxBreaks { get; set; }

        /// <summary>The Luck of a duplicate is added up to this. The rest of it is lost.</summary>
        [Key(7)] public int MaxLuck { get; set; }

        /// <summary>The most that boosts can add now. What they have added is in Unit.</summary>
        [Key(8)] public StatsInfo BoostRoom { get; set; } = new StatsInfo();

        /// <summary>Null: this is its last tier.</summary>
        [Key(9)] public TierStep? NextTier { get; set; }

        /// <summary>One break with a stone, so more cost that much more. Null: it has all the breaks of its tier.</summary>
        [Key(10)] public PriceInfo? Stone { get; set; }

        /// <summary>What a duplicate becomes now. 0: it is still worth a break, now or after the next tiers.</summary>
        [Key(11)] public int TokensForDuplicate { get; set; }

        [Key(12)] public XpItemInfo[] XpItems { get; set; } = Array.Empty<XpItemInfo>();

        [Key(13)] public BoostItemInfo[] BoostItems { get; set; } = Array.Empty<BoostItemInfo>();

        /// <summary>So many stones and duplicates together one LimitBreak takes now. 0: it has all the breaks of its tier, but not yet all it can ever have.</summary>
        [Key(14)] public int MostAtOnce { get; set; }
    }

    [MessagePackObject]
    public sealed class GrowthReply
    {
        /// <summary>The unit after the step, and what the next one needs.</summary>
        [Key(0)] public GrowthInfo Now { get; set; } = new GrowthInfo();

        [Key(1)] public StatsInfo StatsBefore { get; set; } = new StatsInfo();

        /// <summary>What was really used. May be less than was offered.</summary>
        [Key(2)] public ItemCount[] Used { get; set; } = Array.Empty<ItemCount>();

        /// <summary>What came back or was given: XP items, tokens. Its Balances hold what is left of everything used and given.</summary>
        [Key(3)] public Received Received { get; set; } = new Received();

        /// <summary>XP that was too little for the smallest item.</summary>
        [Key(4)] public int LostXp { get; set; }

        /// <summary>The first of Duplicates. Null: none was used up.</summary>
        [Key(5)] public UsedDuplicate? Duplicate { get; set; }

        /// <summary>All that were used up, in the order of the request, each with the Luck that went over at its break.</summary>
        [Key(6)] public UsedDuplicate[] Duplicates { get; set; } = Array.Empty<UsedDuplicate>();
    }

    /// <summary>What a step would do if it came now.</summary>
    [MessagePackObject]
    public sealed class GrowthPreview
    {
        /// <summary>Stands for all units that the step touches, and the prices. Send it back with the step, as it is.</summary>
        [Key(0)] public string Seen { get; set; } = "";

        /// <summary>The unit before the step.</summary>
        [Key(1)] public GrowthInfo Now { get; set; } = new GrowthInfo();

        /// <summary>The code that the step would be refused with, such as BoxErrorCodes.UnitLocked for the duplicate. Null: it can be done.</summary>
        [Key(2)] public string? Refused { get; set; }

        /// <summary>How many more are needed. Only with WalletErrorCodes.NotEnough.</summary>
        [Key(3)] public ItemCount[] Missing { get; set; } = Array.Empty<ItemCount>();

        /// <summary>Exactly what the step would answer: the unit after it, what is used, comes back and is lost. Null when it is refused.</summary>
        [Key(4)] public GrowthReply? After { get; set; }
    }

    [MessagePackObject]
    public sealed class UsedDuplicate
    {
        /// <summary>As it was before the step. All of it is gone afterwards but KeptLuck.</summary>
        [Key(0)] public UnitInfo Unit { get; set; } = new UnitInfo();

        /// <summary>How much of its Luck went into the other unit.</summary>
        [Key(1)] public int KeptLuck { get; set; }

        [Key(2)] public int LostLuck { get; set; }
    }

    /// <summary>
    /// Comes with a refused step, beside the code. gRPC's own way to say more than a code: a binary trailer (grpc.io/docs/guides/error,
    /// "Richer error model"). Nothing was charged and the request id is free again.
    /// </summary>
    [MessagePackObject]
    public sealed class GrowthRefused
    {
        public const string Trailer = "growth-refused-bin";

        /// <summary>How many more are needed for what was asked. Only with WalletErrorCodes.NotEnough.</summary>
        [Key(0)] public ItemCount[] Missing { get; set; } = Array.Empty<ItemCount>();

        /// <summary>Draw the screen from this.</summary>
        [Key(1)] public GrowthInfo Now { get; set; } = new GrowthInfo();

        /// <summary>Null when the refusal brings none, such as not_found or bad_request.</summary>
        public static GrowthRefused? Of(RpcException refusal)
        {
            foreach (var entry in refusal.Trailers)
                if (entry.Key == Trailer) return MessagePackSerializer.Deserialize<GrowthRefused>(entry.ValueBytes);
            return null;
        }
    }

    /// <summary>
    /// Nothing changed. Beside these a step may answer with WalletErrorCodes.NotEnough, and with BoxErrorCodes.UnitLocked,
    /// UnitInTeam or UnitEquipped when that holds for the duplicate.
    /// </summary>
    public static class GrowthErrorCodes
    {
        /// <summary>The unit, the duplicate or the prices are not what the player saw, or the duplicate is gone. Draw the screen again and let the player decide anew.</summary>
        public const string Changed = "growth_changed";

        public const string UnknownItem = "growth_unknown_item";

        /// <summary>No item, a number that cannot be, or more materials than GrowthInfo.MostAtOnce allows any unit.</summary>
        public const string BadCount = "growth_bad_count";

        public const string UnknownWay = "growth_unknown_way";

        /// <summary>Raise the tier first.</summary>
        public const string LevelCap = "growth_level_cap";

        /// <summary>XP items do not help from this level on.</summary>
        public const string OnlyBattles = "growth_only_battles";

        public const string LevelTooLow = "growth_level_too_low";

        /// <summary>This call does not lead on from the tier of the unit.</summary>
        public const string WrongTier = "growth_wrong_tier";

        public const string LastTier = "growth_last_tier";

        public const string MaxBreaks = "growth_max_breaks";

        /// <summary>No tokens: the duplicate is worth a break, now or after the next tiers.</summary>
        public const string CanStillBreak = "growth_can_still_break";

        /// <summary>A unit cannot be used up for itself, nor twice.</summary>
        public const string SameUnit = "growth_same_unit";

        /// <summary>It is no duplicate.</summary>
        public const string OtherKind = "growth_other_kind";

        public const string BoostsFull = "growth_boosts_full";
    }
}
