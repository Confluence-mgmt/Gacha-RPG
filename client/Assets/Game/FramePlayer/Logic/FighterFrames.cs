using System;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Fighter = Game.BattleView.Figure;

namespace Game.FramePlayer
{
    /// <summary>What one fighter with an animation.json shows in a picture of the fight: which action, which frame of it, and how far his feet are from his place.</summary>
    public sealed class FighterFrames
    {
        /// <summary>Beside the actions of 15.6, for heroes that move by code: he sways and does nothing, and he brings something and strikes nobody. A figure without them does as in idle.</summary>
        public const string Dazed = "dazed", Cast = "cast";

        /// <summary>Four who breathe in step look like one machine.</summary>
        private const int Apart = 11;

        /// <summary>A way of so many pixels needs a flight home, and it takes so many ticks.</summary>
        private const float Far = 6, Home = 6, Begins = 3;

        private readonly Fighter _fighter;
        private readonly SetAction[] _sets;
        private readonly float[] _rights; // of each: so far to the right of his place do its pictures go
        private readonly FigureAction[] _actions; // by their name only once: the name of a pose is new text each time
        private readonly FigureAction _dazed, _cast;
        private readonly PlaySheet?[] _plays;
        private readonly SetAction? _poses;
        private ActionConfig? _timed;
        private int[] _hits = Array.Empty<int>();
        private Pose _pose;
        private float _ticks;
        private ArtPoint _off; // so far from where he belongs was he when something else began
        private float _offAt, _offFor = Home;
        private bool _goesElsewhere, _isThere;

        public FighterFrames(Figure art, Fighter fighter)
        {
            if (art.Name != fighter.Id) throw new FormatException($"{fighter.Id} would wear the figure of {art.Name}"); // then he stays a plain shape
            _fighter = fighter;
            var poses = (Pose[])Enum.GetValues(typeof(Pose));
            _actions = new FigureAction[poses.Length];
            foreach (var pose in poses) _actions[(int)pose] = Of(Poses.Name(pose));
            (_dazed, _cast) = (Of(Dazed), Of(Cast));
            _plays = poses.Select(p => art.Parts[0].Set.Plays.TryGetValue(Poses.Name(p), out var play) ? play : null).ToArray();
            _poses = art.Parts[0].Set.Actions.TryGetValue(FrameSet.PlayAction, out var drawnPoses) ? drawnPoses : null;
            _sets = _actions.Concat(new[] { _dazed, _cast }).Select(a => art.Parts[0].Set.Actions[a.Name]).ToArray();
            _rights = _sets.Select(a => a.Pictures.Max(p => (float)((1 - p.PivotX) * p.Width))).ToArray();

            FigureAction Of(string name) => art.Action(art.Has(name) ? name : "idle");
        }

        /// <summary>Of the width of a figure, as the sheets of Motion count: from his middle to the edge at which a blow lands.</summary>
        private const float Edge = .68f;

        /// <summary>A plain blow is over in a moment, and everybody strikes them at his own place: for a scythe that swings out behind nobody goes before the face of another one.</summary>
        private const float InABlow = 2, WhileHeWaits = 12, WhenItIsWon = 80, WhileHeGathers = 50;

