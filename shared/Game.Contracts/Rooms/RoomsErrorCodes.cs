namespace Game.Contracts
{
    /// <summary>Why a room said no. Nothing changed then.</summary>
    public static class RoomsErrorCodes
    {
        /// <summary>No open room has this code. The same answer for one that never was and one that is closed.</summary>
        public const string NoRoom = "rooms_no_room";

        public const string Full = "rooms_full";

        /// <summary>A player is in one room at most. Leave the other one first, or go back to it. Whoever left a fight on purpose
        /// is in that room until the fight is over.</summary>
        public const string InAnotherRoom = "rooms_in_another_room";

        /// <summary>No room can be opened just now. Joining one still works.</summary>
        public const string ServerFull = "rooms_server_full";

        /// <summary>The countdown runs or the fight has begun, so nobody can join, choose or be removed any more.</summary>
        public const string Started = "rooms_started";

        /// <summary>The host removed this player, or the player left while the countdown ran, or left too often. The room is closed to them.</summary>
        public const string Barred = "rooms_barred";

        /// <summary>The player left this fight on purpose and cannot come back to it.</summary>
        public const string Left = "rooms_left";

        public const string NotInRoom = "rooms_not_in_room";

        /// <summary>The player came back on another connection, and only the newest one has a say.</summary>
        public const string OtherPhone = "rooms_other_phone";

        public const string OnlyHost = "rooms_only_host";

        /// <summary>Ready needs as many chosen units as this player brings now. That number changes when somebody comes or goes.</summary>
        public const string ChooseUnits = "rooms_choose_units";

        /// <summary>The boss, the host or the people changed while the "ready" was on its way. Show the room and ask again.</summary>
        public const string Changed = "rooms_changed";

        /// <summary>There is no fight, or it is over.</summary>
        public const string NoFight = "rooms_no_fight";

        public const string NotYourUnit = "rooms_not_your_unit";

        /// <summary>The tap belongs to a moment that is too long ago. Forget it.</summary>
        public const string InputLate = "rooms_input_late";

        /// <summary>The tap names a tick that the server has not played yet.</summary>
        public const string InputAhead = "rooms_input_ahead";

        /// <summary>The app and the server do not play by the same rules. Update the app.</summary>
        public const string WrongVersion = "rooms_wrong_version";

        /// <summary>The app has other game data than this room. Load the new data, then join again.</summary>
        public const string WrongConfig = "rooms_wrong_config";
    }
}
