using System;
using Game.Contracts;

namespace Game.PhoneSignIn
{
    public enum SignInEnd
    {
        /// <summary>Proof is there. Whether it is good only our server can say.</summary>
        Done,

        /// <summary>The player closed the window, or the app took it away. No message: they know.</summary>
        Cancelled,

        /// <summary>There is no account of this maker on the phone that could be used.</summary>
        NoAccount,

        NoNetwork,

        /// <summary>Not set up in this build, or the phone lacks what it needs, such as Google Play. Trying again does not help.</summary>
        NotAvailable,

        /// <summary>The one-time number has run out. Get a new one from the server and begin again.</summary>
        TooLate,

        /// <summary>Anything else. Trying again may help.</summary>
        Failed,
    }

    /// <summary>How one sign-in ended. Keep it nowhere and write it into no log: only End and Why are fit for that.</summary>
    public sealed class SignInAnswer
    {
        private SignInAnswer(SignInEnd end, string why, LoginProof? proof, string appleCode) => (End, Why, Proof, AppleCode) = (end, why, proof, appleCode);

        public SignInEnd End { get; }

        /// <summary>For the log, in our own words or the name of a fault. Never something about the player.</summary>
        public string Why { get; }

        /// <summary>For the call to our server. Only when Done.</summary>
        public LoginProof? Proof { get; }

        /// <summary>Apple only: the code that our server trades to end the link when an account is deleted. Good once, for five minutes. Else empty.</summary>
        public string AppleCode { get; }

        internal static SignInAnswer Of(SignInEnd end, string why) => new SignInAnswer(end, why, null, "");

        internal static SignInAnswer Good(LoginProvider provider, string number, string token, string appleCode) =>
            new SignInAnswer(SignInEnd.Done, "", new LoginProof { Provider = provider, Number = number, Token = token }, appleCode);

        public override string ToString() => Why.Length > 0 ? $"{End}: {Why}" : End.ToString();
    }
}
