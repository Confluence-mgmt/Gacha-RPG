using System;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.Motion
{
    /// <summary>
    /// One object of motion.json, read by hand and not by reflection, so that IL2CPP has nothing to strip away (as in the frame player). What
    /// is wrong is said in words, with its place.
    /// </summary>
    internal readonly struct Row
    {
        /// <summary>Longer or farther than anything on a field, in seconds, widths, degrees or pixels.</summary>
        private const double Most = 100_000;

        private readonly JObject _row;
        private readonly string _where;

        private Row(JToken token, string where)
        {
            _where = where;
            _row = token as JObject ?? throw new FormatException($"{where}: must be an object");
        }

        public static Row Of(string json, string file)
        {
            JObject all;
            try { all = JObject.Parse(json); }
            catch (JsonException e) { throw new FormatException($"{file} is not JSON: {e.Message}", e); }
            return new Row(all, file);
        }

        public FormatException Fault(string what) => new FormatException($"{_where}: {what}");

        public bool Has(string name) => _row[name] != null;

        /// <summary>A key that nobody reads is a word that nobody follows: the picture would silently be another one.</summary>
        public void Knows(string[] keys)
        {
            foreach (var one in _row.Properties())
                if (Array.IndexOf(keys, one.Name) < 0) throw Fault($"nobody knows '{one.Name}'. Known: {string.Join(", ", keys)}");
        }

        public Row Object(string name) => new Row(Get(name), $"{_where}, {name}");

        public (string Name, Row Value)[] Objects(string name)
        {
            var all = Object(name);
            return all._row.Properties().Select(p => (p.Name, new Row(p.Value, $"{all._where}, {p.Name}"))).ToArray();
        }

        /// <summary>Left out: none.</summary>
        public Row[] List(string name)
        {
            if (!Has(name)) return Array.Empty<Row>();
            var where = $"{_where}, {name}";
            return Items(name).Select((item, i) => new Row(item, $"{where} {i + 1}")).ToArray();
        }

        public string Text(string name) => Get(name) is JValue { Type: JTokenType.String } value && ((string)value!).Length > 0 ? (string)value! : throw Fault($"'{name}' must be a text");

        public string? MaybeText(string name) => Has(name) ? Text(name) : null;

        public string[] Texts(string name)
        {
            var fault = Fault($"'{name}' must be a list of texts, with one at least");
            var texts = Items(name).Select(t => t is JValue { Type: JTokenType.String } value && ((string)value!).Length > 0 ? (string)value! : throw fault).ToArray();
            return texts.Length > 0 ? texts : throw fault;
        }

        /// <summary>One of these words.</summary>
        public T Word<T>(string name, params (string Word, T Means)[] words)
        {
            var word = Get(name) is JValue { Type: JTokenType.String } value ? (string)value! : throw Fault($"'{name}' must be a text");
            foreach (var one in words)
                if (one.Word == word) return one.Means;
            throw Fault($"nobody knows the {name} '{word}'. Known: {string.Join(", ", words.Select(w => w.Word))}");
        }

        public bool Flag(string name) => Has(name) && (_row[name] is JValue { Type: JTokenType.Boolean } value ? (bool)value : throw Fault($"'{name}' must be true or false"));

        public double Number(string name) => NumberIn(Get(name)) ?? throw Fault($"'{name}' must be a number");

        public double Number(string name, double least)
        {
            var number = Number(name);
            return number >= least ? number : throw Fault($"'{name}' is {Say(number)}, and must be {Say(least)} or more");
        }

        public float? Maybe(string name) => Has(name) ? (float)Number(name) : (float?)null;

        public float Or(string name, float otherwise) => Maybe(name) ?? otherwise;

        public double[] Numbers(string name)
        {
            var fault = Fault($"'{name}' must be a list of numbers");
            return Items(name).Select(n => NumberIn(n) ?? throw fault).ToArray();
        }

        public int Whole(string name, int least, int most)
        {
            var number = Number(name);
            return number == Math.Floor(number) && number >= least && number <= most ? (int)number : throw Fault($"'{name}' must be a whole number from {least} to {most}");
        }

        public static string Say(double number) => number.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        private JArray Items(string name) => Get(name) as JArray ?? throw Fault($"'{name}' must be a list");

        private JToken Get(string name) => _row[name] ?? throw Fault($"'{name}' is missing");

        /// <summary>A number too long for a long is a BigInteger in Newtonsoft, and only this cast takes both.</summary>
        private static double? NumberIn(JToken token)
        {
            if (token.Type != JTokenType.Integer && token.Type != JTokenType.Float) return null;
            var number = (double)token;
            return Math.Abs(number) <= Most ? number : (double?)null; // no number and endless neither
        }
    }
}
