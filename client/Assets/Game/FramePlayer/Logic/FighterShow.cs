using System;
using Game.BattleView;
using Game.Sim;
using Fighter = Game.BattleView.Figure;

namespace Game.FramePlayer
{
    /// <summary>One picture as it lies under the holder of a figure: in pixels of the art from his place, as the files look (X below 0 is to the enemy), Turn in degrees against the clock.</summary>
    public readonly struct LaidPicture
    {
        public LaidPicture(string action, int frame, float x, float up, float turn, float wide, float high, float alpha) =>
            (Action, Frame, X, Up, Turn, Wide, High, Alpha) = (action, frame, x, up, turn, wide, high, alpha);

        /// <summary>Null: nothing is there.</summary>
        public string? Action { get; }

        /// <summary>From 1.</summary>
        public int Frame { get; }
        public float X { get; }
        public float Up { get; }
        public float Turn { get; }

        /// <summary>Below 0: mirrored. Both in whole pixels of his canvas.</summary>
        public float Wide { get; }
        public float High { get; }
        public float Alpha { get; }
    }

    /// <summary>
    /// What lies where in one picture of a fight, for a hero who moves by code: his body, his after-images and what flies from him. Plain C#, so that a played fight can be asked
    /// (PlayedFightTests); FrameLook copies it to the glass. Which pose he shows at which tick is said by <see cref="FighterFrames"/>.
    /// </summary>
    public sealed class FighterShow
    {
        public const int MostGhosts = 4, BoltParts = 3; // what flies, and two behind it

        /// <summary>After-images in the color of his element: so much of it in the picture.</summary>
        public const float GhostMix = .65f;

        // So much of them, so many ticks from one to the next, and none so close to him.
        private const float GhostAlpha = .4f, GhostEach = .8f, GhostNear = 5, BoltEach = .5f, BoltFades = .3f;

        /// <summary>So many ticks he still stands in the blow that ended a battle.</summary>
        private const float Ends = 5;

        private readonly FigureSet _art;
        private readonly GhostLight _light;
        private readonly float _bright;
        private int _serial = -1, _target = -1, _landed;
        private float _seen;
        private bool _isDark;
        private int _darkPose;

        /// <param name="light">One for all in the fight.</param>
        public FighterShow(Figure art, Fighter figure, GhostLight light)
        {
            (Figure, Frames, _light) = (figure, new FighterFrames(art, figure), light);
            var set = art.Parts[0].Set;
            _art = new FigureSet(set.Width, set.Height, set.Plays.Count > 0 ? set.Actions[FrameSet.PlayAction] : null, set.Actions.TryGetValue(FrameSet.BoltAction, out var bolt) ? bolt : null);
            var tint = PlainLooks.Of(figure.Unit.Config.Element);
            _bright = (.2126f * Brightest(tint.R)) + (.7152f * Brightest(tint.G)) + (.0722f * Brightest(tint.B));
            light.Add(this);
        }

        public Fighter Figure { get; }
        public FighterFrames Frames { get; }
        public LaidPicture Body { get; private set; }
        public LaidPicture[] Ghosts { get; } = new LaidPicture[MostGhosts];
        public LaidPicture[] Bolts { get; } = new LaidPicture[BoltParts];

        /// <summary>The after-images or the bolts of another one had to go, and he is drawn already.</summary>
        public event Action? Darkened;

