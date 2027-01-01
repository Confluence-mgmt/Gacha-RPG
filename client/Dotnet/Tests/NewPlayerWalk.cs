using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.BattleOverlay;
using Game.Contracts;
using Game.FirstSession;
using Game.FirstSession.Tests;
using Game.Home;
using Game.Results;
using Game.UiKit;

namespace Game.Client.Tests
{
    /// <summary>
    /// A new player who knows nothing: he taps what leads on, as it stands on the glass, and nothing else. When nothing that he can reach leads on, he is stuck, and Stuck says
    /// where. He never touches the small way out: what it is for has tests of its own, and no page may need it.
    /// </summary>
    internal sealed class NewPlayerWalk : IDisposable
    {
        /// <summary>What leads on, the surest first. What only shows something, leads elsewhere or does a thing again is not in here.</summary>
        private static readonly string[] LeadsOn = { "Yes", "GoOn", "Go", "Open", "Ok", "Send", "Anywhere", "Close" };

        /// <summary>BlueStacks in its four usual sizes, and a tablet. The canvas grows to the longer side (SceneFrame, Expand), so 900 x 1600 and 1080 x 1920 are one glass, and both lying ones too.</summary>
        public static readonly (string Name, Glass Glass)[] Glasses =
        {
            ("900x1600 and 1080x1920", new Glass(1080, 1920, 0, 0)), ("1600x900 and 1920x1080", new Glass(1920 * 16 / 9f, 1920, 0, 0)), ("tablet", new Glass(1440, 1920, 48, 24)), ("tall", new Glass(1080, 2340, 140, 100)),
        };

        private readonly Glass _glass;
        private int _played;

        public NewPlayerWalk(Glass glass, SessionStep at = SessionStep.AgeQuestion)
        {
            _glass = glass;
            All = new SessionCalls(glass, at);
        }

        public SessionCalls All { get; }

        /// <summary>So often he has tapped something that led on.</summary>
        public int Taps { get; private set; }

        /// <summary>What he does with the next fight instead of playing it to its end. Null: he wins it.</summary>
        public Action? InTheFight { get; set; }

        /// <summary>Called each time he looks at the glass.</summary>
        public Action? Before { get; set; }

        public bool IsHome => All.Step == SessionStep.Finished && All.Menu.Desk.Page is HomePage && All.Menu.Has("Continue") && All.Menu.Desk.PopUp == null;

        /// <summary>To Home, or to where he is stuck. Null: he is at home.</summary>
        /// <param name="around">Called before each tap with its number and what will be tapped. It gives back what happens right after it.</param>
        public string? Stuck(Func<int, string, Action?>? around = null)
        {
            string before = "", steps = "";
            for (int same = 0, rounds = 0; same < 25;)
            {
                if (IsHome) return null;
                Before?.Invoke();
                if (++rounds > 250) return "it goes on for ever at " + Where() + steps;
                if (Fights(around)) continue;
                var next = Next();
                if (next == "") continue;
                if (next == null) return "nothing leads on at " + Where() + steps;
                var now = All.Step + next + All.Menu.Desk.Page?.GetType().Name + All.Menu.Desk.PopUp?.GetType().Name + (All.Menu.Has("Head") ? All.Menu.Part("Head").Text : "") + All.Info.Seen;
                same = now == before ? same + 1 : 0;
                before = now;
                steps = (steps.Length > 300 ? steps.Substring(steps.Length - 300) : steps) + " > " + next;
                var then = around?.Invoke(Taps++, next);
                All.Menu.Tap(next);
                All.Menu.Pass(600); // also when a sheet that is just going still took the finger
                then?.Invoke();
            }
            return "the same again and again at " + Where() + steps;
        }

        /// <summary>A fight has begun: it takes the glass until it is over.</summary>
        private bool Fights(Func<int, string, Action?>? around)
        {
            if (All.Opened.Count == _played) return false;
            _played = All.Opened.Count;
            Settle();
            var then = around?.Invoke(Taps++, "the end of a fight");
            if (InTheFight is { } other)
            {
                InTheFight = null;
                other();
                then?.Invoke();
                return true;
            }
            var order = All.Opened[^1];
            if (Opening.Now?.Order == order)
            {
                Opening.Ended(order, order.Start(Game.Menu.Tests.PaperMenu.Config), EndPhase.Standing);
                All.Menu.ComeBack();
            }
            else All.PlayTheFight();
            then?.Invoke();
            return true;
        }

        /// <summary>Until nothing comes or goes. A pop-up that is just going takes 0.2 s for it: Unity takes it away with its scene, and the paper glass wants it gone before.</summary>
        public void Settle()
        {
            for (int still = 0, before = -1, i = 0; still < 4 && i < 40; i++)
            {
                All.Menu.Pass(100);
                still = All.Menu.Screens == before ? still + 1 : 0;
                before = All.Menu.Screens;
            }
        }

        /// <summary>He waits as long as anybody would, and then a little. Null: nothing. "": look again.</summary>
        private string? Next()
        {
            for (var i = 0; i < 40; i++)
            {
                if (LeadsOn.FirstOrDefault(CanReach) is { } id) return id;
                if (i > 0 && (IsHome || All.Opened.Count > _played)) return ""; // something came by itself
                All.Menu.Pass(500);
            }
            return null;
        }

        /// <summary>It answers, a finger can get to its middle, and nothing else would take the finger there.</summary>
        public bool CanReach(string id)
        {
            var menu = All.Menu;
            if (menu.Desk.Busy || !menu.Has(id) || !Parts.Answers(menu.Part(id))) return false;
            // What lies under the dark of a pop-up takes no finger.
            if (menu.Desk.PopUp is { } front && id != "Close" && front.Parts().All(e => e.Id != id)) return false;
            var hits = menu.Pieces.Where(p => p.Hit != null).ToArray();
            if (!(hits.LastOrDefault(p => p.Id == id || p.Id.StartsWith(id + "/", StringComparison.Ordinal))?.Hit is { } box)) return false;
            // What is as large as the glass takes a finger anywhere, so also below its middle.
            var (x, y) = (box.MiddleX, id == "Anywhere" ? box.Y + box.Height * .7f : box.MiddleY);
            if (x < 0 || x > _glass.Width || y < _glass.Above || y > _glass.Height - _glass.Below) return false;
            var on = hits.Last(p => p.Hit!.Value.Holds(x, y));
            return on.Id == id || on.Id.StartsWith(id + "/", StringComparison.Ordinal);
        }

        /// <summary>The same for the way out, which lies over every pop-up.</summary>
        public bool CanReachCorner(string id)
        {
            var box = All.Menu.Place(id);
            return box.X >= 0 && box.Right <= _glass.Width && box.Y >= _glass.Above && box.Bottom <= _glass.Height - _glass.Below && All.Menu.Pieces.Last(p => p.Hit?.Holds(box.MiddleX, box.MiddleY) == true).Id.StartsWith(id, StringComparison.Ordinal);
        }

        public string Where() => All.Step + ", " + All.Menu.Desk.Page?.GetType().Name + ", " + All.Menu.Desk.PopUp?.GetType().Name + ": " + string.Join(" ", All.Menu.Ids.Distinct().Select(i => i + (All.Menu.Part(i).State is State.Normal ? "" : "(" + All.Menu.Part(i).State + ")")));

        public void Dispose() => All.Dispose();
    }
}
