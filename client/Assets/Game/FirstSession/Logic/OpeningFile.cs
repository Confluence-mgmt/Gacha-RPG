using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Game.FirstSession
{
    /// <summary>config/opening.json: the first fight. What each number means: config/schemas/opening.schema.json.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class OpeningFile
    {
        public const string Path = "config/opening.json";

        [JsonProperty("stage", Required = Required.Always)] public string Stage { get; private set; } = "";
        [JsonProperty("seed", Required = Required.Always)] public ulong Seed { get; private set; }
        [JsonProperty("heroes", Required = Required.Always)] public IReadOnlyList<string> Heroes { get; private set; } = Array.Empty<string>();
        [JsonProperty("skill", Required = Required.Always)] public string Skill { get; private set; } = "";
        [JsonProperty("arts", Required = Required.Always)] public string Arts { get; private set; } = "";
        [JsonProperty("break", Required = Required.Always)] public string Break { get; private set; } = "";
        [JsonProperty("giant", Required = Required.Always)] public OpeningGiant Giant { get; private set; } = new OpeningGiant();
        [JsonProperty("gaugeGainBp", Required = Required.Always)] public int GaugeGainBp { get; private set; }
        [JsonProperty("firstLessonMs", Required = Required.Always)] public int FirstLessonMs { get; private set; }
        [JsonProperty("helpAfterMs", Required = Required.Always)] public int HelpAfterMs { get; private set; }
        [JsonProperty("endAfterMs", Required = Required.Always)] public int EndAfterMs { get; private set; }

        /// <summary>Fails when a lesson is about somebody who is not there.</summary>
        public static OpeningFile Parse(string json)
        {
            var file = JsonConvert.DeserializeObject<OpeningFile>(json) ?? throw new FormatException("the opening is empty");
            foreach (var who in new[] { file.Skill, file.Arts, file.Break })
                if (!file.Heroes.Contains(who)) throw new FormatException("the opening: " + who + " is not there");
            return file;
        }
    }

    [JsonObject(MemberSerialization.OptIn)]
    public sealed class OpeningGiant
    {
        [JsonProperty("health", Required = Required.Always)] public long Health { get; private set; }
        [JsonProperty("attackBp", Required = Required.Always)] public int AttackBp { get; private set; }
        [JsonProperty("breakBar", Required = Required.Always)] public long BreakBar { get; private set; }
        [JsonProperty("orbMs", Required = Required.Always)] public int OrbMs { get; private set; }
    }
}
