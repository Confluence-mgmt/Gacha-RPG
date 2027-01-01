using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Game.BattleView;
using Game.Sim;
using Game.Sim.FromConfig;
using Game.UiKit;
using NUnit.Framework;

namespace Game.BattleOverlay.Tests
{
    /// <summary>T-219: names, words and numbers over the field, in whole fights of four against four in which everybody plays by himself.</summary>
    public sealed class LabelTests
    {
        /// <summary>What can be read stands alone: all that is over the field in one picture, by what it belongs to.</summary>
        private static readonly string[] OverTheField = { "Hits/", "Used ", "Gift ", "Enemy ", "Rules", "Boss", "Next blow", "Chain/", "Menu", "Speed", "Auto", "Way", "Last", "Loot/" };

        /// <summary>
        /// Names of whoever fights and of what he uses, words such as "Weak", numbers, bars and signs: none ever lies on another, from the first picture of a fight to its last, on three phones. Four
        /// against four in the Arena, and a crowd of four and then a boss, with Arts whenever they are ready.
        /// </summary>
        [Test, Combinatorial]
        public void NothingCoversANumber([Values(0, 1, 2)] int glass, [Values] Kind kind, [Values(1ul, 2ul)] ulong seed)
        {
            var desk = new Desk(Of(kind, seed), glass);
            var (numbers, names, plates, arts, crowded, wanted, nameless, jumps) = (0, 0, 0, 0, 0, 0, 0, 0);
            var were = new Dictionary<EnemyTag, (float X, float Y)>();
            desk.Fight.Ticked += () =>
            {
                for (var i = 0; i < desk.Fight.Events.Count; i++)
                    if (desk.Fight.Events[i] is { Type: BattleEventType.ActionStarted } e && e.Kind >= (int)ActionSlot.Arts && e.Kind <= (int)ActionSlot.SuperArts) arts++;
            };
            for (var i = 0; i < 60 * 60 && desk.Overlay.End.Phase != EndPhase.Word; i++)
            {
                desk.Picture();
                var all = Seen(desk);
                numbers += all.Count(a => a.Owner.StartsWith("Hits/", StringComparison.Ordinal) && a.Id.Contains("/Big") | a.Id.Contains("/Small") | a.Id.Contains("/Healed"));
                names += all.Count(a => a.Id.EndsWith("/Name", StringComparison.Ordinal) && a.Owner.StartsWith("Enemy ", StringComparison.Ordinal));
                plates += all.Count(a => a.Id.EndsWith("/Name", StringComparison.Ordinal) && a.Owner.StartsWith("Used ", StringComparison.Ordinal));
                if (all.Select(a => a.Owner).Distinct().Count(o => o.StartsWith("Hits/", StringComparison.Ordinal)) > 3) crowded++;
                foreach (var tag in desk.Overlay.Tags.Where(t => t.Figure.Unit.Present && t.Figure.Unit.Alive && t.Group.Alpha > .5f))
                {
                    wanted++;
                    if (!tag.Group.On) nameless++;
                    var place = desk.Fight.PlaceOnGlass(desk.Field, tag.Figure);
                    var now = (X: tag.Group.X - place.X, Y: tag.Group.Y - place.HeadY);
                    if (tag.Group.On && were.TryGetValue(tag, out var was) && Math.Abs(now.X - was.X) + Math.Abs(now.Y - was.Y) > 40) jumps++;
                    were[tag] = now;
                }
                AssertNoneLiesOnAnother(all, () => $"{kind} {seed} on {Desk.Glasses[glass].Name}, tick {desk.Fight.State.Tick}");
            }
            TestContext.Out.WriteLine($"{kind} {seed} on {Desk.Glasses[glass].Name}: {desk.Fight.State.Tick} ticks, {arts} Arts, numbers {numbers}, names {names}, items {plates}, pictures with more than three numbers {crowded}, enemies without their name {nameless} of {wanted}, names that jump {jumps}");
            Assert.LessOrEqual(nameless, wanted / 100, "a name gives way only where there is no place at all");
            Assert.Greater(numbers, 600, "a fight without numbers proves nothing");
            Assert.Greater(names, 600);
            Assert.Greater(plates, 60);
            Assert.Greater(arts, 3);
            Assert.Greater(crowded, 30);
        }

