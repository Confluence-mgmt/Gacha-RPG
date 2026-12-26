using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.MenuPages
{
    /// <summary>What each day of playing brings, side by side for as many rows as the server has. One claim gives the next day of each.</summary>
    public sealed class LoginRewardsPage : MenuPage
    {
        private const int Across = 5;
        private long _asked;

        public override string? Title => Desk.Words.Text(TextIds.LoginRewards);
        public override string? Main => Desk.Words.Text(TextIds.Claim);
        public override bool MainReady => Desk.Player.Daily.Login.CanClaim;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return SocialPage.EndOfList();
            if (!Desk.Player.Loaded)
            {
                for (var i = 0; i < 2; i++) yield return Make.Part("Coming " + i, "panel", "list", 60, 563 + 560 * i, 960, 540, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            var login = Desk.Player.Daily.Login;
            var y = 563f;
            if (!login.CanClaim && login.NextAtMs > 0)
            {
                yield return Make.Part("Next", "timer-flag", "list", 60, y, 560, 64, e => e.Text = words.Text(TextIds.NextLogin, ("time", Desk.Left(login.NextAtMs))));
                y += 84;
            }
            foreach (var track in login.Tracks)
            {
                yield return Make.Part("Track/" + track.Id, "name-plate", "list", 208, y, 664, 66, e => (e.Text, e.Role) = (words.HasText(TextIds.Track + track.Id) ? words.Text(TextIds.Track + track.Id) : words.Text(TextIds.LoginRewards), "section"));
                y += 84;
                for (var i = 0; i < track.Days.Length; i++)
                {
                    var (day, gives) = (i + 1, track.Days[i].Rewards);
                    var id = Day(track, i);
                    float x = 60 + 194 * (i % Across), top = y + 222 * (i / Across);
                    yield return Make.Part(id, "panel", "list", x, top, 184, 212, e =>
                    {
                        if (i == track.Claimed && login.CanClaim) e.State = State.Selected;
                    });
                    yield return Make.Text(id + "/Word", "list", x + 8, top + 8, 168, 44, words.Text(TextIds.Day, ("day", day)), "label", "center");
                    if (gives.Length == 0) continue;
                    var done = i < track.Claimed;
                    yield return Make.Part(id + "/Sign", "art", "list", x + 46, top + 56, 92, 92, e => (e.Art, e.Tint) = done ? ("icon_check", "gain") : ("icon_" + Things.Icon(gives[0].Item), Things.Tint(gives[0].Item)));
                    yield return Make.Text(id + "/Count", "list", x + 8, top + 156, 168, 46, gives.Length > 1 ? words.Text(TextIds.AndMore, ("count", Written.Number(gives[0].Count)), ("more", gives.Length - 1)) : Written.Number(gives[0].Count), "number", "center");
                }
                y += 222 * ((track.Days.Length + Across - 1) / Across) + 24;
            }
        }

        /// <summary>The time for the next one comes while the page stands: ask, and not twice for the same moment.</summary>
        public override void Tick(float milliseconds)
        {
            var login = Desk.Player.Daily.Login;
            if (login.CanClaim || login.NextAtMs == 0 || login.NextAtMs == _asked || Desk.Now.ToUnixTimeMilliseconds() < login.NextAtMs) return;
            _asked = login.NextAtMs;
            Desk.Load(this);
        }

        public override async System.Threading.Tasks.Task LoadAsync() => Desk.Player.Take(await Desk.Server.Service<IDailyService>().GetDaily());

        public override void Tapped(string id)
        {
            var login = Desk.Player.Daily.Login;
            if (id != Menu.MenuFrame.Main) return;
            if (!login.CanClaim)
            {
                Desk.Say(DailyErrorCodes.LoginClaimed);
                return;
            }
            var from = login.Tracks.Where(t => t.Claimed < t.Days.Length).Select(t => Day(t, t.Claimed)).ToArray();
            _ = Desk.ChangeAsync(new ClaimLoginRequest { RequestId = Guid.NewGuid() }, (s, r) => s.Service<IDailyService>().ClaimLogin(r), reply =>
            {
                Desk.Fly(reply.Received, from);
                Desk.Player.Take(reply);
            });
        }

        private static string Day(LoginTrackInfo track, int index) => "Day/" + track.Id + "/" + index;
    }
}
