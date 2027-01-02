using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.MenuPages;
using Game.Net;
using Game.UiKit;
using Grpc.Core;

namespace Game.MoveAccount
{
    /// <summary>"Move the account": what opens this account, linking and taking off, signing out other phones, and the way back to an account that was set aside.</summary>
    public sealed class MoveAccountPage : LoginPage
    {
        /// <summary>The place in the menu, and the one after a deletion (EndLinksPage).</summary>
        public const string Place = "Linking", EndPlace = "EndLinks";

        private const string LoginRow = "Login/", AsideRow = "Aside/";
        private const float Wide = 960, ButtonHigh = 130;

        private readonly LinkWatch _watch;
        private LinksInfo? _links;

        public MoveAccountPage(LinkWatch watch) => (_watch, _links) = (watch, watch.Links);

        public static IReadOnlyList<MenuPlace> Places(LinkWatch watch) => new[]
        {
            new MenuPlace(Place, () => new MoveAccountPage(watch)) { IsThere = () => watch.IsThere, Mark = _ => watch.Mark },
            new MenuPlace(EndPlace, () => new EndLinksPage()),
        };

        public override string? Title => Desk.Words.Text(TextIds.Title);

        /// <summary>A login that opens the account, or a provider without one.</summary>
        private IEnumerable<(LoginProvider Provider, LinkedLogin? Login)> Rows(LinksInfo links) => LoginWindows.Both.Where(p => links.Providers.Any(i => i.Provider == p) || links.Logins.Any(l => l.Provider == p)).SelectMany(p =>
        {
            var own = links.Logins.Where(l => l.Provider == p).OrderBy(l => !l.IsLinked).ToArray();
            return own.Length == 0 ? new[] { (p, (LinkedLogin?)null) } : own.Select(l => (p, (LinkedLogin?)l));
        });

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            if (!(_links is { } links))
            {
                for (var i = 0; i < 3; i++) yield return Make.Part("Coming " + i, "panel", "list", 60, 563 + 400 * i, Wide, 380, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            var y = 563f;
            if (links.News.Length > 0)
            {
                // It comes first: somebody else may be in the account.
                var shown = links.News.Reverse().Take(3).ToArray();
                const float line = 190;
                yield return Make.Part("News", "panel", "list", 60, y, Wide, 110 + line * shown.Length + ButtonHigh + 30, e => e.Text = words.Text(TextIds.News));
                for (var i = 0; i < shown.Length; i++) yield return Make.Text("News/" + i, "list", 92, y + 104 + line * i, 896, line - 10, LinkWords.Of(words, shown[i], links), "body", "left", true);
                yield return Button("Seen", y + 110 + line * shown.Length, words.Text(TextIds.NewsSeen));
                y += 130 + line * shown.Length + ButtonHigh + 30;
            }
            var closed = links.LinkRefused == PrivacyErrorCodes.NotForThisAccount || links.LinkRefused == PrivacyErrorCodes.Closed;
            if (links.Providers.Length > 0 && !(closed && links.Logins.Length == 0))
            {
                var linked = links.Logins.Count(l => l.IsLinked);
                yield return Make.Part("About", "panel", "list", 60, y, Wide, 330, e =>
                    (e.Text, e.Text2) = (words.Text(TextIds.Safe), LinkWords.KeptUntil(links) is { } ends ? words.Text(TextIds.AboutKept, ("day", LinkWords.Day(ends))) : words.Text(linked > 1 ? TextIds.AboutBoth : linked == 1 ? TextIds.AboutOne : links.OnlyThisPhone ? TextIds.AboutNone : TextIds.AboutNoLogin)));
                y += 350;
                var note = links.LinkRefused is { } code ? Refusal(code) : links.LinkWaitsUntilMs is { } until && links.Logins.Count(l => !l.IsLinked) > 1 ? words.Text(TextIds.Waits, ("day", LinkWords.Day(until))) : null;
                if (note != null)
                {
                    yield return Make.Text("Why", "list", 80, y, 920, 110, note, "low", "center", true);
                    y += 120;
                }
                foreach (var (provider, login) in Rows(links))
                {
                    var id = LoginRow + provider + (login == null ? "" : "/" + login.Id.ToString(CultureInfo.InvariantCulture));
                    var button = ButtonOf(links, provider, login);
                    yield return Make.Part(id, "panel", "list", 60, y, Wide, button == null ? 240 : 380, e => (e.Text, e.Text2) = (NameOf(provider), StateOf(links, provider, login)));
                    if (button is { } it)
                        yield return Button(id + "/Do", y + 230, it.Text, e =>
                        {
                            e.Means = id;
                            if (it.IsOff || IsAsking) e.Tint = "off";
                        });
                    y += button == null ? 260 : 400;
                }
            }
            if (links.OtherPhones.Length > 0)
            {
                var last = links.OtherPhones.Max(p => p.LastLoginMs ?? p.AddedAtMs);
                yield return Make.Part("Phones", "panel", "list", 60, y, Wide, 380, e => (e.Text, e.Text2) = (words.Text(TextIds.Phones),
                    words.Text(links.OtherPhones.Length == 1 ? TextIds.PhonesOne : TextIds.PhonesMany, ("count", links.OtherPhones.Length), ("day", LinkWords.Day(last)))));
                yield return Button("SignOut", y + 230, words.Text(TextIds.SignOut), e => e.Part = "danger-button");
                y += 400;
            }
            foreach (var key in _watch.Phone?.Aside ?? Array.Empty<PhoneKey>())
            {
                yield return Make.Part(AsideRow + key.Player, "panel", "list", 60, y, Wide, 380, e => (e.Text, e.Text2) = (words.Text(TextIds.Aside), words.Text(TextIds.AsideAbout, ("name", Called(key)), ("day", LinkWords.Day(key.AsideAtMs)))));
                yield return Button(AsideRow + key.Player + "/Do", y + 230, words.Text(TextIds.AsideGo));
                y += 400;
            }
        }

        public override async Task LoadAsync()
        {
            var links = await Desk.Server.Service<ILinkingService>().GetLinks();
            Take(links);
        }

        public override void Tapped(string id)
        {
            if (IsAsking || Desk.Busy || !(_links is { } links)) return;
            if (id == "Seen") _ = Desk.ChangeAsync(new SeeNewsRequest { RequestId = Guid.NewGuid(), UpTo = links.News.Max(n => n.Id) }, (s, r) => s.Service<ILinkingService>().SeeNews(r), Take);
            else if (id == "SignOut")
                Desk.Open(new SurePopUp(Desk.Words.Text(TextIds.Phones), Desk.Words.Text(TextIds.SignOutAsk), Desk.Words.Text(TextIds.SignOutYes), () =>
                    _ = Desk.ChangeAsync(new SignOutOthersRequest { RequestId = Guid.NewGuid() }, (s, r) => s.Service<ILinkingService>().SignOutOthers(r), Take)));
            else if (id.StartsWith(AsideRow, StringComparison.Ordinal) && _watch.Phone?.Aside.FirstOrDefault(k => id == AsideRow + k.Player + "/Do") is { } key) GoBack(key);
            else if (id.StartsWith(LoginRow, StringComparison.Ordinal))
                foreach (var (provider, login) in Rows(links))
                    if (id == LoginRow + provider + (login == null ? "" : "/" + login.Id.ToString(CultureInfo.InvariantCulture)) + "/Do")
                    {
                        if (login is { IsLinked: true }) TakeOff(links, login);
                        else Link(links, provider, login);
                        return;
                    }
        }

        private void Take(LinksInfo links)
        {
            _links = links;
            _watch.Take(Desk.Server.Player, links);
            Show();
        }

        private Element Button(string id, float y, string text, Action<Element>? more = null) => Make.Part(id, "second-button", "list", 188, y, 704, ButtonHigh, e =>
        {
            e.Text = text;
            more?.Invoke(e);
        });

        private string Called(PhoneKey key) => PlayerNames.Full(Desk.Words, key.Name, key.Tag);

        private string Refusal(string code) => Desk.Words.Text(Desk.Words.HasText(TextIds.Refused + code) ? TextIds.Refused + code : Menu.TextIds.Locked);

        private string StateOf(LinksInfo links, LoginProvider provider, LinkedLogin? login) =>
            login is { IsLinked: true } ? Desk.Words.Text(TextIds.Linked)
            : login != null ? Desk.Words.Text(TextIds.Kept, ("day", LinkWords.Day(login.KeptUntilMs ?? 0)))
            : !Has(provider) ? Desk.Words.Text(TextIds.NotHere, ("login", NameOf(provider)))
            : links.Providers.First(p => p.Provider == provider).IsOpen ? Desk.Words.Text(TextIds.NotLinked) : Desk.Words.Text(TextIds.NotOpen);

        /// <summary>Null: there is nothing to do with it.</summary>
        private (string Text, bool IsOff)? ButtonOf(LinksInfo links, LoginProvider provider, LinkedLogin? login)
        {
            if (login is { IsLinked: true }) return (Desk.Words.Text(TextIds.TakeOff), login.KeptUntilMs == null || Proof(links, provider) == null);
            // Beside a linked one of the same maker the kept one only runs out.
            if (login != null && links.Logins.Any(l => l.IsLinked && l.Provider == provider)) return null;
            var isOff = links.LinkRefused != null || !Has(provider) || !links.Providers.Any(p => p.Provider == provider && p.IsOpen);
            return (Desk.Words.Text(login != null ? TextIds.LinkAgain : SignInWith(provider)), isOff);
        }

        /// <summary>With which linked login the player can show here that they are the owner. The one that it is about comes first.</summary>
        private static LoginProvider? Proof(LinksInfo links, LoginProvider first) =>
            links.Logins.Where(l => l.IsLinked && Has(l.Provider)).OrderBy(l => l.Provider != first).Select(l => (LoginProvider?)l.Provider).FirstOrDefault();

        /// <summary>
        /// The first login needs one sign-in. Any further one needs a proof of the owner before it: the kept login while one is kept, else a linked one
        /// (ILinkingService.Link). A login that is kept comes back without that.
        /// </summary>
        private void Link(LinksInfo links, LoginProvider provider, LinkedLogin? kept)
        {
            if (links.LinkRefused is { } code)
            {
                Desk.Say(code);
                return;
            }
            if (!Has(provider) || !links.Providers.Any(p => p.Provider == provider && p.IsOpen))
            {
                Tell(Has(provider) ? TextIds.NotOpen : TextIds.NotHere, ("login", NameOf(provider)));
                return;
            }
            var others = links.Logins.Where(l => !l.IsLinked).ToArray();
            // Null while the only one that is kept cannot be proven by anybody any more: then it does not count.
            var isKept = links.LinkWaitsUntilMs != null;
            if (kept != null || !isKept && !links.Logins.Any(l => l.IsLinked))
            {
                Ask(provider, answer => Send(provider, answer.Proof!, null));
                return;
            }
            if (isKept && others.Length > 1)
            {
                Tell(TextIds.Waits, ("day", LinkWords.Day(links.LinkWaitsUntilMs!.Value)));
                return;
            }
            var needs = isKept ? others[0].Provider : links.Logins.First(l => l.IsLinked).Provider;
            if (!Has(needs))
            {
                Tell(TextIds.NoProof, ("login", NameOf(needs)));
                return;
            }
            Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.TwoStepsTitle), Desk.Words.Text(TextIds.TwoSteps, ("first", NameOf(needs)), ("then", NameOf(provider))), Desk.Words.Text(TextIds.Later), Desk.Words.Text(TextIds.Go),
                () => Ask(needs, first => Ask(provider, then => Send(provider, then.Proof!, first.Proof)))));
        }

        private void Send(LoginProvider provider, LoginProof login, LoginProof? confirm) =>
            _ = Desk.ChangeAsync(new LinkRequest { RequestId = Guid.NewGuid(), Login = login, Confirm = confirm, PhoneSays = Desk.Server.PhoneBand?.Invoke() }, (s, r) => s.Service<ILinkingService>().Link(r), Take, refusal =>
            {
                if (ServerFaults.CodeOf(refusal) != LinkingErrorCodes.LoginTaken || !Stands) return LookAgain(refusal);
                Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.TakenTitle), Desk.Words.Text(TextIds.Taken, ("login", NameOf(provider))), Desk.Words.Text(TextIds.Later), Desk.Words.Text(TextIds.Go), () => Ask(provider, Look)));
                return true;
            });

        /// <summary>Both accounts, after one more sign-in: the number of the first one is used up.</summary>
        private void Look(LoginAnswer answer)
        {
            var request = new ChoiceLookRequest { RequestId = Guid.NewGuid(), Login = answer.Proof!, PhoneSays = Desk.Server.PhoneBand?.Invoke() };
            _ = Desk.ChangeAsync(request, (s, r) => s.Service<IAccountChoiceService>().Look(r), reply =>
            {
                if (!Stands) return;
                if (reply.Opens == LoginOpens.OtherAccount && reply.Mine != null && reply.Other != null) Desk.Go(new TwoAccountsPage(reply, request.PhoneSays, _watch));
                else if (reply.Opens == LoginOpens.Nothing) Tell(TextIds.Nothing);
                else if (reply.Opens == LoginOpens.ThisAccount) Tell(TextIds.This);
                else Tell(TextIds.Ends + "failed");
                Desk.Load(this);
            }, LookAgain);
        }

        private void TakeOff(LinksInfo links, LinkedLogin login)
        {
            if (login.KeptUntilMs == null || !(Proof(links, login.Provider) is { } proof))
            {
                Tell(login.KeptUntilMs == null ? TextIds.TakeOffNow : TextIds.NoProof, ("login", NameOf(login.Provider)));
                return;
            }
            var text = Desk.Words.Text(TextIds.TakeOffAsk, ("login", NameOf(login.Provider)), ("day", LinkWords.Day(login.KeptUntilMs.Value)), ("proof", NameOf(proof)));
            Desk.Open(new SurePopUp(NameOf(login.Provider), text, Desk.Words.Text(TextIds.TakeOff), () => Ask(proof, answer =>
                _ = Desk.ChangeAsync(new UnlinkRequest { RequestId = Guid.NewGuid(), Provider = login.Provider, LoginId = login.Id, Confirm = answer.Proof! }, (s, r) => s.Service<ILinkingService>().Unlink(r), Take, LookAgain))));
        }

        private void GoBack(PhoneKey key)
        {
            if (Desk.Server.IsAgeWaiting)
            {
                // The answer about the age belongs to the account of now, and the server has not got it yet.
                Tell(TextIds.AsideAge);
                return;
            }
            Desk.Open(new SurePopUp(Desk.Words.Text(TextIds.AsideGo), Desk.Words.Text(TextIds.AsideAsk, ("name", Called(key))), Desk.Words.Text(TextIds.AsideYes), () =>
            {
                // From here on everything begins anew with the other account: StartFlow.
                if (_watch.Phone?.GoBack(key.Player, Desk.Server.Player, Desk.Player.Name.Tag, Desk.Player.Name.Name, Desk.Now.ToUnixTimeMilliseconds()) != true) Tell(TextIds.PhoneLocked);
            }));
        }
    }
}
