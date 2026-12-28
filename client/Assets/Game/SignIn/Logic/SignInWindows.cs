using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Game.Contracts;

namespace Game.PhoneSignIn
{
    /// <summary>
    /// Signs in with Apple or Google through the window of the phone. The same for both. It always comes to an end: with the answer of the
    /// phone, when the one-time number or the patience with this window runs out, or when the window is gone without a word. One at a time, from the main thread.
    /// </summary>
    public sealed class SignInWindows
    {
        /// <summary>So long the game may be in front without an answer. Google needs a moment before its window shows.</summary>
        public static readonly TimeSpan Silence = TimeSpan.FromSeconds(30);

        /// <summary>Whatever the server says about its number.</summary>
        public static readonly TimeSpan Longest = TimeSpan.FromMinutes(15);

        private static readonly Regex Nonce = new Regex(@"\A[0-9a-f]{64}\z");

        private readonly IReadOnlyDictionary<LoginProvider, ISignInPhone> _phones;
        private readonly Func<bool> _online;
        private readonly Func<TimeSpan> _clock;
        private Running? _running;

        /// <param name="phones">Only those that this phone and this build have.</param>
        /// <param name="online">False only when the phone surely has no network.</param>
        /// <param name="clock">Goes on evenly. Not the clock that the player can turn.</param>
        public SignInWindows(IReadOnlyDictionary<LoginProvider, ISignInPhone> phones, Func<bool> online, Func<TimeSpan> clock) => (_phones, _online, _clock) = (phones, online, clock);

        /// <summary>False: show "sign-in is not available" instead of the button. AskAsync then says NotAvailable too.</summary>
        public bool IsAvailable(LoginProvider provider) => _phones.ContainsKey(provider);

        public bool IsOpen => _running != null;

        /// <summary>Never throws. A second one beside an open window is Cancelled.</summary>
        /// <param name="number">Fresh from BeginProof, for this provider.</param>
        /// <param name="serverNow">The time of the server, which has made the number. Not that of the phone.</param>
        public Task<SignInAnswer> AskAsync(LoginProvider provider, SignInNumber number, DateTimeOffset serverNow)
        {
            if (!_phones.TryGetValue(provider, out var phone)) return Now(SignInEnd.NotAvailable, "not set up");
            if (_running != null) return Now(SignInEnd.Cancelled, "one at a time");
            if (string.IsNullOrEmpty(number.Number) || !Nonce.IsMatch(number.Nonce ?? "")) return Now(SignInEnd.Failed, "no one-time number");
            // Taken as numbers: nonsense from the server must not throw here.
            var left = number.EndsAtMs - (double)serverNow.ToUnixTimeMilliseconds();
            if (left <= 0) return Now(SignInEnd.TooLate, "the number had run out before");
            var running = new Running(provider, phone, number.Number, _clock() + TimeSpan.FromMilliseconds(Math.Min(left, Math.Min(phone.Patience.TotalMilliseconds, Longest.TotalMilliseconds))));
            try { phone.Open(number.Nonce!); }
            catch (Exception e)
            {
                Close(phone);
                return Now(SignInEnd.Failed, e.GetType().Name);
            }
            _running = running;
            return running.End.Task;
        }

        /// <summary>The page is gone, or the player does not want to wait any more.</summary>
        public void Cancel()
        {
            if (_running is { } running) Finish(running, SignInAnswer.Of(SignInEnd.Cancelled, "taken away"));
        }

        /// <summary>With every picture, in every scene.</summary>
        public void Tick()
        {
            if (!(_running is { } running)) return;
            PhoneSays says;
            bool inFront;
            try { (says, inFront) = (running.Phone.Look(), running.Phone.GameIsInFront); }
            catch (Exception e)
            {
                Finish(running, SignInAnswer.Of(SignInEnd.Failed, e.GetType().Name));
                return;
            }
            var now = _clock();
            if (says.End is { } end) Finish(running, Answer(running, end, says));
            else if (now >= running.Until) Finish(running, SignInAnswer.Of(SignInEnd.TooLate, "no answer in time"));
            else if (!inFront) running.InFrontSince = null;
            else if (now - (running.InFrontSince ??= now) >= Silence) Finish(running, SignInAnswer.Of(IsOnline() ? SignInEnd.Failed : SignInEnd.NoNetwork, "the window is gone without a word"));
        }

        private SignInAnswer Answer(Running running, SignInEnd end, PhoneSays says)
        {
            if (end == SignInEnd.Done)
                return PhoneAnswers.LooksLikeAToken(says.Text ?? "") ? SignInAnswer.Good(running.Provider, running.Number, says.Text!, says.Code ?? "") : SignInAnswer.Of(SignInEnd.Failed, "no token");
            // Without a network the makers name all sorts of reasons, "no account" too.
            if ((end == SignInEnd.Failed || end == SignInEnd.NoAccount) && !IsOnline()) end = SignInEnd.NoNetwork;
            return SignInAnswer.Of(end, says.Text ?? "");
        }

        private bool IsOnline()
        {
            try { return _online(); }
            catch (Exception) { return true; }
        }

        private void Finish(Running running, SignInAnswer answer)
        {
            // First free, then told: whoever hears it may ask again at once.
            _running = null;
            Close(running.Phone);
            running.End.SetResult(answer);
        }

        private static void Close(ISignInPhone phone)
        {
            try { phone.Close(); }
            catch (Exception) { /* It ended already. The next Open forgets whatever is left there. */ }
        }

        private static Task<SignInAnswer> Now(SignInEnd end, string why) => Task.FromResult(SignInAnswer.Of(end, why));

        private sealed class Running
        {
            public Running(LoginProvider provider, ISignInPhone phone, string number, TimeSpan until) => (Provider, Phone, Number, Until) = (provider, phone, number, until);

            public LoginProvider Provider { get; }
            public ISignInPhone Phone { get; }
            public string Number { get; }
            public TimeSpan Until { get; }
            public TimeSpan? InFrontSince { get; set; }
            public TaskCompletionSource<SignInAnswer> End { get; } = new TaskCompletionSource<SignInAnswer>();
        }
    }
}
