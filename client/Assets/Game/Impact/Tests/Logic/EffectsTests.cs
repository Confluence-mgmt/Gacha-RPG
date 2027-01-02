using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Config;
using Game.Effects;
using Game.Sim;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;
using Element = Game.Sim.Element;

namespace Game.Impact.Tests
{
    /// <summary>Spec 15.5: the effects of the five elements, and the one guard for everything that is bright or dark.</summary>
    [Parallelizable(Fights.AtOnce)]
    public sealed class EffectsTests
    {
#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>
        /// The player taps one Arts after the other, as fast as he can, and they are always ready. Neither the effects nor the dark behind an
        /// Arts may make a large part of the glass flash more than three times in one second, whatever the ground is like.
        /// </summary>
        [Test, Combinatorial]
        public void OneGuardForAllLight([Values("alone", "alone at 2x", "together")] string how, [Values] bool isCalm)
        {
            var grounds = new float?[] { null, .2f, .45f, .8f };
            var isTogether = how == "together";
            var arts = 0;
            foreach (var mode in new[] { CutInMode.Full, CutInMode.Short, CutInMode.Off })
                foreach (var elements in new[] { new[] { Element.Fire, Element.Water, Element.Earth, Element.Light }, new[] { Element.Dark, Element.Light } })
                {
                    var fight = Fights.Start(2, setup => Attacks.Endless(Attacks.With(elements)(isTogether ? Fights.OfTwoPlayers(setup) : setup)));
                    if (how == "alone at 2x") fight.Clock.NextSpeed();
                    var screen = new WholeScreen(fight, isCalm, grounds, new SeenCutIns(null, _ => { }) { Mode = mode });
                    var mine = Attacks.Tapping(fight);
                    var others = Attacks.Tapping(fight, 1);
                    fight.Ticked += () =>
                    {
                        for (var i = 0; i < fight.Events.Count; i++)
                            if (fight.Events[i].Type == BattleEventType.ActionStarted && ImpactRows.IsArts((ActionSlot)fight.Events[i].Kind) && fight.Events[i].Source < 4) arts++;
                    };
                    while (screen.Now < 20)
                    {
                        mine();
                        if (isTogether) others();
                        screen.Next();
                    }
                    for (var g = 0; g < grounds.Length; g++)
                    {
                        var (area, at) = screen.LargestThrice(g);
                        var what = $"{mode}, {elements[0]}, ground {grounds[g]}: {screen.MostBegan} [{screen.WhichBegan}], {area / 1000:0}k at {at:0.00}, hits {screen.HitsShone}, arts {arts}";
                        TestContext.Out.WriteLine(what);
                        Assert.LessOrEqual(screen.MostBegan, 3, "lights in one second, " + what);
                        Assert.Less(area, WholeScreen.LargeArea, "a large place flashed three times in one second, " + what);
                    }
                }
            Assert.Greater(arts, 60, "the finger was fast enough");
        }
#endif

        /// <summary>One Arts in a real fight, for each element: every layer comes, at its time, and from the list in animation.json.</summary>
        [TestCaseSource(typeof(Attacks), nameof(Attacks.Elements))]
        public void SixLayers(Element element)
        {
            var whole = Watch(element, Attacks.StandIn(element));
            CollectionAssert.AreEquivalent(new[] { EffectLayer.Charge, EffectLayer.Travel, EffectLayer.Impact, EffectLayer.Glow, EffectLayer.Floor, EffectLayer.Great, EffectLayer.Screen }, whole.Keys, "and since T-258 the large shape of an Arts");
            // Pictures 2, 9, 14 and 18 of 24 in a second; the ticks of the fight are 30.
            Assert.AreEqual(whole[EffectLayer.Charge] + (7 / 24f), whole[EffectLayer.Travel], .06f, "it leaves after it was gathered");
            Assert.Less(whole[EffectLayer.Travel], 0, "and before it hits");
            foreach (var layer in new[] { EffectLayer.Impact, EffectLayer.Floor, EffectLayer.Screen }) Assert.AreEqual(0, whole[layer], .04f, layer + " in the same moment as the hit of the fight");
            Assert.AreEqual(4 / 24f, whole[EffectLayer.Glow], .05f, "what glows on comes after it");

            // Whoever changes the list changes the picture.
            var name = element.ToString().ToLowerInvariant();
            var without = Watch(element, Attacks.StandIn(element).Replace($"fx_{name}_floor_m", $"fx_{name}_glow_m"));
            Assert.IsFalse(without.ContainsKey(EffectLayer.Floor));
            var later = Watch(element, Attacks.StandIn(element).Replace($"\"frame\": 9, \"id\": \"fx_{name}_travel_m\"", $"\"frame\": 12, \"id\": \"fx_{name}_travel_m\""));
            Assert.AreEqual(whole[EffectLayer.Travel] + (3 / 24f), later[EffectLayer.Travel], .04f);
        }

