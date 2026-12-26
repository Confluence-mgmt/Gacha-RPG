using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.UiKit;
using Grpc.Core;

namespace Game.MenuPages
{
    /// <summary>
    /// Everything that is lost and everything that stays, before the player says yes. There are two ways out of the game, each with its
    /// own button and its own question. What was shown here goes along, and when it is no longer true the server refuses and it is shown anew.
    /// </summary>
    public sealed class DeletionPage : MenuPage
    {
        private DeletionWarningInfo? _wait, _now;
        private Guid _player;

        public override string? Title => Desk.Words.Text(TextIds.Delete);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            if (!(_wait is { } wait) || !(_now is { } now))
            {
                for (var i = 0; i < 3; i++) yield return Make.Part("Coming " + i, "panel", "list", 60, 563 + 400 * i, 960, 380, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            var lost = new List<string>
            {
                words.Text(TextIds.LostAll),
                words.Text(TextIds.LostCrystals, ("paid", Written.Number(now.PaidCrystals)), ("free", Written.Number(now.FreeCrystals))),
                words.Text(TextIds.LostFriends),
            };
            if (now.CardDays > 0) lost.Add(words.Text(TextIds.LostCard, ("days", now.CardDays)));
            if (now.LeadsGuild) lost.Add(words.Text(TextIds.LostGuild));
            if (now.OpenPayments > 0) lost.Add(words.Text(TextIds.OpenPayments, ("count", now.OpenPayments)));
            var y = 563f;
            foreach (var (id, title, lines, high) in new[] { ("Lost", TextIds.Lost, lost, 180f), ("Stays", TextIds.Stays, new List<string> { words.Text(TextIds.StaysHistory), words.Text(TextIds.StaysAge) }, 270f) })
            {
                yield return Make.Part(id, "panel", "list", 60, y, 960, 110 + high * lines.Count, e => e.Text = words.Text(title));
                for (var i = 0; i < lines.Count; i++) yield return Make.Text(id + "/" + i, "list", 92, y + 104 + high * i, 896, high - 10, lines[i], "body", "left", true);
                y += 130 + high * lines.Count;
            }
            var refused = now.Refused ?? wait.Refused;
            if (refused != null) yield return Make.Text("Why", "list", 80, y, 920, 100, Said.Why(words, refused), "low", "center", true);
            if (refused != null) y += 110;
            yield return Make.Part("Wait", "danger-button", "list", 128, y, 824, 150, e =>
            {
                (e.Text, e.Text2) = (words.Text(TextIds.DeleteWait), words.Text(TextIds.DeleteWaitLine, ("days", Days(wait))));
                if (wait.Refused != null) e.State = State.Disabled;
            });
            yield return Make.Part("Now", "danger-button", "list", 128, y + 230, 824, 150, e =>
            {
                (e.Text, e.Text2) = (words.Text(TextIds.DeleteNow), words.Text(TextIds.DeleteNowLine));
                if (now.Refused != null) e.State = State.Disabled;
            });
        }

        public override async Task LoadAsync()
        {
            var server = Desk.Server.Service<IPrivacyService>();
            try { _player = (await Desk.Server.Service<IPlayerService>().GetState()).PlayerId; }
            catch (RpcException) when (Desk.Server.IsSignedOut)
            {
                // The answer to the deletion was lost, and this call found no session any more: see GameConnection.
                Desk.Open(new GonePopUp(_player));
                return;
            }
            var wait = await server.GetDeletionWarning(new GetDeletionWarningRequest { Choice = DeletionChoice.AfterWait });
            (_now, _wait) = (await server.GetDeletionWarning(new GetDeletionWarningRequest { Choice = DeletionChoice.Now }), wait);
            Show();
        }

        public override void Tapped(string id)
        {
            if (id != "Wait" && id != "Now" || !(_wait is { } wait) || !(_now is { } now)) return;
            var words = Desk.Words;
            var seen = id == "Now" ? now : wait;
            Desk.Open(new SurePopUp(words.Text(TextIds.Delete), id == "Now" ? words.Text(TextIds.SureNow) : words.Text(TextIds.SureWait, ("days", Days(wait))),
                words.Text(id == "Now" ? TextIds.SureNowYes : TextIds.SureWaitYes), () => Delete(seen)));
        }

        private void Delete(DeletionWarningInfo seen) =>
            _ = Desk.ChangeAsync(new DeleteAccountRequest { RequestId = Guid.NewGuid(), Choice = seen.Choice, Seen = seen }, (s, r) => s.Service<IPrivacyService>().DeleteAccount(r), deletion =>
            {
                if (deletion.IsDone) Desk.Open(new GonePopUp(_player));
                else Desk.Back(); // the page before says how long there is still a way back
            }, Refused);

        /// <summary>
        /// Without an answer the same request is sent again. When the first one had done it, there is no session any more; the
        /// connection knows by that, and logs nobody in. Else the server says what is no longer true, and it is shown anew.
        /// </summary>
        private bool Refused(RpcException refusal)
        {
            if (Desk.Server.IsSignedOut)
            {
                Desk.Open(new GonePopUp(_player));
                return true;
            }
            if (PrivacyRefused.Of(refusal)?.Warning is { } warning)
            {
                if (warning.Choice == DeletionChoice.Now) _now = warning;
                else _wait = warning;
                Show();
            }
            return false;
        }

        private static int Days(DeletionWarningInfo wait) => (int)Math.Max(1, Math.Round(wait.WaitMs / 86_400_000.0));
    }