        /// <summary>Counted from where the fight has him: his slot, wherever that is.</summary>
        public static PlayRoom RoomOf(Fight fight, FieldLayout layout, Fighter figure, int target)
        {
            var place = fight.Place(layout, figure);
            // What of the field is seen now: where the camera stands near, that ends before the field does.
            float left = Math.Max(0, fight.Gate.View.InField(0, 0).X), right = Math.Min(layout.Width, fight.Gate.View.InField(layout.Width, 0).X);
            float pixel = place.Scale, ahead = place.Flipped ? right - place.X : place.X - left, near = PlayRoom.Usual.Near, deep = PlayRoom.Usual.Deep, tall = PlayRoom.Usual.Tall;
            if (target >= 0 && fight.Figures[target].IsEnemy != figure.IsEnemy)
            {
                var foe = fight.Place(layout, fight.Figures[target]);
                near = (((place.X - foe.X) * (place.Flipped ? -1 : 1)) - (Edge * foe.Width / 2) - figure.KeepsOff) / pixel;
                deep = Edge * foe.Width / pixel;
                tall = foe.Height / pixel;
            }
            return new PlayRoom(near, deep, ahead / pixel, (right - left - ahead) / pixel, place.FeetY / pixel, tall, figure.Goes, figure.Hops, figure.KeepsOff / pixel, figure.IsEnemy ? 0 : figure.Pose switch { Pose.Skill or Pose.Arts or Pose.TrueArts or Pose.SuperArts => WhileHeGathers, Pose.Victory => WhenItIsWon, Pose.Idle => WhileHeWaits, _ => InABlow });
        }

        public FigureAction Action { get; private set; } = null!;

        /// <summary>From 1.</summary>
        public int Frame { get; private set; }

        /// <summary>He lies there, or as good as.</summary>
        public bool IsDown { get; private set; }

        /// <summary>From his place to his feet, in pixels of the art, as the files look: below 0 is to the enemy.</summary>
        public ArtPoint Feet { get; private set; }

        /// <summary>And so far to the right of that lies the middle of his shadow: a staff or a ring may push him to the side of his canvas.</summary>
        public double Shade { get; private set; }

        /// <summary>He does an ability, and it has a play: then this is what he shows, and not Action and Frame (T-259).</summary>
        public PlayShot? Play { get; private set; }

        /// <summary>So far from his place his picture is to be laid. That of Feet has the way in it that Action has in its pictures already.</summary>
        public ArtPoint Way { get; private set; }

        /// <summary>He is on his way from somewhere else into this, so he was not where his play was before.</summary>
        public bool IsFlying { get; private set; }

        /// <summary>Where he was so many ticks ago in the same play, for an after-image.</summary>
        public PlayShot PlayBefore(float ticks, in PlayRoom room, bool isCalm) => _plays[(int)_pose]!.At(_ticks - ticks, _hits, _timed!.DurationTicks, room, isCalm);

        /// <summary>So much higher his picture has to lie, or he would lean into the ground.</summary>
        public float LiftOf(in PlayShot shot, float up) => _plays[(int)_pose]!.LiftOf(shot, up);

        /// <summary>He strikes another one from here on: with the next picture he flies there, he is not there at once.</summary>
        public void GoElsewhere() => _goesElsewhere = true;

        /// <summary>A blow of his lands with the next picture: then there is no time to fly, wherever he comes from.</summary>
        public void BeThere() => _isThere = true;

        /// <summary>Is it the pose of this ability?</summary>
        public static bool Does(Pose pose, ActionSlot slot) => Poses.Of(slot, 0) is var first && (first == Pose.Basic1 ? pose >= Pose.Basic1 && pose <= Pose.Basic1 + 2 : pose == first);

        /// <summary>What flies from him in this moment, so many ticks ago. Null: nothing.</summary>
        public BoltShot? BoltBefore(float ticks, in PlayRoom room, bool isCalm)
        {
            if (Play == null || _plays[(int)_pose] is not { } play) return null;
            for (var i = 0; i < play.Bolts; i++)
                if (play.BoltAt(i, _ticks - ticks, _hits, _timed!.DurationTicks, room, isCalm) is { } bolt) return bolt;
            return null;
        }

        public void Show(Pose pose, float ticks, bool isHelpless) => Show(pose, ticks, isHelpless, PlayRoom.Usual, false);

