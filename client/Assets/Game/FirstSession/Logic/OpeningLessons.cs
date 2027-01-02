using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Menu;
using Game.Sim;
using Game.Strings;
using Game.UiKit;
using Element = Game.UiKit.Element;

namespace Game.FirstSession
{
    public enum Lesson
    {
        Skill,
        Arts,
        Break,
        /// <summary>All three are done: the rest of the fight is his.</summary>
        Free,
    }

    /// <summary>
    /// The three lessons of the first fight. At the right moment the fight stands still, one card is bright and all other controls are dark and out of
    /// reach, and one sentence below that card says what to do. The player does it with the real card, and the fight goes on. The sentence lies under the
    /// cards, over items that nobody needs yet: so it never lies over the card, the giant or its bars.
    /// No Unity in it: CoachScreen calls Pass and shows Layout.
    /// </summary>
    public sealed class OpeningLessons
    {
        /// <summary>The first card, and how far it is to the next one: the places of fight.layout.json.</summary>
        private const float CardX = 3, CardY = 1473, CardWidth = 258, CardHigh = 268, CardStep = 271;

        /// <summary>So far beside the drawn screen that it reaches the edge of a tablet too.</summary>
        private const float Beside = 500;

        /// <summary>In ticks. From the tap of the last lesson until he is free, so that he sees the giant break.</summary>
        private const int SeesItBreak = 60;

        /// <summary>In seconds. All that flies has gone before that; if something ever stayed, the lesson still comes. Counted while the display runs: as long as he reads a card or a cut-in holds the time, nothing can fly away.</summary>
        internal const float LongestClear = 3;

        /// <summary>In milliseconds of the fight. The longest way from one lesson to the next is about a third of it.</summary>
        private const int LongestBetween = 30_000;

        private readonly Overlay _overlay;
        private readonly OpeningFile _file;
        private readonly StringTable _words;
        private readonly int[] _columns;
        private readonly Figure _giant;
        private float _since;
        private int _freeFrom = -1, _lastTap, _heard, _inVain, _between;
        private bool _touches, _isArtsToCome; // the lesson of the Arts has ended with a swipe, and the hero has not begun yet
        private float _clears; // so long already the field is being cleared for the next lesson. 0: it is not

        public OpeningLessons(Overlay overlay, OpeningFile file, StringTable words)
        {
            (_overlay, _file, _words) = (overlay, file, words);
            _columns = new[] { file.Skill, file.Arts, file.Break }.Select(id => file.Heroes.TakeWhile(h => h != id).Count()).ToArray();
            _giant = overlay.Fight.Figures.First(f => f.IsGiant);
            overlay.Hands.Touched += (place, _, __) => _touches |= Waits && place.Equals(Card);
            overlay.Hands.Dropped += TeachAgain;
        }

        /// <summary>
        /// His Arts can still be taken back, when his gauge falls or somebody stuns him before it begins. A tap does not do it any more (T-264). Nobody has seen an Arts then, so its lesson comes once more, as soon as it can be done.
        /// </summary>
        private void TeachAgain(int column)
        {
            if (!_isArtsToCome || column != _columns[(int)Lesson.Arts] || Fight.IsOver) return;
            _isArtsToCome = false;
            if (Now != Lesson.Break || Waits || _freeFrom >= 0) return; // he is past it, and breaks the giant
            (_clears, Fight.Clock.RunsOut) = (0, false); // the field was being cleared for the next one
            (Now, _since, _between) = (Lesson.Arts, 0, Fight.State.Tick);
        }

        /// <summary>For a player who wants less movement: the light stands still.</summary>
        public bool Still { get; set; }

        public Lesson Now { get; private set; }

        /// <summary>The fight stands still until he has done it.</summary>
        public bool Waits
        {
            get => _overlay.Hands.IsTaught;
            private set => _overlay.Hands.IsTaught = value;
        }

        /// <summary>Another one: what Layout says has other parts now.</summary>
        public (Lesson, bool, bool, bool) Shown => (Now, Waits, Helps, IsPaused);

