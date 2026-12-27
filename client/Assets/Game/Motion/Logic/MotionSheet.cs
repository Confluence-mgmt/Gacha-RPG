using System;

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
        internal MotionSheet(MotionAction action, string? ability, double length, double start, double tail, double[] hits)
        {
            Action = action;
            Ability = ability;
            Length = length;
            Start = start;
            Tail = tail;
            Hits = hits;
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
