using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.FramePlayer;
using Game.Sim;
using Figure = Game.FramePlayer.Figure;

namespace Game.Effects
{
    /// <summary>One line of "effects" in animation.json, in the time of the fight.</summary>
    public sealed class EffectCue
    {
        internal EffectCue(EffectId id, float ticks, float until, int hit, int leads, float due, float right, float up)
        {
            Id = id;
            Ticks = ticks;
            Until = until;
            Hit = hit;
            Leads = leads;
            Due = due;
            Right = right;
            Up = up;
        }

        public EffectId Id { get; }

        /// <summary>When it begins: since the pose began, or since its hit.</summary>
        public float Ticks { get; }

        /// <summary>From its beginning to the next hit.</summary>
        public float Until { get; }

        /// <summary>Which hit of the action brings it, from 0. Below 0: it comes by itself.</summary>
        public int Hit { get; }

        /// <summary>What comes by itself leads to this hit of the action, and that one is due in the pictures so long after the pose began. Below 0: to none.</summary>
        public int Leads { get; }
        public float Due { get; }

        /// <summary>Its place, seen from the feet, in pixels of the art (FigurePlace.Scale). The pictures look to the left.</summary>
        public float Right { get; }
        public float Up { get; }
    }

    /// <summary>
    /// Which effects each figure of a fight has in each pose. They stand in the animation.json of the unit, and somebody without art has
    /// those of the stand-in for his element. All is read before the fight.
    /// </summary>
    public sealed class EffectBook
    {
        private static readonly EffectCue[] None = Array.Empty<EffectCue>();
        private static readonly Pose[] All = (Pose[])Enum.GetValues(typeof(Pose));

        private readonly EffectCue[][][] _cues;

        /// <param name="art">The figure of a unit by its id. Null: it has no art.</param>
        /// <param name="standIn">The animation.json for everybody else of this element, or null.</param>
        /// <param name="say">What nobody can draw. The fight goes on without it.</param>
        public EffectBook(Fight fight, Func<string, Figure?> art, Func<Element, string?> standIn, Action<string> say)
        {
            var known = new Dictionary<string, EffectCue[][]>();
            _cues = new EffectCue[fight.Figures.Count][][];
            for (var i = 0; i < _cues.Length; i++)
            {
                var figure = fight.Figures[i];
                var element = figure.Unit.Config.Element;
                var own = art(figure.Id);
                var name = own != null ? figure.Id : "stand-in " + element + " of " + figure.Body.Rows;
                // Art counts in its own pixels already. The one list for the stand-ins is written for a frame of 384, and they are of many sizes.
                var frame = own != null ? 0 : (figure.IsGiant ? FieldLayout.BossFrame : FieldLayout.Frame) * figure.Body.PlainScale;
                if (!known.TryGetValue(name, out var cues)) known.Add(name, cues = Read(own ?? StandIn(name, standIn(element)), frame, say));
                _cues[i] = cues;
            }
        }

        public EffectCue[] Of(int figure, Pose pose) => _cues[figure][(int)pose];

        private static Figure? StandIn(string name, string? json) => json == null ? null : Figure.Read(name, null, _ => json);

        /// <summary>The cues of each pose, in the order of their time.</summary>
        /// <param name="frame">How many pixels of the art its picture stands for. 0: as many as it has.</param>
        internal static EffectCue[][] Read(Figure? figure, float frame, Action<string> say)
        {
            var cues = new EffectCue[All.Length][];
            foreach (var pose in All) cues[(int)pose] = figure != null && figure.Has(Poses.Name(pose)) ? Read(figure, figure.Action(Poses.Name(pose)), frame, say) : None;
            return cues;
        }

        private static EffectCue[] Read(Figure figure, FigureAction action, float frame, Action<string> say)
        {
            var ticks = (float)SimInfo.TicksPerSecond / action.Fps;
            var read = new List<EffectCue>();
            foreach (var part in figure.Parts)
                foreach (var effect in part.Set.Actions[action.Name].Effects)
                {
                    if (!EffectId.TryRead(effect.Id, out var id))
                    {
                        say($"{figure.Name}, {action.Name}: nobody can draw the effect '{effect.Id}'");
                        continue;
                    }
                    // A hit of the pictures is a hit of the fight. What is written on its frame or after it belongs to it.
                    var hit = -1;
                    if (id.ComesWithTheHit) hit = Math.Max(0, action.Hits.Count(h => h <= effect.Frame) - 1);
                    var from = hit < 0 ? 1 : hit < action.Hits.Count ? action.Hits[hit] : effect.Frame;
                    var next = action.Hits.FirstOrDefault(h => h > effect.Frame);
                    var leads = hit < 0 && next > 0 ? action.Hits.Count(h => h < next) : -1;
                    var size = frame > 0 ? frame / part.Set.Width : 1;
                    read.Add(new EffectCue(id, Math.Max(0, effect.Frame - from) * ticks, ((next == 0 ? action.Frames : next) - effect.Frame) * ticks, hit, leads, (next - 1) * ticks,
                        (float)(part.Place.X + effect.Place.X) * size, (float)(part.Place.Y + effect.Place.Y) * size));
                }
            return read.OrderBy(c => c.Ticks).ToArray();
        }
    }
}