        /// <summary>
        /// Of our own health a number says what can be seen in the bar of the card: a fiftieth of it and more. Less than that is a scratch, and has none. Checked with every blow and every healing of a fight.
        /// </summary>
        [Test]
        public void WhatOneOfUsLosesIsSaidFromAFiftiethOn()
        {
            int said = 0, scratches = 0, unsaid = 0, quarter = 0;
            for (ulong seed = 1; seed <= 4; seed++)
            {
                var desk = new Desk(Fights.Start(seed, Fights.Saving));
                var fight = desk.Fight;
                var had = new Dictionary<(NumberKind, int), long>();
                long Sum(NumberKind kind, int target) => desk.Overlay.Numbers.Shown.Where(n => n.Kind == kind && n.Target == target).Sum(n => n.Sum);
                fight.Ticked += () =>
                {
                    var tick = Enumerable.Range(0, fight.Events.Count).Select(i => fight.Events[i])
                        .Where(e => e.Type is BattleEventType.Hit or BattleEventType.DamageOverTime or BattleEventType.Healed && e.Target >= 0 && e.Amount > 0 && !fight.Figures[e.Target].IsEnemy)
                        .GroupBy(e => (Kind: e.Type == BattleEventType.Healed ? NumberKind.Healed : NumberKind.Taken, e.Target));
                    foreach (var at in tick)
                    {
                        var most = fight.State.Units[at.Key.Target].MaxHealth;
                        var before = had.TryGetValue(at.Key, out var sum) ? sum : 0;
                        var now = Sum(at.Key.Kind, at.Key.Target);
                        if (at.All(e => e.Amount * 50 < most))
                        {
                            scratches++;
                            Assert.LessOrEqual(now, before, "a scratch");
                        }
                        else if (now >= at.Where(e => e.Amount * 50 >= most).Max(e => e.Amount))
                        {
                            said++;
                            if (at.All(e => e.Amount * 4 < most)) quarter++;
                        }
                        else unsaid++; // eight others were there, all as important
                    }
                    had.Clear();
                };
                while (!fight.IsOver)
                {
                    foreach (var n in desk.Overlay.Numbers.Shown) had[(n.Kind, n.Target)] = Sum(n.Kind, n.Target);
                    desk.Picture(1f / 60);
                }
            }
            TestContext.Out.WriteLine($"said {said}, of them under a quarter of the health {quarter}, scratches {scratches}, unsaid {unsaid}");
            Assert.IsTrue(quarter > 30 && scratches > 10 && unsaid <= said / 20);
        }

        /// <summary>
        /// The name of an enemy hangs two units into the place over a head: then the name of the item comes a little nearer to the head, and does not step aside by half its width. With the calmer letters that
        /// happened in half of all pictures (T-250). Where the gap is too low, or nothing is in the way, nothing changes.
        /// </summary>
        [TestCase(0, 0)]
        [TestCase(14, 7)]
        [TestCase(20, 0)]
        public void ANameSettlesIntoTheGapOverTheHead(float tall, float down)
        {
            var (board, berth, wants) = (new Board(), new Berth(210, 220, 230, true), new Box(630, 569, 312, 50));
            board.Clear(new Box(8, 8, 1064, 1200));
            if (tall > 0) board.Take(new Box(468, 557, 235, tall));
            board.Spare(new Box(700, 631, 100, 90)); // the face
            Assert.AreEqual(down, board.IntoGap(wants, 8));
            var box = berth.Put(board, wants, 0, gap: 8)!.Value;
            if (tall < 20) Assert.AreEqual(wants.Moved(0, down), box, "it stands over its hero");
            else Assert.AreNotEqual(wants, box, "no room: it goes to the nearest free place");
        }

