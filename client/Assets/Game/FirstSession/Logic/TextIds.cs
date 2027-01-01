namespace Game.FirstSession
{
    /// <summary>The words of this feature: strings/text/first_session.en.json.</summary>
    public static class TextIds
    {
        private const string F = "first_session.";
        public const string NextStory = F + "next.story", NextGoals = F + "next.goals", NextGrow = F + "next.grow", NextYard = F + "next.yard", NextGear = F + "next.gear", NextDaily = F + "next.daily", NextGoal = F + "next.goal", NextGiant = F + "next.giant", NextWake = F + "next.wake", GoOn = F + "go_on";
        public const string AgeTitle = F + "age.title", AgeLine = F + "age.line", AgeGo = F + "age.go";

        /// <summary>The way out in the corner.</summary>
        public const string OutTitle = F + "out.title", OutLine = F + "out.line", OutAgain = F + "out.again", OutStart = F + "out.start", OutSkip = F + "out.skip";
        public const string OpeningTitle = F + "opening.title", OpeningLine = F + "opening.line", OpeningGo = F + "opening.go", OpeningSkip = F + "opening.skip";

        /// <summary>Plus skill, arts or break, and then .line.</summary>
        public const string Lesson = F + "lesson.", LessonLine = ".line", LessonHelp = F + "lesson.help", LessonTap = F + "lesson.tap";
        public const string StarterTitle = F + "starter.title", StarterLine = F + "starter.line", StarterGo = F + "starter.go", StarterAsk = F + "starter.ask", StarterAskLine = F + "starter.ask.line",
            StarterNo = F + "starter.no", StarterYes = F + "starter.yes", StarterJoins = F + "starter.joins";

        /// <summary>Plus the id of a unit, plus its role in the config.</summary>
        public const string Hero = F + "hero.", Role = F + "role.";
        public const string FreeTitle = F + "free.title", FreeLine = F + "free.line", FreeGo = F + "free.go", FreeCame = F + "free.came", FreeChance = F + "free.chance", FreeChances = F + "free.chances",
            ChancesEach = F + "free.chances.each", ChancesLast = F + "free.chances.last", FreeLeft = F + "free.left", FreeLeftOne = F + "free.left_one", FreeLeftNone = F + "free.left_none",
            FreeAgain = F + "free.again", FreeAgainLine = F + "free.again.line", FreeKeep = F + "free.keep", KeepAsk = F + "free.keep.ask", KeepLine = F + "free.keep.line", KeepNo = F + "free.keep.no",
            FreeNew = F + "free.new", FreeLost = F + "free.lost", FreeReplaces = F + "free.replaces", FreeTimes = F + "free.times";

        /// <summary>Plus the tier.</summary>
        public const string Tier = F + "tier.";
        public const string TeamTitle = F + "team.title", TeamNext = F + "team.next", TeamLast = F + "team.last", TeamGo = F + "team.go", TeamEnergy = F + "team.energy";
        public const string LevelTitle = F + "level.title", LevelLine = F + "level.line", LevelGo = F + "level.go", LevelDone = F + "level.done", LevelOf = F + "level.of", LevelUses = F + "level.uses";
        public const string WearTitle = F + "wear.title", WearLine = F + "wear.line", WearGo = F + "wear.go", WearDone = F + "wear.done";
        public const string AutoTitle = F + "auto.title", AutoLine = F + "auto.line", AutoButton = F + "auto.button";

        /// <summary>Plus the painted name of an item (Things.OwnPicture): what it does for him, in one plain line.</summary>
        public const string ItemDoes = F + "item.";
        public const string NoneTitle = F + "none.title", NoneLine = F + "none.line";
        public const string Hp = F + "hp", Atk = F + "atk", Def = F + "def";
    }
}
