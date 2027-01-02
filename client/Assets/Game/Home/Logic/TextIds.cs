namespace Game.Home
{
    /// <summary>Every text of Home and what lies one tap behind it, by its id in strings/text/home.en.json. A test looks up all of them.</summary>
    public static class TextIds
    {
        /// <summary>The word on a button: "home.button." and its id in small letters.</summary>
        public const string Button = "home.button.";

        /// <summary>The line on the button of the raid.</summary>
        public const string RaidEnds = "home.raid_ends";
        public const string RaidRank = "home.raid_rank";

        public const string Level = "home.level";
        public const string Luck = "home.luck";
        public const string Hp = "home.hp";
        public const string Atk = "home.atk";
        public const string Def = "home.def";

        public const string Gifts = "home.gifts";
        public const string GiftsNone = "home.gifts_none";
        public const string GiftsCount = "home.gifts_count";
        public const string GiftsPage = "home.gifts_page";
        public const string GiftsPages = "home.gifts_pages";

        /// <summary>Why a gift came, by the fixed name that the server gives it. Alone: one that nobody has words for.</summary>
        public const string Gift = "home.gift";
        public const string Thing = "home.thing";
        public const string ThingsMore = "home.things_more";
        public const string Claim = "home.claim";
        public const string ClaimAll = "home.claim_all";

        public const string Items = "home.items";
        public const string ItemsNone = "home.items_none";
        public const string Held = "home.held";
        public const string Use = "home.use";
        public const string Refill = "home.refill";
        public const string RefillAbout = "home.refill_about";
        public const string RefillAsk = "home.refill_ask";

        /// <summary>What a thing is for, by its id or its kind. Alone: one that nobody has words for.</summary>
        public const string About = "home.about";

        public const string GoOn = "home.go_on";
        public const string Missions = "home.missions";
        public const string Starter = "home.starter";
        public const string StarterAbout = "home.starter_about";
        public const string Login = "home.login";
        public const string LoginDay = "home.login_day";
        public const string LoginAll = "home.login_all";
        public const string Later = "home.later";
        public const string MissionsToday = "home.missions_today";
        public const string MissionsNew = "home.missions_new";
        public const string MissionDaily = "home.mission_daily";
        public const string MissionWeekly = "home.mission_weekly";
        public const string MissionOnce = "home.mission_once";
        public const string MissionsNone = "home.missions_none";
        public const string MissionsNoneClaimed = "home.missions_none_claimed";
        public const string ToClaimed = "home.to_claimed";
        public const string ToOpen = "home.to_open";
        public const string Go = "home.go";
        public const string Done = "home.done";

        /// <summary>What to do for a mission, by its id or its kind. Alone: one that nobody has words for.</summary>
        public const string Mission = "mission";
    }
}