        /// <summary>However far the name of the enemy hangs in, and wherever a face is: in the gap it lies on neither.</summary>
        [Test]
        public void InTheGapItLiesOnNoFace()
        {
            var settled = 0;
            for (var face = 600; face < 660; face++)
                for (var ends = 560; ends < 590; ends++)
                {
                    var (board, wants, head, name) = (new Board(), new Box(630, 569, 312, 50), new Box(700, face, 100, 90), new Box(468, ends - 62, 235, 62));
                    board.Clear(new Box(8, 8, 1064, 1200));
                    board.Take(name);
                    board.Spare(head);
                    // Also who stands there already goes before a face comes to him.
                    for (var last = 1; last <= 8; last++)
                        if (board.IntoGap(wants, 8, last) is > 0 and var kept)
                            Assert.That(Math.Min(head.Y - wants.Bottom - kept, wants.Y + kept - name.Bottom), Is.GreaterThanOrEqualTo(Board.KeptAir), $"{last} down, the face at {face}, the name ends at {ends}");
                    if (board.IntoGap(wants, 8) is var down && down <= 0) continue;
                    settled++;
                    var box = wants.Moved(0, down);
                    Assert.That(down, Is.LessThanOrEqualTo(8));
                    Assert.That(head.Y - box.Bottom, Is.GreaterThanOrEqualTo(Board.TightAir), $"on the face at {face}");
                    Assert.That(box.Y - name.Bottom, Is.GreaterThanOrEqualTo(Board.TightAir), $"on the name that ends at {ends}");
                }
            Assert.That(settled, Is.GreaterThan(100));
        }

        /// <summary>The gap opens and closes while he moves. Who stands over his hero keeps the step he has as long as it is free, and who stands aside does not hear of it (review of f8c0616d: it trembled).</summary>
        [Test]
        public void ItDoesNotTrembleAtTheEdgeOfTheGap([Values(true, false)] bool aside)
        {
            var (board, berth, wants) = (new Board(), new Berth(210, 220, 230, true), new Box(630, 569, 312, 50));
            Box Put(int picture, float ends, bool full)
            {
                board.Clear(new Box(8, 8, 1064, 1200));
                board.Take(new Box(468, ends - 62, 235, 62));
                if (full) board.Take(new Box(560, 620, 400, 80)); // something under it: there is no gap
                board.Spare(new Box(700, 631, 100, 90));
                return berth.Put(board, wants, picture, gap: 8)!.Value;
            }
            var first = Put(0, 571, aside);
            Assert.AreEqual(aside ? 0 : 7, aside ? 0 : first.Y - wants.Y, .01f);
            Assert.AreNotEqual(wants, first);
            for (var picture = 1; picture < 9; picture++) Assert.AreEqual(first, Put(picture, picture % 2 == 0 ? 571 : 570, false), "picture " + picture);
        }

        /// <summary>A name that had to go aside comes back over its own head as soon as that place is free for a while. A number stays where it is read.</summary>
        [Test]
        public void ADisplacedNameGoesBack([Values(true, false)] bool isName)
        {
            var (board, berth, wants) = (new Board(), new Berth(300, 300, 300, isName), new Box(400, 800, 200, 60));
            Box Put(bool blocked, double tick)
            {
                board.Clear(new Box(0, 0, 1080, 2000));
                if (blocked) board.Take(wants);
                return berth.Put(board, wants, tick) ?? throw new AssertionException("there is room enough");
            }
            Assert.AreEqual((wants.X, wants.Y), (Put(false, 0).X, Put(false, 0).Y));
            berth.Leave();
            var aside = Put(true, 1);
            Assert.IsNull(aside.Within(wants), "beside the one that stands there");
            Assert.AreEqual((aside.X, aside.Y), (Put(false, 5).X, Put(false, 5).Y), "not at once, or it would flicker");
            var after = Put(false, 40);
            Assert.AreEqual(isName ? (wants.X, wants.Y) : (aside.X, aside.Y), (after.X, after.Y));
        }

