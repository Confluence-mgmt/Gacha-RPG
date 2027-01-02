using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.Home
{
    /// <summary>
    /// What waits in the mail, a page at a time as the server gives it. The reference has a second tab with what was taken before:
    /// our server keeps no such list, so its place stays free.
    /// </summary>
    public sealed class GiftsPopUp : MenuPopUp
    {
        private const string Row = "Gift/", ClaimOne = "Claim/";

        /// <summary>The oldest of the page before each page that was opened. The first one begins with the newest mail.</summary>
        private readonly List<long> _pages = new List<long> { 0 };

        /// <summary>How much lay on each of those before this one.</summary>
        private readonly List<int> _before = new List<int>();
        private GetMailReply? _mail;

        public override float MostStretch => 1; // a window ends where it ends, and higher rows would only tear a gift and its reason apart

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Panel", "panel", "tall", 28, 492, 1024, 1537);
            yield return Make.Part("Tab", "tab", "top", 50, 398, 298, 96, e => (e.Text, e.State) = (words.Text(TextIds.Gifts), State.Selected));
            var mail = _mail?.Mail;
            if (mail == null)
                for (var i = 0; i < 3; i++) yield return Make.Part("Coming " + i, "list-row", "list", 48, 512 + 196 * i, 984, 184, e => (e.Text, e.State) = ("", State.Loading));
            else if (mail.Length == 0) yield return Make.Text("None", "list", 80, 640, 920, 60, words.Text(TextIds.GiftsNone), "body", "center");
            else
            {
                var y = 512f;
                foreach (var m in mail)
                {
                    var known = m.Things.Length > 0;
                    yield return Make.Part(Row + m.Id, "list-row", "list", 48, y, 984, 184, e =>
                    {
                        (e.Form, e.Icon) = ("button", "mail");
                        if (known) Things.Show(Desk.Config, e, m.Things[0].Id);
                    });
                    // In two lines, and never under the button at the right.
                    var things = known ? Contents.Of(words, 2, m.Things.Select(t => (t.Id, t.Count)).ToArray()) : words.Text(TextIds.Gift);
                    var facts = m.Facts.Select(f => (f.Name, (object?)Written.Number(f.Count))).ToArray();
                    var why = Things.Words(words, TextIds.Gift + ".", m.Reason.Replace('.', '_').ToLowerInvariant(), facts) ?? words.Text(TextIds.Gift);
                    // One with numbers is news about the player's money: that is what has to be read, and the gift is only beside it.
                    if (facts.Length > 0) (things, why) = (why, things);
                    yield return Make.Text("Name/" + m.Id, "list", 246, y + 16, 540, 100, things, "body", "left", true);
                    yield return Make.Text("Reason/" + m.Id, "list", 246, y + 122, 540, 46, why, "quiet");
                    if (known) yield return Make.Part(ClaimOne + m.Id, "main-button", "list", 802, y + 30, 210, 124, e => (e.Means, e.Text) = (m.Id.ToString(), words.Text(TextIds.Claim)));
                    y += 196;
                }
            }
            // The strip: how many pages, which one, how much waits. Beside the page the ways to the next ones, when there are any.
            yield return Make.Part("Strip", "name-plate", "bottom", 50, 1759, 980, 120);
            yield return Make.Part("Close", "second-button", "bottom", 64, 1893, 270, 112, e => e.Text = words.Text(Menu.TextIds.Close)); // also while it loads
            if (mail == null) yield break;
            // The server says only that there are more. So it is a number with a plus until the last page is open: the one of the box may be old, and a wrong one is worse than none (T-279).
            string Known(int count) => Written.Number(count) + (_mail!.More ? "+" : "");
            yield return Make.Text("Pages", "bottom", 90, 1789, 230, 60, words.Text(TextIds.GiftsPages, ("pages", Known(_pages.Count + (_mail!.More ? 1 : 0)))), "label");
            yield return Make.Text("Page", "bottom", 440, 1789, 200, 60, words.Text(TextIds.GiftsPage, ("page", _pages.Count)), "label", "center");
            yield return Make.Text("Count", "bottom", 760, 1789, 230, 60, words.Text(TextIds.GiftsCount, ("count", Known(Seen))), "label", "right");
            if (_pages.Count > 1) yield return Make.Part("Newer", "icon-button", "bottom", 322, 1757, 124, 124, e => e.Icon = "before");
            if (_mail.More) yield return Make.Part("Older", "icon-button", "bottom", 634, 1757, 124, 124, e => e.Icon = "next");
            yield return Make.Part("All", "main-button", "bottom", 656, 1893, 360, 112, e =>
            {
                e.Text = words.Text(TextIds.ClaimAll);
                if (!mail.Any(m => m.Things.Length > 0)) (e.Tint, e.State) = ("off", State.Disabled);
            });
        }

        /// <summary>How much lies on the pages up to this one.</summary>
        private int Seen => _before.Sum() + (_mail?.Mail.Length ?? 0);

        public override async Task LoadAsync()
        {
            _mail = await Desk.Server.Service<IBoxService>().GetMail(new GetMailRequest { Before = _pages[_pages.Count - 1] });
            Desk.Player.MailSeen(Seen, _mail.More);
            Show();
        }

        public override void Tapped(string id)
        {
            if (Desk.Busy) return; // what does not fit into the box is said here
            if (id == "Close") Desk.Close(this);
            else if (id == "Older") Turn(() =>
            {
                _before.Add(_mail!.Mail.Length);
                _pages.Add(_mail.Mail[_mail.Mail.Length - 1].Id);
            });
            else if (id == "Newer") Turn(() =>
            {
                _before.RemoveAt(_before.Count - 1);
                _pages.RemoveAt(_pages.Count - 1);
            });
            else if (id == "All") Claim(_mail!.Mail.Where(m => m.Things.Length > 0).Take(ClaimMailRequest.Most).Select(m => m.Id).ToArray());
            else if (id.StartsWith(ClaimOne, StringComparison.Ordinal)) Claim(new[] { long.Parse(id.Substring(ClaimOne.Length)) });
        }

        private void Turn(Action where)
        {
            where();
            _mail = null;
            Show();
            Desk.Load(this);
        }

        private void Claim(long[] mail) => _ = Desk.ChangeAsync(new ClaimMailRequest { RequestId = Guid.NewGuid(), MailIds = mail }, (s, r) => s.Service<IBoxService>().ClaimMail(r), reply =>
        {
            var left = reply.Left.Select(l => l.MailId).ToHashSet();
            var taken = mail.Where(m => !left.Contains(m)).ToArray();
            Desk.Fly(reply.Received, taken.Select(m => Row + m).ToArray());
            // Before the store tells everybody: this pop-up is drawn again right then.
            if (_mail != null) _mail.Mail = _mail.Mail.Where(m => !taken.Contains(m.Id)).ToArray();
            Desk.Player.MailClaimed(taken.Length);
            Desk.Player.Take(reply.Received);
            if (reply.Left.Length > 0) Desk.Say(reply.Left[0].Why);
            if (_mail?.Mail.Length != 0) return;
            _pages.RemoveRange(1, _pages.Count - 1);
            _before.Clear();
            Desk.Load(this);
        });
    }
}