    /// <summary>
    /// Everything is gone. While this stands GameConnection is signed out: whoever asks the server for something, the page below, the
    /// app coming back to the front or Here, sends nothing and logs nobody in. Only the button begins a new game, on the same phone.
    /// </summary>
    public sealed class GonePopUp : MenuPopUp
    {
        /// <summary>Holds the secret of this phone. Set in MenuPagesFeature, by a test in the test.</summary>
        public static Func<DeviceAccount>? Phone { get; set; }

        private readonly Guid _old;
        private bool _begins;

        /// <param name="old">Whose account it was.</param>
        public GonePopUp(Guid old) => _old = old;

        public override bool HasClose => false;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Box", "pop-up", "middle", 60, 740, 960, 780, e => (e.Text, e.Text2) = (words.Text(TextIds.Gone), words.Text(TextIds.GoneAbout)));
            yield return Make.Part("NewGame", "main-button", "middle", 330, 1350, 420, 130, e => (e.Text, e.State) = (words.Text(TextIds.NewGame), _begins ? State.Loading : State.Normal));
        }

        public override void Tapped(string id)
        {
            if (id != "NewGame" || _begins) return;
            _begins = true;
            Show();
            BeginAsync();
        }

        /// <summary>
        /// The menus begin again from Home, with nothing of the old player: that is what another name in SignIn does. The same name
        /// can come back too: then the deletion had never arrived, and that has to be said.
        /// </summary>
        private async void BeginAsync()
        {
            var words = Desk.Words;
            string? why = null;
            try
            {
                var phone = (Phone ?? throw new InvalidOperationException("nobody said where the secret is"))();
                // The old account is gone, and the player has just asked for a new one: a lost secret stops nobody here.
                var secret = phone.StartAnew();
                if (secret.State == SecretState.Found)
                {
                    // Not a second time when only what follows had no answer.
                    if (Desk.Server.IsSignedOut) phone.Remember((await Desk.Server.SignInAnewAsync(secret.Secret!)).PlayerId);
                    var state = await Desk.Server.Service<IPlayerService>().GetState();
                    var clock = new ServerClock(state.ServerTimeMs);
                    Desk.Close(this);
                    if (state.PlayerId == _old)
                    {
                        Desk.Open(new MessagePopUp(words.Text(TextIds.StillThere), words.Text(TextIds.StillThereAbout), words.Text(Menu.TextIds.Close)));
                        Desk.Refresh();
                    }
                    SignIn.Enter(state.PlayerId, () => clock.Now);
                    return;
                }
                why = words.Text(TextIds.PhoneLocked);
            }
            catch (RpcException e) when (ServerFaults.Of(e) == ServerFault.NoAnswer) { why = words.Text(Menu.TextIds.OfflineBody); }
            catch (RpcException) { why = words.Text(Menu.TextIds.TroubleBody); }
            _begins = false;
            Show();
            Desk.Open(new MessagePopUp(words.Text(TextIds.NewGame), why, words.Text(Menu.TextIds.Close)));
        }
    }
}
