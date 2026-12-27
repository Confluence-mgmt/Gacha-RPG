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
        public const string Cost = "quests.cost";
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
        public const string KindEvent = "quests.kind_event";
        public const string KindDaily = "quests.kind_daily";
        public const string KindGiant = "quests.kind_giant";

        public const string Mode = "quests.mode";
        public const string ModeAlone = "quests.mode_alone";
        public const string ModeTogether = "quests.mode_together";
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
        public const string Battle = "quests.battle";
        public const string Auto = "quests.auto";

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
