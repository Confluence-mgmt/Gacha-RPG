using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;

namespace Game.BattleOverlay.Tests
{
    /// <summary>From fingers on the glass to inputs of the sim.</summary>
    public sealed class GestureTests
    {
        private const float CardY = 1600, ItemY = 1800, RowHeight = 150;
        private static readonly InputAction[] ThreeArts = { InputAction.Arts, InputAction.TrueArts, InputAction.SuperArts };

        [Test]
        public void AllActions()
        {
            var t = new Table(Fights.Start(1, Fights.WithoutAuto));
            t.Tap(0, CardY);
            t.Play(1);
            Assert.AreEqual(InputAction.Skill, t.Inputs.Single());
            for (var row = 0; row < 3; row++)
            {
                t.Tap(1, ItemY + row * RowHeight);
                t.Play(1);
                Assert.AreEqual(InputAction.Equip1 + row, t.Inputs.Last());
                t.Fight.PlayUntil(() => t.Hands.RefusalOf(1, ActionSlot.Basic) != ActionRefusal.Busy);
                Assert.AreEqual(1, t.Fight.Inputs.Last().UnitSlot);
                Assert.AreEqual(BattleInput.AnyTarget, t.Fight.Inputs.Last().TargetSlot);
            }

            for (var flicks = 1; flicks <= 3; flicks++)
            {
                t = new Table(Fights.Start(1, Fights.WithoutAuto));
                t.FillGauge(0);
                for (var i = 0; i < flicks; i++)
                {
                    Assert.IsEmpty(t.Inputs, "nothing goes off before the player is done");
                    t.Flick(0);
                    if (flicks < 3) Assert.AreEqual(i + 1, t.Hands.LevelOf(0), "the card says what is chosen");
                    t.Rest(0.1f);
                }
                t.Rest(Hands.AgainSeconds);
                Assert.AreEqual(ThreeArts[flicks - 1], t.Inputs.Single(), "{0} flicks", flicks);
                Assert.AreEqual(0, t.Hands.LevelOf(0));
                t.Play(3);
                Assert.IsFalse(t.Rejected);
            }
        }

        /// <summary>With gauge for one Arts only nobody has to wait for a second flick, and more flicks do not hurt.</summary>
        [Test]
        public void TheHighestThatCanBePaidGoesAtOnce()
        {
            var t = new Table(Fights.Start(1, Fights.WithoutAuto));
            t.Fight.State.Units[0].Gauge.Milli = 150_000;
            t.Flick(0);
            Assert.AreEqual(0, t.Hands.LevelOf(0));
            t.Rest(Fights.Picture * 2);
            Assert.AreEqual(InputAction.Arts, t.Inputs.Single());

            t = new Table(Fights.Start(1, Fights.WithoutAuto));
            t.Fight.State.Units[0].Gauge.Milli = 60_000;
            t.Flick(0);
            t.Rest(1);
            Assert.IsEmpty(t.Inputs);
            Assert.AreEqual(ActionRefusal.NotEnoughGauge, t.Refusals.Single());
        }

        /// <summary>A finger that already pulls again says that more is wanted, however slow it is.</summary>
        [Test]
        public void ASlowSecondFlickCounts()
        {
            var t = new Table(Fights.Start(1, Fights.WithoutAuto));
            t.FillGauge(0);
            t.Flick(0);
            t.Rest(Hands.AgainSeconds * .7f);
            t.Gestures.Down(1, t.X(0), CardY);
            t.Gestures.Move(1, t.X(0), CardY - Gestures.FlickFrom + 1);
            t.Rest(1);
            Assert.IsEmpty(t.Inputs);
            t.Gestures.Move(1, t.X(0), CardY - 100); // since T-258 it counts here, and not when the finger lifts
            t.Rest(1);
            Assert.AreEqual(InputAction.TrueArts, t.Inputs.Single());
        }

