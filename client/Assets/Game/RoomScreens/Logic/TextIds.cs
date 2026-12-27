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
        public const string Player = "rooms.player";

        // The room.
        public const string YouPay = "rooms.you_pay";
        public const string HostPays = "rooms.host_pays";
        public const string Invite = "rooms.invite";
        public const string InviteFriends = "rooms.invite_friends";
        public const string InviteGuild = "rooms.invite_guild";
        public const string InviteCode = "rooms.invite_code";
        public const string InvitePublic = "rooms.invite_public";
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
        public const string StartsIn = "rooms.starts_in";
        public const string Starting = "rooms.starting";
        public const string Fight = "rooms.fight";
        public const string FightAbout = "rooms.fight_about";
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
        public const string Done = "rooms.done";
    }
}
