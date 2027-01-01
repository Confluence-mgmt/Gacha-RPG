using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;
using Element = Game.UiKit.Element;

namespace Game.BattleOverlay
{
    /// <summary>The strip right above the cards: element, name, health with its marks, orbs and Break. Over it the rules of this boss.</summary>
    public sealed class BossPanel
    {
        /// <summary>So long the rules can be read after the boss is there, unless one of them stays.</summary>
        public const float RulesTicks = 6 * SimInfo.TicksPerSecond;

        private const float FadeTicks = 9, FlashSeconds = 0.4f, TrailWaits = 0.3f, TrailShare = 0.4f;

        private readonly Figure _figure;
        private readonly BattleConfig _rules;
        private readonly string _brokenWord, _breakWord;
        private readonly Group _strip, _lines;
        private readonly Mark _percent, _fill, _lost, _breakFill, _break;
        private readonly Mark[] _orbs;
        private readonly Box[] _orbAt;
        private readonly float[] _filled;
        private readonly SignRow _signs;
        private readonly Group _ring;
        private readonly Mark _ringShare, _ringIcon;
        private double _here = -1;
        private float _trail = 1, _trailWaits, _shown = 1;
        private int _wereFull;

        /// <param name="before">The one of the same boss on the glass before.</param>
        internal BossPanel(Sheet sheet, Func<string, (Element Element, Box Box)> of, Figure figure, BattleConfig rules, FightWords words, int number, IReadOnlyList<UnitState> all, Func<string, string, float> width, BossPanel? before)
        {
            // On a glass of another size: he is here since then, and not only now. The clock of the fight may stand still, and then a strip that comes anew would never be seen.
            if (before != null) (_here, _trail, _trailWaits, _shown, _wereFull) = (before._here, before._trail, before._trailWaits, before._shown, before._wereFull);
            _figure = figure;
            _rules = rules;
            Facts = BossFacts.Of(figure.Unit.Setup, rules, words);
            _breakWord = of("Boss/Break").Element.Text!;
            _brokenWord = words[TextIds.BrokenNow];
            var suffix = number == 0 ? "" : " " + (number + 1);

            var ring = of("Next blow");
            var e = ring.Element.Copy();
            e.Id += suffix;
            _ring = sheet.Add(e, ring.Box);
            _ringShare = _ring["/Fill"];
            _ringIcon = _ring["/Icon"];

            var life = of("Boss/Life").Box;
            _strip = sheet.Add("Boss" + suffix, life);
            Mark Part(string name, Action<Element>? change = null)
            {
                var (element, box) = of("Boss/" + name);
                var copy = element.Copy();
                copy.Id = _strip.Id + "/" + name;
                change?.Invoke(copy);
                _strip.Add(copy, box, sheet.Look);
                return _strip["/" + name + (copy.Form == "orbs" ? "/Orb 1" : "")];
            }
            var kind = figure.Unit.Config.Element;
            if (kind != Sim.Element.Neutral) Part("Element", x => x.Icon = kind.ToString().ToLowerInvariant());
            Part("Name", x => x.Text = words.NameOf(figure.Id));
            _percent = Part("Percent");
            Part("Life");
            _fill = _strip["/Life/Fill"];
            _lost = _strip["/Life/Lost"];
            for (var i = 0; i < Facts.Marks.Count; i++)
                _strip.Picture("/Life/Mark " + (i + 1), new Box(life.X + life.Width * Facts.Marks[i] - 4, life.Y - 7, 8, life.Height + 14), "line", "new", "box");
            var most = rules.Break.OrbsToCast;
            if (most > 0) Part("Orbs", x => x.Count = x.Max = most);
            _orbs = Enumerable.Range(1, most).Select(i => _strip["/Orbs/Orb " + i]).ToArray();
            _orbAt = _orbs.Select(o => o.Drawn).ToArray();
            _filled = Enumerable.Repeat(float.PositiveInfinity, most).ToArray();
            _break = Part("Break");
            Part("Break bar");
            _breakFill = _strip["/Break bar/Fill"];
            var signs = of("Boss/Signs").Box;
            _signs = new SignRow(_strip, Enumerable.Range(0, Signs.Most).Select(i => (signs.X + i * (SignRow.Wide + 2), signs.Y)).ToArray(), new Box(signs.Right - 47, signs.Y, 47, SignRow.Wide), 0, figure.Unit, all, rules);

            _lines = sheet.Add("Rules" + suffix, of("Rules/1").Box);
            StripBox = new Box(0, of("Boss/Name").Box.Y, sheet.Glass.Width, of("Boss/Break bar").Box.Bottom - of("Boss/Name").Box.Y);
            // One line stands at the lower place, right over the strip.
            for (var i = 0; i < Facts.Lines.Count; i++)
            {
                var (element, box) = of("Rules/" + (i + 3 - Facts.Lines.Count));
                _lines.Word("/" + (i + 1), box, element.Role ?? "rule", "left", Facts.Lines[i]);
                var wide = Math.Max(RulesBox.Width, width(Facts.Lines[i], element.Role ?? "rule") + 8);
                RulesBox = new Box(box.X - 4, i == 0 ? box.Y : RulesBox.Y, wide, box.Bottom - (i == 0 ? box.Y : RulesBox.Y));
            }
        }

