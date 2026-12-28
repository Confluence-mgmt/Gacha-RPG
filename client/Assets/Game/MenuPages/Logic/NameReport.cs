using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Net;

namespace Game.MenuPages
{
    /// <summary>
    /// A bad name is reported: a button where the name stands large, one question, one thank you. Every page with names of others uses this.
    /// The server gets the name as it came from there, and not as PlayerNames writes it. Names of guilds have a way of their own (GuildPlacePage).
    /// </summary>
    public sealed class NameReport
    {
        /// <summary>The id of the button.</summary>
        public const string Button = "ReportName";

        private readonly MenuDesk _desk;
        private readonly NamePlace _from;
        private readonly Guid _entry;
        private readonly string _name;
        private readonly int _tag;
        private readonly Action? _again;

        /// <param name="entry">Where NamePlace asks for one, else empty.</param>
        /// <param name="name">As the server sent it.</param>
        /// <param name="again">Loads the list anew: the server does not find this name there any more. Null: the page hears of it by itself.</param>
        public NameReport(MenuDesk desk, NamePlace from, Guid entry, string name, int tag, Action? again = null) => (_desk, _from, _entry, _name, _tag, _again) = (desk, from, entry, name, tag, again);

        /// <summary>False: this player has no name, so there is no button. "Player" and the number are ours.</summary>
        public bool CanBe => _name != "";

        /// <summary>One more choice for a window about this player, or none.</summary>
        internal IEnumerable<(string Id, string Word, string Part, Action Go)> Choice()
        {
            if (CanBe) yield return (Button, _desk.Words.Text(TextIds.ReportPlayer), "second-button", Ask);
        }

        /// <summary>The window for a place that has none of its own: the name large, a line about the player, and the button.</summary>
        public void Open(string line) => _desk.Open(new ChoicesPopUp(PlayerNames.Full(_desk.Words, _name, _tag), line, Choice().ToArray()) { OfAPlayer = true });

        /// <summary>The question. Its yes sends the report.</summary>
        public void Ask()
        {
            var words = _desk.Words;
            _desk.Open(new SurePopUp(words.Text(TextIds.ReportTitle), words.Text(TextIds.ReportPlayerAsk, ("player", PlayerNames.Full(words, _name, _tag))), words.Text(TextIds.ReportYes), Send) { OfAReport = true });
        }

        private void Send()
        {
            var request = new ReportNameRequest { RequestId = Guid.NewGuid(), From = _from, EntryId = _entry, Tag = _tag, Name = _name };
            _ = _desk.ChangeAsync(request, (s, r) => s.Service<INameReportService>().ReportName(r), _ => Tell(TextIds.ReportThanks, TextIds.ReportThanksAbout), refusal =>
            {
                if (ServerFaults.CodeOf(refusal) != ErrorCodes.NotFound) return false; // the desk says why, as everywhere
                Tell(Menu.TextIds.RefusedTitle, TextIds.ReportGone);
                _again?.Invoke();
                return true;
            });
        }

        private void Tell(string title, string text) => _desk.Open(new MessagePopUp(_desk.Words.Text(title), _desk.Words.Text(text), _desk.Words.Text(Menu.TextIds.Close)));
    }
}
