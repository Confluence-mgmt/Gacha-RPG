namespace Game.Menu
{
    /// <summary>Every text of the frame, by its id in strings/text/menu.en.json. A test looks up all of them.</summary>
    public static class TextIds
    {
        public const string Rank = "menu.rank";
        public const string Energy = "menu.energy";
        public const string EnergyIn = "menu.energy_in";
        public const string EnergyOf = "menu.energy_of";
        public const string Back = "menu.back";
        public const string Close = "menu.close";
        public const string Wait = "menu.wait";
        public const string OffTitle = "menu.off_title";
        public const string OffUntil = "menu.off_until";
        public const string LockedTitle = "menu.locked_title";
        public const string LockedStage = "menu.locked_stage";
        public const string LockedChapter = "menu.locked_chapter";
        public const string LockedRank = "menu.locked_rank";
        public const string LockedAwakened = "menu.locked_awakened";
        public const string LockedAscended = "menu.locked_ascended";
        public const string Locked = "menu.locked";
        public const string RefusedTitle = "menu.refused_title";
        public const string LostTitle = "menu.lost_title";
        public const string LostBody = "menu.lost";
        public const string UnreadTitle = "menu.unread_title";
        public const string UnreadBody = "menu.unread";
        public const string UnreadRetry = "menu.unread_retry";
        public const string Days = "menu.days";
        public const string Hours = "menu.hours";
        public const string Minutes = "menu.minutes";

        // How players are called (PlayerNames): strings/text/player_name.en.json.
        public const string PlayerNobody = "player_name.nobody";
        public const string PlayerFull = "player_name.full";
        public const string PlayerLine = "player_name.line";
        public const string PlayerRule = "player_name.rule";
        public const string PlayerChoose = "player_name.choose";
        public const string PlayerChange = "player_name.change";
        public const string PlayerNextOn = "player_name.next_on";
        public const string PlayerNextIn = "player_name.next_in";

        /// <summary>1 to 12.</summary>
        public const string PlayerMonth = "menu_pages.month.";

        /// <summary>The name of a tab: "menu.tab." and its id in small letters.</summary>
        public const string Tab = "menu.tab.";

        /// <summary>The same for a place in the bar of the quests.</summary>
        public const string Place = "menu.place.";

        /// <summary>The banner under a short list: this and the id of the place it leads to in small letters, and the line below the name.</summary>
        public const string Lead = "menu.lead.";

        /// <summary>What the player reads after a refusal: this and the code. A feature brings the words for its own codes. Without any, trouble.body.</summary>
        public const string Refused = "refused.";

        // Of the start of the app. The words are the same in the middle of the game.
        public const string OfflineTitle = "offline.title";
        public const string OfflineBody = "offline.body";
        public const string Retry = "offline.retry";
        public const string UpdateTitle = "update_required.title";
        public const string UpdateBody = "update_required.body";
        public const string TroubleTitle = "trouble.title";
        public const string TroubleBody = "trouble.body";
    }
}