        [Test]
        public void EarlyRelease()
        {
            var t = new Table(Fights.Start(1, Fights.WithoutAuto));
            t.FillGauge(0);
            foreach (var pull in new[] { Gestures.Slip + 1, 40, Gestures.FlickFrom - 1 })
            {
                t.Gestures.Down(1, t.X(0), CardY);
                t.Gestures.Move(1, t.X(0), CardY - pull);
                Assert.AreEqual(pull, t.Gestures.PullOf(0), 0.01f, "the card follows the finger");
                t.Gestures.Up(1, t.X(0), CardY - pull);
                t.Rest(1);
                Assert.IsEmpty(t.Inputs, "pulled {0}: neither the Arts nor the skill", pull);
            }
            // Pulled, then thought better of it. Until T-258 this could be done from any height, for a flick only counted when the finger lifted. The founder felt that as a swipe that waits: now it counts as soon as it is
            // far enough, so only what is not yet that far can be taken back.
            t.Gestures.Down(1, t.X(0), CardY);
            t.Gestures.Move(1, t.X(0), CardY - Gestures.FlickFrom + 1);
            t.Gestures.Move(1, t.X(0), CardY - 10);
            t.Gestures.Up(1, t.X(0), CardY - 10);
            // Down and to the side mean nothing, and neither does a finger that the phone took away.
            t.Drag(0, CardY, 0, CardY + 120);
            t.Drag(0, CardY, 1, CardY);
            t.Gestures.Down(1, t.X(0), CardY);
            t.Gestures.Move(1, t.X(0), CardY - Gestures.FlickFrom + 1);
            t.Gestures.CancelAll();
            t.Rest(1);
            Assert.IsEmpty(t.Inputs);
            Assert.IsEmpty(t.Refusals);
            t.Gestures.Down(1, t.X(0), CardY);
            t.Gestures.Up(1, t.X(0), CardY - Gestures.FlickFrom);
            t.Rest(1);
            Assert.AreEqual(1, t.Inputs.Length, "just far enough");
        }

        /// <summary>A hand with a mouse presses, rests longer than it takes for the text to open, and only then pulls. That was the first swipe of the founder, and nothing came of it.</summary>
        [Test]
        public void APullAfterARestCounts([Values(0f, .3f, .5f, .6f, 1f)] float rests, [Values(1, 3, 30)] int steps)
        {
            var t = new Table(Fights.Start(1, Fights.WithoutAuto));
            t.Fight.State.Units[0].Gauge.Milli = 150_000;
            var calls = 0;
            t.Hands.Called += (_, _, _) => calls++;
            t.Gestures.Down(1, t.X(0), CardY);
            t.Rest(rests);
            for (var i = 1; i <= steps; i++)
            {
                t.Gestures.Move(1, t.X(0) + 10f * i / steps, CardY - 200f * i / steps);
                t.Rest(Fights.Picture);
            }
            t.Gestures.Up(1, t.X(0) + 10, CardY - 200);
            Assert.AreEqual(PlaceKind.None, t.Hands.Reading.Kind, "the text is closed");
            t.Rest(1);
            Assert.AreEqual(1, calls);
            Assert.AreEqual(InputAction.Arts, t.Inputs.Single());
        }

        /// <summary>Whoever reads and lets his finger wander a little calls nothing, and no skill either.</summary>
        [Test]
        public void WhoReadsCallsNothing()
        {
            var t = new Table(Fights.Start(1, Fights.WithoutAuto));
            t.FillGauge(0);
            t.Gestures.Down(1, t.X(0), CardY);
            t.Rest(1);
            Assert.AreEqual(PlaceKind.Card, t.Hands.Reading.Kind);
            t.Gestures.Move(1, t.X(0) + 150, CardY - Gestures.FlickFrom + 2);
            t.Gestures.Move(1, t.X(0) - 200, CardY + 40);
            t.Gestures.Up(1, t.X(0) - 200, CardY + 20);
            t.Rest(1);
            Assert.IsEmpty(t.Inputs);
            Assert.AreEqual(PlaceKind.None, t.Hands.Reading.Kind);

            // Far aside on one height, and then up: from there it is as far up as a swipe is long, and it is none.
            foreach (var aside in new[] { -500, -200, 300 })
            {
                t.Gestures.Down(1, t.X(0), CardY);
                t.Rest(1);
                for (var i = 1; i <= 20; i++) t.Gestures.Move(1, t.X(0) + (aside * i / 20f), CardY);
                t.Gestures.Move(1, t.X(0) + aside, CardY - (Gestures.FlickFrom * 2));
                t.Gestures.Up(1, t.X(0) + aside, CardY - (Gestures.FlickFrom * 2));
                t.Rest(1);
                Assert.IsEmpty(t.Inputs, "aside " + aside);
            }
        }