        /// <returns>
        /// When each layer was seen first, in seconds since the hit. An Arts has many, one after the other: the first one brings its layers, and light over
        /// the whole field belongs to the heaviest, so that one is counted from there.
        /// </returns>
        private static Dictionary<EffectLayer, float> Watch(Element element, string json)
        {
            var fight = Fights.Start(2, setup => Attacks.OnlyOneArts(Attacks.Endless(Attacks.All(setup, element))));
            var effects = new EffectShow(fight, new EffectBook(fight, _ => null, _ => json, text => Assert.Fail(text)));
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }, effects: effects);
            show.Fit(new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli));
            var setup = fight.Figures[0].Unit.Setup;
            var end = Heaviest(fight.Figures[0].Unit.Config.Actions.Single(a => a.Slot == ActionSlot.Arts));
            var (hitAt, lastAt, isMine) = (-1, -1, false);
            fight.Ticked += () =>
            {
                for (var i = 0; i < fight.Events.Count; i++)
                {
                    var what = fight.Events[i];
                    if (what.Type == BattleEventType.ActionStarted && what.Source == 0) isMine = (ActionSlot)what.Kind == ActionSlot.Arts;
                    if (what.Type == BattleEventType.Hit && what.Source == 0 && isMine && hitAt < 0) hitAt = -2;
                    if (what.Type == BattleEventType.Hit && what.Source == 0 && isMine && what.HitIndex == end && lastAt < 0) lastAt = -2;
                }
            };
            var seen = new Dictionary<EffectLayer, int>();
            for (var picture = 0; picture < 600 && (lastAt < 0 || picture < lastAt + 40); picture++)
            {
                if (picture >= 60 && !isMine) fight.Press(new BattleInput(0, setup.PlayerSlot, setup.UnitSlot, InputAction.Arts));
                fight.Pass(Stage.Picture);
                show.Draw(Stage.Picture);
                if (hitAt == -2) hitAt = picture;
                if (lastAt == -2) lastAt = picture;
                if (!isMine) continue;
                foreach (var sheet in new[] { effects.Under, effects.Over })
                    for (var i = 0; i < sheet.Count; i++)
                    {
                        // Spray belongs to the plain hits, which go on beside the Arts.
                        if (sheet.Quads[i].Layer == EffectLayer.Spray || seen.ContainsKey(sheet.Quads[i].Layer)) continue;
                        Assert.AreEqual(element, sheet.Quads[i].Element);
                        seen.Add(sheet.Quads[i].Layer, picture);
                    }
            }
            Assert.Greater(hitAt, 0, "it hit");
            Assert.Greater(lastAt, 0, "with its heaviest blow too");
            return seen.ToDictionary(s => s.Key, s => (s.Value - (s.Key == EffectLayer.Screen ? lastAt : hitAt)) * Stage.Picture);
        }

        /// <summary>By its power in the config, and of equals the last.</summary>
        private static int Heaviest(ActionConfig action) => Array.FindLastIndex(action.Hits, h => h.RateBp == action.Hits.Max(o => o.RateBp));

        /// <summary>
        /// An ability has up to twelve blows (ruling R92), and the pictures of a stand-in know one hit. What is gathered lasts until the first blow, each
        /// blow is as large as it is heavy, the ground is not lit anew by each of them, and light over the field comes once, with the heaviest.
        /// </summary>
        [TestCase(ActionSlot.Arts)]
        [TestCase(ActionSlot.TrueArts)]
        [TestCase(ActionSlot.SuperArts)]
        public void EachBlowIsAsLargeAsItIsHeavy(ActionSlot slot)
        {
            var (action, halos, screens, floors, gap) = Blows(slot);
            var heaviest = Heaviest(action);
            Assert.Greater(action.Hits.Length, 3);
            CollectionAssert.AreEqual(new[] { heaviest }, screens, "light over the field");
            Assert.LessOrEqual(floors, 2 * 3, "a floor is one light and two rings: at most two of them burn, the last one and a new one");
            Assert.LessOrEqual(gap, 2, "pictures between what is gathered and the first blow");
            var lightest = Array.FindIndex(action.Hits, h => h.RateBp == action.Hits.Min(o => o.RateBp));
            Assert.That(halos[lightest] / halos[heaviest], Is.InRange(.3f, .75f), "the lightest beside the heaviest");
            Assert.Greater(halos.Min(), 60, "and yet every blow is seen");
        }

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>
        /// The whole party strikes with Arts as fast as a finger can, so there is never room for all the light. The heaviest blows come first: whatever else
        /// begins in the second before leaves them the room (TheHeaviestComes). On 28 December 2026 they had it 30 of 63 times, at 2x 56 of 123; without
        /// that room 17 to 29 and 5 to 33. And lighter hits come softly just before them, so that theirs has the white core: 1.01 and .87, without it .71 and .44.
        /// </summary>
        [TestCase(1, .85f)]
        [TestCase(2, .65f)]
        public void TheHeaviestBlowsHaveTheLightOverTheField(int speed, float leastCore)
        {
            foreach (var element in Attacks.Elements)
            {
                var (heavy, lit, core) = (0, 0, 0f);
                foreach (var seed in new ulong[] { 2, 3, 5 })
                {
                    var (its, shone, white) = Heaviest(element, seed, speed);
                    (heavy, lit, core) = (heavy + its, lit + shone, core + white);
                }
                TestContext.Out.WriteLine($"{element} at {speed}x: light over the field with {lit} of {heavy} heaviest blows, white {core / heavy:0.00}");
                Assert.Greater(lit, .4f * heavy, element.ToString());
                if (element == Element.Light) Assert.Greater(core / heavy, leastCore, "the white core, at the element that has the most of it");
            }
        }
