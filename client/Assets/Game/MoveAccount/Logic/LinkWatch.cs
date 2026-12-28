using System;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Grpc.Core;

namespace Game.MoveAccount
{
    /// <summary>
    /// Asks after each start what is linked, so that the menu knows whether it has the page, and says on Home what the player must not miss: that something
    /// happened to the logins, and once, after some days, that the account is only on this phone. It asks quietly: without an answer nothing is said.
    /// </summary>
    public sealed class LinkWatch
    {
        /// <summary>After an answer, and without one.</summary>
        public const float Again = 600_000, Soon = 60_000;

        private readonly Func<DeviceAccount?> _phone;
        private readonly PlayDays _days;
        private Guid _player;
        private float _wait;
        private bool _asks;
        private long _said;

        public LinkWatch(Func<DeviceAccount?> phone, PlayDays days) => (_phone, _days) = (phone, days);

        /// <summary>Null: not known yet for this player.</summary>
        public LinksInfo? Links { get; private set; }

        public DeviceAccount? Phone => _phone();

        /// <summary>
        /// Is there a page at all? Not under 13, and not where nothing can be linked (the server says which). Whoever has something to see or to get back
        /// there all the same finds it: a login that opens the account, or an account that was set aside.
        /// </summary>
        public bool IsThere => Phone?.Aside.Count > 0
            || Links is { } links && (links.Logins.Length > 0 || links.Providers.Length > 0 && links.LinkRefused != PrivacyErrorCodes.NotForThisAccount && links.LinkRefused != PrivacyErrorCodes.Closed);

        /// <summary>The red sign on the button.</summary>
        public string? Mark => IsThere && Links?.News.Length > 0 ? "!" : null;

        /// <summary>Each newer answer, whoever asked.</summary>
        public void Take(Guid player, LinksInfo links) => (_player, Links, _wait) = (player, links, Again);

        /// <summary>Another account comes. Nothing of the one before may show.</summary>
        public void Forget()
        {
            (Links, _player, _wait, _said) = (null, Guid.Empty, 0, 0);
            _days.Forget();
        }

        /// <summary>With every picture while the menus are there.</summary>
        public void Tick(float milliseconds, MenuDesk desk)
        {
            var player = desk.Server.Player;
            if (desk.Server.IsSignedOut || player == Guid.Empty || !desk.Player.Loaded) return;
            if (_player != player)
            {
                Forget();
                _player = player;
            }
            _wait -= milliseconds;
            if (_wait <= 0 && !_asks) _ = AskAsync(desk, player);
            if (Links == null || desk.PopUp != null || desk.Busy || desk.Way.Place != MenuFrame.Home) return;
            _days.Here(desk.Now.ToUnixTimeMilliseconds());
            if (IsThere) Say(desk, Links);
        }

        private void Say(MenuDesk desk, LinksInfo links)
        {
            var words = desk.Words;
            void Open(string title, string text) => desk.Open(new MessagePopUp(words.Text(title), text, words.Text(TextIds.Later), words.Text(TextIds.NewsLook), () => desk.Go(MoveAccountPage.Place)));
            if (links.News.Length > 0 && links.News.Max(n => n.Id) is var newest && newest > _said)
            {
                _said = newest; // once in each run of the app. It stays on the page until the player has read it there
                Open(TextIds.News, LinkWords.Of(words, links.News.Last(), links));
                return;
            }
            // Whoever set an account aside here knows about it. Without a window there is nothing that the player could do.
            if (!links.OnlyThisPhone || LinkWords.KeptUntil(links) != null || links.LinkRefused != null || Phone?.Aside.Count > 0 || !links.Providers.Any(p => p.IsOpen && LoginWindows.Now.Has(p.Provider)) || !_days.IsTime) return;
            _days.Told();
            Open(TextIds.RemindTitle, words.Text(TextIds.Remind));
        }

        private async Task AskAsync(MenuDesk desk, Guid player)
        {
            (_asks, _wait) = (true, Soon);
            try
            {
                var links = await desk.Server.Service<ILinkingService>().GetLinks();
                if (desk.Server.Player != player) return;
                var before = (IsThere, Mark);
                Take(player, links);
                // The menu may stand there already, without the button.
                if (before != (IsThere, Mark) && desk.Way.Place == "Menu" && desk.Page is { } page) desk.Load(page);
            }
            catch (RpcException) { } // it asks again
            finally { _asks = false; }
        }
    }
}
