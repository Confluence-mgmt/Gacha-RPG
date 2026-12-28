using System;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Net;
using Game.PhoneSignIn;

namespace Game.MoveAccount
{
    /// <summary>The windows of the feature SignIn, for the pages here and for the start of the app.</summary>
    internal sealed class RealWindows : ILoginWindows
    {
        public bool Has(LoginProvider provider) => SignInFeature.Windows.IsAvailable(provider);

        public void Cancel() => SignInFeature.Windows.Cancel();

        public async Task<LoginAnswer> AskAsync(LoginProvider provider, SignInNumber number, DateTimeOffset serverNow)
        {
            var answer = await SignInFeature.Windows.AskAsync(provider, number, serverNow);
            // By name: MoveAccountTests.TheRealWindowsAreConnected holds both lists together.
            return new LoginAnswer((LoginEnd)Enum.Parse(typeof(LoginEnd), answer.End.ToString()), answer.Proof, answer.AppleCode);
        }
    }
}