        /// <summary>He has touched the card, and it was not what the lesson asks for. From now on any touch of it will do.</summary>
        private bool Helps => Waits && _inVain > 0;

        /// <summary>The page behind Menu stands there. Nothing of a lesson may lie over it, whichever screen was built last.</summary>
        private bool IsPaused => (Fight.Clock.Holds & Hold.Player) != 0;

        private TouchPlace Card => new TouchPlace(PlaceKind.Card, Column);

        /// <summary>The card that it is about.</summary>
        public int Column => _columns[Math.Min((int)Now, _columns.Length - 1)];

        private Fight Fight => _overlay.Fight;
        private UnitState Hero => _overlay.Mine[Column].Unit;
        private ActionSlot Slot => Now == Lesson.Arts ? ActionSlot.Arts : ActionSlot.Skill;

        /// <summary>Once for each picture, after the fight and the overlay.</summary>
        public void Pass(float seconds)
        {
            _since += seconds;
            if (Fight.IsOver) Go(Lesson.Free);
            if (_isArtsToCome && _overlay.Mine[_columns[(int)Lesson.Arts]].Unit.Action is { Phase: not ActionPhase.None, Slot: >= ActionSlot.Arts and <= ActionSlot.SuperArts }) _isArtsToCome = false;
            if (_clears > 0)
            {
                Clear(seconds);
                return;
            }
            if (Now == Lesson.Free)
            {
                Help();
                return;
            }
            if (Waits)
            {
                // The card itself refuses what cannot be done now. Its Arts instead of its skill is his good right: it hits harder.
                // A swipe counts in the moment it is made: its cut-in holds the time from then on and the order waits for its end, so a lesson that waited for the order would hold both for ever.
                if (_overlay.Hands.LevelOf(Column) > 0 || Fight.Waiting.Any(i => i.UnitSlot == Hero.Setup.UnitSlot && (i.Action == InputAction.Skill || i.Action == InputAction.Arts))) Go(Now + 1);
                else if ((Fight.Clock.Holds & Hold.CutIn) != 0) Waits = false; // his swipe was taken back before this looked: its cut-in goes on, and the lesson comes again after it
                else if (!CanBeDone()) Waits = false; // it comes again as soon as it can be: a fight that stands still for something that no touch can do would stand for ever
                else
                {
                    Assist();
                }
                if (!Waits) Fight.Clock.Set(Hold.Reading, _overlay.Hands.Reading.Kind != PlaceKind.None);
            }
            else if (_freeFrom >= 0)
            {
                if (Fight.State.Tick >= _freeFrom) Go(Lesson.Free);
            }
            else if (Fight.State.Tick - _between > Ticks(LongestBetween)) Go(Lesson.Free); // its moment does not come any more, and the cards are dark as long as he waits for it
            else if (IsTime()) Clear(seconds);
        }

        /// <summary>
        /// First no tick comes any more and all that flies ends by itself: the fire of the blow before, its numbers, the words over our heads. Only then the time stands, for he shall see whom he strikes
        /// as long as he reads. Before, the fire of the skill stood over the giant through the whole lesson.
        /// </summary>
        private void Clear(float seconds)
        {
            var isNew = _clears == 0;
            // At least one picture goes by: what the last tick brought is on the glass only then.
            if (!Fight.IsOver && (isNew || (Fight.HasFlying && _clears < LongestClear)))
            {
                if (!Fight.Clock.IsHeld) _clears += Math.Max(.001f, seconds);
                Fight.Clock.RunsOut = true;
                return;
            }
            (_clears, Fight.Clock.RunsOut) = (0, false);
            if (Fight.IsOver) return;
            (Waits, _since, _inVain, _touches) = (true, 0, 0, false);
            Fight.Clock.Set(Hold.Reading, true);
        }

        /// <summary>Its skill or its Arts: either of them ends the lesson.</summary>
        private bool CanBeDone() => _overlay.Hands.RefusalOf(Column, ActionSlot.Skill) == ActionRefusal.None || _overlay.Hands.RefusalOf(Column, ActionSlot.Arts) == ActionRefusal.None;

