using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Config;
using Game.Effects;
using Game.FramePlayer;
using Game.Motion;
using Game.Sim;
using ActionSlot = Game.Sim.ActionSlot;
using Element = Game.Sim.Element;
using Figure = Game.BattleView.Figure;

namespace Game.Impact.Tests
{
    /// <summary>
    /// A fight as the app plays it, from the finger to the picture: fingers, hands, the sim, the heroes with their drawings, effects, hits and cut-ins, in the order in which the scene calls them. Only the glass is missing.
    /// </summary>
    internal sealed class ArtsStage
    {
        public const float Picture = 1f / 60, CardY = 1600;
        public const string Giant = "fire_giant_advanced", Story = "s1_3";

        private static readonly Lazy<MotionSheets> Sheets = new Lazy<MotionSheets>(() => MotionSheets.Read(File.ReadAllText(InRepo("client/Assets/Art/Units/u01/Resources/Motion/u01/motion.json")), "u01"));
        private static readonly Lazy<PaintedBook> Book = new Lazy<PaintedBook>(() => PaintedBook.Read(File.ReadAllText(InRepo("client/Assets/Art/Effects/Resources/PaintedEffects/fire/painted.json"))));

        private readonly FighterShow?[] _heroes;

        /// <param name="height">Of the glass.</param>
        /// <param name="stage">Of the config. The heroes never fall, and an enemy only when <paramref name="enemiesFall"/>.</param>
        public ArtsStage(string stage, ulong seed, bool isAuto = false, CutInMode mode = CutInMode.Full, string[]? party = null, bool enemiesFall = false, bool isCalm = false, IFightSource? source = null, float height = 1920, float width = 1080)
        {
            var config = Fights.Config;
            var test = FightOrder.Test(config, seed);
            var units = test.Party.ToArray();
            if (party != null) units = units.Select((u, i) => u with { UnitId = party[i] }).ToArray();
            var fight = new FightOrder(stage, units, seed).Start(config);
            var setup = fight.Setup with
            {
                Players = fight.Setup.Players.Select(p => p with
                {
                    Unit = p.Unit with { MaxHealth = 100_000_000 },
                    Auto = isAuto ? p.Auto : new AutoSetup { Modes = Enumerable.Repeat(AutoMode.Off, AutoState.Slots).ToArray() },
                }).ToArray(),
                Waves = fight.Setup.Waves.Select(w => w with { Enemies = w.Enemies.Select(e => enemiesFall ? e : e with { Unit = e.Unit with { MaxHealth = 1_000_000_000_000 } }).ToArray() }).ToArray(),
            };
            if (!enemiesFall) setup = setup with { Waves = new[] { setup.Waves.Last() } };
            var ids = fight.Figures.Where(f => !f.IsEnemy).Select(f => f.Id).Concat(enemiesFall ? fight.Figures.Where(f => f.IsEnemy).Select(f => f.Id) : fight.Figures.Where(f => f.IsEnemy).Select(f => f.Id).TakeLast(setup.Waves[0].Enemies.Length)).ToArray();
            Fight = new Fight(fight.Rules, setup, seed, ids, config.Combat.Auto.SoloSpeeds, source);
            Layout = new FieldLayout(width, height, 0, Fight.Rules.Movement.FieldWidthMilli, Fight.Rules.Movement.FieldDepthMilli);
            Motion = new MotionShow(Fight, config, Sheet, _ => { });
            Bodies = new BodyShow(Fight, Motion, Sheet);
            Bodies.Fit(Layout, 1);
            Effects = new EffectShow(Fight, new EffectBook(Fight, Art, element => element == Element.Neutral ? null : File.ReadAllText(InRepo($"client/Assets/Art/Effects/Resources/StandInEffects/{element.ToString().ToLowerInvariant()}/animation.json")), _ => { }));
            Effects.Painted = new PaintedShow(Fight, Motion, Bodies, Book.Value, 0);
            Show = new ImpactShow(Fight, config.Impact!, config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = mode }, 0, Effects) { ReducedFlashes = isCalm };
            Show.Follow(Motion, Bodies);
            Show.Fit(Layout);
            Fight.SkipMoment();
            Hands = new Hands(Fight, Fight.Figures.Where(f => !f.IsEnemy).ToArray(), true);
            Hands.Called += (column, level, isSoon) => Show.Swipe(Hands.UnitOf(column), level, isSoon);
            Hands.Dropped += column => Show.Drop(Hands.UnitOf(column));
            Gestures = new Gestures((x, y) => y < CardY - 130 ? default : new TouchPlace(PlaceKind.Card, Column(x)), (x, y) => Column(x), Hands);
            var light = new GhostLight();
            _heroes = Fight.Figures.Select(f => Art(f.Id) is { } art ? new FighterShow(art, f, light) : null).ToArray();

            static int Column(float x) => Math.Min(3, Math.Max(0, (int)(x / 270)));
            static MotionSheets? Sheet(string id) => id == "u01" ? Sheets.Value : null;
        }

        public static FramePlayer.Figure? Art(string id)
        {
            var file = InRepo("client/Assets/Art/Units/") + id + "/animation.json";
            return File.Exists(file) ? FramePlayer.Figure.Read(id, null, _ => File.ReadAllText(file)) : null;
        }

