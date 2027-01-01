using System;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.FramePlayer
{
    /// <summary>
    /// Reads one JSON file and says in plain words what is wrong with it. By hand and not by reflection, so that IL2CPP has
    /// nothing to strip away. Keys that nobody knows are passed over: a newer packer may write more.
    /// </summary>
    internal readonly struct Reading
    {
        private readonly string _where;

        private Reading(JToken token, string where)
        {
            Token = token;
            _where = where;
        }

        public JToken Token { get; }

        public static Reading Of(string json, string file)
        {
            try { return new Reading(JObject.Parse(json), file); }
            catch (JsonException e) { throw new FormatException($"{file} is not JSON: {e.Message}", e); }
        }

        public FormatException Fault(string what) => new FormatException($"{_where}: {what}");

        public bool Has(string name) => Token is JObject o && o[name] != null;

        public Reading Get(string name) => new Reading((Token as JObject)?[name] ?? throw Fault($"'{name}' is missing"), $"{_where}, {name}");

        public Reading[] List(string name)
        {
            var list = Get(name);
            if (!(list.Token is JArray array)) throw list.Fault("must be a list");
            return array.Select((item, i) => new Reading(item, $"{list._where} {i + 1}")).ToArray();
        }

        public (string Name, Reading Value)[] Entries(string name)
        {
            var all = Get(name);
            if (!(all.Token is JObject o)) throw all.Fault("must be an object");
            return o.Properties().Select(p => (p.Name, new Reading(p.Value, $"{all._where}, {p.Name}"))).ToArray();
        }

        public string Text(string name) => Get(name) is var at && at.Token is JValue { Type: JTokenType.String } value && ((string)value!).Length > 0
            ? (string)value! : throw at.Fault("must be a text");

        public bool Flag(string name) => Get(name) is var at && at.Token is JValue { Type: JTokenType.Boolean } value ? (bool)value : throw at.Fault("must be true or false");

        public int Whole(string name, int least, int most) => Get(name).Whole(least, most);

        public int Whole(int least, int most) => Token is JValue { Type: JTokenType.Integer } value && Number(value) >= least && Number(value) <= most
            ? (int)value : throw Fault($"must be a whole number from {least} to {most}");

        /// <summary>One number.</summary>
        public float Number(string name)
        {
            var at = Get(name);
            return at.Token.Type is JTokenType.Integer or JTokenType.Float && Math.Abs(Number(at.Token)) <= 1_000_000 ? (float)Number(at.Token) : throw at.Fault("must be a number");
        }

        /// <param name="usual">When the file does not say it.</param>
        public float Number(string name, float usual) => Has(name) ? Number(name) : usual;

        public double[] Numbers(string name, int count) => Get(name).Numbers(count);

        public double[] Numbers(int count)
        {
            var list = this;
            if (!(list.Token is JArray array) || array.Count != count || array.Any(n => n.Type != JTokenType.Integer && n.Type != JTokenType.Float))
                throw list.Fault($"must be {count} numbers");
            var numbers = array.Select(Number).ToArray();
            return numbers.All(n => Math.Abs(n) <= 1_000_000) ? numbers : throw list.Fault("is too large");
        }

        public int[] Wholes(string name, int count)
        {
            var list = Get(name);
            var numbers = Numbers(name, count);
            return numbers.All(n => n == Math.Floor(n)) ? numbers.Select(n => (int)n).ToArray() : throw list.Fault("must be whole numbers");
        }

        /// <summary>A number too long for a long is a BigInteger in Newtonsoft, and only this cast takes both.</summary>
        private static double Number(JToken token) => (double)token;
    }
}
