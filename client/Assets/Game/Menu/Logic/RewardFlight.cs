using System;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.UiKit;

namespace Game.Menu
{
    /// <summary>
    /// What was claimed flies from its row up to the counter, one thing after the other and each in a bow. The counter lights up with the first one, runs up at once, and stays lit until the last one is
    /// there. It takes no taps, so the player can go on at once. The time of each is the token "reward".
    /// </summary>
    internal sealed class RewardFlight
    {
        /// <summary>One begins so long after the other (the film of the reference, 160.5 s).</summary>
        public const float EachMs = 50;

        private const int Most = 6;
        private const float Size = 96, Small = 48, Bow = 170, LightMs = 300;

        /// <summary>To the side of every glass, for what has arrived: nothing is built anew while they fly.</summary>
        private const float Away = 3000;

        private readonly Layer _layer;
        private readonly float _time;
        private readonly Curve _way;
        private readonly Action _arrived;
        private (Box From, Box To, Box? Counter)[] _flying = Array.Empty<(Box, Box, Box?)>();
        private int _there, _tellAt;
        private bool _told;
        private float _since;

        public RewardFlight(Layer layer, Look look, Action arrived)
        {
            _layer = layer;
            _time = look.Time("reward");
            _way = look.Ease("leave");
            _arrived = arrived;
        }

        public bool IsOn => _flying.Length > 0;

        private float LastAt => _time + (_flying.Length - 1) * EachMs;

        /// <summary>from: where the rows were, in measures from the top. things: ids of the config.</summary>
        public void Start(IReadOnlyList<(string Thing, Box From)> things)
        {
            End();
            if (things.Count == 0) return;
            var some = things.Take(Most).ToArray();
            (_since, _there, _told) = (0, 0, false);
            _flying = some.Select(t => (Middle(t.From, Size), Middle(Goal(t.Thing), Small), Chip(t.Thing))).ToArray();
            _tellAt = Math.Max(0, Array.FindIndex(_flying, f => f.Counter != null)); // the numbers begin with the first thing that they count
            _layer.Show(new ScreenLayout("rewards", some.Select((t, i) =>
                Make.Part("Reward " + (i + 1), "art", "top", _flying[i].From.X, _flying[i].From.Y, Size, Size, e =>
                {
                    e.Art = "icon_" + Things.Icon(t.Thing);
                    e.Tint = Things.Tint(t.Thing);
                    e.Still = true;
                })).ToArray()), Game.UiKit.Way.Page);
        }

        public void Tick(float milliseconds)
        {
            if (!IsOn) return;
            _layer.Tick();
            _since += milliseconds;
            var there = Math.Min(_flying.Length, _since < _time ? 0 : 1 + (int)((_since - _time) / EachMs));
            if (there > _there)
            {
                for (var i = _there; i < there; i++) Put(i, new Box(Away, _flying[i].To.Y, Small, Small)); // also on the picture that stands until the next one is built
                _there = there;
                Cues.Say(Cue.Coin);
                if (there > _tellAt) Tell();
                if (there == _flying.Length && _flying.All(f => f.Counter == null))
                {
                    End();
                    return;
                }
                // With the first one the light comes, and when all are there only the light still stands. In between nothing is built anew.
                _layer.Show(new ScreenLayout("rewards", (there == _flying.Length ? Array.Empty<Element>() : Enumerable.Range(2, _flying.Length - 1).Select(i => _layer.Part("Reward " + i))).Concat(Lights()).ToArray()), Game.UiKit.Way.Page);
            }
            if (_since >= LastAt + LightMs)
            {
                End();
                return;
            }
            for (var i = there; i < _flying.Length; i++) Put(i, At(i, (_since - i * EachMs) / _time));
        }

        /// <summary>They are there, or nobody sees them any more.</summary>
        public void End()
        {
            if (!IsOn) return;
            _flying = Array.Empty<(Box, Box, Box?)>();
            _layer.Drop();
            Tell();
        }

        private void Tell()
        {
            if (_told) return;
            _told = true;
            _arrived();
        }

        /// <summary>Around each counter that something flies to: an edge of light. Away from the glass until the first thing is there.</summary>
        private IEnumerable<Element> Lights()
        {
            var at = 0;
            foreach (var chip in _flying.Where(f => f.Counter != null).Select(f => f.Counter!.Value).Distinct())
            {
                var lit = Array.FindIndex(_flying, f => f.Counter.Equals(chip)) < _there;
                var box = chip.Grown(8);
                yield return Make.Part("Light " + ++at, "art", "top", lit ? box.X : Away, box.Y, box.Width, box.Height, e => (e.Art, e.Tint, e.Still) = ("edge_chosen", "chosen", true));
            }
        }

        private void Put(int i, Box box) => _layer.Change("Reward " + (i + 1), e => e.Numbers = new[] { box.X, box.Y, box.Width, box.Height });

        /// <summary>Out to the side first and then up: it is thrown, and not pulled on a string. It takes a breath before it goes.</summary>
        private Box At(int i, float time)
        {
            var (from, to, _) = _flying[i];
            if (time <= 0) return from;
            var t = _way.At(time);
            float a = (1 - t) * (1 - t), b = 2 * t * (1 - t), c = t * t;
            var bow = from.MiddleX + (to.MiddleX - from.MiddleX) * .5f + (to.MiddleX < 540 ? -Bow : Bow) * (i % 2 == 0 ? 1 : .55f);
            var size = (Size + (Small - Size) * t) * (1 + .2f * (float)Math.Sin(Math.Min(1, time / .3f) * Math.PI));
            float x = a * from.MiddleX + b * bow + c * to.MiddleX, y = a * from.MiddleY + b * (from.MiddleY + (to.MiddleY - from.MiddleY) * .4f) + c * to.MiddleY;
            return new Box(x - size / 2, y - size / 2, size, size);
        }

        /// <summary>Gold and crystals have a counter up there. Everything else goes to the player, in the middle.</summary>
        private static Box Goal(string thing) => thing == PlayerStore.Gold ? new Box(634, 174, 60, 58) : thing == "crystals" ? new Box(904, 174, 60, 58) : new Box(420, 150, 232, 220);

        /// <summary>The whole counter: TopBar.</summary>
        private static Box? Chip(string thing) => thing == PlayerStore.Gold ? new Box(628, 174, 262, 58) : thing == "crystals" ? new Box(898, 174, 170, 58) : (Box?)null;

        private static Box Middle(Box box, float size) => new Box(box.MiddleX - size / 2, box.MiddleY - size / 2, size, size);
    }
}
