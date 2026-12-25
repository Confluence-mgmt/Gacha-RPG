using System;
using Grpc.Core;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// The first session, the map, what is unlocked and what comes next. Winning a stage is not said here: the server knows it
    /// from the battle that it checked. Every step of the first session answers with everything as it is then. A refused one
    /// brings ProgressRefused with the screen as it is now.
    /// </summary>
    public interface IProgressService : IService<IProgressService>
    {
        /// <summary>Everything, for a screen that is opened again, such as after a battle.</summary>
        UnaryResult<ProgressInfo> GetProgress();

        /// <summary>
        /// Once after each Login, in the place of GetProgress. It writes down what is open now, so that it never closes again.
        /// It gives nothing.
        /// </summary>
        UnaryResult<ProgressReply> Open(OpenProgressRequest request);

        /// <summary>For the steps that the player only looks at: AgeQuestion, OpeningFight, StoryScene and Home.</summary>
        UnaryResult<ProgressReply> PassStep(PassStepRequest request);

        /// <summary>Once, for ever.</summary>
        UnaryResult<ProgressReply> ChooseStarter(ChooseStarterRequest request);

        /// <summary>
        /// The first draw of the free summon, or another one in the place of the last. Nothing is in the box yet. The draw is
        /// saved before the answer goes out: after a restart GetProgress has the same one.
        /// </summary>
        UnaryResult<ProgressReply> DrawFree(DrawFreeRequest request);

        /// <summary>The last draw goes into the box. The free summon is over then.</summary>
        UnaryResult<ProgressReply> KeepFree(KeepFreeRequest request);
    }

    /// <summary>In their order. The age question, the opening fight, the scene and Home end with PassStep, the others with what they are about.</summary>
    public enum SessionStep
    {
        AgeQuestion,
        OpeningFight,
        StoryScene,
        /// <summary>ChooseStarter.</summary>
        Starter,
        /// <summary>DrawFree, then KeepFree.</summary>
        FreeSummon,
        /// <summary>Win the stages that ProgressInfo.Next names.</summary>
        FirstStages,
        /// <summary>Level up one unit with an XP item, and let one wear an item.</summary>
        Grow,
        /// <summary>Win the stages that ProgressInfo.Next names.</summary>
        LaterStages,
        Home,
        /// <summary>The first session is over.</summary>
        Finished,
    }

    [MessagePackObject]
    public sealed class ProgressInfo
    {
        /// <summary>In milliseconds since 1970, UTC. Count down from here, never from the phone's clock.</summary>
        [Key(0)] public long ServerTimeMs { get; set; }

        [Key(1)] public FirstSessionInfo Session { get; set; } = new FirstSessionInfo();

        /// <summary>The stages of the story that can be played now, in their order. A closed one is not here.</summary>
        [Key(2)] public StageInfo[] Stages { get; set; } = Array.Empty<StageInfo>();

        /// <summary>The daily stages that can be played now.</summary>
        [Key(3)] public DailyStageInfo[] Daily { get; set; } = Array.Empty<DailyStageInfo>();

        /// <summary>Then the daily stages change.</summary>
        [Key(4)] public long DailyEndsAtMs { get; set; }

        /// <summary>Everything that opens later, in the order of the screen.</summary>
        [Key(5)] public UnlockInfo[] Unlocks { get; set; } = Array.Empty<UnlockInfo>();

        /// <summary>For the one button on Home. There is always one.</summary>
        [Key(6)] public NextInfo Next { get; set; } = new NextInfo();
    }

    [MessagePackObject]
    public sealed class FirstSessionInfo
    {
        /// <summary>The step the player is at.</summary>
        [Key(0)] public SessionStep Step { get; set; }

        /// <summary>
        /// Stands for all that is in this class. Goes back with every step, like an ETag with If-Match (RFC 9110, 13.1.1). If
        /// anything is another by now, the step is refused with ProgressErrorCodes.Changed: draw the new screen and let the
        /// player tap again.
        /// </summary>
        [Key(1)] public string Seen { get; set; } = "";

        /// <summary>The units to choose from. Only at the step Starter.</summary>
        [Key(2)] public string[] Starters { get; set; } = Array.Empty<string>();

        /// <summary>The one that was chosen. Null: none yet.</summary>
        [Key(3)] public string? Starter { get; set; }

        /// <summary>Only at the step FreeSummon.</summary>
        [Key(4)] public FreeSummonInfo? Free { get; set; }

        /// <summary>One half of the step Grow. It counts also when it was done before.</summary>
        [Key(5)] public bool LeveledUp { get; set; }

        [Key(6)] public bool Equipped { get; set; }
    }

    [MessagePackObject]
    public sealed class FreeSummonInfo
    {
        /// <summary>So many draws are used. 0: none yet. One that replaces a lost draw uses none, so this can stay the same: see Roll.</summary>
        [Key(0)] public int Draws { get; set; }

        /// <summary>The last draw, in its order. Show it as new only when its Roll is higher than the last one that this app has shown.</summary>
        [Key(1)] public PulledOne[] Drawn { get; set; } = Array.Empty<PulledOne>();

        /// <summary>So many more after the last one. Before the first draw it is one more than this.</summary>
        [Key(2)] public int RedrawsLeft { get; set; }

        /// <summary>The last draw holds a unit that is not in the game any more. It cannot be kept, and drawing again costs no redraw.</summary>
        [Key(3)] public bool Lost { get; set; }

        [Key(4)] public int MultiCount { get; set; }

        /// <summary>The chances of every draw, made by what rolls them.</summary>
        [Key(5)] public ChanceRow Odds { get; set; } = new ChanceRow();

        /// <summary>One higher with every draw, also with one that replaces a lost draw. Only for telling a new draw from one that was shown.</summary>
        [Key(6)] public int Roll { get; set; }
    }

    [MessagePackObject]
    public sealed class StageInfo
    {
        /// <summary>The id in the config.</summary>
        [Key(0)] public string Id { get; set; } = "";

        [Key(1)] public int Chapter { get; set; }

        /// <summary>The Normal stage that this is the Hard one of. Null: this is a Normal one.</summary>
        [Key(2)] public string? HardOf { get; set; }

        [Key(3)] public bool Won { get; set; }

        [Key(4)] public StageGoalInfo[] Goals { get; set; } = Array.Empty<StageGoalInfo>();
    }

    [MessagePackObject]
    public sealed class StageGoalInfo
    {
        /// <summary>The id in the config, within its stage.</summary>
        [Key(0)] public string Id { get; set; } = "";

        [Key(1)] public ItemCount[] Rewards { get; set; } = Array.Empty<ItemCount>();

        /// <summary>It was paid, so it never pays again.</summary>
        [Key(2)] public bool Done { get; set; }
    }

    [MessagePackObject]
    public sealed class DailyStageInfo
    {
        /// <summary>The id in the config.</summary>
        [Key(0)] public string Id { get; set; } = "";

        /// <summary>Null: it is there every day.</summary>
        [Key(1)] public string? Element { get; set; }
    }

    /// <summary>What opens later. Later versions may add some: leave out one that the app does not know.</summary>
    public enum Unlock
    {
        DailyMissions,
        Shop,
        EquipmentUpgrade,
        Friends,
        Coop,
        GiantBosses,
        Arena,
        Awakening,
        Guilds,
        WeeklyRaid,
        Ascension,
    }

    public enum UnlockUnit
    {
        /// <summary>The unlock needs no unit.</summary>
        None,
        /// <summary>A unit that was awakened.</summary>
        Awakened,
        /// <summary>A unit that can become Ascended, at its level cap.</summary>
        AscendedAtCap,
    }

    /// <summary>All that is not null or 0 is needed.</summary>
    [MessagePackObject]
    public sealed class UnlockInfo
    {
        [Key(0)] public Unlock What { get; set; }

        /// <summary>
        /// For the message "newly opened": the app remembers what it has announced, for each player, and compares it with this
        /// after every answer. Many things open in calls that say nothing about it, such as the end of a battle.
        /// </summary>
        [Key(1)] public bool Open { get; set; }

        /// <summary>This stage has to be won.</summary>
        [Key(2)] public string? Stage { get; set; }

        /// <summary>All Normal stages of this chapter have to be won, once: one that comes later takes nothing back. 0: none.</summary>
        [Key(3)] public int Chapter { get; set; }

        /// <summary>0: none.</summary>
        [Key(4)] public int Rank { get; set; }

        [Key(5)] public UnlockUnit Unit { get; set; }
    }

    public enum NextKind
    {
        /// <summary>The step of ProgressInfo.Session.</summary>
        FirstSession,
        /// <summary>A stage that is not won yet.</summary>
        Story,
        /// <summary>A stage that was won and has a goal left.</summary>
        BonusGoals,
        DailyStage,
    }

    [MessagePackObject]
    public sealed class NextInfo
    {
        [Key(0)] public NextKind Kind { get; set; }

        /// <summary>Null only for a step of the first session that is no battle of the story.</summary>
        [Key(1)] public string? Stage { get; set; }
    }

    [MessagePackObject]
    public sealed class ProgressReply
    {
        /// <summary>The starter or the units of the draw that was kept, and where each one is: in the box or in the mail.</summary>
        [Key(0)] public Received Received { get; set; } = new Received();

        /// <summary>What this very call has written down as open. Most of it is written elsewhere, so not for a message: see UnlockInfo.Open.</summary>
        [Key(1)] public Unlock[] Opened { get; set; } = Array.Empty<Unlock>();

        /// <summary>Everything as it is after this change.</summary>
        [Key(2)] public ProgressInfo Progress { get; set; } = new ProgressInfo();
    }

    [MessagePackObject]
    public sealed class OpenProgressRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
    }

    [MessagePackObject]
    public sealed class PassStepRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>FirstSessionInfo.Seen.</summary>
        [Key(1)] public string Seen { get; set; } = "";

        /// <summary>The one that is over.</summary>
        [Key(2)] public SessionStep Step { get; set; }
    }

    [MessagePackObject]
    public sealed class ChooseStarterRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>FirstSessionInfo.Seen.</summary>
        [Key(1)] public string Seen { get; set; } = "";

        /// <summary>One of FirstSessionInfo.Starters.</summary>
        [Key(2)] public string Unit { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class DrawFreeRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>FirstSessionInfo.Seen, with the draw that this one replaces.</summary>
        [Key(1)] public string Seen { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class KeepFreeRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>FirstSessionInfo.Seen, with the draw to keep.</summary>
        [Key(1)] public string Seen { get; set; } = "";
    }

    /// <summary>Comes with a refused step of the first session, beside the code, in a binary trailer as in GrowthRefused.</summary>
    [MessagePackObject]
    public sealed class ProgressRefused
    {
        public const string Trailer = "progress-refused-bin";

        /// <summary>Draw the screen from this.</summary>
        [Key(0)] public FirstSessionInfo Now { get; set; } = new FirstSessionInfo();

        /// <summary>Null when the refusal brings none, such as bad_request.</summary>
        public static ProgressRefused? Of(RpcException refusal)
        {
            foreach (var entry in refusal.Trailers)
                if (entry.Key == Trailer) return MessagePackSerializer.Deserialize<ProgressRefused>(entry.ValueBytes);
            return null;
        }
    }

    /// <summary>Nothing changed.</summary>
    public static class ProgressErrorCodes
    {
        /// <summary>The server has no stages of the story yet. Nothing here can be done, and no battle begins.</summary>
        public const string Closed = "progress_closed";

        /// <summary>
        /// The first session is not where the player saw it, or its units or chances are others by now. Also when the draw is from
        /// a newer version of the game than the server that was asked. Then nothing looks different: the next tap helps, or a later one.
        /// </summary>
        public const string Changed = "progress_changed";

        public const string StepDone = "progress_step_done";

        /// <summary>Steps before this one are still open. Also from StartBattle: this stage comes later in the first session.</summary>
        public const string StepNotYet = "progress_step_not_yet";

        /// <summary>PassStep is not for this one: it ends by what it is about.</summary>
        public const string StepNeedsItsDeed = "progress_step_needs_its_deed";

        /// <summary>The age question is not answered, so it cannot be passed.</summary>
        public const string AgeNotAnswered = "progress_age_not_answered";

        public const string UnknownStarter = "progress_unknown_starter";

        public const string StarterChosen = "progress_starter_chosen";

        public const string AlreadyKept = "progress_already_kept";

        public const string NothingDrawn = "progress_nothing_drawn";

        public const string NoRedrawLeft = "progress_no_redraw_left";

        /// <summary>FreeSummonInfo.Lost.</summary>
        public const string DrawLost = "progress_draw_lost";

        /// <summary>From StartBattle: a stage before it is not won.</summary>
        public const string StageClosed = "progress_stage_closed";

        /// <summary>From StartBattle: a daily stage of another day.</summary>
        public const string NotToday = "progress_not_today";

        /// <summary>From every call that does something for a feature that is in ProgressInfo.Unlocks and not open.</summary>
        public const string FeatureLocked = "progress_feature_locked";
    }
}
