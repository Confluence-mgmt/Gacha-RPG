using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace Game.Strings
{
    /// <summary>Reads one JSON object of id and text, token by token. No reflection, so IL2CPP has nothing to strip.</summary>
    internal static class FlatJson
    {
        public static Dictionary<string, string> Read(string json, string what)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            // Without DateParseHandling.None a text that looks like a date is rewritten.
            using var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None };
            try
            {
                Expect(reader.Read() && reader.TokenType == JsonToken.StartObject, what, "is not an object");
                while (reader.Read() && reader.TokenType == JsonToken.PropertyName)
                {
                    var id = (string)reader.Value!;
                    Expect(reader.Read() && reader.TokenType == JsonToken.String, what, $"has no text for '{id}'");
                    Expect(result.TryAdd(id, (string)reader.Value!), what, $"has '{id}' twice");
                }
                Expect(reader.TokenType == JsonToken.EndObject, what, "ends too early");
                Expect(!reader.Read(), what, "goes on after its end");
            }
            catch (JsonException e) { throw new FormatException($"The {what} file is not JSON: {e.Message}", e); }
            return result;
        }

        private static void Expect(bool ok, string what, string problem)
        {
            if (!ok) throw new FormatException($"The {what} file {problem}");
        }
    }
}
