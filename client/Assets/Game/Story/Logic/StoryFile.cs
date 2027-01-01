using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Game.Story
{
    /// <summary>config/story.json: who speaks at which stage, and with which words. What may stand in it: config/schemas/story.schema.json.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class StoryFile
    {
        public const string Path = "config/story.json";

        [JsonProperty("speakers", Required = Required.Always)] public IReadOnlyList<Speaker> Speakers { get; private set; } = Array.Empty<Speaker>();
        [JsonProperty("scenes", Required = Required.Always)] public IReadOnlyList<Scene> Scenes { get; private set; } = Array.Empty<Scene>();

        /// <summary>Fails when somebody in a scene is no speaker, or says something without standing there.</summary>
        public static StoryFile Parse(string json)
        {
            var file = JsonConvert.DeserializeObject<StoryFile>(json) ?? throw new FormatException("the story is empty");
            foreach (var scene in file.Scenes)
            {
                if (scene.When != Scene.Before && scene.When != Scene.After) throw new FormatException(scene.Id + ": before or after");
                if (scene.Lines.Count == 0) throw new FormatException(scene.Id + ": nobody says anything");
                foreach (var who in scene.Lines.Select(l => l.Who).Append(scene.Left).Append(scene.Right))
                    if (who != null && (who != scene.Left && who != scene.Right || file.Speakers.All(s => s.Id != who))) throw new FormatException(scene.Id + ": who is " + who + "?");
            }
            return file;
        }

        public Speaker Who(string id) => Speakers.First(s => s.Id == id);
    }

    [JsonObject(MemberSerialization.OptIn)]
    public sealed class Speaker
    {
        [JsonProperty("id", Required = Required.Always)] public string Id { get; private set; } = "";
        [JsonProperty("element", Required = Required.Always)] public string Element { get; private set; } = "";

        /// <summary>Null: there is none yet, and the sign of the element stands there.</summary>
        [JsonProperty("picture")] public Portrait? Picture { get; private set; }
    }

    /// <summary>A picture of the look, how large it is on a screen 1080 wide, and how far from its left edge the body stands.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class Portrait
    {
        [JsonProperty("id", Required = Required.Always)] public string Id { get; private set; } = "";
        [JsonProperty("width", Required = Required.Always)] public float Width { get; private set; }
        [JsonProperty("height", Required = Required.Always)] public float Height { get; private set; }
        [JsonProperty("middle", Required = Required.Always)] public float Middle { get; private set; }

        /// <summary>Where he begins and ends above the waist. Null: he may leave the glass, as the giants do, who are larger than it.</summary>
        [JsonProperty("from")] public float? From { get; private set; }
        [JsonProperty("to")] public float? To { get; private set; }
    }

    /// <summary>Who stands at the left is farther away: smaller, higher, and the other one is drawn over him.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class Behind
    {
        [JsonProperty("percent", Required = Required.Always)] public float Percent { get; private set; }
        [JsonProperty("up", Required = Required.Always)] public float Up { get; private set; }
    }

    [JsonObject(MemberSerialization.OptIn)]
    public sealed class Scene
    {
        public const string Before = "before", After = "after";

        [JsonProperty("stage", Required = Required.Always)] public string Stage { get; private set; } = "";
        [JsonProperty("when", Required = Required.Always)] public string When { get; private set; } = "";

        /// <summary>Who stands there. Null: nobody.</summary>
        [JsonProperty("left")] public string? Left { get; private set; }
        [JsonProperty("right")] public string? Right { get; private set; }
        /// <summary>Beside a giant, whose face needs the room: he keeps his place, though something of him leaves the glass.</summary>
        [JsonProperty("leftMayLeave")] public bool LeftMayLeave { get; private set; }
        [JsonProperty("leftBehind")] public Behind? LeftBehind { get; private set; }
        [JsonProperty("lines", Required = Required.Always)] public IReadOnlyList<Line> Lines { get; private set; } = Array.Empty<Line>();

        /// <summary>What the phone remembers it by.</summary>
        public string Id => Stage + "." + When;
    }

    [JsonObject(MemberSerialization.OptIn)]
    public sealed class Line
    {
        [JsonProperty("who", Required = Required.Always)] public string Who { get; private set; } = "";

        /// <summary>An id of strings/text/story.en.json.</summary>
        [JsonProperty("text", Required = Required.Always)] public string Text { get; private set; } = "";
    }
}
