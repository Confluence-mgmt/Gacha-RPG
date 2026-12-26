using Game.Contracts;
using Grpc.Core;

namespace Game.Net
{
    /// <summary>What a failed call means for the app.</summary>
    public enum ServerFault
    {
        /// <summary>Nobody knows whether it happened. Repeat the same bytes, later or now.</summary>
        NoAnswer,

        /// <summary>The session is over. The connection logs in again by itself, so a feature sees this only when that did not help.</summary>
        NotLoggedIn,

        /// <summary>This app is too old for the server.</summary>
        UpdateNeeded,

        /// <summary>The server said no, and said why: ServerFaults.CodeOf. A repeat would get the same answer.</summary>
        Refused,
    }

    public static class ServerFaults
    {
        /// <summary>The code of T-074, before a battle begins. When its contract is on main, use that one.</summary>
        public const string UpdateNeededCode = "update_needed";

        public static ServerFault Of(RpcException fault)
        {
            switch (CodeOf(fault))
            {
                // Words that are not from our server: a cut line, a time limit, the login page of a hotel, a proxy. Also a plain
                // 404 on the way, while the server is being replaced: gRPC turns it into Unimplemented too, with other words.
                case null: return IsUnknownCall(fault.Status) ? ServerFault.UpdateNeeded : ServerFault.NoAnswer;
                case ErrorCodes.TryAgain:
                case ErrorCodes.TooManyRequests: return ServerFault.NoAnswer;
                case ErrorCodes.NotLoggedIn: return ServerFault.NotLoggedIn;
                case UpdateNeededCode: return ServerFault.UpdateNeeded;
                default: return ServerFault.Refused;
            }
        }

        /// <summary>The words of Grpc.AspNetCore (ServerCallHandlerFactory), so of our own server: this call is gone for good.</summary>
        private static bool IsUnknownCall(Status status) =>
            status.StatusCode == StatusCode.Unimplemented && (status.Detail == "Service is unimplemented." || status.Detail == "Method is unimplemented.");

        /// <summary>The code from Game.Contracts, or null when the words are not from our server. Never show it to the player.</summary>
        public static string? CodeOf(RpcException fault)
        {
            var text = fault.Status.Detail;
            if (string.IsNullOrEmpty(text) || text[0] < 'a' || text[0] > 'z') return null;
            foreach (var letter in text)
                if (letter != '_' && (letter < 'a' || letter > 'z') && (letter < '0' || letter > '9')) return null;
            return text;
        }
    }
}
