using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Contracts;

namespace Game.PhoneSignIn.Tests
{
    /// <summary>A phone of paper: says what the test wants, and remembers what it was told.</summary>
    internal sealed class PaperPhone : ISignInPhone
    {
        public readonly List<string> Nonces = new List<string>();
        public PhoneSays Says = PhoneSays.Open;
        public Exception? OpenThrows, LookThrows, CloseThrows;
        public int Closed;

        public bool GameIsInFront { get; set; }

        public TimeSpan Patience { get; set; } = TimeSpan.FromHours(1);

        public void Open(string nonce)
        {
            Nonces.Add(nonce);
            Says = PhoneSays.Open;
            if (OpenThrows != null) throw OpenThrows;
        }

        public PhoneSays Look() => LookThrows != null ? throw LookThrows : Says;

        public void Close()
        {
            Closed++;
            Says = PhoneSays.Open;
            if (CloseThrows != null) throw CloseThrows;
        }
    }

    internal sealed class PaperDesk
    {
        public const string Token = "eyJh.eyJz.c2ln";
        public static readonly DateTimeOffset ServerNow = new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

        public readonly PaperPhone Apple = new PaperPhone(), Google = new PaperPhone();
        public readonly SignInWindows Windows;
        public bool Online = true;
        public TimeSpan Clock = TimeSpan.FromHours(3);

        public PaperDesk() => Windows = new SignInWindows(new Dictionary<LoginProvider, ISignInPhone> { [LoginProvider.Apple] = Apple, [LoginProvider.Google] = Google }, () => Online, () => Clock);

        public static SignInNumber Number(double minutes = 10) =>
            new SignInNumber { Number = "the-number-itself", Nonce = new string('a', 63) + "7", EndsAtMs = ServerNow.AddMinutes(minutes).ToUnixTimeMilliseconds() };

        public Task<SignInAnswer> Ask(LoginProvider provider = LoginProvider.Google, SignInNumber? number = null) => Windows.AskAsync(provider, number ?? Number(), ServerNow);

        public void Pass(double seconds)
        {
            Clock += TimeSpan.FromSeconds(seconds);
            Windows.Tick();
        }

        /// <summary>The end that the phone's words lead to.</summary>
        public SignInAnswer EndOf(PhoneSays says)
        {
            var asked = Ask();
            Google.Says = says;
            Windows.Tick();
            return Said(asked);
        }

        /// <summary>Red instead of waiting for ever.</summary>
        public static SignInAnswer Said(Task<SignInAnswer> asked) => asked.IsCompleted ? asked.Result : throw new InvalidOperationException("it still waits");
    }
}