        /// <summary>
        /// A pull that is too short or too slow, as of a mouse, a tap that slips and a finger that rests do nothing in a fight, and here he would stand before it for ever. So the second touch of the card
        /// counts, whatever it was: what asks for a way of the finger has to go with a simple tap too (WCAG 2.2, 2.5.1 Pointer Gestures).
        /// </summary>
        private void Assist()
        {
            if (!_touches || _overlay.Gestures.IsDown(Card) || _overlay.Hands.Reading.Kind != PlaceKind.None || _overlay.Hands.LevelOf(Column) > 0) return;
            _touches = false;
            if (++_inVain < 2) return;
            if (_overlay.Hands.RefusalOf(Column, Slot) != ActionRefusal.None ? Slot == ActionSlot.Skill : Slot == ActionSlot.Arts) _overlay.Hands.Flicked(Column);
            else _overlay.Hands.Tapped(Card);
        }

        /// <summary>The moment for the next lesson: what it asks for can be done now, and does what the sentence says.</summary>
        private bool IsTime()
        {
            if (Fight.Clock.IsHeld || Fight.Moment.Kind != MomentKind.None || _overlay.Hands.RefusalOf(Column, Slot) != ActionRefusal.None) return false;
            // An ability of somebody that still has a blow to come would stand in its middle, with all its fire.
            if (!_overlay.Mine.All(f => f.Unit.Action.Phase == ActionPhase.None || f.Unit.Action.Slot == ActionSlot.Basic)) return false;
            return Now switch
            {
                Lesson.Skill => Fight.State.Tick >= Ticks(_file.FirstLessonMs),
                Lesson.Arts => true, // the gauge is full
                // It is about to strike, and the blow before has landed: now one skill breaks it.
                _ => _giant.Unit.Break.Orbs >= Fight.Rules.Break.OrbsToCast,
            };
        }

        private void Go(Lesson next)
        {
            var waited = Waits;
            Waits = false;
            if (waited) Fight.Clock.Set(Hold.Reading, _overlay.Hands.Reading.Kind != PlaceKind.None);
            if (next == Lesson.Free && _freeFrom < 0)
            {
                _freeFrom = Fight.State.Tick + SeesItBreak;
                if (!Fight.IsOver) return; // he sees it first
            }
            if (Now == next) return;
            _isArtsToCome = Now == Lesson.Arts && next == Lesson.Break;
            (Now, _since, _between) = (next, 0, Fight.State.Tick);
            if (next == Lesson.Free) (_lastTap, _heard) = (Fight.State.Tick, Fight.Inputs.Count);
        }

        /// <summary>
        /// Nobody stands there for ever: whoever taps nothing for a while gets Auto, and after a while everybody does. It is his own button, so he sees
        /// it go on and can turn it off again.
        /// </summary>
        private void Help()
        {
            var tick = Fight.State.Tick;
            for (; _heard < Fight.Inputs.Count; _heard++)
                if (Fight.Inputs[_heard].Action != InputAction.SetAuto) _lastTap = tick;
            if (Fight.IsOver || Fight.Clock.IsHeld || _overlay.IsAuto) return;
            var late = tick - _freeFrom >= Ticks(_file.EndAfterMs);
            if (tick - _lastTap < Ticks(_file.HelpAfterMs) && !late) return;
            _lastTap = tick;
            _overlay.Hands.Tapped(new TouchPlace(PlaceKind.Button, 0, (int)FightButton.Auto));
        }

        private static int Ticks(int milliseconds) => milliseconds * SimInfo.TicksPerSecond / 1000;

        /// <summary>What lies over the controls now. Null: nothing. The parts are the same as long as Shown is, and only the light among them moves.</summary>
        public ScreenLayout? Layout() => Now == Lesson.Free || IsPaused ? null : new ScreenLayout("lesson", Waits ? Asks().ToArray() : Between().ToArray());

        /// <summary>Between two lessons he watches: all controls are a little dark.</summary>
        private static IEnumerable<Element> Between()
        {
            yield return Make.Part("Dark/All", "scrim", "bottom", -Beside, 1454, 1080 + 2 * Beside, 1000);
            yield return AutoOff();
        }

