using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.Home
{
    /// <summary>
    /// The login reward of the day, which comes up by itself on Home: once a day, never in the first session. A day counts only when it was claimed, so
    /// who only walked past the mark on the Menu tab lost it. All days: the page LoginRewards.
    /// </summary>
    public sealed class LoginPopUp : MenuPopUp
    {
        /// <summary>The page with all days. Without it this does not come up either.</summary>
        public const string AllDays = "LoginRewards";

        private const int Shown = 7;
        private const float FromLeft = 60, Wide = 960;

        /// <summary>The day it was shown last, for each player, as long as the app runs.</summary>
        private static readonly ConditionalWeakTable<MenuWay, Days> Told = new ConditionalWeakTable<MenuWay, Days>();

        /// <summary>The same on the phone, for the next start of the app. The feature sets it.</summary>
        public static LoginNotes? Notes { get; set; }

        /// <summary>Whether it is to come up now. It answers true once a day.</summary>
        public static bool IsDue(MenuDesk desk)
        {
            var daily = desk.Player.Daily;
            if (!desk.Player.Loaded || !daily.Login.CanClaim || daily.Login.Tracks.Length == 0) return false;
            if (!(MenuPlaces.Find(AllDays) is { } place) || desk.WhyNot(place) != null) return false;
            var (player, day) = (desk.Server.Player, (daily.DayEndsAtMs + 43_200_000) / 86_400_000);
            return Told.GetOrCreateValue(desk.Way).IsNew(player, day) && (Notes == null || Notes.IsNew(player, day));
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var tracks = Desk.Player.Daily.Login.Tracks.Where(t => t.Days.Length > 0).Take(2).ToArray();
            var high = 150 + 420 * tracks.Length + 190;
            var top = 1140f - high / 2f;
            yield return Make.Part("Box", "pop-up", "middle", FromLeft, top, Wide, high, e => e.Text = words.Text(TextIds.Login));
            var y = top + 130;
            foreach (var track in tracks)
            {
                var today = Math.Min(track.Claimed, track.Days.Length - 1);
                var gives = track.Days[today].Rewards;
                var first = Math.Max(0, Math.Min(today - today % Shown, track.Days.Length - 1));
                if (gives.Length > 0)
                {
                    yield return Make.Part("Today/" + track.Id + "/Plate", "panel", "middle", 110, y, 176, 176);
                    yield return Make.Part("Today/" + track.Id, "art", "middle", 128, y + 18, 140, 140, e => (e.Art, e.Tint) = ("icon_" + Things.Icon(gives[0].Item), Things.Tint(gives[0].Item)));
                    yield return Make.Text("Today/" + track.Id + "/Day", "middle", 316, y + 14, 640, 56, words.Text(TextIds.LoginDay, ("day", today + 1)), "section");
                    yield return Make.Text("Today/" + track.Id + "/Words", "middle", 316, y + 78, 640, 90, Contents.Of(words, 2, gives.Select(g => (g.Item, g.Count)).ToArray()), "number", "left", true);
                }
                for (var i = first; i < Math.Min(first + Shown, track.Days.Length); i++)
                {
                    var x = 100 + 126 * (i - first);
                    var id = "Day/" + track.Id + "/" + i;
                    var that = track.Days[i].Rewards.FirstOrDefault();
                    yield return Make.Part(id, "panel", "middle", x, y + 200, 118, 176, e =>
                    {
                        if (i == today) e.State = State.Selected;
                    });
                    yield return Make.Text(id + "/Word", "middle", x + 4, y + 208, 110, 40, Written.Number(i + 1), "label", "center");
                    if (that == null) continue;
                    yield return Make.Part(id + "/Sign", "art", "middle", x + 25, y + 252, 68, 68, e => (e.Art, e.Tint) = i < track.Claimed ? ("icon_check", "gain") : ("icon_" + Things.Icon(that.Item), Things.Tint(that.Item)));
                    yield return Make.Text(id + "/Count", "middle", x + 4, y + 326, 110, 40, Written.Number(that.Count, 10_000), "label", "center");
                }
                y += 420;
            }
            yield return Make.Part(Close, "second-button", "middle", 100, top + high - 170, 260, 124, e => e.Text = words.Text(TextIds.Later));
            yield return Make.Part("Claim", "main-button", "middle", 380, top + high - 170, 340, 124, e => e.Text = words.Text(TextIds.Claim));
            yield return Make.Part("All", "second-button", "middle", 740, top + high - 170, 240, 124, e => e.Text = words.Text(TextIds.LoginAll));
        }

        private const string Close = MenuFrame.Close;

        public override void Tapped(string id)
        {
            if (id == Close) Desk.Close(this);
            else if (id == "All")
            {
                Desk.Close(this);
                Desk.Go(AllDays);
            }
            else if (id == "Claim" && !Desk.Busy)
                _ = Desk.ChangeAsync(new ClaimLoginRequest { RequestId = Guid.NewGuid() }, (s, r) => s.Service<IDailyService>().ClaimLogin(r), reply =>
                {
                    Desk.Fly(reply.Received, Desk.Player.Daily.Login.Tracks.Take(2).Select(t => "Today/" + t.Id).ToArray());
                    Desk.Player.Take(reply);
                    Desk.Close(this);
                });
        }

        /// <summary>Fetched elsewhere meanwhile, or the day is over.</summary>
        public override void Tick(float milliseconds)
        {
            if (!Desk.Busy && !Desk.Player.Daily.Login.CanClaim) Desk.Close(this);
        }

        private sealed class Days
        {
            private Guid _player;
            private long _day = -1;

            public bool IsNew(Guid player, long day)
            {
                if (_player == player && _day == day) return false;
                (_player, _day) = (player, day);
                return true;
            }
        }
    }
}