        /// <summary>The sum of an Arts has its last great hit in it. Both beside each other would say the same twice.</summary>
        [Test]
        public void ASumStandsWithoutItsLastGreatHit()
        {
            var went = 0;
            foreach (var kind in new[] { Kind.Arena, Kind.Crowd })
            {
                var desk = new Desk(Of(kind, 1));
                var runs = new HashSet<int>();
                bool HasGreat(int target) => desk.Overlay.Numbers.Shown.Any(n => n.Kind == NumberKind.Dealt && n.Target == target && (n.Flags & HitFlags.Critical) != 0);
                desk.Fight.Ticked += () =>
                {
                    for (var i = 0; i < desk.Fight.Events.Count; i++)
                    {
                        var e = desk.Fight.Events[i];
                        if (e.Type == BattleEventType.ActionStarted && e.Source is >= 0 and < 4 && e.Kind >= (int)ActionSlot.Arts && e.Kind <= (int)ActionSlot.SuperArts) runs.Add(e.ActionSerial);
                        // The dice give a great one too seldom, so each blow of an Arts is one here.
                        if (e.Type == BattleEventType.Hit && e.Target >= 4 && e.Amount > 0 && runs.Contains(e.ActionSerial)) desk.Overlay.Numbers.Show(NumberKind.Dealt, e.Target, e.Amount, HitFlags.Critical, desk.Fight.Clock.Time);
                    }
                };
                var before = new HashSet<int>();
                var known = new HashSet<Group>();
                for (var i = 0; i < 60 * 60 && !desk.Fight.IsOver; i++)
                {
                    desk.Picture();
                    var sums = desk.Overlay.Numbers.Shown.Where(n => n.Kind == NumberKind.Total).ToArray();
                    foreach (var sum in sums.Where(n => known.Add(n.Group) && before.Contains(n.Target)))
                    {
                        // Somebody else may strike him in the very tick in which these Arts end. That blow is not in their sum and stands there rightly.
                        var ended = Events(desk.Fight).Where(e => e.Type is BattleEventType.ActionFinished or BattleEventType.ActionCancelled && e.Target == sum.Target).Select(e => e.ActionSerial).ToArray();
                        if (Events(desk.Fight).Any(e => e.Type == BattleEventType.Hit && e.Target == sum.Target && !ended.Contains(e.ActionSerial))) continue;
                        went++;
                        Assert.IsFalse(HasGreat(sum.Target), $"{kind}, tick {desk.Fight.State.Tick}");
                    }
                    known.RemoveWhere(g => sums.All(n => n.Group != g));
                    before = new HashSet<int>(Enumerable.Range(0, desk.Fight.Figures.Count).Where(HasGreat));
                }
            }
            Assert.Greater(went, 3, "a fight without one proves nothing");

            static IEnumerable<BattleEvent> Events(Fight fight) => Enumerable.Range(0, fight.Events.Count).Select(i => fight.Events[i]);
        }

        /// <summary>A number or a name that comes new leaves the faces free: those of the heroes, of the enemies and of a giant.</summary>
        [Test]
        public void NewLabelsLeaveTheFacesFree([Values(Kind.Arena, Kind.Crowd)] Kind kind)
        {
            int come = 0, onAFace = 0;
            for (ulong seed = 1; seed <= 3; seed++)
            {
                var desk = new Desk(Of(kind, seed));
                var were = new HashSet<string>();
                for (var i = 0; i < 60 * 60 && desk.Overlay.End.Phase == EndPhase.Fighting; i++)
                {
                    desk.Picture();
                    var faces = desk.Fight.Figures.Where(f => f.Unit.Present && f.Unit.Alive).Select(f => (f.IsGiant, At: desk.Fight.PlaceOnGlass(desk.Field, f)))
                        .Select(f => f.IsGiant ? new Box(f.At.X - f.At.Height * .05f, f.At.HeadY, f.At.Height * .32f, f.At.Height * .3f) : new Box(f.At.X - f.At.Height * .23f, f.At.HeadY, f.At.Height * .46f, f.At.Height * .42f)).ToArray();
                    var labels = Seen(desk).Where(a => a.Owner.StartsWith("Hits/", StringComparison.Ordinal) || a.Owner.StartsWith("Used ", StringComparison.Ordinal)).GroupBy(a => a.Owner).ToArray();
                    foreach (var label in labels.Where(l => !were.Contains(l.Key)))
                    {
                        come++;
                        if (label.Any(part => faces.Any(f => f.Grown(-2).Within(part.Box) != null))) onAFace++;
                    }
                    were = new HashSet<string>(labels.Select(l => l.Key));
                }
            }
            TestContext.Out.WriteLine($"{kind}: {come} came, {onAFace} on a face");
            Assert.Greater(come, 100);
            Assert.LessOrEqual(onAFace, come / 10);
        }

