using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.FramePlayer
{
    public enum FrameEventKind
    {
        /// <summary>The strike lands on this frame.</summary>
        Hit,

        /// <summary>An effect starts on this frame.</summary>
        Effect,

        /// <summary>The last frame of an action without a loop has had its whole time. The figure stays on it.</summary>
        End,
    }

    /// <summary>Something that happens while an action plays.</summary>
    public sealed class FrameEvent
    {
        internal FrameEvent(FrameEventKind kind, string action, int frame, string effect, string at, ArtPoint place)
        {
            Kind = kind;
            Action = action;
            Frame = frame;
            Effect = effect;
            At = at;
            Place = place;
        }

        public FrameEventKind Kind { get; }
        public string Action { get; }

        /// <summary>From 1.</summary>
        public int Frame { get; }

        /// <summary>The id of the effect, such as "fx_fire_slash_m". Empty for the others.</summary>
        public string Effect { get; }

        /// <summary>The name of its place, such as "weapon". "pivot" when nothing else is said.</summary>
        public string At { get; }

        /// <summary>Seen from the ground point of the whole figure. FigureView.PlaceOf turns it into a place in the scene.</summary>
        public ArtPoint Place { get; }

        public override string ToString() => $"{Action} {Frame}: {Kind} {Effect}".TrimEnd();
    }

    /// <summary>One set of a figure and where it stands. Most units have one, a boss may have 2 or 3 (ruling R21).</summary>
    public sealed class FigurePart
    {
        internal FigurePart(FrameSet set, ArtPoint place, int depth)
        {
            Set = set;
            Place = place;
            Depth = depth;
        }

        public FrameSet Set { get; }

        /// <summary>Its ground point, seen from that of the figure.</summary>
        public ArtPoint Place { get; }

        /// <summary>The higher one is in front.</summary>
        public int Depth { get; }
    }

    /// <summary>One action of the whole figure, all parts together.</summary>
    public sealed class FigureAction
    {
        private static readonly FrameEvent[] Nothing = Array.Empty<FrameEvent>();
        private readonly FrameEvent[]?[] _events;

        internal FigureAction(string name, int fps, IReadOnlyList<(SetAction Action, ArtPoint Place)> parts)
        {
            var first = parts[0].Action;
            Name = name;
            Frames = first.Pictures.Count;
            Fps = fps;
            Loop = first.Loop;
            LoopFrom = first.LoopFrom;
            Smear = parts.Select(p => p.Action.Smear).FirstOrDefault(s => s != null);
            // Every part of a boss names the same strike, and it lands once.
            Hits = parts.SelectMany(p => p.Action.Hits).Distinct().OrderBy(h => h).ToArray();
            _events = new FrameEvent[Frames][];
            foreach (var row in Hits.Select(h => new FrameEvent(FrameEventKind.Hit, name, h, "", "pivot", default))
                .Concat(parts.SelectMany(p => p.Action.Effects.Select(e =>
                    new FrameEvent(FrameEventKind.Effect, name, e.Frame, e.Id, e.At, new ArtPoint(p.Place.X + e.Place.X, p.Place.Y + e.Place.Y)))))
                .GroupBy(e => e.Frame)) _events[row.Key - 1] = row.ToArray();
            End = new[] { new FrameEvent(FrameEventKind.End, name, Frames, "", "pivot", default) };
        }

        public string Name { get; }
        public int Frames { get; }
        public int Fps { get; }
        public bool Loop { get; }

        /// <summary>Where a loop goes back to: 1, and 13 for the victory of a unit.</summary>
        public int LoopFrom { get; }

        /// <summary>The frame with the drawn arc, only for attacks.</summary>
        public int? Smear { get; }

        public IReadOnlyList<int> Hits { get; }

        /// <summary>How long it takes once, at normal speed.</summary>
        public double Seconds => (double)Frames / Fps;

        /// <summary>When a frame begins, at normal speed. Frame 1 begins at 0.</summary>
        public double StartOf(int frame) => (frame - 1.0) / Fps;

        internal FrameEvent[] End { get; }

        internal FrameEvent[] EventsOn(int frame) => _events[frame - 1] ?? Nothing;
    }

    /// <summary>Everything that moves as one: a unit, or a boss with its parts. Only data, so many players may share it.</summary>
    public sealed class Figure
    {
        public const string PartsFileName = "parts.json";

        private readonly Dictionary<string, FigureAction> _actions;

        private Figure(string name, FigurePart[] parts)
        {
            Name = name;
            Parts = parts;
            var first = parts[0].Set;
            foreach (var part in parts.Skip(1))
            {
                if (part.Set.Fps != first.Fps) throw new FormatException($"{name}: {part.Set.Name} runs at {part.Set.Fps} frames a second and {first.Name} at {first.Fps}. All parts run on one clock");
                var different = first.Actions.Keys.Union(part.Set.Actions.Keys).FirstOrDefault(a =>
                    !first.Actions.TryGetValue(a, out var one) || !part.Set.Actions.TryGetValue(a, out var two)
                    || one.Pictures.Count != two.Pictures.Count || one.Loop != two.Loop || one.LoopFrom != two.LoopFrom);
                if (different != null) throw new FormatException($"{name}: '{different}' is not the same in {first.Name} and {part.Set.Name}. Each part needs every action, with as many frames and the same loop");
            }
            Actions = first.Actions.Keys.ToArray();
            _actions = Actions.ToDictionary(a => a, a => new FigureAction(a, first.Fps, parts.Select(p => (p.Set.Actions[a], p.Place)).ToArray()), StringComparer.Ordinal);
        }

        /// <summary>The name of its folder, such as "u01".</summary>
        public string Name { get; }

        public IReadOnlyList<FigurePart> Parts { get; }

        /// <summary>In the order of the file.</summary>
        public IReadOnlyList<string> Actions { get; }

        /// <summary>The canvas of its largest part.</summary>
        public int Height => Parts.Max(p => p.Set.Height);

        public bool Has(string action) => _actions.ContainsKey(action);

        /// <summary>Throws KeyNotFoundException with the names there are.</summary>
        public FigureAction Action(string name) => _actions.TryGetValue(name, out var action) ? action
            : throw new KeyNotFoundException($"{Name} has no action '{name}'. It has: {string.Join(", ", Actions)}");

        /// <summary>
        /// partsJson: the parts.json of a boss in parts, or null. setJson: gives the animation.json of a set by its name.
        /// Throws FormatException with the place and the reason.
        /// </summary>
        public static Figure Read(string name, string? partsJson, Func<string, string> setJson) => new Figure(name, partsJson == null
            ? new[] { new FigurePart(FrameSet.Read(setJson(name), name), default, 0) }
            : ReadParts(name, partsJson).Select(p => new FigurePart(FrameSet.Read(setJson(p.Set), p.Set), p.Place, p.Depth)).ToArray());

        /// <summary>The sets that a parts.json names, in its order.</summary>
        internal static IReadOnlyList<(string Set, ArtPoint Place, int Depth)> ReadParts(string name, string partsJson)
        {
            var file = Reading.Of(partsJson, $"{name}/{PartsFileName}");
            // Pixels as in animation.json: y goes down there.
            var parts = file.List("parts").Select(p => (Row: p, Set: p.Text("set"), Offset: p.Numbers("offset", 2), Depth: p.Whole("depth", -100, 100)))
                .Select(p => FrameSet.IsPlainName(p.Set) ? (p.Set, new ArtPoint(p.Offset[0], 0 - p.Offset[1]), p.Depth) : throw p.Row.Fault("'set' must be the name of a folder beside this file")).ToArray();
            if (parts.Length < 2 || parts.Length > 3) throw file.Fault("a boss has 2 or 3 parts (15.6)");
            if (parts.Select(p => p.Set).Distinct().Count() != parts.Length) throw file.Fault("the same set twice");
            if (parts.Select(p => p.Depth).Distinct().Count() != parts.Length) throw file.Fault("two parts have the same depth, so nobody knows which is in front");
            return parts;
        }
    }
}