        /// <summary>What was called and cannot come is taken back, once: else its hero stands poised for ever.</summary>
        [Test]
        public void WhatDoesNotComeIsTakenBack([Values("falls", "has no gauge")] string why)
        {
            var t = new Table(Fights.Start(1, Fights.WithoutAuto));
            t.FillGauge(0);
            var (called, dropped) = (new List<int>(), new List<int>());
            t.Hands.Called += (column, _, _) => called.Add(column);
            t.Hands.Dropped += dropped.Add;
            t.Flick(0);
            Assert.AreEqual(1, called.Count);
            Assert.IsEmpty(dropped);
            var unit = t.Fight.State.Units[0];
            if (why == "falls") (unit.Health, unit.Alive) = (0, false);
            else unit.Gauge.Milli = 0;
            t.Rest(Hands.AgainSeconds + .2f);
            CollectionAssert.AreEqual(new[] { 0 }, dropped);
            CollectionAssert.DoesNotContain(t.Inputs, InputAction.Arts);
        }

        /// <summary>Until January 2027 a tap took the Arts back. Since Arts wait for each other people lost them by it, so the rule was turned round (T-264): the tap is refused, and the Arts comes.</summary>
        [Test]
        public void ATapForTheSkillTakesNoArtsBack()
        {
            var t = new Table(Fights.Start(1, Fights.WithoutAuto));
            t.FillGauge(0);
            var dropped = 0;
            t.Hands.Dropped += _ => dropped++;
            t.Flick(0);
            t.Tap(0, CardY);
            t.Rest(Hands.AgainSeconds + .2f);
            Assert.AreEqual(0, dropped);
            Assert.AreEqual(ActionRefusal.Busy, t.Refusals.Single());
            Assert.AreEqual(InputAction.Arts, t.Inputs.Single());
        }

