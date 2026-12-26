using System;
using System.Globalization;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.Strings;
using Grpc.Core;

namespace Game.MenuPages
{
    /// <summary>How other players, codes and refusals are written on these pages. Nobody has a name yet: six digits tell people apart, and they find nobody.</summary>
    internal static class Said
    {
        public static string Player(StringTable words, int tag) => words.Text(TextIds.PlayerTag, ("tag", tag.ToString("000000", CultureInfo.InvariantCulture)));

        /// <summary>ABC DEF GHJ</summary>
        public static string Code(string code)
        {
            var parts = new System.Text.StringBuilder();
            for (var i = 0; i < code.Length; i++)
            {
                if (i > 0 && i % 3 == 0) parts.Append(' ');
                parts.Append(code[i]);
            }
            return parts.ToString();
        }

        /// <summary>The day by the time of the server, without the hour.</summary>
        public static string Day(long atMs) => DateTimeOffset.FromUnixTimeMilliseconds(atMs).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public static string Why(StringTable words, string code) => words.HasText("refused." + code) ? words.Text("refused." + code) : words.Text(Menu.TextIds.Locked);

        /// <summary>The code of a refusal that is about the player's own account: a page says it instead of its lists. Null: something else is wrong.</summary>
        public static string? AboutMe(RpcException e) => ServerFaults.CodeOf(e) is { } code && Array.IndexOf(OwnAccount, code) >= 0 ? code : null;

        private static readonly string[] OwnAccount =
        {
            SocialErrorCodes.TooYoung, SocialErrorCodes.StageNotWon, SocialErrorCodes.RankTooLow, SocialErrorCodes.AccountLeaves, SocialErrorCodes.FriendsClosed, SocialErrorCodes.GuildsClosed,
        };
    }
}