        public BossFacts Facts { get; }

        /// <summary>Where nothing else may lie while they are there: the strip, and the lines over it.</summary>
        internal Box StripBox { get; }
        internal Box RulesBox { get; private set; }

        /// <summary>The boss is in the field, alive.</summary>
        public bool IsShown => _strip.On;

        /// <summary>The ring of the next great blow stands there.</summary>
        public bool IsRingShown => _ring.On;

        /// <summary>How near the next big attack is, 0 to 1. At 1 the warning runs.</summary>
        public float NextBlow { get; private set; }
        public bool AreRulesShown => _lines.On && _lines.Alpha > 0;

        /// <param name="sees">The boss can be seen: the strip comes when it is light again.</param>
        /// <param name="isFree">Nothing stands where the ring belongs.</param>
        internal void Draw(float seconds, float now, float tick, double time, bool sees, bool isFree)
        {
            var unit = _figure.Unit;
            var isHere = unit.Present && sees;
            if (isHere && _here < 0) _here = time;
            var shown = isHere ? (float)Math.Min(1, (time - _here) / FadeTicks) : 0;
            _strip.On = shown > 0 && (unit.Alive || _figure.OpacityAt(time) > 0);
            _strip.Alpha = shown;
            var age = (float)(time - _here);
            _lines.On = _strip.On && unit.Alive && (Facts.Stay || age < RulesTicks);
            _lines.Alpha = Facts.Stay ? shown : Math.Min(shown, Math.Max(0, (RulesTicks - age) / FadeTicks));
            _ring.On = _strip.On && isFree && unit.Alive && _rules.Break.OrbsToCast > 0;
            _ring.Alpha = shown;
            if (!_strip.On) return;

            var share = _figure.HealthShare;
            _fill.Fill(share);
            _percent.Say((long)Math.Ceiling(share * 100), "", "%");
            if (share < _shown) _trailWaits = TrailWaits;
            _shown = share;
            _trailWaits -= seconds;
            if (_trail < share) _trail = share;
            else if (_trailWaits <= 0) _trail = Math.Max(share, _trail - seconds * TrailShare);
            _lost.Fill(_trail > share ? _trail : 0);
            _signs.Draw(tick, unit.Alive);
            Break(unit, now);
            Orbs(unit, seconds, now, tick);
        }

        private void Break(UnitState unit, float now)
        {
            var state = unit.Break;
            _break.Say(state.IsBroken ? _brokenWord : _breakWord);
            _break.WordColor = state.IsBroken ? "new" : "";
            // Broken: the bar comes back while the time runs out.
            _breakFill.Fill(state.BarMax <= 0 ? 0 : (float)state.Bar / state.BarMax);
            _breakFill.Tint = "skill";
            _break.Alpha = state.IsBroken ? .55f + .45f * CardPanel.Wave(now, .6f) : 1;
        }

        private void Orbs(UnitState unit, float seconds, float now, float tick)
        {
            var state = unit.Break;
            var most = _orbs.Length;
            if (most == 0) return;
            if (state.Orbs > _wereFull)
                for (var i = _wereFull; i < state.Orbs && i < most; i++) _filled[i] = 0;
            _wereFull = state.Orbs;
            for (var i = 0; i < most; i++)
            {
                var on = i < state.Orbs;
                _filled[i] += seconds;
                var flash = on && _filled[i] < FlashSeconds;
                _orbs[i].Picture = on ? "orb_on" : "orb";
                _orbs[i].Tint = flash ? "sign" : on ? "ready" : "edge";
                _orbs[i].Box = flash ? _orbAt[i].Grown((float)Math.Round(6 * (1 - _filled[i] / FlashSeconds))) : _orbAt[i];
            }

            var isHeld = state.GaugeStopped || state.IsBroken || unit.Status.IsStunned;
            var all = unit.Config.Break.OrbTicks > 0 ? unit.Config.Break.OrbTicks : _rules.Break.OrbTicks;
            var warns = state.Orbs >= most;
            var part = isHeld || warns || all <= 0 ? 0 : Math.Min(1, Math.Max(0, 1 - (state.NextOrbTick - tick) / all));
            NextBlow = isHeld ? 0 : warns ? 1 : (state.Orbs + part) / most;
            _ringShare.Share = (float)Math.Round(NextBlow * 200) / 200;
            // Green, yellow, red, and a sign of its own for each: a sword is near, a lock says that it cannot.
            _ringShare.Tint = NextBlow >= .8f ? "danger" : NextBlow >= .5f ? "ready" : "health";
            _ringIcon.Picture = isHeld ? "icon_lock" : NextBlow >= .8f ? "icon_blade" : "icon_target_foe";
            _ring.Scale = warns && !isHeld ? 1 + .12f * CardPanel.Wave(now, .4f) : 1;
        }
    }

