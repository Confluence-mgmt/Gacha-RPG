using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact
{
    /// <summary>One picture of a painting. They are all as large as the painting, a square, and lie on each other.</summary>
    public sealed class ShowcaseLayer
    {
        /// <summary>The light of it in so many places across and down.</summary>
        public const int Fine = 16;

        internal ShowcaseLayer(string file, float moves, float[] light)
        {
            (File, Moves, Light) = (file, moves, light);
            for (var i = 0; i < light.Length; i += 2) Covers += light[i] / (Fine * Fine);
        }

        /// <summary>Without ".png", beside the showcase.json.</summary>
        public string File { get; }

        /// <summary>So far it may go from its place against the layer behind it, as a share of the painting. Farther, and what it hides would be missed.</summary>
        public float Moves { get; }

        /// <summary>For the last gate of light: how much of each place is there and how much light it brings, the lowest row first.</summary>
        public float[] Light { get; }

        /// <summary>How much of the square is not clear.</summary>
        internal float Covers { get; }
    }

    /// <summary>The painting before one ability, from the back to the front.</summary>
    public sealed class Showcase
    {
        public const int MostLayers = 4;

        internal Showcase(float faceX, float faceY, ShowcaseLayer[] layers, float near = 1, (float X, float Y)? sign = null, ShowcaseLayer? aura = null, (float X, float Y)? look = null) =>
            (FaceX, FaceY, Layers, Near, Sign, Aura, Look) = (faceX, faceY, layers, near, sign, aura, look);

        /// <summary>The middle of the face, from the top left of the painting, 0 to 1. The look goes there.</summary>
        public float FaceX { get; }
        public float FaceY { get; }
        public IReadOnlyList<ShowcaseLayer> Layers { get; }

        /// <summary>So many times as large as it would be by itself in this step. 1 when the file says nothing.</summary>
        public float Near { get; }

        /// <summary>What the hero fights with, as a place of the painting: the lantern, the blade, the fist. It is on the glass with the face in every step. Null: framed by the face alone, as for Kaeda.</summary>
        public (float X, float Y)? Sign { get; }

        /// <summary>Where the close look of the superArts begins. Null: at the sign, and without one beside the breast, where Kaeda has her grip.</summary>
        public (float X, float Y)? Look { get; }

        /// <summary>The hero as a soft white shape, to shine behind in the color of the element. Null: copies of the figure do it, as for Kaeda, whose coat is light enough.</summary>
        public ShowcaseLayer? Aura { get; }

        internal IEnumerable<ShowcaseLayer> All => Aura == null ? Layers : Layers.Append(Aura);

        /// <summary>The first layer with something clear round it: only behind such a one an aura can be seen. Null: none.</summary>
        internal ShowcaseLayer? Figure => Layers.FirstOrDefault(l => l.Covers < .9f);
    }

    /// <summary>
    /// The showcase.json of a hero: a line for each step that has a painting. A step without one has the cut-in that everybody has, so a painting that
    /// comes later is a file and a line, and no code. How to make both: README.md.
    /// </summary>
    public sealed class ShowcaseBook
    {
        public const string FileName = "showcase.json";

        private const float LeastNear = .5f, MostNear = 2.5f;
        private const float MostMoves = 60f / 2048, UsualMoves = 10f / 2048;

        private static readonly (string Word, ActionSlot Level)[] Steps = { ("arts", ActionSlot.Arts), ("true", ActionSlot.TrueArts), ("super", ActionSlot.SuperArts) };

        private readonly Dictionary<ActionSlot, Showcase> _paintings;

        internal ShowcaseBook(Dictionary<ActionSlot, Showcase> paintings) => _paintings = paintings;

        /// <summary>Null: there is none, and today's cut-in comes.</summary>
        public Showcase? Of(ActionSlot level) => _paintings.TryGetValue(level, out var painting) ? painting : null;

        /// <summary>Its files, without those that two steps share.</summary>
        public IEnumerable<string> Files => _paintings.Values.SelectMany(p => p.All).Select(l => l.File).Distinct();

        /// <summary>Says each layer that shows this file.</summary>
        public void Hold(string file, Action<ShowcaseLayer> with)
        {
            foreach (var layer in _paintings.Values.SelectMany(p => p.All).Where(l => l.File == file)) with(layer);
        }

        /// <summary>This picture is not there: every step that needs it goes without a painting.</summary>
        public void Without(string file)
        {
            foreach (var step in _paintings.Where(p => p.Value.All.Any(l => l.File == file)).Select(p => p.Key).ToArray()) _paintings.Remove(step);
        }

        /// <summary>Throws FormatException with the place and the reason.</summary>
        public static ShowcaseBook Read(string json, string unit)
        {
            var file = unit + "/" + FileName;
            JObject all;
            try { all = JObject.Parse(json); }
            catch (JsonException e) { throw new FormatException($"{file} is not JSON: {e.Message}", e); }
            Knows(all, file, "unit", "arts", "true", "super");
            if ((string?)(all["unit"] as JValue) != unit) throw new FormatException($"{file}: 'unit' must be '{unit}'");
            var paintings = new Dictionary<ActionSlot, Showcase>();
            foreach (var (word, level) in Steps)
            {
                if (!(all[word] is { } step)) continue;
                var where = $"{file}, {word}";
                Knows(step, where, "face", "near", "sign", "look", "aura", "layers");
                if (!(step["face"] is JArray { Count: 2 } face)) throw new FormatException($"{where}: 'face' must be two numbers");
                if (!(step["layers"] is JArray { Count: > 0 } layers) || layers.Count > Showcase.MostLayers) throw new FormatException($"{where}: 'layers' must be 1 to {Showcase.MostLayers}");
                (float, float)? Place(string key) => !(step[key] is { } at) ? ((float, float)?)null : at is JArray { Count: 2 } two ? (Number(two[0], 0, 1, where + ", " + key), Number(two[1], 0, 1, where + ", " + key)) : throw new FormatException($"{where}: '{key}' must be two numbers");
                var near = step["near"] is { } times ? Number(times, LeastNear, MostNear, where + ", near") : 1;
                paintings.Add(level, new Showcase(Number(face[0], 0, 1, where + ", face"), Number(face[1], 0, 1, where + ", face"), layers.Select((l, i) => ReadLayer(l, $"{where}, layer {i + 1}")).ToArray(), near, Place("sign"), step["aura"] is { } aura ? ReadLayer(aura, where + ", aura") : null, Place("look")));
            }
            return new ShowcaseBook(paintings);
        }

        private static ShowcaseLayer ReadLayer(JToken layer, string where)
        {
            Knows(layer, where, "file", "from", "moves", "light");
            var name = Text("file");
            if (name.Any(c => !(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '_')) throw new FormatException($"{where}: 'file' is a name without a folder and without .png: '{name}'");
            Text("from"); // where it comes from, for whoever looks after it
            var light = Text("light");
            const int numbers = ShowcaseLayer.Fine * ShowcaseLayer.Fine * 2;
            if (light.Length != numbers * 2 || light.Any(c => Digit(c) < 0)) throw new FormatException($"{where}: 'light' must be {numbers * 2} digits, from app.py");
            var parts = new float[numbers];
            for (var i = 0; i < numbers; i++) parts[i] = ((Digit(light[i * 2]) * 16) + Digit(light[(i * 2) + 1])) / 255f;
            return new ShowcaseLayer(name, layer["moves"] is { } moves ? Number(moves, 0, MostMoves, where + ", moves") : UsualMoves, parts);

            string Text(string key) => (layer[key] as JValue)?.Value is string text && text.Length > 0 ? text : throw new FormatException($"{where}: '{key}' must be a text");
        }

        private static int Digit(char c) => c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : -1;

        private static float Number(JToken token, float least, float most, string where)
        {
            var number = token is JValue { Type: JTokenType.Integer } || token is JValue { Type: JTokenType.Float } ? (float)token : float.NaN;
            return number >= least && number <= most ? number : throw new FormatException($"{where}: must be a number from {least} to {most}");
        }

        /// <summary>A key that nobody reads is a wish that nobody follows.</summary>
        private static void Knows(JToken token, string where, params string[] keys)
        {
            if (!(token is JObject row)) throw new FormatException($"{where}: must be an object");
            foreach (var one in row.Properties())
                if (Array.IndexOf(keys, one.Name) < 0) throw new FormatException($"{where}: nobody knows '{one.Name}'. Known: {string.Join(", ", keys)}");
        }
    }
}
