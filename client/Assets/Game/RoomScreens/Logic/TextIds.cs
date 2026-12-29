namespace Game.RoomScreens
{
    /// <summary>Every text of the rooms, by its id in strings/text/rooms.en.json. A test looks up all of them.</summary>
    public static class TextIds
    {
        // Open and join.
        public const string Friends = "rooms.friends";
        public const string FriendsAbout = "rooms.friends_about";
        public const string Guild = "rooms.guild";
        public const string GuildAbout = "rooms.guild_about";
        public const string Code = "rooms.code";
        public const string CodeAbout = "rooms.code_about";
        public const string OpenAbout = "rooms.open_about";
        public const string Join = "rooms.join";
        public const string JoinButton = "rooms.join_button";
        public const string TypeCode = "rooms.type_code";
        public const string Paste = "rooms.paste";
        public const string PasteNone = "rooms.paste_none";
        public const string NoOpen = "rooms.none";
        public const string NoOpenAbout = "rooms.none_about";
        public const string GuildRoom = "rooms.guild_room";
        public const string FriendOnline = "rooms.friend_online";
        public const string FriendRoom = "rooms.friend_room";
        public const string Seats = "rooms.seats";
        public const string OrAnyone = "rooms.or_anyone";
        public const string Anyone = "rooms.anyone";
        public const string AnyoneAbout = "rooms.anyone_about";

        // The search for strangers.
        public const string Searching = "rooms.searching";
        public const string SearchingAbout = "rooms.searching_about";
        public const string SearchCost = "rooms.search_cost";
        public const string StopSearch = "rooms.stop_search";
        public const string NobodyYet = "rooms.nobody_yet";
        public const string NobodyYetAbout = "rooms.nobody_yet_about";
        public const string StartBorrowed = "rooms.start_borrowed";
        public const string KeepLooking = "rooms.keep_looking";
        public const string BorrowedComes = "rooms.borrowed_comes";
        public const string SearchLost = "rooms.search_lost";
        public const string SearchFound = "rooms.search_found";
        public const string SearchFoundAbout = "rooms.search_found_about";
        public const string FoundLost = "rooms.found_lost";
        public const string TooLate = "rooms.too_late";
        public const string TooLateAbout = "rooms.too_late_about";
        public const string SearchOver = "rooms.search_over";
        public const string SearchPause = "rooms.search_pause";
        public const string OnceMore = "rooms.once_more";
        public const string OnceMoreAbout = "rooms.once_more_about";
        public const string LookAgain = "rooms.look_again";
        public const string SeatFree = "rooms.seat_free";
        public const string SeatFound = "rooms.seat_found";
        public const string Borrowed = "rooms.borrowed";
        public const string SeatBorrowed = "rooms.seat_borrowed";
        public const string Gathers = "rooms.gathers";
        public const string Coming = "rooms.coming";
        public const string LeaveGroup = "rooms.leave_group";

        // The room.
        public const string YouPay = "rooms.you_pay";
        public const string HostPays = "rooms.host_pays";
        public const string Invite = "rooms.invite";
        public const string InviteFriends = "rooms.invite_friends";
        public const string InviteGuild = "rooms.invite_guild";
        public const string InviteCode = "rooms.invite_code";
        public const string Copy = "rooms.copy";
        public const string Copied = "rooms.copied";
        public const string Host = "rooms.host";
        public const string Seat = "rooms.seat";
        public const string SeatYou = "rooms.seat_you";
        public const string SeatOther = "rooms.seat_other";
        public const string Level = "rooms.level";
        public const string Chooses = "rooms.chooses";
        public const string IsReady = "rooms.is_ready";
        public const string Away = "rooms.away";
        public const string Ready = "rooms.ready";
        public const string NotReady = "rooms.not_ready";
        public const string Start = "rooms.start";
        public const string Stop = "rooms.stop";
        public const string Units = "rooms.units";
        public const string UnitsAbout = "rooms.units_about";
        public const string UnitsDone = "rooms.units_done";
        public const string WaitsFor = "rooms.waits_for";
        public const string WaitsHost = "rooms.waits_host";
        public const string NobodyHeals = "rooms.nobody_heals";
        public const string StartsIn = "rooms.starts_in";
        public const string Starting = "rooms.starting";
        public const string Fight = "rooms.fight";
        public const string FightAbout = "rooms.fight_about";
        public const string FightLeft = "rooms.fight_left";
        public const string ToTheFight = "rooms.to_the_fight";
        public const string OtherView = "rooms.other_view";
        public const string OtherViewAbout = "rooms.other_view_about";
        public const string Came = "rooms.came";
        public const string Went = "rooms.went";
        public const string NewHost = "rooms.new_host";
        public const string NewHostYou = "rooms.new_host_you";
        public const string NewHostYouAbout = "rooms.new_host_you_about";
        public const string Problem = "rooms.problem";
        public const string ProblemEnergy = "rooms.problem_energy";
        public const string StillHere = "rooms.still_here";

        // The way out.
        public const string Leave = "rooms.leave";
        public const string LeaveYes = "rooms.leave_yes";
        public const string LeaveLobby = "rooms.leave_lobby";
        public const string LeaveCountdown = "rooms.leave_countdown";
        public const string LeaveFight = "rooms.leave_fight";
        public const string Remove = "rooms.remove";
        public const string RemoveYes = "rooms.remove_yes";
        public const string RemoveAsk = "rooms.remove_ask";

        // Stickers and words.
        public const string Log = "rooms.log";
        public const string LogNone = "rooms.log_none";
        public const string LogSticker = "rooms.log_sticker";
        public const string Stickers = "rooms.stickers";
        public const string Words = "rooms.words";

        /// <summary>One for each sticker and each quick word, by its number.</summary>
        /// <summary>With a code behind it: what a room refuses with words that are common to the whole app. Under "refused." they would hide a fault of ours on every page (MenuDesk.Tell).</summary>
        public const string No = "rooms.no.";
        public const string Phrase = "rooms.phrase.";

        // What went wrong.
        public const string Lost = "rooms.lost";
        public const string LostAbout = "rooms.lost_about";
        public const string LostFight = "rooms.lost_fight";
        public const string TryNow = "rooms.try_now";
        public const string Over = "rooms.over";
        public const string GoOnHere = "rooms.go_on_here";
        public const string Back = "rooms.back";

        /// <summary>The title of an end of the room, and what it says: this and the code of the server.</summary>
        public const string Closed = "rooms.closed.";
        public const string ClosedAbout = "rooms.closed_about.";

        // The end of a fight.
        public const string Won = "rooms.won";
        public const string LostGame = "rooms.lost_game";
        public const string Cancelled = "rooms.cancelled";
        public const string LostGameAbout = "rooms.lost_game_about";
        public const string TimeOver = "rooms.time_over";
        public const string TimeOverAbout = "rooms.time_over_about";
        public const string CancelledAbout = "rooms.cancelled_about";
        public const string Counting = "rooms.counting";
        public const string FightOver = "rooms.fight_over";
        public const string EnergyBack = "rooms.energy_back";
        public const string Rank = "rooms.rank";
        public const string RankUp = "rooms.rank_up";
        public const string Halved = "rooms.halved";
        public const string Sold = "rooms.sold";
        public const string InMail = "rooms.in_mail";
        public const string First = "rooms.first";
        public const string Count = "rooms.count";
        public const string Ask = "rooms.ask";
        public const string Asked = "rooms.asked";
        public const string IsFriend = "rooms.is_friend";
        public const string Again = "rooms.again";

        /// <summary>With the name of a RoomPraiseKind behind it: what somebody did best, and how much of it.</summary>
        public const string Praise = "rooms.praise.";
        public const string PraiseAbout = "rooms.praise_about.";
        public const string PraiseUnit = "rooms.praise_unit.";
        public const string FoughtWith = "rooms.fought_with";
        public const string Done = "rooms.done";
    }
}