    /// <summary>Element, name and bar over the head of every enemy but a giant, which has only its strip.</summary>
    public sealed class EnemyTag
    {
        private const float Wide = 282, High = 62, Over = 10, Sign = 44, BarWide = 140;

        private readonly Mark _fill;
        private readonly float _wide;
        private readonly Berth _berth;

        internal EnemyTag(Sheet sheet, Figure figure, FightWords words, Func<string, string, float> width)
        {
            var rim = sheet.Look.Role("small").OutlineWidth;
            _wide = Math.Max(Sign + 6 + width(words.ShortNameOf(figure.Id), "small") + rim, Sign - 2 + BarWide);
            Figure = figure;
            LeavesFaces = figure.Kind != null;
            _berth = new Berth(150, 190, 60, true, LeavesFaces);
            Group = sheet.Add("Enemy " + figure.Unit.Index, new Box(0, 0, Wide, High));
            Group.Word("/Name", new Box(Sign + 6, 0, Wide - Sign - 6, 40), "small", "left", words.ShortNameOf(figure.Id));
            var bar = new Box(Sign - 2, 42, BarWide, 18);
            Group.Picture("/Bar", bar, "bar", "edge", "box");
            _fill = Group.Picture("/Bar/Fill", bar.Grown(-3), "bar_fill", "danger");
            var kind = figure.Unit.Config.Element;
            var element = "element_" + kind.ToString().ToLowerInvariant();
            if (kind != Sim.Element.Neutral) Group.Picture("/Element", new Box(0, High - Sign, Sign, Sign), element, element, "box");
        }

        public Figure Figure { get; }
        public Group Group { get; }

        /// <summary>One of the drawn enemies: heroes come close to strike him. In the arena the enemies are heroes, and their names stay.</summary>
        internal bool LeavesFaces { get; }

        /// <param name="board">Not out of the glass when the camera is near, and never over another one: where two stand close, one name goes up. No place at all: it gives way.</param>
        internal void Draw(Fight fight, FieldLayout layout, double time, float light, Board board)
        {
            Group.Alpha = Math.Min(1, Figure.OpacityAt(time)) * light;
            Group.On = Group.Alpha > 0 && Figure.Unit.Alive; // whoever falls needs no name, and half a name nobody can read
            if (!Group.On)
            {
                _berth.Leave();
                return;
            }
            _fill.Fill(Figure.HealthShare);
            var place = fight.PlaceOnGlass(layout, Figure);
            var top = place.HeadY - (RaisedOver(fight, time) * place.Scale);
            var wants = new Box(place.X - (Sign + BarWide) / 2, top - High - Over, _wide, High); // the bar over the head, the name as long as it is
            if (_berth.Put(board, wants, time, 0, LeavesFaces ? place.FeetY - place.HeadY + High : 0) is { } box) (Group.X, Group.Y) = (box.X, box.Y);
            else Group.On = false;
        }

        /// <summary>
        /// The raised blade is the warning, and no name lies on it: it goes up with the blade, at once, and comes down by degrees when the blow has fallen. So many pixels of the art over his head.
        /// </summary>
        private float RaisedOver(Fight fight, double time)
        {
            if (Figure.Kind is not { } kind) return 0;
            var (pose, _, up) = EnemyMoves.Now(fight, Figure);
            var over = pose == EnemyPose.Windup ? Math.Max(0, EnemyFigures.WholeOf(kind, pose).High + up - Figure.Body.Head) : 0;
            _raised = Math.Max(over, _raised - (float)Math.Max(0, time - _raisedAt) * ComesDown);
            _raisedAt = time;
            return _raised;
        }

        /// <summary>Pixels of the art in a tick.</summary>
        private const float ComesDown = 6;
        private float _raised;
        private double _raisedAt;

        /// <summary>The Arts Chain came to stand here, because there was no other place for it.</summary>
        internal void GiveWayTo(Box? other)
        {
            if (Group.On && other is { } box && Seen.Within(box) != null) Group.On = false;
        }

        /// <summary>Where it can be read now.</summary>
        public Box Seen => new Box(Group.X, Group.Y, _wide, High);
    }
}
