using System;
using Game.Sim;

namespace Game.Motion
{
    public enum MotionAction
    {
        Basic, Skill, Arts, TrueArts, SuperArts,
        /// <summary>The hero is struck.</summary>
        Hit,
        Victory, Ko,
    }

    /// <summary>The showcase before an ability (R88): "arts", "true" or "super", and its layers from the back to the front.</summary>
    public sealed class Showcase
    {
        internal Showcase(string kind, string[] layers) => (Kind, Layers) = (kind, layers);

        public string Kind { get; }
        public string[] Layers { get; }
    }

    /// <summary>The score sheet of one action: what is where at which second. Only data, so all fights may share it. The lists are to read.</summary>
    public sealed class MotionSheet
    {
        internal MotionSheet(MotionAction action, string? ability, double length, double start, double tail, double[] hits, double? gives)
        {
            Action = action;
            Ability = ability;
            Length = length;
            Start = start;
            Tail = tail;
            Hits = hits;
            Gives = gives;
            Moments = gives is { } at ? new[] { at } : hits;
        }

        public MotionAction Action { get; }

        /// <summary>"for": its row in config/skills.json. Null for the last three.</summary>
        public string? Ability { get; }
        public double Length { get; }

        /// <summary>The second at which the action of the sim begins.</summary>
        public double Start { get; }

        /// <summary>From here on anything else may begin.</summary>
        public double Tail { get; }

        /// <summary>Hit k of the sheet is hit k of the sim.</summary>
        public double[] Hits { get; }

        /// <summary>Only of an ability without hits: the second at which it brings its heal, its shield or whatever it brings.</summary>
        public double? Gives { get; }

        /// <summary>What has its tick in the sim: the hits, or else the second at which it gives.</summary>
        internal double[] Moments { get; }

        /// <summary>
        /// The second to be seen when it begins. The first line of "hit" and "ko" is still the stance before the blow, for less than a tick, and a hit-stop
        /// would hold him in it. So they begin with the drawing after it.
        /// </summary>
        internal double Opens
        {
            get
            {
                var next = BodyAt(Start) + 1;
                var isBlow = Action == MotionAction.Hit || Action == MotionAction.Ko;
                return isBlow && next < Body.Length && (Body[next].At - Start) * SimInfo.TicksPerSecond <= 1 ? Body[next].At : Start;
            }
        }

        /// <summary>Does any line show what it brings?</summary>
        internal bool HasGifts => Array.Exists(Effects, e => e.Gives);
        public Showcase? Showcase { get; internal set; }

        /// <summary>In the order of their time.</summary>
        public BodyLine[] Body { get; internal set; } = Array.Empty<BodyLine>();
        public WeaponLine[] Weapon { get; internal set; } = Array.Empty<WeaponLine>();
        public EffectLine[] Effects { get; internal set; } = Array.Empty<EffectLine>();
        public EnemyLine[] Enemy { get; internal set; } = Array.Empty<EnemyLine>();
        public LeanLine[] Lean { get; internal set; } = Array.Empty<LeanLine>();
        public CameraLine[] Camera { get; internal set; } = Array.Empty<CameraLine>();
        public VeilLine[] Dark { get; internal set; } = Array.Empty<VeilLine>();
        public VeilLine[] Flood { get; internal set; } = Array.Empty<VeilLine>();

        /// <summary>The place in <see cref="Body"/> of the line that counts then. The one before it is where he comes from.</summary>
        public int BodyAt(double seconds)
        {
            var at = 0;
            while (at + 1 < Body.Length && Body[at + 1].At <= seconds) at++;
            return at;
        }

        public WeaponState WeaponAt(double seconds)
        {
            var state = WeaponState.Whole;
            foreach (var line in Weapon)
                if (line.At <= seconds) state = line.State;
            return state;
        }
    }
}
