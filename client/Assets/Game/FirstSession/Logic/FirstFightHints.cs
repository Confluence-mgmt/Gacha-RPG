using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Sim;
using Game.Strings;
using Game.UiKit;
using Element = Game.UiKit.Element;

namespace Game.FirstSession
{
    /// <summary>
    /// The three battles after the first one are led by hand (TeamView). Whoever does nothing there would lose them, and would not know why: so a card that can do something gets a light and the word Tap
    /// after a while, and after a longer while his heroes help themselves with Auto. The fight never stops for it.
    /// </summary>
    public sealed class FirstFightHints
    {
        /// <summary>So long he taps nothing though something can be done, in milliseconds of the fight.</summary>
        public const int HintAfter = 4000, NextHintAfter = 1200, HelpAfter = 15_000;

        /// <summary>So much of the time in which something could be done he lets go by in all, each time counted from HintAfter on. Whoever taps once every 14 seconds loses as surely as whoever never does.</summary>
        public const int MissesMost = HelpAfter - HintAfter;

        private readonly Overlay _overlay;
        private readonly StringTable _words;
        private int _lastTap, _heard, _could = -1, _before, _missed;
        private float _since;
        private bool _follows; // he has tapped while a light was there: then the next one comes sooner

        public FirstFightHints(Overlay overlay, StringTable words) => (_overlay, _words) = (overlay, words);

        /// <summary>One of his first battles: nobody else plays in it, and the session is still on its way.</summary>
        public static bool IsFor(FightOrder order, PlayerSession mine, IEnumerable<string> stages) => order.Together == null && !mine.IsThrough && !mine.KnowsAuto && stages.Contains(order.Stage);

        public bool Still { get; set; }

        /// <summary>The card with the light. Below 0: none.</summary>
        public int Column { get; private set; } = -1;

        /// <summary>It is his Arts that is ready and not his skill: that is a swipe.</summary>
        public bool IsArts { get; private set; }

        private Fight Fight => _overlay.Fight;

        /// <summary>Once for each picture, after the fight and the overlay.</summary>
        public void Pass(float seconds)
        {
            _since += seconds;
            var tick = Fight.State.Tick;
            var passed = tick - _before;
            _before = tick;
            for (; _heard < Fight.Inputs.Count; _heard++) (_lastTap, _follows) = (tick, _follows || Column >= 0);
            if (Fight.IsOver || _overlay.IsAuto || Fight.Moment.Kind != MomentKind.None)
            {
                Column = -1;
                if (Fight.Moment.Kind != MomentKind.None) _lastTap = tick; // he watches who comes
                return;
            }
            // A swipe counts in the moment it is made: its cut-in holds the time, and the order comes only after it.
            for (var i = 0; i < _overlay.Mine.Count; i++)
            {
                if (_overlay.Hands.LevelOf(i) == 0) continue;
                (_lastTap, _follows, Column) = (tick, _follows || Column >= 0, -1);
                return;
            }
            var idle = (tick - _lastTap) * 1000 / SimInfo.TicksPerSecond;
            if ((idle >= HelpAfter || _missed * 1000 / SimInfo.TicksPerSecond >= MissesMost) && !Fight.Clock.IsHeld)
            {
                _overlay.Hands.Tapped(new TouchPlace(PlaceKind.Button, 0, (int)FightButton.Auto)); // his own button, so he sees it go on and can turn it off
                (_lastTap, Column, _missed) = (tick, -1, 0);
                return;
            }
            // The waiting counts from when something could be done: before that there is nothing he has missed.
            var can = false;
            for (var i = 0; i < _overlay.Mine.Count; i++) can |= Can(i, ActionSlot.Skill) || Can(i, ActionSlot.Arts);
            if (!can) _could = -1;
            else if (_could < 0) _could = tick;
            var waits = (tick - Math.Max(_lastTap, _could)) * 1000 / SimInfo.TicksPerSecond;
            if (can && waits >= HintAfter) _missed += passed;
            if (!can || waits < (_follows ? NextHintAfter : HintAfter))
            {
                Column = -1;
                return;
            }
            // The one it stands on stays, as long as he can do it.
            if (Column >= 0 && Can(Column, IsArts ? ActionSlot.Arts : ActionSlot.Skill)) return;
            Column = -1;
            foreach (var slot in new[] { ActionSlot.Skill, ActionSlot.Arts })
                for (var i = 0; i < _overlay.Mine.Count && Column < 0; i++)
                    if (Can(i, slot)) (Column, IsArts) = (i, slot == ActionSlot.Arts);
        }

        private bool Can(int column, ActionSlot slot) => _overlay.Hands.RefusalOf(column, slot) == ActionRefusal.None;

        /// <summary>Another one: what Layout says has other parts now. None over the page behind Menu and over a cut-in.</summary>
        public (int, bool) Shown => (Fight.Clock.IsHeld && (Fight.Clock.Holds & (Hold.Player | Hold.CutIn)) != 0 ? -1 : Column, IsArts);

        /// <summary>Null: nothing. None of its parts takes a finger: that goes to the card below.</summary>
        public ScreenLayout? Layout()
        {
            if (Shown.Item1 < 0) return null;
            var parts = Lights().ToList();
            if (!IsArts) parts.Add(OpeningLessons.TapPlate(Column, _words.Text(TextIds.LessonTap)));
            return new ScreenLayout("hint", parts.ToArray());
        }

        public IEnumerable<Element> Lights() => OpeningLessons.LightsOn(Column, IsArts, Still, _since);
    }
}
