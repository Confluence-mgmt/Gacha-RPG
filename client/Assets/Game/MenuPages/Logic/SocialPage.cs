using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Grpc.Core;

namespace Game.MenuPages
{
    /// <summary>
    /// What friends and guild have in common. When the server says that they are not for this account now, the page says that and shows
    /// no lists, and nobody asks again by himself. The question of the month of birth is asked here when it is still open.
    /// </summary>
    public abstract class SocialPage : MenuPage
    {
        private protected const string Tab = "Lists/";
        private string? _why;
        private bool _ageOpen;

        private long _next = long.MaxValue;

        /// <summary>Which door of the server it is.</summary>
        private protected abstract PrivacyDoor Door { get; }

        private protected bool Closed => _why != null;

        /// <summary>The lists. A refusal about the own account may come out of it.</summary>
        private protected abstract Task LoadListsAsync();

        private protected abstract IEnumerable<Element> Lists();

        private protected abstract void ListTapped(string id);

        public sealed override IEnumerable<Element> Parts()
        {
            if (_why == null) return Main == null ? Lists() : Lists().Append(EndOfList());
            var words = Desk.Words;
            var parts = new List<Element> { Make.Part("Closed", "empty-state", "list", 60, 563, 960, 560, e => (e.Icon, e.Text, e.Text2) = (_ageOpen ? "book" : "lock", words.Text(_ageOpen ? TextIds.AgeOpen : TextIds.NotNow), _why)) };
            if (_ageOpen) parts.Add(Make.Part("Age", "main-button", "list", 188, 1150, 704, 150, e => e.Text = words.Text(TextIds.AgeAnswer)));
            return parts;
        }

        /// <summary>For a list on a page with a main button. The frame lets every list run on under its foot, and there that button would cut the middle of the rows.</summary>
        internal static Element EndOfList() => Make.Room("Above", "bottom", 1892 - 8);

        public sealed override async Task LoadAsync()
        {
            var privacy = await Desk.Server.Service<IPrivacyService>().GetPrivacy();
            (_ageOpen, _why) = (false, null);
            if (!privacy.AgeAnswered && privacy.AgeRefused == null) (_ageOpen, _why) = (true, Desk.Words.Text(TextIds.AgeOpenAbout));
            else if (privacy.Doors.FirstOrDefault(d => d.Door == Door) is { IsOpen: false } door) _why = Desk.Words.Text(TextIds.Door + door.Why.ToString().ToLowerInvariant());
            else
                try { await LoadListsAsync(); }
                catch (RpcException e) when (Said.AboutMe(e) is { } code) { _why = Said.Why(Desk.Words, code); }
            Show();
        }

        public sealed override void Tapped(string id)
        {
            if (id == "Age") Desk.Open(new AgePopUp(_ => Desk.Load(this)));
            else if (_why == null) ListTapped(id);
        }

        /// <summary>Something in the lists ends at one of these moments. Then they are asked for again, once.</summary>
        private protected void EndAt(IEnumerable<long> ends)
        {
            var now = Desk.Now.ToUnixTimeMilliseconds();
            _next = ends.Where(e => e > now).DefaultIfEmpty(long.MaxValue).Min();
        }

        public override void Tick(float milliseconds)
        {
            if (_next == long.MaxValue || Desk.Now.ToUnixTimeMilliseconds() < _next) return;
            _next = long.MaxValue;
            Desk.Load(this);
        }

        /// <summary>One change. Whatever the answer is, the lists are asked for again: another phone may have been faster.</summary>
        private protected void Do<TRequest, TReply>(TRequest request, Func<Game.Net.GameConnection, TRequest, MagicOnion.UnaryResult<TReply>> call, Action<TReply>? done = null) where TRequest : IChangeRequest =>
            _ = Desk.ChangeAsync(request, call, reply =>
            {
                done?.Invoke(reply);
                Desk.Load(this);
            }, _ =>
            {
                Desk.Load(this);
                return false;
            });

        private protected IEnumerable<Element> Tabs((string Id, string? Mark)[] tabs, string chosen, float y = 564)
        {
            var step = 1024f / tabs.Length;
            for (var i = 0; i < tabs.Length; i++)
            {
                var (id, mark) = tabs[i];
                yield return Make.Part(Tab + id, "tab", "top", 36 + step * i, y, step - 16, 124, e =>
                {
                    (e.Text, e.Mark) = (Desk.Words.Text(TextIds.Lists + id), mark);
                    if (id == chosen) e.State = State.Selected;
                });
            }
        }

        private protected IEnumerable<Element> Coming(float y)
        {
            for (var i = 0; i < 4; i++) yield return Make.Part("Coming " + i, "list-row", "list", 60, y + 166 * i, 960, 150, e => (e.Text, e.State) = ("", State.Loading));
        }

        /// <summary>Under a few rows, while no room can be joined yet: how there get to be more (T-280). Nothing where a banner leads on, or where the page is full without it.</summary>
        private protected IEnumerable<Element> More(float y, string icon, string word)
        {
            var free = MenuFrame.Under(Desk, this, y);
            if (LeadsTo is { } to && MenuFrame.LeadPlace(Desk, to) != null || free < 300) yield break;
            // The fewer rows, the higher: about a sixth of the glass stays free under it.
            var high = Math.Max(170, Math.Min(340, (free - Desk.GlassHigh / 6) / MostStretch - 20));
            yield return Make.Part("More", "panel", "list", 60, y + 20, 960, high);
            yield return Make.Part("More/Sign", "art", "list", 96, y + 20 + (high - 110) / 2, 110, 110, e => (e.Art, e.Tint) = ("icon_" + icon, "faded"));
            yield return Make.Text("More/Words", "list", 236, y + 20 + (high - 104) / 2, 750, 104, Desk.Words.Text(word), "body", "left", true);
        }

        /// <summary>Where a banner leads on, one line says it. Without one it is a panel, or the page would end in nothing (T-280).</summary>
        private protected Element Nobody(float y, string word) => LeadsTo is { } to && MenuFrame.LeadPlace(Desk, to) != null
            ? Make.Text("None", "list", 80, y + 60, 920, 110, Desk.Words.Text(word), "body", "center", true)
            : Make.Part("None", "empty-state", "list", 140, y + 50, 800, 430, e => (e.Icon, e.Text, e.Text2) = ("friend", Desk.Words.Text(TextIds.NobodyYet), Desk.Words.Text(word)));

        internal static string? Many(int count) => count > 99 ? "99+" : count > 0 ? Written.Number(count) : null;
    }
}
