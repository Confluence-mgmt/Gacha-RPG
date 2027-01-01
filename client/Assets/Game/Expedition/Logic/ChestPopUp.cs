using System;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.Expedition
{
    /// <summary>
    /// The chest: it falls, trembles, and bursts into light, and what was in it comes out one after the other. A tap ends the show. Everything in it is the player's already;
    /// what counts up at the top waits until it is taken, so that it flies there.
    /// </summary>
    public sealed class ChestPopUp : MenuPopUp
    {
        public const float FallMs = 320, TrembleMs = 620, LightMs = 420, EachMs = 130, GrowMs = 200;
        private const float Middle = 700, Floor = 1060, Size = 350;

        /// <summary>Unity says it: this player wants less movement. Then the chest is open at once.</summary>
        public static Func<bool>? Still { get; set; }

        private readonly string _place;
        private readonly string _unit;
        private readonly Received _got;
        private readonly ReceivedLine[] _lines;
        private float _time;
        private bool _landed, _taken;

        /// <param name="units">Who brought it.</param>
        public ChestPopUp(string place, string[] units, Received got)
        {
            (_place, _unit, _got) = (place, units.FirstOrDefault() ?? HeroArt.Nobody, got);
            _lines = got.Lines.Take(3).ToArray();
            if (Still?.Invoke() == true) _time = End;
        }

        private static float OpensAt => FallMs + TrembleMs;
        private float End => OpensAt + EachMs * _lines.Length + GrowMs + LightMs;
        private bool IsOpen => _time >= OpensAt;
        private bool IsOver => _time >= End;

        /// <summary>Not in the middle of the show. A tap ends that.</summary>
        public override bool HasClose => IsOver;

        public override IEnumerable<Element> Parts()
        {
            yield return Make.Part("Box", "pop-up", "middle", 50, 500, 980, 1230, e => e.Text = Desk.Words.Text(TextIds.Chest, ("place", _place)));
            foreach (var e in Moving()) yield return e;
            if (!IsOver)
            {
                yield return Make.Part("Skip", "art", "middle", 0, 300, 1, 1, e => (e.Art, e.HitNumbers) = ("line", new[] { 0f, 300, 1080, 1700 }));
                yield break;
            }
            for (var i = 0; i < _lines.Length; i++)
            {
                yield return Make.Text("Got/" + i + "/Count", "middle", ItemX(i) - 30, 1402, 300, 64, Written.Number(_lines[i].Count), "section", "center");
                yield return Make.Text("Got/" + i + "/Name", "middle", ItemX(i) - 30, 1466, 300, 48, Things.Name(Desk.Words, _lines[i].Id), "label", "center");
            }
            yield return Make.Part(MenuFrame.Close, "main-button", "middle", 290, 1550, 500, 140, e => e.Text = Desk.Words.Text(TextIds.Take));
        }

        private float ItemX(int i) => 540 - 120 + 310 * (i - (_lines.Length - 1) / 2f);

        private IEnumerable<Element> Moving()
        {
            // The light behind it: once up, and then it stays low. No flicker (ruling R85).
            var light = IsOpen ? Math.Min(1, (_time - OpensAt) / LightMs) : 0;
            var wide = 300 + 560 * (float)Math.Sin(light * Math.PI / 2);
            yield return Make.Part("Light", "art", "middle", Middle - wide / 2, Floor - Size / 2 - wide / 2, wide, wide, e => (e.Art, e.Tint) = (IsOpen ? "grow_glow" : "clear", "skill"));
            yield return Make.Part("Rays", "art", "middle", Middle - wide / 2, Floor - Size / 2 - wide / 2, wide, wide, e => (e.Art, e.Tint, e.Turn) = (IsOpen ? "burst" : "clear", "ready", Still?.Invoke() == true ? 0 : _time / 90));
            float fall = Math.Min(1, _time / FallMs), drop = 700 * (1 - fall * fall);
            var shake = !IsOpen && fall >= 1 ? (float)Math.Sin((_time - FallMs) / TrembleMs * Math.PI * 10) * 5 * (_time - FallMs) / TrembleMs : 0;
            // It gives way when it lands and springs open.
            var squash = fall >= 1 && !IsOpen ? .10f * Math.Max(0, 1 - (_time - FallMs) / 140) : IsOpen ? -.14f * (float)Math.Sin(Math.Min(1, (_time - OpensAt) / 260) * Math.PI) : 0;
            float w = Size * (1 + squash), h = Size * (1 - squash);
            yield return Make.Part("Chest", "art", "middle", Middle - w / 2, Floor - h - drop, w, h, e => (e.Art, e.Tint, e.Turn) = ("icon_chest", "support", shake));
            // As on Home: the painting and the ground under it have one frame.
            const float tall = 590, slim = tall * 1050 / 1694, top = Floor + 24 - tall * HeroArt.FootLine;
            yield return Make.Part("Hero/Ground", "art", "middle", 270 - slim / 2, top, slim, tall, e => e.Art = "home_ground");
            var (x0, y0, w0, h0) = HeroArt.Stand(_unit, 270 - slim / 2, top, slim, tall);
            yield return Make.Part("Hero", "art", "middle", x0, y0, w0, h0, e => e.Art = Things.Figure(_unit));
            for (var i = 0; i < _lines.Length; i++)
            {
                var grown = Math.Max(0, Math.Min(1, (_time - OpensAt - EachMs * i) / GrowMs));
                var line = _lines[i];
                // Out of the chest, in a bow, to its place. Before that it lies there, too small to see.
                float x = Middle + (ItemX(i) + 120 - Middle) * grown, y = Floor - 200 + 420 * grown - 260 * (float)Math.Sin(grown * Math.PI), size = Math.Max(1, 200 * grown);
                yield return Make.Part("Got/" + i + "/Plate", "panel", "middle", x - size / 2, y - size / 2, size, size);
                yield return Make.Part("Got/" + i, "art", "middle", x - size * .4f, y - size * .4f, size * .8f, size * .8f, e => (e.Art, e.Tint) = ("icon_" + Things.Icon(line.Id), Things.Tint(line.Id)));
            }
        }

        public override void Tick(float milliseconds)
        {
            var over = IsOver;
            var open = IsOpen;
            _time += milliseconds;
            if (over)
            {
                // Only the rays go on.
                if (Still?.Invoke() != true) Change(Moving().First(e => e.Id == "Rays"));
                return;
            }
            if (!_landed && _time >= FallMs)
            {
                _landed = true;
                Cues.Say(Cue.Chest);
            }
            if (IsOpen && !open) Cues.Say(Cue.ChestOpen);
            if (IsOver || IsOpen != open) Show();
            else
                foreach (var e in Moving()) Change(e);
        }

        public override void Tapped(string id)
        {
            if (id == "Skip")
            {
                if (!IsOpen) Cues.Say(Cue.ChestOpen);
                _time = End;
                Show();
            }
            else if (id == MenuFrame.Close && IsOver)
            {
                Desk.Fly(_got, Enumerable.Range(0, _lines.Length).Select(i => "Got/" + i).ToArray());
                Take();
                Desk.Close(this);
            }
        }

        /// <summary>However it goes away: the player has it.</summary>
        public override void Left() => Take();

        private void Take()
        {
            if (_taken) return;
            _taken = true;
            Desk.Player.Take(_got);
        }
    }
}
