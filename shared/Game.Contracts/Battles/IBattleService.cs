using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// Fights that run on the phone and are proved by the server. The server fixes the seed, the team and the config at the
    /// start. The phone sends only what the player tapped, and the server plays it again.
    /// </summary>
    public interface IBattleService : IService<IBattleService>
    {
        /// <summary>One battle at a time: BattleErrorCodes.StillOpen while another one can still be finished.</summary>
        UnaryResult<BattleInfo> StartBattle(StartBattleRequest request);

        /// <summary>The battle that was begun and not ended, for after the app was closed.</summary>
        UnaryResult<GetOpenBattleReply> GetOpenBattle();

        /// <summary>ErrorCodes.TryAgain when the server is busy: nothing is lost, send the same request again after a pause.</summary>
        UnaryResult<FinishBattleReply> FinishBattle(FinishBattleRequest request);

        /// <summary>Ends it without a result. What it cost comes back.</summary>
        UnaryResult<GiveUpBattleReply> GiveUpBattle(GiveUpBattleRequest request);
    }

    [MessagePackObject]
    public sealed class StartBattleRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>The id in the config.</summary>
        [Key(1)] public string Stage { get; set; } = "";

        /// <summary>The team in order, by the ids in the box.</summary>
        [Key(2)] public long[] Units { get; set; } = Array.Empty<long>();

        /// <summary>One for each unit, in the same order, or nothing at all. Null: as a new unit has it.</summary>
        [Key(3)] public BattleAuto?[] Auto { get; set; } = Array.Empty<BattleAuto?>();

        /// <summary>The config that the app will play with: GetConfigVersionReply.ContentHash.</summary>
        [Key(4)] public string ConfigHash { get; set; } = "";

        /// <summary>SimInfo.Version of this app. Another one than the server's, also a newer one, or none: ErrorCodes.UpdateNeeded, and nothing is taken.</summary>
        [Key(5)] public int SimVersion { get; set; }
    }

    /// <summary>Game.Sim.AutoSetup. The numbers are those of the enums in Game.Sim.</summary>
    [MessagePackObject]
    public sealed class BattleAuto
    {
        /// <summary>AutoMode by AutoSlot.</summary>
        [Key(0)] public int[] Modes { get; set; } = Array.Empty<int>();

        /// <summary>AutoArts.</summary>
        [Key(1)] public int? Arts { get; set; }

        [Key(2)] public BattleAutoRule[] Rules { get; set; } = Array.Empty<BattleAutoRule>();
    }

    [MessagePackObject]
    public sealed class BattleAutoRule
    {
        /// <summary>AutoCondition.</summary>
        [Key(0)] public int Condition { get; set; }

        [Key(1)] public long Value { get; set; }

        /// <summary>ActionSlot.</summary>
        [Key(2)] public int Action { get; set; }
    }

    /// <summary>A unit as it fights, fixed at the start. Nothing here is worked out by the app: it becomes a PlayerUnit as it is, Worn too.</summary>
    [MessagePackObject]
    public sealed class BattleUnit
    {
        /// <summary>In the box.</summary>
        [Key(0)] public long Id { get; set; }

        /// <summary>In the config.</summary>
        [Key(1)] public string Unit { get; set; } = "";

        /// <summary>As in UnitInfo.Tier, and the number of Tier in Game.Config. It goes into PlayerUnit.Tier: true_arts and all passives come with it.</summary>
        [Key(2)] public int Tier { get; set; }

        /// <summary>With level, breaks, boosts and items in them, like the next two.</summary>
        [Key(3)] public long MaxHealth { get; set; }

        [Key(4)] public long Attack { get; set; }

        [Key(5)] public long Defense { get; set; }

        /// <summary>What it wears, by the ids in the config. One for each slot, null when it is empty. Worn has what they do.</summary>
        [Key(6)] public string?[] Items { get; set; } = Array.Empty<string?>();

        [Key(7)] public int PlayerSlot { get; set; }

        [Key(8)] public int UnitSlot { get; set; }

        [Key(9)] public int Luck { get; set; }

        [Key(10)] public BattleAuto? Auto { get; set; }

        /// <summary>What the abilities of the worn items are worth, by slot like Items. Their HP, ATK and DEF are in the numbers above.</summary>
        [Key(11)] public BattleItem?[] Worn { get; set; } = Array.Empty<BattleItem?>();
    }

    /// <summary>The ability of a worn item, with its level and breaks in it.</summary>
    [MessagePackObject]
    public sealed class BattleItem
    {
        /// <summary>For heals, effects, gauge and break: how much of what the config says. 10000 is all of it.</summary>
        [Key(0)] public int StrengthBp { get; set; }

        /// <summary>Of its damage. 0: it does none.</summary>
        [Key(1)] public int PowerBp { get; set; }

        [Key(2)] public int CooldownMs { get; set; }
    }

    [MessagePackObject]
    public sealed class BattleInfo
    {
        /// <summary>Names this battle. Of no use to another player.</summary>
        [Key(0)] public Guid Token { get; set; }

        [Key(1)] public string Stage { get; set; } = "";

        [Key(2)] public ulong Seed { get; set; }

        /// <summary>
        /// The battle is played and proved with this config, also when a newer one comes meanwhile. An app that no longer has it
        /// cannot go on: give up, and what the battle cost comes back.
        /// </summary>
        [Key(3)] public string ConfigHash { get; set; } = "";

        [Key(4)] public BattleUnit[] Units { get; set; } = Array.Empty<BattleUnit>();

        /// <summary>
        /// BattleFingerprint.Of the rules, the setup and the seed that go into Battle.Create. If the app gets another one, its
        /// fight would come out differently: give up at once, nothing is lost, and ask the player to update the app.
        /// </summary>
        [Key(5)] public ulong StartHash { get; set; }

        /// <summary>How much time was left when the server answered. 0: it can only be given up.</summary>
        [Key(6)] public long FinishWithinMs { get; set; }

        /// <summary>Energy that would come back if it were given up now.</summary>
        [Key(7)] public int CostBack { get; set; }

        /// <summary>Only from StartBattle: the energy after paying. Null when the stage took none.</summary>
        [Key(8)] public EnergyInfo? Energy { get; set; }

        /// <summary>Only from StartBattle: an older battle that this start has ended, because its time was over. Tell the player.</summary>
        [Key(9)] public ClosedBattle? Closed { get; set; }
    }

    [MessagePackObject]
    public sealed class ClosedBattle
    {
        [Key(0)] public Guid Token { get; set; }

        [Key(1)] public string Stage { get; set; } = "";

        /// <summary>Energy that came back.</summary>
        [Key(2)] public int CostBack { get; set; }
    }

    [MessagePackObject]
    public sealed class GetOpenBattleReply
    {
        /// <summary>Null: there is none.</summary>
        [Key(0)] public BattleInfo? Battle { get; set; }
    }

    /// <summary>What the player did. It is always the player of this session, so only the unit is named.</summary>
    [MessagePackObject]
    public sealed class BattleTap
    {
        /// <summary>BattleInput.Tick. From 1, never smaller than the one before.</summary>
        [Key(0)] public int Tick { get; set; }

        [Key(1)] public int UnitSlot { get; set; }

        /// <summary>The number of Game.Sim.InputAction. Continue is not allowed.</summary>
        [Key(2)] public int Action { get; set; }

        [Key(3)] public int Target { get; set; }
    }

    [MessagePackObject]
    public sealed class FinishBattleRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public Guid Token { get; set; }

        /// <summary>Every tap that the sim got, in order. Those that it refused may be left out.</summary>
        [Key(2)] public BattleTap[] Taps { get; set; } = Array.Empty<BattleTap>();

        /// <summary>
        /// How it ended on the phone, like the next two. The server never believes it. It only compares, to notice an app that
        /// comes to another end.
        /// </summary>
        [Key(3)] public bool Won { get; set; }

        /// <summary>State.Tick at the end.</summary>
        [Key(4)] public int Ticks { get; set; }

        /// <summary>StateHash() at the end.</summary>
        [Key(5)] public ulong EndHash { get; set; }

        /// <summary>For our log. At most 32 letters, digits, dots, plus and minus signs.</summary>
        [Key(6)] public string AppVersion { get; set; } = "";
    }

    public enum BattleResult
    {
        Won,
        Lost,
        /// <summary>
        /// The server came to another end than the phone. Nothing is won, and what the battle cost comes back, but only a few times
        /// a day: see CostBack. An older app is the usual reason, so tell the player to update before the next battle.
        /// </summary>
        Differs,
        /// <summary>The server could not play this battle to its end, or was asked too often. The cost comes back as with Differs. Always when the server was updated in the middle of the battle.</summary>
        CannotCheck,
    }

    [MessagePackObject]
    public sealed class FinishBattleReply
    {
        [Key(0)] public BattleResult Result { get; set; }

        /// <summary>Everything that was won, also what went to the mail.</summary>
        [Key(1)] public Received Received { get; set; } = new Received();

        /// <summary>The units of the team that got XP, as they are now.</summary>
        [Key(2)] public UnitInfo[] Units { get; set; } = Array.Empty<UnitInfo>();

        /// <summary>Energy that came back. 0 also when that has happened too often today.</summary>
        [Key(3)] public int CostBack { get; set; }

        /// <summary>The energy after that. Null when nothing came back.</summary>
        [Key(4)] public EnergyInfo? Energy { get; set; }

        /// <summary>For the results screen: what dropped, what of it came from Luck, and the count to the guaranteed item. All of it is in Received too. Null when it was not won.</summary>
        [Key(5)] public StageLoot? Loot { get; set; }

        /// <summary>The XP for the rank of the player, and the energy when there is a new rank. Null when it was not won.</summary>
        [Key(6)] public RankEarned? Rank { get; set; }

        /// <summary>
        /// Say it on the results screen: the player had won this stage before and has not paid all of its energy now, so what was free
        /// gave neither XP for the rank nor currency of an event (ruling R57). Drops and XP for the units it gave.
        /// </summary>
        [Key(7)] public bool FreeAgain { get; set; }

        /// <summary>Copies that the player lets the game sell. Say it on the results screen. Loot has them too, Received does not. Null: none.</summary>
        [Key(8)] public AutoSold? Sold { get; set; }
    }

    [MessagePackObject]
    public sealed class GiveUpBattleRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public Guid Token { get; set; }
    }

    [MessagePackObject]
    public sealed class GiveUpBattleReply
    {
        /// <summary>Energy that came back. 0 also when the battle was sent to be checked before, and that has happened too often today.</summary>
        [Key(0)] public int CostBack { get; set; }

        /// <summary>The energy after that. Null when nothing came back.</summary>
        [Key(1)] public EnergyInfo? Energy { get; set; }
    }

    /// <summary>Nothing changed after any of these.</summary>
    public static class BattleErrorCodes
    {
        /// <summary>
        /// Another battle was begun and can still be finished. BattleTrailers.OpenBattle says which one, and GetOpenBattle has all
        /// of it. Offer to go on or to give up.
        /// </summary>
        public const string StillOpen = "battle_still_open";

        /// <summary>It has ended already, perhaps on another phone. Ask for the state again.</summary>
        public const string Over = "battle_over";

        /// <summary>The time to finish it has passed. Give it up, or just begin another one: both bring back what it cost.</summary>
        public const string TooLate = "battle_too_late";

        /// <summary>
        /// Nobody can have played so many ticks since the start. The battle is still open. An app that works never sees this: it
        /// plays no faster than the fastest of soloSpeeds.
        /// </summary>
        public const string TooEarly = "battle_too_early";

        /// <summary>Too many battles were begun and not played to the end in the last hour. Try again later.</summary>
        public const string TooManyStarts = "battle_too_many_starts";

        /// <summary>No app that works sends such taps: out of order, after the end, too many, or of a unit that is not there.</summary>
        public const string BadLog = "battle_bad_log";

        /// <summary>The app has another config than this server. Load the one that GetConfigVersion names.</summary>
        public const string OtherConfig = "battle_other_config";

        /// <summary>No units, or more than fit into a team. Twice the same unit is BoxErrorCodes.TeamSameUnit.</summary>
        public const string BadTeam = "battle_bad_team";

        /// <summary>Settings for auto play that AutoCheck does not allow, or a condition that the config does not offer.</summary>
        public const string BadAuto = "battle_bad_auto";
    }

    /// <summary>What a refusal says beside its code: RpcException.Trailers.</summary>
    public static class BattleTrailers
    {
        /// <summary>With BattleErrorCodes.StillOpen: the token of the open battle.</summary>
        public const string OpenBattle = "battle-open";
    }
}
