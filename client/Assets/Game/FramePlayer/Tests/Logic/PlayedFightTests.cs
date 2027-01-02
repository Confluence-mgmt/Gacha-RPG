using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Config;
using Game.Impact;
using Game.Sim;
using Game.Sim.FromConfig;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.FramePlayer.Tests
{
    /// <summary>
    /// Whole fights with everything that holds the heroes of T-259 back or sends them somewhere: the stops of the hits (ImpactShow), the room on the glass, whom they strike, the way
    /// between two battles. Looked at is what lies on the glass in each picture: FrameLook only copies it.
    /// </summary>
    public sealed class PlayedFightTests
    {
        private const float Glass = 1080;
        private static readonly string[] Runners = { "u03", "u04", "u07", "u10" }, Throwers = { "u05", "u14" };
        private static readonly string[][] Parties = { new[] { "u03", "u04", "u07", "u10" }, new[] { "u05", "u14", "u02", "u08" }, new[] { "u15", "u10", "u05", "u04" } };
        private static readonly Lazy<GameConfig> Config = new Lazy<GameConfig>(() => ConfigLoader.Load(ConfigFiles.FromFolder(Path.Combine(DrawnUnits.Project, "../config"))));
        private static readonly Dictionary<string, Hero> Heroes = Parties.SelectMany(p => p).Distinct().ToDictionary(u => u, u => new Hero(u));

        private sealed class Hero
        {
            public Hero(string unit)
            {
                Art = UnitFolder.All(Path.Combine(DrawnUnits.Project, UnitFolder.Root)).Single(u => u.Name == unit).Read();
                Outlines = JObject.Parse(File.ReadAllText(Path.Combine(DrawnUnits.Project, UnitFolder.Root, unit, "animation.json")))["shapes"]!.Select(s => s["outline"]!.Select(p => ((float)p[0]!, (float)p[1]!)).ToArray()).ToArray();
            }

            public Figure Art { get; }
            public (float X, float Y)[][] Outlines { get; }
            public FrameSet Set => Art.Parts[0].Set;
        }

        /// <param name="isGiant">The last battle alone.</param>
        /// <param name="lives">So many times the health, of everybody: longer than any Arts.</param>
        internal static Fight Start(string[] party, ulong seed, int lives, bool isGiant, int level)
        {
            var units = Config.Value.Tables.UnitTable;
            var order = new FightOrder(FightOrder.TestStage, party.Select((id, slot) => units.FindById(id) is var u ? new PlayerUnit { UnitId = id, MaxHealth = u.Stats90.Hp * 20L, Attack = u.Stats90.Atk, Defense = u.Stats90.Def, UnitSlot = slot, Equipment = u.Slots.Select(_ => (string?)null).ToArray() } : null!).ToArray(), seed);
            var fight = order.Start(Config.Value);
            var setup = fight.Setup with { Waves = fight.Setup.Waves.Skip(isGiant ? fight.Setup.Waves.Length - 1 : 0).Select(w => w with { Enemies = w.Enemies.Select(e => e with { Unit = e.Unit with { MaxHealth = e.Unit.MaxHealth * lives } }).ToArray() }).ToArray() };
            var others = fight.Figures.Count - party.Length - setup.Waves.Sum(w => w.Enemies.Length);
            // The gauge fills sooner, and each saves for another ability: so all of them are seen.
            setup = setup with { Players = setup.Players.Select((p, i) => p with { Auto = p.Auto with { Arts = (Game.Sim.AutoArts)((i + level) % 3) }, Unit = p.Unit with { Actions = p.Unit.Actions.Select(a => a with { GaugeCostMilli = a.GaugeCostMilli / 2 }).ToArray() } }).ToArray() };
            fight = new Fight(fight.Rules, setup, seed, fight.Figures.Where((_, i) => i < party.Length || i >= party.Length + others).Select(f => f.Id).ToArray(), Config.Value.Combat.Auto.SoloSpeeds);
            fight.SkipMoment();
            return fight;
        }

        private sealed class Seen
        {
            public int Hits, Plays, Ghosts, Bolts, Waits, Turned, Held, Runs, Alone, FromHisPlace;
            public float Most, MostTurn;
            public List<string> Wrong { get; } = new List<string>();
            public HashSet<string> Poses { get; } = new HashSet<string>();
        }

        /// <summary>Plays one fight and looks at each picture of it.</summary>
        private static Seen Play(string[] party, ulong seed, int lives, int speed, int perSecond, bool isCalm, bool isDim, int seconds, bool isGiant = false)
        {
            var (seen, fight) = (new Seen(), Start(party, seed, lives, isGiant, (int)seed + speed + (perSecond / 30) + (isGiant ? 1 : 0)));
            var glass = perSecond == 30 ? 1440 : Glass; // the slow one is a tablet
            var layout = new FieldLayout(glass, 1920, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            fight.Gate.Fit(layout);
            for (var i = 1; i < speed; i++) fight.Clock.NextSpeed();
            var impact = new ImpactShow(fight, Config.Value.Impact!, Config.Value.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }) { ReducedFlashes = isDim, ReducedShake = isCalm };
            impact.Fit(layout);
            var light = new GhostLight();
            var shows = party.Select((id, i) => new FighterShow(Heroes[id].Art, fight.Figures[i], light)).ToArray();
            var struck = new int[party.Length];
            var target = new int[party.Length];
            var flew = new (float X, double Ticks)?[party.Length];
            fight.Ticked += () =>
            {
                // Whom he aimed at. Others may be struck with him, and when he falls the next one is the aim in this very tick.
                for (var i = 0; i < party.Length; i++)
                {
                    var struckNow = Enumerable.Range(0, fight.Events.Count).Select(e => fight.Events[e]).Where(e => e.Type == BattleEventType.Hit && e.Source == i).Select(e => (int)e.Target).ToArray();
                    if (struckNow.Length > 0) target[i] = struckNow.Contains(fight.Figures[i].Unit.Action.Target) ? fight.Figures[i].Unit.Action.Target : struckNow[0];
                }
            };
            for (var picture = 0; picture < seconds * perSecond && !fight.IsOver; picture++)
            {
                if (picture % (perSecond * 5) == 0)
                    for (var i = 0; i < party.Length; i++) fight.Press(new BattleInput(0, 0, i, InputAction.Skill));
                fight.Pass(1f / perSecond);
                for (var i = 0; i < party.Length; i++) Look(i);
                impact.Draw(1f / perSecond);
                while (impact.TakeSound(out _)) { }

                void Look(int i)
                {
                    var (show, figure, hero) = (shows[i], fight.Figures[i], Heroes[party[i]]);
                    var ticks = (float)Math.Max(0, fight.Clock.Time - figure.Late - figure.PoseSince);
                    show.Show(fight, layout, figure.Pose, ticks, figure.IsHelpless, 1, isCalm, isDim);
                    var (place, action, body) = (fight.Place(layout, figure), figure.Unit.Action, show.Body);
                    var does = action.Phase == ActionPhase.Performing && FighterFrames.Does(figure.Pose, action.Slot) ? figure.Unit.Config.ActionIn(action.Slot, action.InStance) : null;
                    var name = Poses.Name(figure.Pose);
                    var where = $"{party[i]} {name}, fight {seed}, speed {speed}, tick {fight.State.Tick}, {fight.State.Tick - action.StartTick} of it";
                    void Is(bool right, string what) { if (!right) seen.Wrong.Add(where + ": " + what); }

                    if (does == null) struck[i] = 0;
                    else if (fight.Moment.Kind == MomentKind.Between && action.NextHit < does.Hits.Length)
                    {
                        seen.Waits++;
                        // The blow that ended the battle is seen. Then he goes home.
                        if (fight.Clock.Time - fight.Moment.Since > 6) Is(show.Frames.Play == null, "the fight waits, and his play goes on");
                        if (fight.Clock.Time - fight.Moment.Since > 12)
                        {
                            // At home, or so far before it as what he holds would be cut by the edge of the glass behind him, and not a pixel farther (T-264).
                            var behind = hero.Set.Actions[body.Action!].Pictures.Max(p => (1 - p.PivotX) * p.Width) + ((place.X - glass) / place.Scale);
                            Is(Math.Abs(body.X) + body.Up < 1 || (body.Up < 1 && body.X < 0 && body.X >= -behind - 7), $"the fight waits, and he is not at home but at {body.X}, {body.Up}, with {behind:0} behind the glass");
                        }
                    }
                    if (show.Frames.Play is not { } play) { flew[i] = null; return; }

                    seen.Plays++;
                    seen.Poses.Add(party[i] + " " + name);
                    seen.Ghosts += show.Ghosts.Count(g => g.Action != null);
                    seen.Bolts = Math.Max(seen.Bolts, show.Bolts.Count(b => b.Action != null));
                    seen.MostTurn = Math.Max(seen.MostTurn, Math.Abs(body.Turn));
                    seen.Most = Math.Max(seen.Most, Math.Abs(body.X) + body.Up);

                    // As it lies on the glass: pressed, leaned, moved, in this order, as Unity does it under its holder.
                    var (sin, cos) = (Math.Sin(body.Turn * Math.PI / 180), Math.Cos(body.Turn * Math.PI / 180));
                    (double X, double Y) On(double x, double y) => (place.X + (place.Scale * (body.X + (cos * x * body.Wide) - (sin * y * body.High))), body.Up + (sin * x * body.Wide) + (cos * y * body.High));
                    var points = hero.Outlines[body.Frame - 1].Select(p => On(p.X, p.Y)).ToArray();
                    double left = points.Min(p => p.X), right = points.Max(p => p.X), low = points.Min(p => p.Y), top = place.FeetY - (points.Max(p => p.Y) * place.Scale);
                    Is(low >= Math.Min(0, hero.Outlines[body.Frame - 1].Min(p => p.Y)) - 1, $"{low:0} under the line");
                    if (Math.Abs(Math.Sin(play.Turn * Math.PI / 180)) > .07)
                    {
                        seen.Turned++;
                        var ahead = On(0, 100).X - On(0, 0).X;
                        Is(ahead * Math.Sin(play.Turn * Math.PI / 180) * (play.LooksBack ? 1 : -1) > 0, "he leans to the wrong side");
                    }
                    if (figure.Pose != Pose.SuperArts) // there he leaves it
                    {
                        var stands = points.Select(p => p.X - ((float)show.Frames.Feet.X * place.Scale)).ToArray();
                        Is(left >= Math.Min(0, stands.Min()) - 14, $"cut off on the left, {left:0}");
                        Is(right <= Math.Max(glass, stands.Max()) + 14, $"cut off on the right, {right:0}");
                        Is(top >= -6, $"cut off above, {top:0}");
                    }
                    Is(isDim ? show.Ghosts.All(g => g.Action == null) && show.Bolts.Skip(1).All(b => b.Action == null) : true, "he wants less flashing");
                    if (isCalm) Is(Math.Abs(body.Turn) < 15 && play.Ghosts == 0, "he wants less movement");
                    Is(Math.Abs((body.Wide * hero.Set.Width) - Math.Round(body.Wide * hero.Set.Width)) < .01 && Math.Abs((body.High * hero.Set.Height) - Math.Round(body.High * hero.Set.Height)) < .01, "pressed by parts of pixels");

                    if (does == null || does.Hits.Length == 0) return;
                    var hits = Array.ConvertAll(does.Hits, h => h.AtTick);
                    if (show.Bolts[0].Action != null) flew[i] = (place.X + (show.Bolts[0].X * place.Scale), fight.State.Tick + fight.Clock.Blend);
                    if (action.NextHit == struck[i]) return;
                    struck[i] = action.NextHit;
                    if (struck[i] == 0) return;
                    // In this very picture a blow landed: its number, its light and its sound come now.
                    var hit = hits[struck[i] - 1];
                    seen.Hits++;
                    if (figure.Late > 0) seen.Held++;
                    var wanted = hero.Set.Plays[name].At(hit, hits, does.DurationTicks, PlayRoom.Usual, isCalm);
                    Is(body.Frame == wanted.Pose && (body.Wide < 0 ? wanted.LooksBack : !wanted.LooksBack || figure.Goes < 1 || figure.KeepsOff > 0), $"hit {struck[i]} at {hit} lands, and he shows picture {body.Frame} and not {wanted.Pose}");
                    var foe = fight.Place(layout, fight.Figures[target[i]]);
                    float half = .34f * foe.Width, feet = place.X + ((float)show.Frames.Feet.X * place.Scale);
                    // Four skills fall in one tick here. One of them leads and goes to the enemy, and the others strike from where one sees them (T-264: Casting, Figure.Goes): his way is looked at, theirs is counted.
                    // He too stands so far beside an enemy (KeepsOff) that the head and the chest of both are seen, and who would strike from behind him does not turn round before him.
                    if (Runners.Contains(party[i]) && !isCalm) seen.Runs++;
                    // While nobody else has anything to do, it is he who leads, and then he is there: counted alone, a fight in which nobody ever goes to the enemy stayed green.
                    if (Runners.Contains(party[i]) && !isCalm && Enumerable.Range(0, party.Length).All(o => o == i || fight.Figures[o].Unit.Action.Phase == ActionPhase.None))
                    {
                        seen.Alone++;
                        Is(figure.Goes > .9f, $"hit {struck[i]}: he strikes alone, and has gone {figure.Goes:0.00} of his way");
                    }
                    if (Runners.Contains(party[i]) && !isCalm && (figure.Goes < 1 || (wanted.LooksBack && body.Wide > 0))) seen.FromHisPlace++;
                    else if (Runners.Contains(party[i]) && !isCalm)
                    {
                        Is(left <= foe.X + half + 12 + figure.KeepsOff && right >= foe.X - half - 12, $"hit {struck[i]}: he is at {left:0} to {right:0}, and whom he strikes at {foe.X - half:0} to {foe.X + half:0}");
                        Is(body.Wide < 0 ? feet <= foe.X + 30 : feet >= foe.X - 30, $"hit {struck[i]}: he stands at {feet:0}, has passed the middle of whom he strikes at {foe.X:0}, and strikes the air behind him");
                    }
                    // Seen up to half a tick before. Who works on an Arts stands further back (T-258), and his bolt does half of its way in that time.
                    if (Throwers.Contains(party[i]) && flew[i] is { } bolt && fight.State.Tick + fight.Clock.Blend - bolt.Ticks < 1) Is(Math.Abs(bolt.X - foe.X) < half + Math.Max(140, .6f * Math.Abs(place.X - foe.X)), $"hit {struck[i]}: what he threw is at {bolt.X:0}, and whom he strikes at {foe.X:0}");
                    flew[i] = null;
                }
            }
            impact.Stop();
            return seen;
        }

        [Test]
        public void EachBlowIsSeenWhereAndWhenItLands()
        {
            var all = new List<Seen>();
            foreach (var party in Parties)
                foreach (var (speed, perSecond) in new[] { (1, 60), (2, 60), (1, 30) })
                    foreach (var isGiant in new[] { false, true }) all.Add(Play(party, 7, 40, speed, perSecond, false, false, 60, isGiant));
            Say(all);
        }

        [Test]
        public void BetweenTwoBattlesHeWaitsAndThenGoesOn()
        {
            var all = new List<Seen>();
            foreach (var party in Parties)
                for (ulong seed = 1; seed < 7; seed++) all.Add(Play(party, seed, 1, (int)(seed % 2) + 1, 60, false, false, 90));
            Say(all);
            Assert.Greater(all.Sum(s => s.Waits), 100, "no battle ended in the middle of a blow");
        }

        [Test]
        public void LessFlashingAndLessShaking()
        {
            foreach (var party in Parties)
            {
                Seen usual = Play(party, 7, 40, 1, 60, false, false, 60), dim = Play(party, 7, 40, 1, 60, false, true, 60), calm = Play(party, 7, 40, 1, 60, true, false, 60);
                Say(new List<Seen> { usual, dim, calm });
                Assert.Greater(usual.Ghosts, 0);
                Assert.AreEqual(0, dim.Ghosts);
                Assert.AreEqual(0, calm.Ghosts);
                Assert.Less(calm.Most, .6f * usual.Most, "less way");
                Assert.Less(calm.MostTurn, .5f * usual.MostTurn, "less leaning");
                if (Throwers.Contains(party[0])) Assert.AreEqual((3, 1), (usual.Bolts, dim.Bolts));
            }
        }

        /// <summary>He holds an Arts already, and the sim still lets him strike as ever: what is seen is how he gathers for the Arts.</summary>
        [Test]
        public void WhoHoldsAnArtsGathersForIt()
        {
            var fight = Start(Parties[0], 7, 40, false, 1);
            var hero = fight.Figures[0];
            var show = new FighterShow(Heroes[hero.Id].Art, hero, new GhostLight());
            var looked = 0;
            for (var i = 0; i < 300; i++)
            {
                fight.Pass(1f / 30);
                if (hero.Unit.Action is not { Phase: ActionPhase.Performing, Slot: Game.Sim.ActionSlot.Basic }) continue;
                looked++;
                show.Show(fight, null, Pose.Arts, 6, false, 1, false, false);
                var arts = hero.Unit.Config.ActionIn(Game.Sim.ActionSlot.Arts)!;
                Assert.AreEqual(Heroes[hero.Id].Set.Plays["arts"].At(6, Array.ConvertAll(arts.Hits, h => h.AtTick), arts.DurationTicks, PlayRoom.Usual, false).Pose, show.Frames.Play?.Pose);
            }
            Assert.Greater(looked, 20);
        }

        /// <summary>After-images and bolts are light: the last gate knows of each, and when it says no they stay away, and he himself is there (ruling R85).</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void TheLastGateIsAsked(bool isFull)
        {
            var fight = Start(new[] { "u05", "u14", "u03", "u10" }, 7, 40, true, 1);
            var layout = new FieldLayout(Glass, 1920, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            fight.Gate.Fit(layout);
            var light = new GhostLight();
            var shows = fight.Figures.Take(4).Select(f => new FighterShow(Heroes[f.Id].Art, f, light)).ToArray();
            int seen = 0, away = 0;
            foreach (var show in shows) show.Darkened += () => away++;
            for (var picture = 0; picture < 60 * 40; picture++)
            {
                fight.Pass(1f / 60);
                if (isFull)
                {
                    fight.Gate.Paint(LightSheet.Flash).Lay(LightBox.Everywhere, 1, picture / 4 % 2);
                    fight.Gate.Shows();
                }
                foreach (var show in shows) show.Show(fight, layout, show.Figure.Pose, (float)Math.Max(0, fight.Clock.Time - show.Figure.PoseSince), false, 1, false, false);
                var ghosts = shows.Sum(s => s.Ghosts.Count(g => g.Action != null));
                var bolts = shows.Sum(s => s.Bolts.Count(b => b.Action != null));
                seen += ghosts + bolts;
                if (ghosts == 0) Assert.AreEqual(0, Known(LightSheet.Afterimages, LightBox.Everywhere), "the gate sees after-images that are not there");
                if (bolts == 0) Assert.AreEqual(0, Known(LightSheet.Bolts, LightBox.Everywhere), "the gate sees bolts that are not there");
                foreach (var show in shows)
                {
                    Assert.IsNotNull(show.Body.Action);
                    var place = fight.Place(layout, show.Figure);
                    foreach (var (sheet, one, size) in new[] { (LightSheet.Afterimages, show.Ghosts[0], 260), (LightSheet.Bolts, show.Bolts[0], 200) })
                    {
                        float x = place.X + (one.X * place.Scale), y = place.FeetY - (one.Up * place.Scale) - (sheet == LightSheet.Bolts ? 0 : 80);
                        if (one.Action == null || x < 100 || x > Glass - 100 || y < 100 || y > layout.FieldHeight - 100) continue; // on his way out of the glass
                        Assert.Greater(Known(sheet, LightBox.Around(x, y, size, size)), 0, $"{show.Figure.Id}: the gate does not know what is at {x:0}, {y:0}: {sheet}");
                    }
                }
            }
            // So much of these places the gate has under it, each with its real share.
            float Known(LightSheet sheet, LightBox box)
            {
                var map = ((LightMap[])typeof(LightGate).GetField("_shown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(fight.Gate)!)[(int)sheet];
                float all = 0;
                for (var i = 0; i < LightGate.Places; i++)
                    if (map.MiddlesX[i % LightGate.Columns] is var x && map.MiddlesY[i / LightGate.Columns] is var y && x >= box.Left && x <= box.Right && y >= box.Top && y <= box.Bottom) all += 1 - map.AllStays[i];
                return all;
            }
            TestContext.WriteLine($"{seen} shown, {away} times they had to go");
            Assert.Greater(seen, 100);
            // Four who leap at once are large light: now and then the gate says no by itself. It may not be the usual case, and with light all over the field it is a common one.
            if (isFull) Assert.Greater(away, 100);
            else Assert.Less(away, 100);
        }

        /// <summary>What nobody can play without Unity: the look asks with the settings of the player, his fight and his glass, and lays down what it gets.</summary>
        [Test]
        public void TheLookOnlyCopies()
        {
            var look = File.ReadAllText(Path.Combine(DrawnUnits.Project, "Assets/Game/FramePlayer/Fight/FrameLooks.cs"));
            StringAssert.Contains("_show.Show(_looks.Fight, _looks.Layout, shot.Pose, shot.Ticks, shot.IsHelpless, shot.Opacity, comfort.ReducedShake, comfort.ReducedFlashes);", look);
            StringAssert.Contains("Quaternion.Euler(0, 0, laid.Turn)", look);
            StringAssert.Contains("new Vector3(laid.X / UnitPictures.PixelsPerUnit, laid.Up / UnitPictures.PixelsPerUnit, behind * .001f)", look);
        }

        private static void Say(List<Seen> all)
        {
            var wrong = all.SelectMany(s => s.Wrong).ToArray();
            TestContext.WriteLine($"{all.Sum(s => s.Hits)} hits, {all.Sum(s => s.Runs)} at close quarters, {all.Sum(s => s.Alone)} of them alone, {all.Sum(s => s.FromHisPlace)} from his place, {all.Sum(s => s.Held)} held back, {all.Sum(s => s.Plays)} pictures of plays, {all.Sum(s => s.Ghosts)} after-images, {all.Sum(s => s.Waits)} waits, {all.Sum(s => s.Turned)} leaned; {all.SelectMany(s => s.Poses).Distinct().Count()} abilities; {all.Sum(s => s.FromHisPlace)} of {all.Sum(s => s.Runs)} blows of runners fall from his place");
            // The first two of each kind, and how many there are.
            var kinds = wrong.GroupBy(w => w.Substring(0, 4) + string.Concat(w.Substring(w.IndexOf(" of it: ", StringComparison.Ordinal) + 8).Where(c => !char.IsDigit(c) && c != '-')));
            if (wrong.Length > 0) Assert.Fail($"{wrong.Length} wrong:\n" + string.Join("\n", kinds.SelectMany(g => g.Take(2).Append($"    {g.Count()} of these"))));
        }
    }
}