        [Test]
        public void ItemTapDragHold()
        {
            var t = new Table(Fights.Start(1, s => Fights.WithoutAuto(Fights.WithADraughtForOne(s))));
            var units = t.Fight.State.Units;
            units[2].Health = 0; // it has fallen: a draught does nothing for it
            units[2].Alive = false;

            // Drag: the columns that it can go to light up, wherever the finger is.
            t.Gestures.Down(1, t.X(0), ItemY);
            t.Gestures.Move(1, t.X(1), ItemY - 50);
            Assert.AreEqual(new TouchPlace(PlaceKind.Item, 0, 0), t.Hands.Dragged);
            CollectionAssert.AreEqual(new[] { true, true, false, true }, Enumerable.Range(0, 4).Select(t.Hands.Takes));
            t.Gestures.Up(1, t.X(3), CardY);
            Assert.AreEqual(PlaceKind.None, t.Hands.Dragged.Kind);
            t.Play(1);
            Assert.AreEqual((InputAction.Equip1, 0, 3), (t.Fight.Inputs.Single().Action, t.Fight.Inputs.Single().UnitSlot, t.Fight.Inputs.Single().TargetSlot));
            units[3].Health = 1;
            t.Play(20);
            Assert.Greater(units[3].Health, 1, "the one that was chosen got it");

            // Over a column that cannot get it, and beside all of them: nothing.
            t = new Table(Fights.Start(1, s => Fights.WithoutAuto(Fights.WithADraughtForOne(s))));
            t.Fight.State.Units[2].Health = 0;
            t.Drag(0, ItemY, 2, CardY);
            t.Gestures.Down(1, t.X(0), ItemY);
            t.Gestures.Move(1, t.X(0), 300);
            t.Gestures.Up(1, t.X(0), 300);
            t.Play(2);
            Assert.IsEmpty(t.Inputs);

            // An item that picks its own targets goes off over its own column only.
            t.Gestures.Down(1, t.X(1), ItemY);
            t.Gestures.Move(1, t.X(1), ItemY - 60);
            CollectionAssert.AreEqual(new[] { false, true, false, false }, Enumerable.Range(0, 4).Select(t.Hands.Takes));
            t.Gestures.Up(1, t.X(0), CardY);
            t.Play(1);
            Assert.IsEmpty(t.Inputs);
            t.Drag(1, ItemY, 1, CardY);
            t.Play(1);
            Assert.AreEqual(InputAction.Equip1, t.Inputs.Single());

            // Hold: the text is open as long as the finger stays, and the item is not used.
            var before = t.Inputs.Length;
            t.Gestures.Down(1, t.X(3), ItemY);
            t.Gestures.Pass(Gestures.HoldSeconds * .9f);
            Assert.AreEqual(PlaceKind.None, t.Hands.Reading.Kind);
            t.Gestures.Pass(Gestures.HoldSeconds * .2f);
            Assert.AreEqual(new TouchPlace(PlaceKind.Item, 3, 0), t.Hands.Reading);
            t.Gestures.Up(1, t.X(3), ItemY);
            Assert.AreEqual(PlaceKind.None, t.Hands.Reading.Kind);
            t.Play(2);
            Assert.AreEqual(before, t.Inputs.Length);
        }

        /// <summary>Two thumbs at once, and a tap on a unit that still swings waits until it is free.</summary>
        [Test]
        public void TwoThumbs()
        {
            var t = new Table(Fights.Start(1, Fights.WithoutAuto));
            t.Gestures.Down(1, t.X(0), CardY);
            t.Gestures.Down(2, t.X(3), CardY);
            t.Gestures.Up(1, t.X(0), CardY);
            t.Gestures.Up(2, t.X(3), CardY);
            t.Play(1);
            CollectionAssert.AreEquivalent(new[] { 0, 3 }, t.Fight.Inputs.Select(i => i.UnitSlot));

            var unit = t.Fight.State.Units[0];
            t.Tap(0, ItemY);
            Assert.IsTrue(t.Hands.Waits(0));
            t.WaitUntilFree(0);
            var used = t.Inputs.Length;
            Assert.IsTrue(used == 3 || t.Refusals.Contains(ActionRefusal.Busy), "it went off, or it says that it did not");
            Assert.IsFalse(t.Rejected, "the sim never had to say no");
        }

        /// <summary>What the overlay says before a tap is what the sim says after it, in every state that a fight comes to.</summary>
        [Test]
        public void TheSimAgrees()
        {
            for (ulong seed = 1; seed <= 3; seed++)
            {
                var fight = Fights.Start(seed);
                var said = new Dictionary<int, ActionRefusal>();
                var seen = new HashSet<ActionRefusal>();
                var turn = 0;
                fight.Ticked += () =>
                {
                    var answers = Enumerable.Range(0, fight.Events.Count).Select(i => fight.Events[i])
                        .Where(e => e.Type == BattleEventType.InputRejected).ToDictionary(e => e.Source, e => (ActionRefusal)e.Kind);
                    foreach (var pair in said)
                    {
                        var answer = answers.TryGetValue(pair.Key, out var no) ? no : ActionRefusal.None;
                        Assert.AreEqual(answer, pair.Value, "tick {0}, unit {1}", fight.State.Tick, pair.Key);
                        seen.Add(answer);
                    }
                    said.Clear();
                };
                for (var i = 0; i < 9000 && !fight.IsOver; i++)
                {
                    var slot = ActionSlot.Skill + turn++ % 7;
                    var unit = fight.State.Units[turn % 4];
                    var refusal = Readiness.Of(unit, slot, fight.State.Tick + 1, fight.Rules.Flow.SkillCancelsBasic);
                    fight.Press(new BattleInput(0, 0, unit.Setup.UnitSlot, InputAction.Skill + (slot - ActionSlot.Skill)));
                    said[unit.Index] = refusal;
                    fight.SkipMoment();
                    fight.Pass(1f / SimInfo.TicksPerSecond);
                    if (said.Count > 0) said.Clear(); // the fight was already over
                }
                CollectionAssert.IsSupersetOf(seen, new[] { ActionRefusal.None, ActionRefusal.OnCooldown, ActionRefusal.NotEnoughGauge, ActionRefusal.Busy });
            }
        }

