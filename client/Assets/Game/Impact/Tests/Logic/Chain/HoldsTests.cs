#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>
    /// Several things hold the time of a fight, and none may wait for what only another one lets happen: the lesson of the Arts waited for the order, the order for the cut-in and the cut-in for the
    /// lesson, and the fight stood still for ever (PR 388). The player's pause and a text end with the player, keeping the taps ends by itself, and a cut-in needs nothing but that the player lets go.
    /// </summary>
    [Parallelizable(ParallelScope.Children)]
    public sealed class HoldsTests
    {
        private static readonly Hold[] All = { Hold.Player, Hold.Reading, Hold.CutIn, Hold.Saving };

        /// <summary>The longest that four cut-ins may need which come one after the other, each waiting for its light, with the ways of the heroes between their blows. In seconds.</summary>
        private const float Longest = 20;

        public static IEnumerable<TestCaseData> Pairs() =>
            from first in All
            from second in All
            where first != second
            select new TestCaseData(first, second);

        /// <summary>Two holds over each other, begun and ended in every order, at ten moments of one to four cut-ins, by turns before the giant and in a fight of the story. When the player has let go, all of it ends, and every flick is answered.</summary>
        [TestCaseSource(nameof(Pairs))]
        public void NoneWaitsForAnother(Hold first, Hold second)
        {
            var longest = 0f;
            for (var at = 0; at < 10; at++)
                foreach (var firstGoesFirst in new[] { true, false })
                {
                    var place = (at % 2 == 0) == firstGoesFirst ? ArtsStage.Giant : ArtsStage.Story;
                    var mode = at % 3 == 2 ? CutInMode.Short : CutInMode.Full;
                    var stage = new ArtsStage(place, (ulong)(at + 1), at % 4 == 3, mode, enemiesFall: at % 5 == 4);
                    var (flicks, answered) = (1 + (at % 4), new HashSet<int>());
                    stage.Hands.Dropped += column => answered.Add(column);
                    for (var i = 0; i < 4; i++) stage.Fill(i, 300_000);
                    for (var i = 0; i < 20; i++) stage.Next();
                    var called = new HashSet<int>();
                    stage.Hands.Called += (column, _, _) => called.Add(column);
                    // A cut-in runs already in half of them: the pair then comes over it.
                    if (at % 2 == 0) Flick();
                    for (var i = 0; i < at * 7; i++) stage.Next();
                    Begin(first);
                    for (var i = 0; i < 1 + (at * 3); i++) stage.Next();
                    Begin(second);
                    for (var i = 0; i < 40; i++) stage.Next();
                    End(firstGoesFirst ? first : second);
                    for (var i = 0; i < 15; i++) stage.Next();
                    End(firstGoesFirst ? second : first);

                    var waited = 0f;
                    while (!IsFree())
                    {
                        stage.Next();
                        foreach (var column in called)
                            if (stage.Fight.Inputs.Any(input => input.UnitSlot == stage.Fight.Figures[column].Unit.Setup.UnitSlot && input.Action is InputAction.Arts or InputAction.TrueArts or InputAction.SuperArts)) answered.Add(column);
                        Assert.Less(waited += ArtsStage.Picture, Longest, $"{first}, {second} at {at}: held by {stage.Fight.Clock.Holds}, cut-in {stage.Show.CutIn.IsOn}, called {string.Join(" ", called)}, answered {string.Join(" ", answered)}");
                    }
                    if (waited > longest) longest = waited;
                    var tick = stage.Fight.State.Tick;
                    for (var i = 0; i < 60 && !stage.Fight.IsOver; i++) stage.Next();
                    Assert.IsTrue(stage.Fight.IsOver || stage.Fight.State.Tick > tick || stage.Fight.Moment.Kind != MomentKind.None, "the fight goes on");

                    bool IsFree() => stage.Fight.IsOver || (stage.Fight.Clock.Holds == Hold.None && !stage.Show.CutIn.IsOn && called.IsSubsetOf(answered) && stage.Fight.Figures.All(f => f.Veil == 0));

                    void Flick()
                    {
                        for (var i = 0; i < flicks; i++) stage.Flick(i);
                    }

                    void Begin(Hold hold)
                    {
                        if (hold == Hold.CutIn) Flick();
                        else if (hold == Hold.Reading) stage.Hands.Reads(new TouchPlace(PlaceKind.Card, 3));
                        else stage.Fight.Clock.Set(hold, true);
                    }

                    void End(Hold hold)
                    {
                        if (hold == Hold.Reading) stage.Hands.ReadIt();
                        else if (hold != Hold.CutIn) stage.Fight.Clock.Set(hold, false); // that one has to end by itself
                    }
                }
            TestContext.Out.WriteLine($"{first}, {second}: free after at most {longest:0.0} s");
        }

        /// <summary>A cut-in ends also while the taps are kept, and the one who keeps them is asked in each picture, whatever holds the fight: neither needs the other one to let go.</summary>
        [Test]
        public void TheTwoThatEndByThemselvesNeedNobody([Values(1, 2, 4)] int swipes)
        {
            var stage = new ArtsStage(ArtsStage.Giant, 1);
            for (var i = 0; i < 4; i++) stage.Fill(i, 300_000);
            var asked = 0;
            stage.Fight.Passed += () => asked++;
            for (var i = 0; i < swipes; i++) stage.Flick(i);
            stage.Fight.Clock.Set(Hold.Saving, true);
            Assert.AreEqual(Hold.CutIn | Hold.Saving, stage.Fight.Clock.Holds);
            for (var i = 0; i < 60 * Longest && (stage.Fight.Clock.Holds & Hold.CutIn) != 0; i++) stage.Next();
            Assert.AreEqual(Hold.Saving, stage.Fight.Clock.Holds, "the cut-ins have ended");
            foreach (var hold in All)
            {
                stage.Fight.Clock.Set(hold, true);
                var before = asked;
                stage.Next();
                Assert.Greater(asked, before, "asked while it is held by " + hold);
                stage.Fight.Clock.Set(hold, false);
            }
        }

        /// <summary>
        /// Two heroes are called together and the cut-ins are short, as after ten times by themselves: then a tap on the card of the second one takes his Arts back while the first one is on its way out. Its
        /// picture stayed, and the field half dark, until the next Arts.
        /// </summary>
        [Test]
        public void ATapTakesTheSecondOneBackAndTheFieldIsBright([Values(CutInMode.Short, CutInMode.Full)] CutInMode mode)
        {
            for (var after = 1; after <= 60; after++)
            {
                var place = after % 4 == 0 ? ArtsStage.Giant : ArtsStage.Story;
                var stage = new ArtsStage(place, 1, mode: mode);
                for (var i = 0; i < 4; i++) stage.Fill(i, 100_000);
                for (var i = 0; i < 20; i++) stage.Next();
                stage.Flick(1);
                stage.Flick(2);
                for (var i = 0; i < after; i++) stage.Next();
                stage.Hands.Tapped(new TouchPlace(PlaceKind.Card, 2));
                var waited = 0f;
                while (stage.Show.CutIn.IsOn || stage.Fight.Clock.Holds != Hold.None || stage.Show.Field[0].Alpha > 0)
                {
                    stage.Next();
                    Assert.Less(waited += ArtsStage.Picture, Longest, $"tapped after {after}: cut-in {stage.Show.CutIn.IsOn}, held by {stage.Fight.Clock.Holds}, dark {stage.Show.Field[0].Alpha:0.00}");
                }
            }
        }

        /// <summary>A flick calls the next one while the one before is on its way out, and the order is dropped again (stunned, fallen). The one before ends nevertheless.</summary>
        [Test]
        public void WhoeverIsDroppedLeavesNoCutInBehind()
        {
            for (var after = 0; after < 150; after += 3)
            {
                var stage = new ArtsStage(ArtsStage.Giant, 1);
                for (var i = 0; i < 4; i++) stage.Fill(i, 100_000);
                stage.Flick(1);
                for (var i = 0; i < 6; i++) stage.Next();
                stage.Flick(2);
                for (var i = 0; i < after; i++) stage.Next();
                stage.Show.Drop(2);
                var waited = 0f;
                while (stage.Show.CutIn.IsOn || (stage.Fight.Clock.Holds & Hold.CutIn) != 0)
                {
                    stage.Next();
                    Assert.Less(waited += ArtsStage.Picture, Longest, "dropped after " + after);
                }
            }
        }

        /// <summary>
        /// However somebody swipes, and keeps swiping while cut-ins run: the fight never stands longer than two and a half seconds in a row, and then it goes on for a moment that one can see. Each swiped Arts
        /// begins. Each swipe called one cut-in more, and the fight stood still for 22 s (T-266).
        /// </summary>
        [Test]
        public void TheFightNeverStandsForLong([Values("all at once", "one after the other", "higher and higher", "taken back", "anything")] string how, [Values(CutInMode.Full, CutInMode.Short)] CutInMode mode, [Values(ArtsStage.Story, ArtsStage.Giant)] string place)
        {
            var (longest, total, least) = (0f, 0f, 5f);
            for (ulong seed = 1; seed <= (how == "anything" ? 3u : 1u); seed++) // the swipes of all others are the same with each seed
            {
                var stage = new ArtsStage(place, seed, mode: mode, enemiesFall: true);
                for (var i = 0; i < 20; i++) stage.Next();
                var random = new System.Random((int)seed);
                var (stands, called, window) = (0f, new HashSet<int>(), new Queue<float>());
                stage.Hands.Dropped += column => called.Remove(column);
                // After the last swipe, until whoever still waits for the one before him has begun: one after the other (Hands.IsItsTurn), and nobody is lost.
                for (var picture = 0; picture < 60 * (called.Count == 0 ? 18 : 12 + Longest) && !stage.Fight.IsOver; picture++)
                {
                    // Nobody has to wait for his gauge: the worst that can be.
                    if (picture < 60 * 12)
                        for (var i = 0; i < 4; i++) stage.Fill(i, 300_000);
                    if (picture < 60 * 12) Swipe(picture);
                    var held = (stage.Fight.Clock.Holds & Hold.CutIn) != 0;
                    if (held) stands += ArtsStage.Picture;
                    else stands = 0;
                    window.Enqueue(held ? 0 : ArtsStage.Picture);
                    if (window.Count > 300 && window.Dequeue() >= 0) least = Math.Min(least, window.Sum());
                    longest = Math.Max(longest, stands);
                    if (held) total += ArtsStage.Picture;
                    stage.Next();
                    for (var i = 0; i < 4; i++)
                        if (stage.Fight.Figures[i].Unit.Action is var action && action.Phase != ActionPhase.None && action.Slot >= ActionSlot.Arts) called.Remove(i);
                }
                Assert.IsTrue(stage.Fight.IsOver || called.Count == 0, "lost: " + string.Join(" ", called));

                void Swipe(int picture)
                {
                    if (how == "all at once" && picture % 240 == 0) for (var i = 0; i < 4; i++) Flick(i);
                    if (how == "one after the other" && picture % 24 == 0) Flick(picture / 24 % 4);
                    if (how == "higher and higher" && picture % 12 == 0) Flick(picture / 12 % 4);
                    if (how == "taken back" && picture % 10 == 0)
                    {
                        if (picture / 10 % 3 == 2) stage.Hands.Tapped(new TouchPlace(PlaceKind.Card, picture / 30 % 4));
                        else Flick(picture / 30 % 4);
                    }
                    if (how == "anything" && random.Next(5) == 0) Flick(random.Next(4));
                }

                void Flick(int hero)
                {
                    stage.Flick(hero);
                    if (stage.Fight.Figures[hero].Unit.Alive && stage.Hands.LevelOf(hero) > 0) called.Add(hero);
                }
            }
            TestContext.Out.WriteLine($" stand {how}, {mode}, {place}: at most {longest:0.00} s in a row, {total:0.0} s in all; in the worst 5 s the fight goes on for {least:0.00} s");
            Assert.LessOrEqual(longest, 2.6f, "in a row");
            Assert.GreaterOrEqual(least, .25f, "and it goes on in between, also when nobody has to wait for a gauge");
        }
    }
}
#endif
