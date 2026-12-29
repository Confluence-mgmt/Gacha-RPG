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

        private readonly Fighter _fighter;
        private readonly SetAction[] _sets;
        private readonly FigureAction[] _actions; // by their name only once: the name of a pose is new text each time
        private readonly FigureAction _dazed, _cast;
        private ActionConfig? _timed;
        private int[] _hits = Array.Empty<int>();

        public FighterFrames(Figure art, Fighter fighter)
        {
            if (art.Name != fighter.Id) throw new FormatException($"{fighter.Id} would wear the figure of {art.Name}"); // then he stays a plain shape
            _fighter = fighter;
            var poses = (Pose[])Enum.GetValues(typeof(Pose));
            _actions = new FigureAction[poses.Length];
            foreach (var pose in poses) _actions[(int)pose] = Of(Poses.Name(pose));
            (_dazed, _cast) = (Of(Dazed), Of(Cast));
            _sets = _actions.Concat(new[] { _dazed, _cast }).Select(a => art.Parts[0].Set.Actions[a.Name]).ToArray();

            FigureAction Of(string name) => art.Action(art.Has(name) ? name : "idle");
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

        /// <summary>For each picture of the screen. Makes no garbage but for a new action.</summary>
        public void Show(Pose pose, float ticks, bool isHelpless)
        {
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
                var config = Action.Hits.Count > 0 && does.Phase == ActionPhase.Performing ? _fighter.Unit.Config.ActionIn(does.Slot, does.InStance) : null;
                if (config != null && config != _timed) (_timed, _hits) = (config, Array.ConvertAll(config.Hits, h => h.AtTick));
                if (config != null && _hits.Length == 0) (Action, at) = (_cast, _actions.Length + 1);
                Frame = config == null || _hits.Length == 0 ? BlowClock.FrameOf(Action, ticks) : BlowClock.FrameOf(Action, ticks, _hits, config.DurationTicks);
            }
            IsDown = pose == Pose.Ko && Frame > Action.Frames / 2;
            var path = _sets[at].Path;
            Feet = path.Count == 0 ? default : path[Frame - 1];
            var shade = _sets[at].Shade;
            Shade = shade.Count == 0 ? 0 : shade[Frame - 1];
        }
    }
}
