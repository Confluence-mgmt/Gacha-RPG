using System;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Grpc.Core;

namespace Game.MoveAccount
{
    /// <summary>
    /// A page that asks for a sign-in with Apple or Google: a one-time number of the server, then the window. What the window brings goes to one call of the
    /// server and is kept nowhere.
    /// </summary>
    public abstract class LoginPage : MenuPage
    {
        private LoginProvider? _window;

        /// <summary>A window is open, or was a moment ago. Nothing on the page answers meanwhile.</summary>
        protected bool IsAsking => _window != null;

        protected static bool Has(LoginProvider login) => LoginWindows.Now.Has(login);

        protected string NameOf(LoginProvider login) => Desk.Words.Text(login == LoginProvider.Apple ? TextIds.Apple : TextIds.Google);

        protected static string SignInWith(LoginProvider login) => login == LoginProvider.Apple ? TextIds.WithApple : TextIds.WithGoogle;

        /// <param name="then">Only with a proof, and only while the page stands there.</param>
        protected void Ask(LoginProvider login, Action<LoginAnswer> then) =>
            _ = Desk.ChangeAsync(new BeginProofRequest { RequestId = Guid.NewGuid(), Provider = login }, (s, r) => s.Service<ILinkingService>().BeginProof(r), number =>
            {
                if (Stands) _ = OpenAsync(login, number, then);
            });

        /// <summary>The player goes somewhere else: nobody waits for the window any more.</summary>
        public override void Covered()
        {
            if (IsAsking) LoginWindows.Now.Cancel();
        }

        protected void Tell(string text, params (string Key, object? Value)[] values)
        {
            if (Stands) Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Title), Desk.Words.Text(text, values), Desk.Words.Text(Menu.TextIds.Close)));
        }

        /// <summary>The question again, when the page does not show it as it is. The words of the refusal come from the desk.</summary>
        protected bool LookAgain(RpcException _)
        {
            Desk.Load(this);
            return false;
        }

        private async Task OpenAsync(LoginProvider login, SignInNumber number, Action<LoginAnswer> then)
        {
            _window = login;
            Show();
            LoginAnswer answer;
            try { answer = await LoginWindows.Now.AskAsync(login, number, Desk.Now); }
            finally { _window = null; }
            if (!Stands) return;
            Show();
            if (answer.End == LoginEnd.Done && answer.Proof != null) then(answer);
            else if (answer.End != LoginEnd.Cancelled) Tell(TextIds.Ends + (answer.End == LoginEnd.Done ? LoginEnd.Failed : answer.End).ToString().ToLowerInvariant());
        }
    }
}
