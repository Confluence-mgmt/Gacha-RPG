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
        private readonly Func<string, bool>? _line;

        /// <param name="entry">Where NamePlace asks for one, else empty.</param>
        /// <param name="name">As the server sent it.</param>
        /// <param name="again">Loads the list anew: the server does not find this name there any more. Null: the page hears of it by itself.</param>
        /// <param name="line">For a page over which no window may open at this moment: it takes the short word itself. False: it can open. Null: it always can.</param>
        public NameReport(MenuDesk desk, NamePlace from, Guid entry, string name, int tag, Action? again = null, Func<string, bool>? line = null) =>
            (_desk, _from, _entry, _name, _tag, _again, _line) = (desk, from, entry, name, tag, again, line);

        /// <summary>False: this player has no name, so there is no button. "Player" and the number are ours.</summary>
        public bool CanBe => _name != "";

        /// <summary>One more choice for a window about this player, or none.</summary>
        internal IEnumerable<(string Id, string Word, string Part, Action Go)> Choice()
        {
            if (CanBe) yield return (Button, _desk.Words.Text(TextIds.ReportPlayer), "second-button", Ask);
        }

        /// <summary>The window for a place that has none of its own: the name large, a line about the player, and the button.</summary>
        /// <param name="before">What else can be done there. It stands above the button.</param>
        public void Open(string line, params (string Id, string Word, string Part, Action Go)[] before) =>
            _desk.Open(new ChoicesPopUp(PlayerNames.Full(_desk.Words, _name, _tag), line, before.Concat(Choice()).ToArray()) { OfAPlayer = true });

        /// <summary>The question. Its yes sends the report.</summary>
        public void Ask()
        {
            var words = _desk.Words;
            _desk.Open(new SurePopUp(words.Text(TextIds.ReportTitle), words.Text(TextIds.ReportPlayerAsk, ("player", PlayerNames.Full(words, _name, _tag))), words.Text(TextIds.ReportYes), Send) { OfAReport = true });
        }

        private void Send()
        {
            var request = new ReportNameRequest { RequestId = Guid.NewGuid(), From = _from, EntryId = _entry, Tag = _tag, Name = _name };
            _ = _desk.ChangeAsync(request, (s, r) => s.Service<INameReportService>().ReportName(r), _ => Tell(TextIds.ReportThanks, TextIds.ReportThanksAbout, TextIds.ReportThanksAbout), refusal =>
            {
                if (ServerFaults.CodeOf(refusal) != ErrorCodes.NotFound) return false; // the desk says why, as everywhere
                Tell(Menu.TextIds.RefusedTitle, TextIds.ReportGone, Menu.TextIds.RefusedTitle);
                _again?.Invoke();
                return true;
            });
        }

        private void Tell(string title, string text, string brief)
        {
            var words = _desk.Words;
            if (_line?.Invoke(words.Text(brief)) != true) _desk.Open(new MessagePopUp(words.Text(title), words.Text(text), words.Text(Menu.TextIds.Close)) { OfAReport = true });
        }
    }
}
