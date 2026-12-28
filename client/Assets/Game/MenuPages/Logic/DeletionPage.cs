using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
        private bool _ticket;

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
            if (_ticket) lost.Add(words.Text(TextIds.LostTicket));
            if (now.LeadsGuild) lost.Add(words.Text(TextIds.LostGuild));
            if (now.OpenPayments > 0) lost.Add(words.Text(TextIds.OpenPayments, ("count", now.OpenPayments)));
            var stays = new List<string> { words.Text(TextIds.StaysHistory), words.Text(TextIds.StaysAge) };
            if (wait.Running.LiveLinks.Length > 0) stays.Add(words.Text(TextIds.StaysLink));
            var y = 563f;
            foreach (var (id, title, lines, high) in new[] { ("Lost", TextIds.Lost, lost, 180f), ("Stays", TextIds.Stays, stays, 270f) })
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
            var wait = await server.GetDeletionWarning(new GetDeletionWarningRequest { Choice = DeletionChoice.AfterWait });
            // The server's warning does not name it. Whoever wants to go is not held up when nobody can say it.
            try { _ticket = (await Desk.Server.Service<IPacksService>().GetPacks()).Ticket.State == TicketState.Ready; }
            catch (RpcException) { _ticket = false; }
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
                if (deletion.IsDone || !Stands) return;
                if (deletion.LiveLinks.Length > 0 && MenuPlaces.Find(MenuPagesPlaces.EndLinks) != null)
                {
                    // One more step, and Back leads to the page before this one.
                    Desk.Way.Pop();
                    Desk.Go(MenuPagesPlaces.EndLinks, deletion);
                }
                else Desk.Back(); // the page before says how long there is still a way back. Done: the start screen comes in front of everything (StartFlow)
            }, Refused);

        /// <summary>
        /// Without an answer the same request is sent again. When the first one had done it, there is no session any more; the
        /// connection knows by that, and logs nobody in. Else the server says what is no longer true, and it is shown anew.
        /// </summary>
        private bool Refused(RpcException refusal)
        {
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
}