        private static Element AutoOff() => Make.Part("Dark/Auto", "scrim", "bottom", 894, 1278, 186, 88);

        private IEnumerable<Element> Asks()
        {
            var (x, right) = (CardX + CardStep * Column, CardX + CardStep * Column + CardWidth);
            yield return Make.Part("Dark/Left", "scrim", "bottom", -Beside, 1454, Beside + x - 5, 294);
            yield return Make.Part("Dark/Right", "scrim", "bottom", right + 5, 1454, 1080 + Beside - right - 5, 294);
            yield return Make.Part("Dark/Below", "scrim", "bottom", -Beside, 1748, 1080 + 2 * Beside, 1000);
            yield return AutoOff();
            foreach (var e in Lights()) yield return e;
            var word = TextIds.Lesson + Now.ToString().ToLowerInvariant();
            // The card may say Arts by itself. When it is the tap that counts, it says that.
            if (Now != Lesson.Arts || Helps) yield return TapPlate(Column, _words.Text(TextIds.LessonTap));
            // As high as the second row of items: it covers whole ones and cuts none.
            yield return Make.Part("Say", "panel", "bottom", 10, 1890, 1060, 160);
            yield return Make.Text("Say/Word", "bottom", 46, 1902, 980, 60, _words.Text(word), "section");
            yield return Make.Text("Say/Line", "bottom", 46, 1966, 980, 64, _words.Text(Helps ? TextIds.LessonHelp : word + TextIds.LessonLine, ("hero", Things.Name(_words, _file.Heroes[Column]).Split(' ')[0])), "body");
        }

        /// <summary>What moves while it waits: the frame of the card breathes, and a sign shows what the finger does. CoachScreen paints these anew for each picture.</summary>
        public IEnumerable<Element> Lights() => LightsOn(Column, Now == Lesson.Arts && !Helps, Still, _since);

        /// <summary>The word over the card that is to be tapped.</summary>
        internal static Element TapPlate(int column, string word) => Make.Part("Tap", "name-plate", "bottom", CardX + CardStep * column - 4, CardY - 24, CardWidth + 8, 84, e => (e.Text, e.Role, e.Tint) = (word, "section", "title"));

        /// <param name="isSwipe">The finger goes up. Else it taps.</param>
        internal static IEnumerable<Element> LightsOn(int column, bool isSwipe, bool isStill, float since)
        {
            var x = CardX + CardStep * column;
            var grow = isStill ? 6 : 6 + 7 * (float)Math.Sin(since * Math.PI * 2 / 1.1);
            yield return Make.Part("Frame", "art", "bottom", x - grow, CardY - 34 - grow, CardWidth + 2 * grow, CardHigh + 34 + 2 * grow, e => (e.Art, e.Tint) = ("edge_chosen", "ready"));
            var middle = x + CardWidth / 2;
            if (isSwipe)
            {
                // Three arrows one after the other go up along the right side of the card and out over it, as the finger does. Its face and its word stay free.
                for (var i = 0; i < 3; i++)
                {
                    var age = isStill ? .3f + .3f * i : (since + .22f * i) % 1.1f / 1.1f;
                    var size = 40 + 44 * (float)Math.Sin(Math.PI * Math.Min(1, age));
                    yield return Make.Part("Finger/" + (i + 1), "art", "bottom", x + CardWidth - 34 - size / 2, CardY + 250 - 330 * age - size / 2, size, size, e => (e.Art, e.Tint, e.Turn) = ("icon_next", "ready", 270));
                }
            }
            else
            {
                var way = isStill ? .7f : Math.Min(1, since % 1.1f / .7f);
                var size = isStill || since % 1.1f < .7f ? 50 + 90 * way : 2;
                yield return Make.Part("Finger", "art", "bottom", middle - size / 2, CardY + 130 - size / 2, size, size, e => (e.Art, e.Tint) = ("tap_ring", "ready"));
            }
        }
    }
}