#endif

        /// <summary>One of these fights in Unity too, with the numbers that dotnet has for it: who takes the test above from Unity must know that both count the same.</summary>
        [Test]
        public void TheHeaviestBlowsAreCountedAlikeEverywhere()
        {
            var (heavy, lit, core) = Heaviest(Element.Light, 2, 1);
            TestContext.Out.WriteLine($"{lit} of {heavy}, white {core:0.0000}");
            // Since T-258 two of these blows never fall together: the fight waits for the second one a moment, and so there are 17 in the 25 seconds and not 19, and each has more of the light.
            Assert.AreEqual(17, heavy, "the fight is the same to the last hit");
            // The light is worked out in fractions, and Unity rounds them in its own way: one light more or less may have room.
            Assert.AreEqual(12, lit, 1);
            // 22.99 since each hero has one place for the whole fight (T-264). Played with the places of before and of now it is the same 17 blows at the same moments, and 12 lit in both: most differ by less than .5, and the one at
            // 22.80 s has its core again, 2.09 and not .22, for the others stand elsewhere.
            Assert.AreEqual(22.99f, core, 1); // 19.84 before that, 22.66 before the places of T-259, 21.58 before only one leads, 18.42 before everybody had his weapon on the glass (T-264): the others stand farther from him, and their sparks are not in the same place as his core
        }

        /// <summary>25 seconds: how many heaviest blows came, how many had the light over the field, and how much white core was just after them.</summary>
        private static (int Heavy, int Lit, float Core) Heaviest(Element element, ulong seed, int speed)
        {
            var (heavy, lit, core) = (0, 0, 0f);
            var fight = Attacks.AgainstTheBoss(seed, setup => Attacks.Endless(Attacks.All(setup, element)));
            if (speed == 2) fight.Clock.NextSpeed();
            Assert.AreEqual(speed, fight.Clock.Speed);
            var effects = Attacks.Of(fight);
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }, effects: effects);
            show.Fit(new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli));
            var since = 0;
            show.Struck += (kind, source, _) =>
            {
                if (kind != StrikeKind.Arts || source >= 4) return;
                heavy++;
                since = 0;
            };
            var tap = Attacks.Tapping(fight);
            var had = false;
            for (var picture = 0; picture < 60 * 25; picture++)
            {
                tap();
                fight.Pass(Stage.Picture);
                show.Draw(Stage.Picture);
                while (show.TakeSound(out _)) { }
                if (effects.HasScreen && !had) lit++;
                had = effects.HasScreen;
                if (heavy == 0 || since++ >= 8) continue;
                foreach (var sheet in new[] { effects.Under, effects.Over })
                    foreach (var quad in sheet.Quads.Take(sheet.Count).Where(q => q.Layer == EffectLayer.Impact)) core += quad.Core * quad.Light * quad.Width * quad.Height / 1e6f;
            }
            return (heavy, lit, core);
        }

        /// <summary>Whoever draws all blows of an ability says by himself how large each of them is.</summary>
        [Test]
        public void ArtWithAllItsBlowsIsNotMadeSmaller()
        {
            var json = Attacks.StandIn(Element.Light).Replace("\"hits\": [14]", "\"hits\": [8, 9, 10, 11, 12, 13, 14]").Replace("{ \"frame\": 9, \"id\": \"fx_light_travel_m\"", "{ \"frame\": 8, \"id\": \"fx_light_impact_m\", \"at\": \"pivot\" }, { \"frame\": 9, \"id\": \"fx_light_travel_m\"");
            StringAssert.Contains("\"frame\": 8", json);
            Assert.AreEqual(1, Halo(json) / Halo(null, 1), .01f, "as it is drawn");
            Assert.AreEqual(.66f, Halo(null) / Halo(null, 1), .01f, "a stand-in has one hit for all blows");

            static float Halo(string? art, float weight = .06f)
            {
                var fight = Fights.Start(2, setup => Attacks.All(setup, Element.Light));
                var drawn = art == null ? null : FramePlayer.Figure.Read("drawn", null, _ => art);
                var effects = new EffectShow(fight, new EffectBook(fight, _ => drawn, Attacks.StandIn, text => Assert.Fail(text)));
                var layout = new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
                effects.Draw(0, false, layout);
                Assert.IsTrue(effects.Hit(0, fight.Figures.First(f => f.IsEnemy && f.Unit.Present).Unit.Index, ActionSlot.Arts, 0, true, true, false, 0, weight));
                effects.Draw(0, false, layout);
                return effects.Over.Quads.Take(effects.Over.Count).Single(q => q.Layer == EffectLayer.Impact && q.Cell == EffectCell.Halo).Width;
            }
        }

        /// <summary>One ability of the first one of the party on the boss, and nobody else does more than his basic attack.</summary>
        private static (ActionConfig Action, float[] Halos, int[] Screens, int Floors, int Gap) Blows(ActionSlot slot)
        {
            var fight = Attacks.AgainstTheBoss(2, setup =>
            {
                var all = Attacks.Endless(Attacks.All(setup, Element.Light));
                return all with { Players = all.Players.Select((p, i) => p with { Unit = p.Unit with { Actions = p.Unit.Actions.Where(a => a.Slot == ActionSlot.Basic || (i == 0 && a.Slot == slot)).ToArray() } }).ToArray() };
            });
            var effects = Attacks.Of(fight);
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }, effects: effects);
            show.Fit(new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli));
            var unit = fight.Figures[0].Unit;
            var action = unit.Config.Actions.Single(a => a.Slot == slot);
            var (halos, screens) = (new float[action.Hits.Length], new List<int>());
            var (hit, last, floors, gap, isMine, isOver, hadScreen) = (-1, -1, 0, 0, false, false, false);
            fight.Ticked += () =>
            {
                for (var i = 0; i < fight.Events.Count; i++)
                {
                    var what = fight.Events[i];
                    if (what.Source != 0) continue;
                    if (what.Type == BattleEventType.ActionStarted) (isOver, isMine) = (isMine, (ActionSlot)what.Kind == slot);
                    if (what.Type == BattleEventType.Hit && isMine) hit = last = what.HitIndex;
                }
            };
            for (var picture = 0; picture < 60 * 20 && !isOver; picture++)
            {
                if (picture > 60 && !isMine) fight.Press(new BattleInput(0, unit.Setup.PlayerSlot, unit.Setup.UnitSlot, slot == ActionSlot.Arts ? InputAction.Arts : slot == ActionSlot.TrueArts ? InputAction.TrueArts : InputAction.SuperArts));
                fight.Pass(Stage.Picture);
                show.Draw(Stage.Picture);
                if (!isMine) continue;
                var quads = new[] { effects.Under, effects.Over }.SelectMany(s => s.Quads.Take(s.Count)).ToArray();
                // Of the halos that are there the last one that was laid is the one of this blow.
                if (hit >= 0) halos[hit] = quads.Last(q => q.Layer == EffectLayer.Impact && q.Cell == EffectCell.Halo).Width;
                hit = -1;
                if (effects.HasScreen && !hadScreen) screens.Add(last);
                hadScreen = effects.HasScreen;
                floors = Math.Max(floors, quads.Count(q => q.Layer == EffectLayer.Floor));
                if (last >= 0 || quads.Any(q => q.Layer == EffectLayer.Charge || q.Layer == EffectLayer.Travel)) gap = last >= 0 ? gap : 0;
                else gap++;
            }
            Assert.IsTrue(isOver, "it came to its end");
            return (action, halos, screens.ToArray(), floors, gap);
        }

        /// <summary>The one who was hit is pushed or walks on. If the light over the field went with him, its edges would flash over the same places.</summary>
        [Test]
        public void WhatLiesOverTheFieldStandsStill()
        {
            var fight = Fights.Start(2);
            var effects = Attacks.Of(fight);
            var layout = new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            fight.SkipMoment();
            var target = fight.Figures.First(f => f.IsEnemy && f.Unit.Present);
            effects.Hit(0, target.Unit.Index, ActionSlot.Arts, 0, true, true, true, 0);
            var (before, was) = (Screen(0), fight.Place(layout, target).X);
            for (var i = 0; i < 15; i++) fight.Pass(Stage.Picture);
            Assert.Greater(Math.Abs(fight.Place(layout, target).X - was), 1, "he walked");
            Assert.IsNotEmpty(before);
            CollectionAssert.AreEqual(before, Screen(.05));

            (float, float)[] Screen(double now)
            {
                effects.Draw(now, false, layout);
                return new[] { effects.Under, effects.Over }.SelectMany(s => s.Quads.Take(s.Count)).Where(q => q.Layer == EffectLayer.Screen).Select(q => (q.X, q.Y)).ToArray();
            }
        }

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>No two elements share a shape, so nobody needs the color to tell them apart.</summary>
        [Test]
        public void NoShapeBelongsToTwoElements()
        {
            var cells = Attacks.Elements.Select(element =>
            {
                var used = new HashSet<EffectCell>();
                // Everything at once, and one alone: that one has room for the light over the field.
                foreach (var isAlone in new[] { false, true })
                {
                    var fight = isAlone ? Attacks.AgainstTheBoss(2, setup => Attacks.OnlyOneArts(Attacks.Endless(Attacks.All(setup, element)))) : Fights.Start(3, setup => Attacks.Endless(Attacks.All(setup, element)));
                    var stage = new WholeScreen(fight, false, (float?)null, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
                    var tap = Attacks.Tapping(fight);
                    while (stage.Now < 8)
                    {
                        tap();
                        stage.Next();
                        foreach (var sheet in new[] { stage.Effects.Under, stage.Effects.Over })
                            for (var i = 0; i < sheet.Count; i++) used.Add(sheet.Quads[i].Cell);
                    }
                }
                used.Remove(EffectCell.Shine); // plain light
                return used;
            }).ToArray();
            for (var i = 0; i < cells.Length; i++)
                for (var k = i + 1; k < cells.Length; k++) CollectionAssert.IsEmpty(cells[i].Intersect(cells[k]), $"{Attacks.Elements[i]} and {Attacks.Elements[k]}");
            CollectionAssert.AreEquivalent(((EffectCell[])Enum.GetValues(typeof(EffectCell))).Where(c => c is not (EffectCell.Shine or EffectCell.Leaf)), cells.SelectMany(c => c), "and none is painted for nothing");
        }
#endif

        /// <summary>
        /// What the phone has to do for each picture, in the worst fight there can be. The limits are half of what a cheap phone fills in a
        /// picture of a 60th of a second beside the rest of the game: the glass eight times over.
        /// </summary>
        // The counter of bytes also counts what a thread loses when another one makes the runtime collect. So nobody runs beside it.
        [Parallelizable(ParallelScope.None)] // the same as NonParallelizable, which the NUnit of Unity does not have
        [Test]
        public void ItStaysCheapAndMakesNoGarbage()
        {
            var fight = Fights.Start(2, setup => Attacks.Endless(Attacks.With(Attacks.Elements)(setup)));
            fight.Clock.NextSpeed();
            var effects = Attacks.Of(fight);
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }, effects: effects);
            var layout = new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            show.Fit(layout);
            var tap = Attacks.Tapping(fight);
            var corners = new EffectCorner[Math.Max(EffectShow.MostOver, EffectShow.MostUnder) * 4];
            var watch = new System.Diagnostics.Stopwatch();
            var (made, pictures, under, over, most, total) = (0L, 0, 0, 0, 0f, 0f);
            for (var picture = 0; picture < 60 * 30; picture++)
            {
                tap();
                fight.Pass(Stage.Picture);
                while (show.TakeSound(out _)) { }
                var before = GC.GetAllocatedBytesForCurrentThread();
                if (picture > 300) watch.Start();
                show.Draw(Stage.Picture);
                effects.Under.Write(corners, Glass.Colors, layout);
                effects.Over.Write(corners, Glass.Colors, layout);
                watch.Stop();
                if (picture <= 300) continue; // the first ones are compiled while they run
                made += GC.GetAllocatedBytesForCurrentThread() - before;
                pictures++;
                (under, over) = (Math.Max(under, effects.Under.Count), Math.Max(over, effects.Over.Count));
                var area = Area(effects.Under, layout) + Area(effects.Over, layout);
                (most, total) = (Math.Max(most, area), total + area);
            }
            TestContext.Out.WriteLine($"{watch.Elapsed.TotalMilliseconds * 1000 / pictures:0} us a picture, {under} quads under and {over} over the figures at most, filling the field {most:0.0} times at most and {total / pictures:0.0} times on average, {made / (float)pictures:0.0} bytes");
            Assert.Less(made / pictures, 8, "bytes for each picture");
            Assert.Less(under, EffectShow.MostUnder, "all of them have a place");
            Assert.Less(over, EffectShow.MostOver, "all of them have a place");
            Assert.Less(most, 8, "times the whole field");
            Assert.Less(total / pictures, 3, "times the whole field, on average");
        }

        /// <summary>How many times the pieces would fill the field, only what is inside it, as if none were turned.</summary>
        private static float Area(EffectSheet sheet, FieldLayout layout)
        {
            var area = 0f;
            for (var i = 0; i < sheet.Count; i++)
            {
                ref var quad = ref sheet.Quads[i];
                area += Math.Min(quad.Width * quad.Height * quad.Flat, layout.Width * layout.FieldHeight);
            }
            return area / (layout.Width * layout.FieldHeight);
        }

        [Test]
        public void EveryShapeHasAnEmptyRim()
        {
            var atlas = Attacks.Atlas;
            Assert.AreEqual(EffectAtlas.Bytes, atlas.Length);
            foreach (EffectCell cell in Enum.GetValues(typeof(EffectCell)))
            {
                var (x, y, size) = EffectAtlas.PlaceOf(cell);
                Assert.That(x >= 0 && y >= 0 && x + size <= EffectAtlas.Width && y + size <= EffectAtlas.Height, cell.ToString());
                float all = 0, rim = 0;
                for (var row = 0; row < size; row++)
                    for (var column = 0; column < size; column++)
                    {
                        var at = (((y + row) * EffectAtlas.Width) + x + column) * 2;
                        all += atlas[at];
                        if (row == 0 || column == 0 || row == size - 1 || column == size - 1) rim = Math.Max(rim, atlas[at]);
                    }
                Assert.Less(rim, 40, $"{cell}: its neighbour would shine in");
                Assert.That(all / 255 / size / size, Is.InRange(.01f, .7f), $"{cell}: there is something, and not a full square");
            }
        }

        [Test]
        public void AnUnknownEffectIsSaidOnce()
        {
            Assert.IsTrue(EffectId.TryRead("fx_fire_slash_m", out var id));
            Assert.AreEqual((Element.Fire, EffectLayer.Slash, 1f), (id.Element, id.Layer, id.Scale));
            foreach (var wrong in new[] { "", "fx", "fx_fire_slash", "fx_neutral_slash_m", "fx_fire_slash_m_2", "fx_fire_song_m", "fx_fire_slash_xxl", "FX_fire_slash_m", "fx_1_2_m" }) Assert.IsFalse(EffectId.TryRead(wrong, out _), wrong);

            var said = new List<string>();
            var fight = Fights.Start(1);
            _ = new EffectBook(fight, _ => null, e => Attacks.StandIn(e).Replace("_travel_m", "_wave_m"), said.Add);
            Assert.IsNotEmpty(said);
            Assert.IsTrue(said.All(text => text.Contains("_wave_m")));
            _ = new EffectBook(fight, _ => null, _ => null, text => Assert.Fail(text)); // nobody has any: the plain sparks stay
        }

        /// <summary>A hit that shows its own effect has no plain sparks and no plain star as well, and every other hit has them.</summary>
        [Test]
        public void AnEffectTakesThePlaceOfThePlainSparks()
        {
            var fight = Fights.Start(2, setup => Attacks.Endless(setup));
            var effects = Attacks.Of(fight);
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }, effects: effects);
            show.Fit(new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli));
            var (own, plain) = (0, 0);
            var tap = Attacks.Tapping(fight);
            for (var picture = 0; picture < 1200; picture++)
            {
                tap();
                var sparks = show.Field.Count(p => p.Picture == ImpactPicture.Spark && p.Alpha > 0);
                bool isOwn = false, isPlain = false;
                void Read()
                {
                    for (var i = 0; i < fight.Events.Count; i++)
                    {
                        var what = fight.Events[i];
                        if (what.Type == BattleEventType.Broken) isPlain = true;
                        if (what.Type != BattleEventType.Hit || (what.Flags & (HitFlags.Missed | HitFlags.Immune)) != 0) continue;
                        if (fight.Figures[what.Source].Unit.Config.Actions.First(a => a.Id == what.ActionId).Slot is ActionSlot.Basic or ActionSlot.Equip1 or ActionSlot.Equip2 or ActionSlot.Equip3) isPlain = true;
                        else isOwn = true;
                    }
                }
                fight.Ticked += Read;
                fight.Pass(Stage.Picture);
                fight.Ticked -= Read;
                show.Draw(Stage.Picture);
                var now = show.Field.Count(p => p.Picture == ImpactPicture.Spark && p.Alpha > 0);
                if (isOwn && !isPlain)
                {
                    own++;
                    Assert.LessOrEqual(now, sparks);
                }
                if (isPlain && !isOwn) plain++;
            }
            Assert.Greater(own, 5);
            Assert.Greater(plain, 5);
            Assert.Less(show.Field.Count(p => p.Alpha > 0), show.Field.Length);
        }

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>The player wants no flashes: no light over the field, and nothing white.</summary>
        [Test]
        public void CalmEffectsHaveNoWhite()
        {
            float most = 0, calm = 0;
            foreach (var isCalm in new[] { false, true })
            {
                var fight = Fights.Start(2, setup => Attacks.Endless(setup));
                var screen = new WholeScreen(fight, isCalm, (float?)null, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
                var tap = Attacks.Tapping(fight);
                while (screen.Now < 8)
                {
                    tap();
                    screen.Next();
                    if (isCalm) Assert.IsFalse(screen.Effects.HasScreen);
                    for (var i = 0; i < screen.Effects.Over.Count; i++)
                        if (screen.Effects.Over.Quads[i].Layer == EffectLayer.Impact) (most, calm) = isCalm ? (most, Math.Max(calm, screen.Effects.Over.Quads[i].Core)) : (Math.Max(most, screen.Effects.Over.Quads[i].Core), calm);
                }
            }
            Assert.Greater(most, .8f);
            Assert.Less(calm, .15f);
        }
#endif
    }
}
