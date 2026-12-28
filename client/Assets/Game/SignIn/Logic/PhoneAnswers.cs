using System;
using System.Text.RegularExpressions;

namespace Game.PhoneSignIn
{
    /// <summary>
    /// The words of the native parts in Plugins: a word, or "word:rest". Here and not beside them, so that dotnet can test it. What nobody
    /// knows is a fault and not "open", so that nobody waits for ever.
    /// </summary>
    public static class PhoneAnswers
    {
        /// <summary>Longer than any real token. Those of Apple and Google have about 1,000 letters.</summary>
        public const int LongestToken = 8192;

        private static readonly Regex Jwt = new Regex(@"\A[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\z");
        private static readonly Regex Reason = new Regex(@"\A[A-Za-z0-9_. -]{1,80}\z");

        /// <summary>From GoogleSignIn.java and SignIn.mm. "token:(token)" or, from Apple, "token:(token) (code)".</summary>
        public static PhoneSays Read(string? answer)
        {
            var parts = (answer ?? "").Split(new[] { ':' }, 2);
            var rest = parts.Length > 1 ? parts[1] : "";
            switch (parts[0])
            {
                case "open": return PhoneSays.Open;
                case "token": return Token(rest);
                case "cancelled": return PhoneSays.Ended(SignInEnd.Cancelled, Why(rest));
                case "no-account": return PhoneSays.Ended(SignInEnd.NoAccount, Why(rest));
                case "no-network": return PhoneSays.Ended(SignInEnd.NoNetwork, Why(rest));
                case "not-available": return PhoneSays.Ended(SignInEnd.NotAvailable, Why(rest));
                case "failed": return PhoneSays.Ended(SignInEnd.Failed, Why(rest));
                default: return PhoneSays.Ended(SignInEnd.Failed, "the phone says something that nobody knows"); // not what: it could be a token
            }
        }

        public static bool LooksLikeAToken(string text) => text.Length <= LongestToken && Jwt.IsMatch(text);

        private static PhoneSays Token(string rest)
        {
            var parts = rest.Split(new[] { ' ' }, 2);
            return LooksLikeAToken(parts[0]) ? PhoneSays.Token(parts[0], parts.Length > 1 ? parts[1] : "") : PhoneSays.Ended(SignInEnd.Failed, "no token");
        }

        /// <summary>Names of faults and numbers pass. A whole sentence of the system could name the player.</summary>
        private static string Why(string rest) => rest.Length == 0 || Reason.IsMatch(rest) ? rest : "a reason that is not for the log";
    }
}
