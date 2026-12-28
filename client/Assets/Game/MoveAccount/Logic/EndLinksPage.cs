using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.UiKit;

namespace Game.MoveAccount
{
    /// <summary>
    /// After the yes to a deletion: the link on the side of Apple or Google ends too. One more sign-in brings a code, and our server ends it with that. The
    /// deletion does not wait for any of it, and what cannot be ended here the player can end by hand.
    /// </summary>
    public sealed class EndLinksPage : LoginPage
    {
        private DeletionInfo? _now;
        private readonly List<LoginProvider> _ended = new List<LoginProvider>();

        public override string? Title => Desk.Words.Text(TextIds.EndTitle);

        /// <summary>From DeletionPage, right after the yes. From anywhere else it is asked for.</summary>
        private DeletionInfo? Now => _now ??= With as DeletionInfo;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            if (!(Now is { } now))
            {
                yield return Make.Part("Coming", "panel", "list", 60, 563, 960, 460, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            var y = 563f;
            var left = LoginWindows.Both.Where(p => now.LiveLinks.Contains(p) || _ended.Contains(p)).ToArray();
            yield return Make.Text("About", "list", 80, y, 920, 200, words.Text(left.Length == 0 ? TextIds.EndNone : TextIds.EndAbout, ("day", LinkWords.Day(now.EndsAtMs))), "body", "center", true);
            y += 220;
            foreach (var login in left)
            {
                var (isLive, canEnd) = (now.LiveLinks.Contains(login), CanEnd(now, login));
                yield return Make.Part("End/" + login, "panel", "list", 60, y, 960, canEnd ? 520 : 360, e => (e.Text, e.Text2) = (NameOf(login), !isLive ? words.Text(TextIds.EndDone)
                    : (canEnd ? words.Text(TextIds.EndWindow) + "\n" : "") + words.Text(login == LoginProvider.Apple ? TextIds.ByHandApple : TextIds.ByHandGoogle)));
                if (canEnd)
                    yield return Make.Part("End/" + login + "/Do", "second-button", "list", 188, y + 370, 704, 130, e =>
                    {
                        e.Text = words.Text(SignInWith(login));
                        if (IsAsking) e.Tint = "off";
                    });
                y += canEnd ? 540 : 380;
            }
        }

        public override async Task LoadAsync()
        {
            _now = (await Desk.Server.Service<IPrivacyService>().GetPrivacy()).Deletion;
            Show();
        }

        public override void Tapped(string id)
        {
            if (IsAsking || Desk.Busy || !(Now is { } now)) return;
            foreach (var login in LoginWindows.Both)
                if (id == "End/" + login + "/Do" && CanEnd(now, login)) Ask(login, answer => End(login, answer.Code));
        }

        private static bool CanEnd(DeletionInfo now, LoginProvider login) => now.LiveLinks.Contains(login) && now.EndsWithCode.Contains(login) && Has(login);

        private void End(LoginProvider login, string code)
        {
            if (code.Length == 0)
            {
                Tell(TextIds.EndNoCode);
                return;
            }
            _ = Desk.ChangeAsync(new EndLoginRequest { RequestId = Guid.NewGuid(), Provider = login, Code = code }, (s, r) => s.Service<ILinkEndingService>().EndLogin(r), deletion =>
            {
                _now = deletion;
                if (!deletion.LiveLinks.Contains(login)) _ended.Add(login);
                Show();
            }, LookAgain);
        }
    }
}