        /// <summary>For each picture, when the fight has passed its time.</summary>
        /// <param name="fight">Null: nobody knows it yet. Then he has the room of the usual glass.</param>
        /// <param name="ticks">Since the pose began, less what the hits hold him back.</param>
        public void Show(Fight? fight, FieldLayout? layout, Pose pose, float ticks, bool isHelpless, float opacity, bool isCalm, bool isDim)
        {
            if (fight != null) (pose, ticks) = InTheSim(fight, pose, ticks);
            var room = fight != null && layout != null ? FighterFrames.RoomOf(fight, layout, Figure, _target) : PlayRoom.Usual;
            Frames.Show(pose, ticks, isHelpless, room, isCalm);
            var play = Frames.Play;
            Body = play is { } now ? Lay(now, (float)Frames.Way.X, (float)Frames.Way.Y, opacity, now.Wide, now.High)
                : new LaidPicture(Frames.Action.Name, Frames.Frame, Half((float)Frames.Way.X), Half((float)Frames.Way.Y), 0, 1, 1, opacity);

            if (_isDark && play?.Pose != _darkPose) _isDark = false; // until his next line
            var ghosts = play is { } seen && !isDim && !_isDark && !Frames.IsFlying ? Math.Min(MostGhosts, seen.Ghosts) : 0;
            for (var i = 0; i < MostGhosts; i++)
            {
                Ghosts[i] = default;
                if (i >= ghosts) continue;
                var before = Frames.PlayBefore((i + 1) * GhostEach, room, isCalm);
                if (Math.Abs(before.X - play!.Value.X) + Math.Abs(before.Up - play.Value.Up) > GhostNear)
                    Ghosts[i] = Lay(play.Value, before.X, before.Up, GhostAlpha * Figure.GhostShare * (1 - ((i + 1f) / (ghosts + 1))) * opacity, 1, 1);
            }
            for (var i = 0; i < BoltParts; i++)
            {
                Bolts[i] = default;
                if (_isDark || (i > 0 && isDim)) continue;
                if (Frames.BoltBefore(i * BoltEach, room, isCalm) is { There: > 0 } bolt) Bolts[i] = new LaidPicture(FrameSet.BoltAction, 1, bolt.X, bolt.Up, bolt.Turn, 1, 1, opacity * bolt.There * (1 - (i * BoltFades)));
            }
            if (fight != null && layout != null) _light.Ask(fight, layout, this);
        }

        /// <summary>
        /// The ticks of the sim and not those of the glass: between two battles the sim waits and the glass goes on. And whoever is held back by a blow shows at least the picture of the
        /// last hit that landed: nobody is stopped before his own blow, as in Motion (BodyShow.HeldAt, Waits).
        /// </summary>
        private (Pose, float) InTheSim(Fight fight, Pose pose, float ticks)
        {
            var action = Figure.Unit.Action;
            if (action.Phase != ActionPhase.Performing || !FighterFrames.Does(pose, action.Slot) || Figure.Unit.Config.ActionIn(action.Slot, action.InStance) is not { } config)
            {
                (_serial, _target) = (-1, -1);
                return (pose, ticks);
            }
            if (action.Serial != _serial) (_serial, _target, _seen, _landed) = (action.Serial, action.Target, 0, 0);
            bool lands = action.NextHit > _landed, isToCome = action.NextHit < config.Hits.Length;
            _landed = action.NextHit;
            if (lands) Frames.BeThere();
            if (_target != action.Target && (isToCome || lands))
            {
                _target = action.Target; // the first one fell: what is left goes to the next one
                Frames.GoElsewhere();
            }
            var waits = fight.Moment.Kind == MomentKind.Between ? (float)(fight.Clock.Time - fight.Moment.Since) : 0;
            // He ends the blow that ended the battle, waits at home, and goes on with the next ones.
            if (waits >= Ends && isToCome) return (Pose.Idle, waits - Ends);
            var natural = (float)Math.Max(0, fight.Clock.Time - Figure.Late - Figure.PoseSince);
            var now = fight.State.Tick - action.StartTick + fight.Clock.Blend - Figure.Late + waits;
            if (ticks > natural + .01f) now = Math.Max(now, ticks); // he had begun to gather before the sim let him (T-258)
            if (action.NextHit > 0) now = Math.Max(now, config.Hits[action.NextHit - 1].AtTick);
            if (waits > 0 && isToCome) now = Math.Min(now, config.Hits[action.NextHit].AtTick - 1);
            return (pose, _seen = Math.Max(_seen, now));
        }