        public Fight Fight { get; }
        public FieldLayout Layout { get; }
        public MotionShow Motion { get; }
        public BodyShow Bodies { get; }
        public EffectShow Effects { get; }
        public ImpactShow Show { get; }
        public Hands Hands { get; }
        public Gestures Gestures { get; }

        /// <summary>In seconds on a real clock, since the beginning.</summary>
        public double Now { get; private set; }

        /// <summary>So many bytes the fight and its show have made: the places are chosen while the time of the fight passes.</summary>
        public long Made { get; private set; }

        public FighterShow? HeroOf(int figure) => _heroes[figure];

        public void Fill(int hero, long milli) => Fight.State.Units[hero].Gauge.Milli = (int)milli;

        /// <summary>A finger that goes up by 150 in one picture.</summary>
        public void Flick(int hero)
        {
            float x = 135 + (270 * hero), y = CardY;
            Gestures.Down(hero, x, y);
            Gestures.Move(hero, x + 8, y - 70);
            Gestures.Up(hero, x + 15, y - 150);
        }

        /// <summary>The moment in a picture in which the real stage lays the figures: after the fight, before Impact.</summary>
        public Action? Laid { get; set; }

        /// <summary>One picture, in the order of the scene: the fight, the figures, the hits, and last the overlay with its hands.</summary>
        public void Next(float seconds = Picture)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            Fight.Pass(seconds);
            Made += GC.GetAllocatedBytesForCurrentThread() - before;
            for (var i = 0; i < _heroes.Length; i++)
            {
                var figure = Fight.Figures[i];
                if (Bodies.Of(i) != null || _heroes[i] is not { } hero) continue;
                var (pose, ticks) = figure.ShownAt(Fight.Clock.Time - figure.Late);
                hero.Show(Fight, Layout, pose, ticks, figure.IsHelpless, figure.OpacityAt(Fight.Clock.Time), false, Show.ReducedFlashes);
                figure.Drawn = (float)hero.Frames.Feet.X * FieldLayout.ArtPixel;
            }
            Laid?.Invoke();
            before = GC.GetAllocatedBytesForCurrentThread();
            Show.Draw(seconds);
            Made += GC.GetAllocatedBytesForCurrentThread() - before;
            while (Show.TakeSound(out _)) { }
            Gestures.Pass(seconds);
            Hands.Pass(seconds, column => Gestures.PullOf(column) > 0);
            Now += seconds;
        }

        /// <summary>Where a figure is seen: his body without his weapon, and his order.</summary>
        public (LightBox Box, int Order) Seen(int i)
        {
            var figure = Fight.Figures[i];
            var place = Fight.PlaceSeen(Layout, figure);
            if (figure.IsGiant)
            {
                float half = PaintedGiant.Wide / 2 * .9f, high = PaintedGiant.Wide * PaintedGiant.PictureHigh / PaintedGiant.PictureWide * .95f;
                return (new LightBox(place.X - half, place.FeetY - high, place.X + half, place.FeetY), place.Order);
            }
            if (figure.IsEnemy)
            {
                var (left, right, tall) = Casting.Drawn(figure);
                return (new LightBox(place.X - left, place.FeetY - tall, place.X + right, place.FeetY), place.Order);
            }
            var up = _heroes[i] is { } hero && Bodies.Of(i) == null ? (float)hero.Frames.Feet.Y * FieldLayout.ArtPixel : 0;
            if (Bodies.Of(i) is { } shot) return (new LightBox(shot.X - (place.Width / 2), shot.Y - place.Height, shot.X + (place.Width / 2), shot.Y), place.Order + shot.Order);
            return (new LightBox(place.X - (place.Width / 2), place.HeadY - up, place.X + (place.Width / 2), place.FeetY - up), place.Order);
        }

        /// <summary>How much of this one others hide who are drawn after him, 0 to 1.</summary>
        /// <param name="isUpper">Only of his upper half: his head and his chest.</param>
        public float HiddenShare(int i, Func<int, bool>? by = null, bool isUpper = false)
        {
            const int steps = 12;
            var (box, order) = Seen(i);
            if (isUpper) box = new LightBox(box.Left, box.Top, box.Right, (box.Top + box.Bottom) / 2);
            var before = new List<LightBox>();
            for (var other = 0; other < Fight.Figures.Count; other++)
            {
                if (other == i || !IsThere(other) || (by != null && !by(other))) continue;
                var (his, hisOrder) = Seen(other);
                if (hisOrder > order && his.Left < box.Right && his.Right > box.Left && his.Top < box.Bottom && his.Bottom > box.Top) before.Add(his);
            }
            if (before.Count == 0) return 0;
            var hidden = 0;
            for (var k = 0; k < steps * steps; k++)
            {
                float x = box.Left + ((box.Right - box.Left) * ((k % steps) + .5f) / steps), y = box.Top + ((box.Bottom - box.Top) * ((k / steps) + .5f) / steps);
                foreach (var his in before)
                {
                    if (x < his.Left || x > his.Right || y < his.Top || y > his.Bottom) continue;
                    hidden++;
                    break;
                }
            }
            return hidden / (float)(steps * steps);
        }

        public bool IsThere(int i) => Fight.Figures[i].Unit.Present && Fight.Figures[i].OpacityAt(Fight.Clock.Time) > .5f;

        public static string InRepo(string path) => Path.Combine(Fights.Project, path);
    }
}