        /// <summary>For each picture of the screen. Makes no garbage but for a new action.</summary>
        /// <param name="isCalm">The player wants less movement.</param>
        public void Show(Pose pose, float ticks, bool isHelpless, in PlayRoom room, bool isCalm)
        {
            var isNew = pose != _pose || (ticks < _ticks && ticks < Begins) || _goesElsewhere;
            _goesElsewhere = false;
            (_pose, _ticks, Play) = (pose, ticks, null);
            var at = (int)pose;
            Action = _actions[at];
            if (pose == Pose.Idle || pose == Pose.Move)
            {
                if (isHelpless) (Action, at) = (_dazed, _actions.Length);
                Frame = BlowClock.FrameOf(Action, ticks + (_fighter.Unit.Index * Apart));
            }
            else
            {
                var does = _fighter.Unit.Action;
                // The screen may let him gather before the sim begins (T-258): that is the beginning of the same play.
                var config = Action.Hits.Count == 0 ? null : does.Phase == ActionPhase.Performing && Does(pose, does.Slot) ? _fighter.Unit.Config.ActionIn(does.Slot, does.InStance) : _plays[at] != null ? Gathers(pose) : null;
                if (config != null && config != _timed) (_timed, _hits) = (config, Array.ConvertAll(config.Hits, h => h.AtTick));
                if (config != null && _plays[at] is { } play && play.Fits(_hits.Length)) Play = play.At(ticks, _hits, config.DurationTicks, room, isCalm);
                if (config != null && _hits.Length == 0) (Action, at) = (_cast, _actions.Length + 1);
                Frame = config == null || _hits.Length == 0 ? BlowClock.FrameOf(Action, ticks) : BlowClock.FrameOf(Action, ticks, _hits, config.DurationTicks);
            }
            IsDown = pose == Pose.Ko && Frame > Action.Frames / 2;
            var path = _sets[at].Path;
            var drawn = path.Count == 0 ? default : path[Frame - 1];
            var goes = Play is { } shot ? new ArtPoint(shot.X, shot.Up) : drawn;
            // What he has in his hands stays on the glass, in all the pictures of this action alike.
            if (Play == null && pose != Pose.Ko) goes = new ArtPoint(goes.X + Math.Min(0, PlaySheet.OnTheGlass(_rights[at], room)), goes.Y);
            // Cut off in the middle of a leap: he flies home, he is not there at once.
            if (isNew)
            {
                _off = _isThere || Math.Abs(Feet.X - goes.X) + Math.Abs(Feet.Y - goes.Y) < Far ? default : new ArtPoint(Feet.X - goes.X, Feet.Y - goes.Y);
                (_offAt, _offFor) = (ticks, Home);
                for (var i = _hits.Length - 1; i >= 0 && Play != null; i--)
                    if (_hits[i] > ticks) _offFor = Math.Min(Home, _hits[i] - ticks); // in the tick of a blow he is there
            }
            _isThere = false;
            var left = Math.Max(0, 1 - ((ticks - _offAt) / _offFor));
            left *= left;
            IsFlying = left > 0 && (_off.X != 0 || _off.Y != 0);
            var x = goes.X + (_off.X * left);
            if (left > 0 && _off.X != 0 && Play is { } there) x = _plays[(int)pose]!.Inside(there, (float)x, room);
            Feet = new ArtPoint(x, Math.Max(0, goes.Y + (_off.Y * left)));
            Way = Play != null ? Feet : new ArtPoint(Feet.X - drawn.X, Feet.Y - drawn.Y);
            var shade = _sets[at].Shade;
            Shade = Play is { } seen ? _poses!.Shade[seen.Pose - 1] * (seen.LooksBack ? -1 : 1) : shade.Count == 0 ? 0 : shade[Frame - 1];
        }

        private ActionConfig? Gathers(Pose pose) => pose switch
        {
            Pose.Skill => _fighter.Unit.Config.ActionIn(ActionSlot.Skill, false),
            Pose.Arts => _fighter.Unit.Config.ActionIn(ActionSlot.Arts, false),
            Pose.TrueArts => _fighter.Unit.Config.ActionIn(ActionSlot.TrueArts, false),
            Pose.SuperArts => _fighter.Unit.Config.ActionIn(ActionSlot.SuperArts, false),
            _ => null,
        };
    }
}
