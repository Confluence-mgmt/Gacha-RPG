namespace Game.Contracts
{
    /// <summary>What the server puts in the status detail. Codes, never text for the player: that comes from the strings file.</summary>
    public static class ErrorCodes
    {
        /// <summary>The request is malformed. Repeating it will not help.</summary>
        public const string BadRequest = "bad_request";

        /// <summary>No session, or it ended. Log in again with the device secret, then repeat the call with the same request id.</summary>
        public const string NotLoggedIn = "not_logged_in";

        /// <summary>The thing does not exist, or it belongs to somebody else. The server does not say which.</summary>
        public const string NotFound = "not_found";

        /// <summary>This request id was already used for something different. Nothing changed. Drop it and ask for the state again.</summary>
        public const string RequestIdReused = "request_id_reused";

        /// <summary>Too many calls. Wait, then repeat with the same request id.</summary>
        public const string TooManyRequests = "too_many_requests";

        /// <summary>It may or may not have happened. Repeat with the same request id to find out.</summary>
        public const string TryAgain = "try_again";

        /// <summary>
        /// The app plays fights by other rules than this server: SimInfo.Version is another one, or the app did not say it. Said before a battle, a room
        /// or a fight of the Arena, and nothing was taken. Ask the player to update. Everything but fighting still works.
        /// </summary>
        public const string UpdateNeeded = "update_needed";

        /// <summary>A fault in the server. Nothing changed.</summary>
        public const string Internal = "internal";
    }
}
