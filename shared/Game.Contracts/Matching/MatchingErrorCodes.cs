namespace Game.Contracts
{
    /// <summary>
    /// Why there is no place in the line. None of them tells anything about somebody else. Whatever a room asks too says its own
    /// code: privacy_... about the own account, progress_... for what is not unlocked, rooms_raid_closed.
    /// </summary>
    public static class MatchingErrorCodes
    {
        /// <summary>Nobody can look for others yet: the config has no rules for it. Rooms with friends work.</summary>
        public const string Closed = "matching_closed";

        /// <summary>The app and the server do not play by the same rules. Update the app.</summary>
        public const string WrongVersion = "matching_wrong_version";

        /// <summary>The app has other game data than the server. Load the new data, then join again.</summary>
        public const string WrongConfig = "matching_wrong_config";

        /// <summary>The player is in a raid room. Go back there, or leave it first.</summary>
        public const string InARoom = "matching_in_a_room";

        /// <summary>As many different units as a whole raid has are needed, because nobody knows yet how many people come.</summary>
        public const string ChooseUnits = "matching_choose_units";

        /// <summary>Everybody can become the host, who pays. So everybody needs the energy of this raid.</summary>
        public const string NotEnoughEnergy = "matching_not_enough_energy";

        /// <summary>The phone has reached none of the regions.</summary>
        public const string NoRegion = "matching_no_region";

        /// <summary>The player's own list of blocked people is too long.</summary>
        public const string TooManyBlocked = "matching_too_many_blocked";

        /// <summary>Left too often. PauseMs says how long it still takes.</summary>
        public const string Paused = "matching_paused";

        /// <summary>Not in the line, or no longer: the group may have been found.</summary>
        public const string NotWaiting = "matching_not_waiting";

        /// <summary>There was no offer to answer yet.</summary>
        public const string NotOffered = "matching_not_offered";

        /// <summary>The player waits on another phone now.</summary>
        public const string OtherPhone = "matching_other_phone";

        /// <summary>Too many connections just now. Try again in a minute.</summary>
        public const string ServerFull = "matching_server_full";

        /// <summary>The server is being replaced, and the line with it. Connect again and join anew.</summary>
        public const string ServerStops = "matching_server_stops";

        /// <summary>The connection did nothing for a long time. Only the connection ends.</summary>
        public const string Idle = "matching_idle";
    }
}
