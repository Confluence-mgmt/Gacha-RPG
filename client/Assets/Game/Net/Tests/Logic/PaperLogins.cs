using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;

namespace Game.Net.Tests
{
    /// <summary>The windows of Apple and Google in a test: whoever is signed in on this phone comes back at once, or what Ends says. Dispose puts the real ones back.</summary>
    public sealed class PaperLogins : ILoginWindows, IDisposable
    {
        private TaskCompletionSource<LoginAnswer>? _open;

        public PaperLogins(params LoginProvider[] there)
        {
            There = there.ToList();
            LoginWindows.Use(this);
        }

        public List<LoginProvider> There { get; }

        /// <summary>The user number at the provider: whose login it is.</summary>
        public Dictionary<LoginProvider, string> Who { get; } = new Dictionary<LoginProvider, string> { [LoginProvider.Apple] = "me", [LoginProvider.Google] = "me" };

        public LoginEnd Ends { get; set; } = LoginEnd.Done;

        /// <summary>Apple gives one with each sign-in.</summary>
        public string Code { get; set; } = "code-of-apple";

        /// <summary>It stays open until Close or Cancel.</summary>
        public bool StaysOpen { get; set; }

        public List<LoginProvider> Asked { get; } = new List<LoginProvider>();
        public List<double> MinutesLeft { get; } = new List<double>();
        public int Cancelled { get; private set; }

        public bool Has(LoginProvider provider) => There.Contains(provider);

        public Task<LoginAnswer> AskAsync(LoginProvider provider, SignInNumber number, DateTimeOffset serverNow)
        {
            Asked.Add(provider);
            MinutesLeft.Add((number.EndsAtMs - serverNow.ToUnixTimeMilliseconds()) / 60_000.0);
            if (StaysOpen) return (_open = new TaskCompletionSource<LoginAnswer>()).Task;
            return Task.FromResult(Answer(provider, number));
        }

        public void Cancel()
        {
            Cancelled++;
            _open?.TrySetResult(new LoginAnswer(LoginEnd.Cancelled));
        }

        public void Dispose() => LoginWindows.Use(null);

        /// <summary>LinkCalls and the tests of the start read it: who, and with which number.</summary>
        private LoginAnswer Answer(LoginProvider provider, SignInNumber number) => Ends != LoginEnd.Done ? new LoginAnswer(Ends)
            : new LoginAnswer(LoginEnd.Done, new LoginProof { Provider = provider, Number = number.Number, Token = "token of " + Who[provider] }, provider == LoginProvider.Apple ? Code : "");
    }
}
