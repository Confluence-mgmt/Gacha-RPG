namespace Game.Quests
{
    /// <summary>Every text of the quest screens, by its id in strings/text/quests.en.json. A test looks up all of them.</summary>
    public static class TextIds
    {
        public const string List = "quests.list";
        public const string Exploring = "quests.exploring";
        public const string Chapter = "quests.chapter";
        public const string New = "quests.new";
        public const string Clear = "quests.clear";
        public const string Complete = "quests.complete";
        public const string Hard = "story.hard";
        public const string Alone = "quests.alone";
        public const string Together = "quests.together";
        public const string Battles = "quests.battles";

        /// <summary>Of a stage in its chapter: 2-4.</summary>
        public const string Number = "quests.number";
        public const string None = "quests.none";
        public const string Closed = "quests.closed";
        public const string Left = "quests.left";
        public const string Exchange = "quests.exchange";
        public const string ShopOnly = "quests.shop_only";
        public const string Earn = "quests.earn";

        /// <summary>The name of a place: this, the chapter, a dot and its number.</summary>
        public const string Place = "quests.place.";

        /// <summary>One sentence about a stage or its kind, for its row: this and the id, or the beginning of the id.</summary>
        public const string About = "quests.about.";

        /// <summary>The name of a kind of daily stages: this and what their ids begin with.</summary>
        public const string Daily = "quests.daily.";

        /// <summary>The tabs of Exploring: this and the name of the tab.</summary>
        public const string Tab = "quests.tab.";
        public const string TabNone = "quests.tab_none.";
        /// <summary>Beside its stars before the fight.</summary>
        public const string StageLevel = "quests.stage_level";

        /// <summary>What it is fought for: this and the kind, such as d_evolve or giant.</summary>
        public const string Gives = "quests.gives.";
        public const string EarnShort = "quests.earn_short", EventStages = "quests.event_stages";

        /// <summary>Which stages lie at a place, and how many of their goals are done.</summary>
        public const string PlaceStages = "quests.place_stages";
        public const string PlaceGoals = "quests.place_goals";

        /// <summary>For an event and a stage that this app has no name for.</summary>
        public const string EventUnknown = "quests.event_unknown", StageUnknown = "quests.stage_unknown";

        public const string KindEvent = "quests.kind_event";
        public const string KindDaily = "quests.kind_daily";
        public const string KindGiant = "quests.kind_giant";

        public const string Mode = "quests.mode";
        public const string RoomsHow = "quests.rooms_how";
        public const string RoomsLine = "quests.rooms_line";

        /// <summary>The answer of the help to the same question (MenuPages, HelpPage), so that it stands in one place only.</summary>
        public const string RoomsHelp = "menu_pages.help.rooms";
        public const string EnergyCost = "quests.energy_cost";

        public const string Level = "quests.level";
        public const string Goals = "quests.goals";
        public const string GoalDone = "quests.goal_done";

        /// <summary>What a goal asks for. The words are common to all, in strings/text.en.json: the end of a battle says them too.</summary>
        public const string GoalNoFalls = "goal.falls.none";
        public const string GoalFalls = "goal.falls";
        public const string GoalTime = "goal.time_ms";
        public const string GoalUnits = "goal.units";
        public const string Enemies = "quests.enemies";
        public const string BattleNumber = "quests.battle_number";
        public const string Boss = "quests.boss";
        public const string FoeCount = "quests.foe_count";
        public const string WeakTo = "quests.weak_to";
        public const string LevelTeam = "quests.level_team";
        public const string Strength = "quests.strength";
        public const string Drops = "quests.drops";
        public const string DropsLuck = "quests.drops_luck";
        public const string DropsNone = "quests.drops_none";
        public const string DropsMain = "quests.drops_main";
        public const string DropsSure = "quests.drops_sure";
        public const string DropsNothing = "quests.drops_nothing";
        public const string Percent = "quests.percent";
        public const string Thing = "quests.thing";

        public const string NoEnergy = "quests.no_energy";
        public const string NoEnergyHow = "quests.no_energy_how";
        public const string Refill = "quests.refill";
        public const string RefillAbout = "quests.refill_about";
        public const string RefillAsk = "quests.refill_ask";
        public const string RefillUsed = "quests.refill_used";
        public const string Held = "quests.held";
        public const string Use = "quests.use";
        public const string Cancel = "quests.cancel";
        public const string Ok = "quests.ok";

        public const string Team = "quests.team";
        public const string TeamChange = "quests.team_change";
        public const string TeamEmpty = "quests.team_empty";
        public const string Leader = "quests.leader";
        public const string UnitLevel = "quests.unit_level";
        public const string UnitLuck = "quests.unit_luck";
        public const string Free = "quests.free";
        public const string Equipment = "quests.equipment";
        public const string EnergyShort = "quests.energy_short";
        public const string WinBooks = "quests.win_books";
        public const string Battle = "quests.battle";
        public const string Auto = "quests.auto";

        public const string KeepGoing = "quests.keep_going";
        public const string KeepAbout = "quests.keep_about";
        public const string KeepAgain = "quests.keep_again";
        public const string KeepNext = "quests.keep_next";
        public const string KeepWay = "quests.keep_way";
        public const string KeepWayLong = "quests.keep_way_long";
        public const string KeepNoNext = "quests.keep_no_next";
        public const string KeepMany = "quests.keep_many";
        public const string KeepTimes = "quests.keep_times";
        public const string KeepNoLimit = "quests.keep_no_limit";
        public const string KeepCost = "quests.keep_cost";
        public const string KeepCostEach = "quests.keep_cost_each";
        public const string KeepHeld = "quests.keep_held";
        public const string KeepLeft = "quests.keep_left";
        public const string KeepEnough = "quests.keep_enough";
        public const string KeepStops = "quests.keep_stops";
        public const string KeepStart = "quests.keep_start";

        public const string StopTapped = "quests.stop_tapped";
        public const string StopDone = "quests.stop_done";
        public const string StopLost = "quests.stop_lost";
        public const string StopEnergy = "quests.stop_energy";
        public const string StopNotFree = "quests.stop_not_free";
        public const string StopChanged = "quests.stop_changed";
        public const string StopBoxFull = "quests.stop_box_full";
        public const string StopRankUp = "quests.stop_rank_up";
        public const string StopUnlock = "quests.stop_unlock";
        public const string StopChapterEnd = "quests.stop_chapter_end";
        public const string StopNotOpen = "quests.stop_not_open";
        public const string StopNoLine = "quests.stop_no_line";
        public const string StopNotCounted = "quests.stop_not_counted";
        public const string StopNotCountedBack = "quests.stop_not_counted_back";
        public const string StopLate = "quests.stop_late";
        public const string StopOver = "quests.stop_over";
        public const string StopNotBegun = "quests.stop_not_begun";
        public const string StopTeamGone = "quests.stop_team_gone";
        public const string StopClosed = "quests.stop_closed";
        public const string StopLeft = "quests.stop_left";

        /// <summary>And then what it is, in small letters.</summary>
        public const string Unlock = "quests.unlock.";

        public const string ResultWaits = "quests.result_waits";
        public const string OpenTitle = "quests.open_title";
        public const string OpenBody = "quests.open_body";
        public const string OpenBodyBack = "quests.open_body_back";
        public const string OpenLate = "quests.open_late";
        public const string OpenLateBack = "quests.open_late_back";
        public const string GoOn = "quests.go_on";
        public const string GiveUp = "quests.give_up";
        public const string GaveUpTitle = "quests.gave_up_title";
        public const string GaveUp = "quests.gave_up";
        public const string GaveUpBack = "quests.gave_up_back";
        public const string ClosedTitle = "quests.closed_title";
        public const string ClosedOld = "quests.closed_old";
        public const string ClosedOldBack = "quests.closed_old_back";
        public const string OtherVersionTitle = "quests.other_version_title";
        public const string OtherVersion = "quests.other_version";
        public const string OtherVersionBack = "quests.other_version_back";
    }
}
