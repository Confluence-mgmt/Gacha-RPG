using System;

namespace Game.PhoneSignIn
{
    /// <summary>The window of one maker on this phone. Asked with every picture instead of calling back, so that nothing comes from a strange thread.</summary>
    public interface ISignInPhone
    {
        /// <summary>Opens the window. What an earlier one still says is lost. It may throw.</summary>
        /// <param name="nonce">SignInNumber.Nonce. It goes in unchanged.</param>
        void Open(string nonce);

        PhoneSays Look();

        /// <summary>Away with the window, and with the token that lies there.</summary>
        void Close();

        /// <summary>
        /// The game is in front again, so no window lies over it. False where the phone cannot tell. When this stays true without an answer,
        /// none will come.
        /// </summary>
        bool GameIsInFront { get; }

        /// <summary>So long we wait for this window at most, also when the one-time number holds longer.</summary>
        TimeSpan Patience { get; }
    }

    /// <summary>What the phone says about the window: still open, or the end with a token or a reason.</summary>
    public readonly struct PhoneSays
    {
        private PhoneSays(SignInEnd? end, string text, string code) => (End, Text, Code) = (end, text, code);

        /// <summary>Null: still open.</summary>
        public SignInEnd? End { get; }

        /// <summary>The token when Done, else the reason.</summary>
        public string Text { get; }

        /// <summary>Apple's code, or empty.</summary>
        public string Code { get; }

        public static PhoneSays Open => new PhoneSays(null, "", "");

        public static PhoneSays Token(string token, string code = "") => new PhoneSays(SignInEnd.Done, token, code);

        public static PhoneSays Ended(SignInEnd end, string why) => new PhoneSays(end, why, "");
    }
}
