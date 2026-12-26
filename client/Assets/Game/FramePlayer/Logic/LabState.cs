using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.FramePlayer
{
    /// <summary>What ArtLab shows and what its buttons do. The screen only draws it. A tool for builders, so its words are English.</summary>
    public sealed class LabState
    {
        /// <summary>2 is the fast battle, the slow ones are for looking at a motion.</summary>
        public static readonly IReadOnlyList<double> Speeds = new[] { 1, 0.5, 0.25, 0.1, 2 };

        /// <summary>How long the last frame stays before an action without a loop starts again.</summary>
        public const double Rest = 0.6;

        /// <summary>
        /// The canvas is 1080 wide. Thumb size: a figure 132 high, as high as a button that a thumb hits (44 points on a phone, client/README.md).
        /// Large: the frame nearly as wide as the screen.
        /// </summary>
        public const double LargeFrame = 1000, ThumbFigure = 132, FigureShare = 260.0 / 384;

        private readonly Func<string, Figure> _load;
        private double _rested;

        /// <summary>load: may throw. Then the lab says why and goes on with the others.</summary>
        public LabState(IReadOnlyList<string> units, Func<string, Figure> load)
        {
            Units = units;
            _load = load;
            if (units.Count > 0) PickUnit(units[0]);
        }

        public IReadOnlyList<string> Units { get; }
        public string? Unit { get; private set; }

        /// <summary>Null when there is no unit, or when this one cannot be read: see Fault.</summary>
        public ActionPlayer? Player { get; private set; }

        public string? Fault { get; private set; }
        public IReadOnlyList<string> Actions => Player?.Figure.Actions ?? Array.Empty<string>();
        public double Speed { get; private set; } = 1;
        public bool Paused { get; private set; }

        /// <summary>The frames before and after shine through.</summary>
        public bool OnionSkin { get; private set; }

        public bool LightGround { get; private set; }
        public bool ThumbSize { get; private set; }

        /// <summary>The last hit, effect or end, in words.</summary>
        public string Heard { get; private set; } = "";

        public void PickUnit(string unit)
        {
            if (!Units.Contains(unit)) throw new ArgumentException($"there is no unit '{unit}'");
            var before = Player?.Action?.Name;
            Unit = unit;
            Player = null;
            Fault = null;
            Heard = "";
            try { Player = new ActionPlayer(_load(unit)); }
            catch (Exception e)
            {
                Fault = e.Message;
                return;
            }
            Player.Happened += e => Heard = e.ToString();
            PickAction(before != null && Player.Figure.Has(before) ? before : Actions[0]);
        }

        public void PickAction(string action)
        {
            if (Player == null || !Player.Play(action)) throw new ArgumentException($"{Unit} has no action '{action}'");
            Heard = "";
            _rested = 0;
        }

        public void NextSpeed() => Speed = Speeds[(Speeds.ToList().IndexOf(Speed) + 1) % Speeds.Count];

        public void TogglePause() => Paused = !Paused;

        public void ToggleOnionSkin() => OnionSkin = !OnionSkin;

        public void ToggleGround() => LightGround = !LightGround;

        public void ToggleSize() => ThumbSize = !ThumbSize;

        /// <summary>One frame on or back, and it stands still there.</summary>
        public void Step(int by)
        {
            if (Player?.Action == null) return;
            Paused = true;
            _rested = 0;
            var frames = Player.Action.Frames;
            Player.Show((Player.Frame - 1 + by % frames + frames) % frames + 1);
        }

        public void Advance(double seconds)
        {
            if (Player == null || Paused) return;
            Player.Speed = Speed;
            Player.Advance(seconds);
            if (!Player.Ended) return;
            _rested += seconds;
            if (_rested >= Rest) PickAction(Player.Action!.Name);
        }

        /// <summary>The frames that shine through: the ones that play before and after this one, or null.</summary>
        public (int? Before, int? After) Ghosts
        {
            get
            {
                if (!OnionSkin || Player?.Action is not { } action) return (null, null);
                var frame = Player.Frame;
                return (frame > 1 ? frame - 1 : action.Loop && action.LoopFrom == 1 ? action.Frames : (int?)null,
                    frame < action.Frames ? frame + 1 : action.Loop ? action.LoopFrom : (int?)null);
            }
        }

        /// <summary>Units of the canvas, 1080 wide, for one pixel of the art. A boss has a canvas twice as large and comes out the same.</summary>
        public double Scale => Player == null ? 1 : (ThumbSize ? ThumbFigure / FigureShare : LargeFrame) / Player.Figure.Height;

        /// <summary>One line on what is seen.</summary>
        public string Words()
        {
            if (Units.Count == 0) return $"No units yet. Put a folder that the packer made into client/{UnitFolder.Root}";
            if (Player?.Action is not { } action) return $"{Unit}: {Fault}";
            var frame = Player.Frame;
            var what = action.Hits.Contains(frame) ? " HIT" : action.Smear == frame ? " smear" : "";
            return $"{Unit}, {action.Name}: frame {frame} of {action.Frames}{what}\n"
                + $"{action.Fps} a second{(action.Loop ? $", goes back to {action.LoopFrom}" : "")}, {ArtMemory.Text(ArtMemory.Bytes(Player.Figure))}{(ArtMemory.Warning(Player.Figure) == null ? "" : ", TOO MUCH")}\n"
                + (Heard.Length > 0 ? "Last: " + Heard : " ");
        }
    }
}