        public enum Kind
        {
            /// <summary>Two teams of heroes.</summary>
            Arena,
            /// <summary>Four enemies at once, then a boss.</summary>
            Crowd,
            /// <summary>The same with the longest names there are and numbers of seven digits.</summary>
            LongWords,
        }

        internal static Fight Of(Kind kind, ulong seed) => kind == Kind.Arena ? Arena(seed) : Crowd(seed, kind == Kind.LongWords);

        internal static Fight Arena(ulong seed)
        {
            var config = Fights.Config;
            var (rules, setup) = ArenaSetup.Make(config, Team("u01 u02 u04 u05"), Team("u06 u04 u02 u05"), 5_000, 8_000);
            return new Fight(rules, setup, seed, "u01 u02 u04 u05 u06 u04 u02 u05".Split(' '), config.Combat.Auto.SoloSpeeds);
        }

        private static PlayerUnit[] Team(string ids, bool isLong = false)
        {
            var config = Fights.Config;
            var words = new FightWords(Fights.Texts(), config);
            return ids.Split(' ').Select((id, i) => config.Tables.UnitTable.All.First(u => u.Id == id) is var u ? new PlayerUnit
            {
                UnitId = id,
                UnitSlot = i,
                Auto = new AutoSetup { Modes = Enumerable.Repeat(AutoMode.On, AutoState.Slots).ToArray() },
                MaxHealth = u.Stats90.Hp * 6,
                Attack = u.Stats90.Atk * (isLong ? 40 : 1),
                Defense = u.Stats90.Def,
                Equipment = u.Slots.Select(s => config.Tables.EquipmentTable.All.Where(e => e.Type == s.Type && e.Stars <= s.Max).OrderByDescending(e => isLong ? Desk.Width(words.Table.Name("item." + e.Id), "small") : 0).FirstOrDefault()?.Id).ToArray(),
            } : throw new InvalidOperationException()).ToArray();
        }

        /// <summary>No stage of the config has more than three at once, but the next one may.</summary>
        private static Fight Crowd(ulong seed, bool isLong)
        {
            var config = Fights.Config;
            var order = new FightOrder("fire_giant_advanced", Team("u01 u02 u04 u05", isLong), seed);
            var start = order.Start(config);
            var waves = start.Setup.Waves;
            var few = waves[0].Enemies;
            var places = new[] { (14_000, 400), (14_400, 3_000), (16_500, 1_500), (16_800, 3_700) };
            var more = places.Select((at, i) => few[i % few.Length] with { StartX = at.Item1, StartY = at.Item2 }).ToArray();
            var last = waves[^1].Enemies.Take(1).Select(b => b with { Unit = b.Unit with { MaxHealth = b.Unit.MaxHealth * (isLong ? 60 : 2) } }).ToArray();
            var words = new FightWords(Fights.Texts(), config);
            var longest = config.Tables.EnemyTable.All.Select(e => e.Id).Where(id => !words.IsGiant(id)).OrderByDescending(id => Desk.Width(words.ShortNameOf(id), "small")).First();
            var ids = start.Figures.Take(4).Select(f => f.Id).Concat(Enumerable.Range(0, 4).Select(i => isLong ? longest : start.Figures[4 + (i % few.Length)].Id)).Append(start.Figures[^1].Id).ToArray();
            if (isLong) more = more.Select(e => e with { Unit = e.Unit with { MaxHealth = e.Unit.MaxHealth * 60 } }).ToArray();
            return new Fight(start.Rules, start.Setup with { Waves = new[] { new WaveSetup { Enemies = more }, new WaveSetup { Enemies = last } } }, seed, ids, config.Combat.Auto.SoloSpeeds);
        }