        /// <summary>Four columns, a card and three items in each, like the screen has them.</summary>
        private sealed class Table
        {
            public Table(Fight fight)
            {
                Fight = fight;
                Hands = new Hands(fight, fight.Figures.Take(4).ToArray(), true);
                Hands.Refused += (_, why) => Refusals.Add(why);
                Gestures = new Gestures(Under, ColumnAt, Hands);
                fight.Ticked += () =>
                {
                    for (var i = 0; i < fight.Events.Count; i++) Rejected |= fight.Events[i].Type == BattleEventType.InputRejected;
                };
            }

            public Fight Fight { get; }
            public Hands Hands { get; }
            public Gestures Gestures { get; }
            public List<ActionRefusal> Refusals { get; } = new List<ActionRefusal>();
            public bool Rejected { get; private set; }
            public InputAction[] Inputs => Fight.Inputs.Select(i => i.Action).ToArray();

            public float X(int column) => 135 + 270 * column;

            public void Tap(int column, float y)
            {
                Gestures.Down(1, X(column), y);
                Gestures.Up(1, X(column) + 3, y - 4);
            }

            public void Flick(int column)
            {
                Gestures.Down(1, X(column), CardY);
                Gestures.Move(1, X(column) + 10, CardY - 60);
                Gestures.Up(1, X(column) + 20, CardY - 150);
            }

            public void Drag(int from, float fromY, int to, float toY)
            {
                Gestures.Down(1, X(from), fromY);
                Gestures.Move(1, (X(from) + X(to)) / 2, (fromY + toY) / 2);
                Gestures.Up(1, X(to), toY);
            }

            public void Rest(float seconds)
            {
                for (var t = 0f; t < seconds + Fights.Picture; t += Fights.Picture)
                {
                    Gestures.Pass(Fights.Picture);
                    Hands.Pass(Fights.Picture, c => Gestures.PullOf(c) > 0);
                    Fight.SkipMoment();
                    Fight.Pass(Fights.Picture);
                }
            }

            public void Play(int ticks) => Rest((float)ticks / SimInfo.TicksPerSecond);

            public void WaitUntilFree(int column)
            {
                for (var i = 0; i < 300 && (Hands.Waits(column) || i == 0); i++) Rest(Fights.Picture);
                Assert.IsFalse(Hands.Waits(column));
            }

            public void FillGauge(int column) => Fight.State.Units[column].Gauge.Milli = Fight.State.Units[column].Gauge.MaxMilli;

            private static int ColumnAt(float x, float y) => x < 0 || x >= 1080 || y < CardY - 130 ? -1 : (int)(x / 270);

            private static TouchPlace Under(float x, float y)
            {
                var column = ColumnAt(x, y);
                if (column < 0) return default;
                return y < ItemY - 70 ? new TouchPlace(PlaceKind.Card, column) : new TouchPlace(PlaceKind.Item, column, (int)((y - ItemY + 70) / RowHeight));
            }
        }
    }
}
