using System;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.UiKit;

namespace Game.Menu
{
    /// <summary>
    /// What was claimed flies from its row up to the counter, and then the counter runs up. It takes no taps, so the player can go
    /// on at once. The time is the token "reward".
    /// </summary>
    internal sealed class RewardFlight
    {
        private const int Most = 6;
        private const float Size = 96, Small = 48;

        private readonly Layer _layer;
        private readonly float _time;
        private readonly Curve _way;
        private readonly Action _arrived;
        private (Box From, Box To)[] _flying = Array.Empty<(Box, Box)>();
        private float _since;

        public RewardFlight(Layer layer, Look look, Action arrived)
        {
            _layer = layer;
            _time = look.Time("reward");
            _way = look.Ease("leave");
            _arrived = arrived;
        }

        public bool IsOn => _flying.Length > 0;

        /// <summary>from: where the rows were, in measures from the top. things: ids of the config.</summary>
        public void Start(IReadOnlyList<(string Thing, Box From)> things)
        {
            End();
            if (things.Count == 0) return;
            var some = things.Take(Most).ToArray();
            _since = 0;
            _flying = some.Select(t => (Middle(t.From, Size), Middle(Goal(t.Thing), Small))).ToArray();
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
            _since += milliseconds;
            if (_since >= _time)
            {
                End();
                Cues.Say(Cue.Coin);
                return;
            }
            var done = _way.At(_since / _time);
            for (var i = 0; i < _flying.Length; i++)
            {
                var (from, to) = _flying[i];
                float At(float a, float b) => a + (b - a) * done;
                var numbers = new[] { At(from.X, to.X), At(from.Y, to.Y), At(from.Width, to.Width), At(from.Height, to.Height) };
                _layer.Change("Reward " + (i + 1), e => e.Numbers = numbers);
            }
        }

        /// <summary>They are there, or nobody sees them any more.</summary>
        public void End()
        {
            if (!IsOn) return;
            _flying = Array.Empty<(Box, Box)>();
            _layer.Drop();
            _arrived();
        }

        /// <summary>Gold and crystals have a counter up there. Everything else goes to the player, in the middle.</summary>
        private static Box Goal(string thing) => thing == PlayerStore.Gold ? new Box(634, 174, 60, 58) : thing == "crystals" ? new Box(904, 174, 60, 58) : new Box(420, 150, 232, 220);

        private static Box Middle(Box box, float size) => new Box(box.MiddleX - size / 2, box.MiddleY - size / 2, size, size);
    }
}
