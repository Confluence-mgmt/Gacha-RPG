using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.MenuPages;
using Game.Net;
using Game.UiKit;
using Grpc.Core;

namespace Game.MoveAccount
{
    /// <summary>
    /// One login, two accounts: both side by side. Neither is marked and both buttons look the same, for the wrong tap costs the player a fright. Back and "Stay
    /// here" change nothing. Going on asks once more, with what stays behind.
    /// </summary>
    public sealed class TwoAccountsPage : MenuPage
    {
        private const float Wide = 470;
        private const int Faces = 3;

        private readonly ChoiceReply _choice;
        private readonly PlayerAgeBand? _says;
        private readonly LinkWatch _watch;

        /// <param name="choice">One that opens another account, with both cards.</param>
        /// <param name="says">The age band that went out with the look: the same one goes along with the choice.</param>
        public TwoAccountsPage(ChoiceReply choice, PlayerAgeBand? says, LinkWatch watch) => (_choice, _says, _watch) = (choice, says, watch);

        private AccountCard Mine => _choice.Mine!;
        private AccountCard Other => _choice.Other!;

        public override string? Title => Desk.Words.Text(TextIds.Two);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("About", "panel", "list", 60, 553, 960, 190, e => e.Text2 = words.Text(TextIds.TwoAbout));
            var (mine, other) = (Lines(Mine), Lines(Other));
            var high = 430 + 66f * Math.Max(mine.Count, other.Count);
            foreach (var (side, x, title, card, lines, button) in new[] { ("Mine", 60f, TextIds.Mine, Mine, mine, TextIds.Stay), ("Other", 550f, TextIds.Other, Other, other, TextIds.GoOn) })
            {
                const float top = 763;
                yield return Make.Part(side, "panel", "list", x, top, Wide, high, e => e.Text = words.Text(title));
                var name = PlayerNames.Short(words, card.Name, card.Tag);
                yield return Make.Text(side + "/Name", "list", x + 20, top + 110, Wide - 40, 60, name, PlayerNames.Role(Desk.Look, name, Wide - 40, "numberBig", "number", "label", "small"), "center");
                yield return Make.Text(side + "/Rank", "list", x + 20, top + 176, Wide - 40, 50, PlayerNames.Line(words, words.Text(TextIds.Rank, ("rank", card.Rank)), card.Name, card.Tag), "body", "center");
                var faces = Math.Min(Faces, card.Units.Length);
                for (var i = 0; i < faces; i++)
                {
                    var unit = card.Units[i];
                    yield return Make.Part(side + "/Unit/" + i, "unit-card", "list", x + 25 + 143 * i + 71.5f * (Faces - faces), top + 250, 134, 134, e =>
                        (e.Means, e.Art, e.Icon) = (unit.Unit, Things.Face(unit.Unit), Things.ElementOf(Desk.Config, unit.Unit)));
                }
                for (var i = 0; i < lines.Count; i++) yield return Make.Text(side + "/Line/" + i, "list", x + 20, top + 405 + 66 * i, Wide - 40, 60, lines[i], "body", "center");
                yield return Make.Part(side + "/Do", "second-button", "list", x, top + high + 20, Wide, 150, e => e.Text = words.Text(button));
            }
        }

        public override void Tapped(string id)
        {
            if (Desk.Busy) return;
            if (id == "Mine/Do") Desk.Back();
            else if (id == "Other/Do") Desk.Open(new SurePopUp(Desk.Words.Text(TextIds.Sure), string.Join("\n\n", Before()), Desk.Words.Text(TextIds.SureYes), Go, 460));
        }

        private List<string> Lines(AccountCard card)
        {
            var words = Desk.Words;
            var lines = new List<string> { words.Text(TextIds.Bought, ("count", Written.Number(card.CrystalsPaid))), words.Text(TextIds.Free, ("count", Written.Number(card.CrystalsFree))) };
            if (card.CrystalsOwed > 0) lines.Add(words.Text(TextIds.Owed, ("owed", Written.Number(card.CrystalsOwed))));
            if (card.CardDays > 0) lines.Add(words.Text(TextIds.CardDays, ("days", card.CardDays)));
            if (card.Ticket) lines.Add(words.Text(TextIds.Ticket));
            if (card.OpenPayments > 0) lines.Add(words.Text(TextIds.OpenPayments, ("count", card.OpenPayments)));
            if (card.LastPlayedMs is { } played) lines.Add(words.Text(TextIds.Played, ("day", LinkWords.Day(played))));
            if (card.DeletedAtMs is { } gone) lines.Add(words.Text(TextIds.Deleted, ("day", LinkWords.Day(gone))));
            return lines;
        }

        /// <summary>What the player has to know before the last yes. What they paid for comes first.</summary>
        private IEnumerable<string> Before()
        {
            var words = Desk.Words;
            if (Mine.HasBought)
            {
                yield return words.Text(TextIds.SureBought, ("paid", Written.Number(Mine.CrystalsPaid)));
                if (Mine.CardDays > 0) yield return words.Text(TextIds.SureDays, ("days", Mine.CardDays));
                if (Mine.Ticket) yield return words.Text(TextIds.SureTicket);
                if (Mine.OpenPayments > 0) yield return words.Text(TextIds.SurePayments, ("count", Mine.OpenPayments));
            }
            yield return words.Text(TextIds.SureAside);
            if (Mine.Linked.Length == 0) yield return LinkWords.KeptUntil(_watch.Links) is { } ends ? words.Text(TextIds.SureKept, ("day", LinkWords.Day(ends))) : words.Text(TextIds.SureOnly);
            if (_choice.MakesOtherYounger) yield return words.Text(TextIds.SureYounger);
        }

        /// <summary>
        /// The new key lies on the phone before the server hears of it, together with all that this one request needs. So whatever ends here, the next start
        /// asks the same again, and the key of now stays in use until the other account is really open (StartFlow).
        /// </summary>
        private void Go()
        {
            if (_watch.Phone is { } full && full.Aside.Count >= DeviceAccount.MostAside)
            {
                Tell(TextIds.AsideFull);
                return;
            }
            if (!(_watch.Phone is { } phone) || !(phone.NextForSwitch(Desk.Server.Player, _choice.ChoiceId, _says, Mine.Tag, Mine.Name) is { } next))
            {
                Tell(TextIds.PhoneLocked);
                return;
            }
            _ = Desk.ChangeAsync(next.Request(), (s, r) => s.Service<IAccountChoiceService>().GoOn(r), reply =>
            {
                if (!phone.Arrive(reply.PlayerId, Desk.Now.ToUnixTimeMilliseconds()) && Stands) Tell(TextIds.PhoneLocked);
            }, refusal =>
            {
                if (ServerFaults.CodeOf(refusal) != ErrorCodes.Internal) phone.DropNext();
                if (Stands) Desk.Back(); // what was shown does not hold any more. The words of the refusal come on top
                return false;
            });
        }

        private void Tell(string text) => Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Two), Desk.Words.Text(text), Desk.Words.Text(Menu.TextIds.Close)));
    }
}
