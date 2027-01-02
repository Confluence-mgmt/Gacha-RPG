using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.MenuPages;
using Game.UiKit;
using Grpc.Core;

namespace Game.MoneyShop
{
    /// <summary>The ticket of the Starter Pack: one unit out of those that the server names. It is asked once more, because the ticket is gone then.</summary>
    public sealed class TicketPopUp : MenuPopUp
    {
        private const string Unit = "Unit/";
        private string? _chosen;

        private static string[] Units => MoneyBook.Now.Packs?.Ticket is { State: TicketState.Ready } ticket ? ticket.Units : Array.Empty<string>();

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var units = Units;
            var rows = (units.Length + 3) / 4;
            var note = PackWords.OfTheTicket(Desk, units) ?? "";
            var noteHigh = note.Length > 0 ? MoneyPages.Said.High(Desk, note, 840, "quiet") + 24 : 0;
            var high = 400 + 310f * rows + noteHigh;
            var top = 1140 - high / 2;
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, high, e => e.Text = words.Text(TextIds.TicketTitle));
            for (var i = 0; i < units.Length; i++)
            {
                var unit = units[i];
                yield return Make.Part(Unit + unit, "unit-card", "middle", 104 + 222 * (i % 4), top + 156 + 310 * (i / 4), 206, 290, e =>
                {
                    (e.Means, e.Form, e.Art, e.Icon, e.Text) = (unit, "medium", Things.Face(unit), Things.ElementOf(Desk.Config, unit), Things.Name(words, unit).Split(' ')[0]);
                    e.Count = e.Max = Desk.Config.Tables.UnitTable.TryFindById(unit, out var row) ? row.Stars : 5;
                    if (unit == _chosen) e.State = State.Selected;
                });
            }
            if (note.Length > 0)
                foreach (var part in PackPopUp.Notes(Desk, top + 156 + 310 * rows, note, "quiet")) yield return part;
            yield return Make.Text("Name", "middle", 110, top + high - 244, 860, 56, _chosen == null ? words.Text(TextIds.TicketAbout) : Things.Name(words, _chosen), "body", "center");
            yield return Make.Part("Close", "second-button", "middle", 110, top + high - 176, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Take", "main-button", "middle", 560, top + high - 176, 410, 130, e =>
            {
                e.Text = words.Text(TextIds.TicketTake);
                if (_chosen == null) e.Tint = "off";
            });
        }

        public override void Tapped(string id)
        {
            if (Desk.Busy) return;
            if (id == "Close") Desk.Close(this);
            else if (id.StartsWith(Unit, StringComparison.Ordinal))
            {
                _chosen = id.Substring(Unit.Length);
                Show();
            }
            else if (id == "Take" && _chosen is { } unit)
                Desk.Open(new SurePopUp(Desk.Words.Text(TextIds.TicketTitle), Sure(unit), Desk.Words.Text(TextIds.TicketTake), () => Take(unit)));
        }

        private string Sure(string unit) => MoneyBook.Now.Packs?.Ticket.AsTokens.FirstOrDefault(t => t.Unit == unit) is { } tokens
            ? PackWords.Tokens(Desk, TextIds.TicketTokens, tokens.Count, new[] { unit }) : Desk.Words.Text(TextIds.TicketSure, ("name", Things.Name(Desk.Words, unit)));

        private void Take(string unit) => _ = Desk.ChangeAsync(new UseTicketRequest { RequestId = Guid.NewGuid(), Unit = unit }, (s, r) => s.Service<IPacksService>().UseTicket(r), reply =>
        {
            MoneyBook.Now.Packs = reply.Now;
            if (Stands) Desk.Fly(reply.Received, Unit + unit);
            Desk.Close(this);
            Desk.Player.Take(reply.Received);
            if (reply.Received.Lines.Any(l => l.As == ReceivedAs.UnitInMail))
                Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.TicketTitle), Desk.Words.Text(TextIds.TicketMail, ("name", Things.Name(Desk.Words, unit))), Desk.Words.Text(Menu.TextIds.Close)));
        }, Refused);

        /// <summary>The frame says why.</summary>
        private bool Refused(RpcException refusal)
        {
            foreach (var entry in refusal.Trailers)
                if (entry.Key == PacksRefused.Trailer) MoneyBook.Now.Packs = MessagePack.MessagePackSerializer.Deserialize<PacksRefused>(entry.ValueBytes).Now;
            if (Units.Length == 0) Desk.Close(this);
            else Show();
            return false;
        }
    }
}