        /// <summary>The gate said no.</summary>
        /// <param name="bolts">Also what flies from him.</param>
        internal void Darken(bool bolts = true)
        {
            var had = false;
            for (var i = 0; i < MostGhosts; i++) (had, Ghosts[i]) = (had || Ghosts[i].Action != null, default);
            for (var i = 0; i < BoltParts && bolts; i++) (had, Bolts[i]) = (had || Bolts[i].Action != null, default);
            if (!had) return;
            (_isDark, _darkPose) = (true, Frames.Play?.Pose ?? 0);
            Darkened?.Invoke();
        }

        /// <summary>How bright they are and where, for the last gate. Each covers what lies behind it.</summary>
        internal void Lay(LightMap sheet, LaidPicture[] pictures, in FigurePlace place)
        {
            foreach (var one in pictures)
            {
                if (one.Action == null) continue;
                float x = place.X + (one.X * (place.Flipped ? -place.Scale : place.Scale)), low = place.FeetY - (one.Up * place.Scale), wide = place.Width, high = place.Height; // himself, as in BodyShow, and not what he swings
                if (one.Action == FrameSet.BoltAction) (wide, high) = (_art.Bolt!.Pictures[0].Width * place.Scale, _art.Bolt.Pictures[0].Height * place.Scale);
                Lay(sheet, x - (wide / 2), x + (wide / 2), low - high, low, _bright, one.Alpha);
            }
        }

        /// <summary>A bolt is smaller than a place of the gate, so each place gets its share of it.</summary>
        private static void Lay(LightMap sheet, float left, float right, float top, float low, float light, float alpha)
        {
            for (var row = 0; row < LightGate.Rows; row++)
            {
                var high = Common(top, low, sheet.MiddlesY[row], sheet.High);
                for (var column = 0; high > 0 && column < LightGate.Columns; column++)
                {
                    var share = high * Common(left, right, sheet.MiddlesX[column], sheet.Wide);
                    if (share <= 0) continue;
                    sheet.LayShare(column, row, alpha * share, light * alpha * share);
                    if (sheet.MiddlesX[column] >= left && sheet.MiddlesX[column] <= right && sheet.MiddlesY[row] >= top && sheet.MiddlesY[row] <= low) sheet.LayMiddle(column, row, alpha, light * alpha);
                }
            }
        }

        /// <summary>So much of a place they have in common, 0 to 1.</summary>
        private static float Common(float from, float to, float middle, float wide) => Math.Max(0, Math.Min(to, middle + (wide / 2)) - Math.Max(from, middle - (wide / 2))) / wide;

        /// <summary>He leans about his soles while he stands and about his middle in the air, and nothing of him goes into the ground.</summary>
        private LaidPicture Lay(in PlayShot shot, float x, float up, float alpha, float wide, float high)
        {
            up = Half(up);
            float middle = PlayShot.MiddleAt(shot.Up), radians = shot.Turn * (float)(Math.PI / 180), lift = Frames.LiftOf(shot, up);
            var aside = middle * (float)Math.Sin(radians) * (shot.LooksBack ? -1 : 1);
            (wide, high) = ((float)Math.Round(wide * _art.Width) / _art.Width, (float)Math.Round(high * _art.Height) / _art.Height);
            return new LaidPicture(FrameSet.PlayAction, shot.Pose, Half(x) + aside, up + lift + (middle * (1 - (float)Math.Cos(radians))), shot.LooksBack ? -shot.Turn : shot.Turn, shot.LooksBack ? -wide : wide, high, alpha);
        }

        /// <summary>Half pixels of the art are whole ones of the glass.</summary>
        private static float Half(float value) => (float)Math.Round(value * 2) / 2;

        /// <summary>A white pixel in the color of an after-image, as light.</summary>
        private static float Brightest(float tint) => (float)Math.Pow(1 - GhostMix + (GhostMix * tint), 2.2);

        private sealed class FigureSet
        {
            public FigureSet(int width, int height, SetAction? play, SetAction? bolt) => (Width, Height, Play, Bolt) = (width, height, play, bolt);

            public int Width { get; }
            public int Height { get; }
            public SetAction? Play { get; }
            public SetAction? Bolt { get; }
        }
    }
}