        internal static void AssertNoneLiesOnAnother(IReadOnlyList<(string Owner, string Id, Box Box)> all, string where) => AssertNoneLiesOnAnother(all, () => where);

        private static void AssertNoneLiesOnAnother(IReadOnlyList<(string Owner, string Id, Box Box)> all, Func<string> where)
        {
            for (var i = 0; i < all.Count; i++)
            {
                var one = all[i];
                for (var k = i + 1; k < all.Count; k++)
                    if (one.Box.Within(all[k].Box) != null && one.Owner != all[k].Owner) Assert.Fail($"{where()}: {one.Id} {one.Box} lies on {all[k].Id} {all[k].Box}");
            }
        }

        /// <summary>To whom each id belongs. Null: it is no thing that covers.</summary>
        private static readonly ConcurrentDictionary<string, string?> Owners = new ConcurrentDictionary<string, string?>();

        /// <summary>The groups in which something is that belongs to somebody, by how many marks each had: a card has none, and the pieces of it need not be made.</summary>
        private static readonly ConditionalWeakTable<Group, StrongBox<(int Marks, bool Has)>> Owned = new ConditionalWeakTable<Group, StrongBox<(int Marks, bool Has)>>();

        private static bool HasOwner(Group group)
        {
            var known = Owned.GetOrCreateValue(group);
            if (known.Value.Marks != group.Marks.Count) known.Value = (group.Marks.Count, group.Marks.Any(m => Owners.GetOrAdd(m.Id, OwnerOf) != null));
            return known.Value.Has;
        }

        private static string? OwnerOf(string id)
        {
            var kind = OverTheField.FirstOrDefault(o => id.StartsWith(o, StringComparison.Ordinal));
            // Light is no thing that covers, and a band that dims the field is behind its own words.
            if (kind == null || id == "Way/Band" || id.EndsWith("/Glow", StringComparison.Ordinal) || id.EndsWith("/Light", StringComparison.Ordinal)) return null;
            return kind.EndsWith(" ", StringComparison.Ordinal) || kind == "Hits/" ? (id + "/").Substring(0, (id + "/").IndexOf('/', kind.Length)) : kind;
        }

        /// <summary>The ink of all that is over the field: measured here from what is painted, and not asked of whoever placed it.</summary>
        internal static List<(string Owner, string Id, Box Box)> Seen(Desk desk)
        {
            var all = new List<(string, string, Box)>();
            foreach (var (p, alpha, _, scale) in desk.Overlay.Sheet.Painted(HasOwner))
            {
                if (alpha < .1f || !(Owners.GetOrAdd(p.Id, OwnerOf) is { } owner)) continue;
                all.Add((owner, p.Id, p.Kind == PieceKind.Word ? Ink(p, scale) : p.Box));
            }
            return all;
        }

        /// <summary>How paint.js writes it: capitals in the middle of the box, so high as the letters are, and the dark rim around them.</summary>
        internal static Box Ink(Piece p, float scale)
        {
            var role = Desk.Look.Role(p.Role);
            float wide = Desk.Width(p.Text, p.Role) * scale, high = role.Size * scale * .74f, rim = role.Outline == "" ? 0 : role.OutlineWidth;
            var x = p.Align == "left" ? p.Box.X : p.Align == "right" ? p.Box.Right - wide : p.Box.MiddleX - (wide / 2);
            return new Box(x - rim, p.Box.MiddleY - (high / 2) - rim, wide + (2 * rim), high + (2 * rim));
        }
    }
}
