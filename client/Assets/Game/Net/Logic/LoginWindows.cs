using System;
using System.Threading.Tasks;
using Game.Contracts;

namespace Game.Net
{
    /// <summary>How a window of Apple or Google ended. The same names and meanings as in the feature that opens them (SignIn, T-120).</summary>
    public enum LoginEnd
    {
        Done,

        /// <summary>The player closed it. No message: they know.</summary>
        Cancelled,

        NoAccount,
        NoNetwork,
        NotAvailable,
        TooLate,
        Failed,
    }

    /// <summary>What a window brought. Keep it nowhere and write it into no log.</summary>
    public sealed class LoginAnswer
    {
        public LoginAnswer(LoginEnd end, LoginProof? proof = null, string code = "") => (End, Proof, Code) = (end, proof, code);

        public LoginEnd End { get; }

        /// <summary>Only when Done.</summary>
        public LoginProof? Proof { get; }

        /// <summary>Apple only: the code that ends the link when an account is deleted. Else empty.</summary>
        public string Code { get; }
    }

    /// <summary>The windows of Apple and Google on this phone. AskAsync never throws and always ends.</summary>
    public interface ILoginWindows
    {
        /// <summary>This phone and this build have a window for it.</summary>
        bool Has(LoginProvider provider);

        /// <param name="number">Fresh, and made for this provider.</param>
        /// <param name="serverNow">The time of the server.</param>
        Task<LoginAnswer> AskAsync(LoginProvider provider, SignInNumber number, DateTimeOffset serverNow);

        /// <summary>The page is gone. Whoever waits gets Cancelled.</summary>
        void Cancel();
    }

    /// <summary>The start of the app and the page in the menu ask here, so that neither has to know the feature with the real windows.</summary>
    public static class LoginWindows
    {
        /// <summary>Both the same size and in this order, on every page (Apple's rule for its button).</summary>
        public static readonly LoginProvider[] Both = { LoginProvider.Apple, LoginProvider.Google };

        private static readonly ILoginWindows Nothing = new None();
        private static ILoginWindows? _now;

        /// <summary>Until a feature brings some, there is none, and no page offers a sign-in.</summary>
        public static ILoginWindows Now => _now ?? Nothing;

        /// <summary>Null: none again.</summary>
        public static void Use(ILoginWindows? windows) => _now = windows;

        private sealed class None : ILoginWindows
        {
            public bool Has(LoginProvider provider) => false;
            public Task<LoginAnswer> AskAsync(LoginProvider provider, SignInNumber number, DateTimeOffset serverNow) => Task.FromResult(new LoginAnswer(LoginEnd.NotAvailable));
            public void Cancel() { }
        }
    }
}
