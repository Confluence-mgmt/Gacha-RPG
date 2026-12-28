using System;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Game.FramePlayer
{
    /// <summary>
    /// A hero with drawings and score sheets (Motion) has no animation.json. For a page that only wants him to stand there, this makes one out of his own drawings: he breathes, and that is all.
    /// Never for a fight, there he moves by his sheets.
    /// </summary>
    public static class StandingDrawings
    {
        private const int Fps = 24;

        /// <summary>The text of an animation.json with "idle" in it. Throws FormatException when the files hold no such drawing.</summary>
        /// <param name="unit">Whose they have to be: nobody gets those of somebody else.</param>
        /// <param name="motion">motion.json</param>
        /// <param name="parts">motion_parts.json</param>
        /// <param name="feetX">The ground between the feet in each drawing: Body.FeetX, FeetY.</param>
        public static string Animation(string unit, string motion, string parts, int feetX, int feetY)
        {
            try
            {
                JObject places = JObject.Parse(parts), sheets = JObject.Parse(motion);
                if ((string?)sheets["unit"] != unit || (string?)places["unit"] != unit) throw new FormatException($"{unit} would wear the drawings of {sheets["unit"]}");
                JObject stands = (JObject)sheets["drawings"]!["idle"]!;
                var each = Fps / (int)stands["fps"]!;
                var sprites = stands["pictures"]!.Select(p => places["drawings"]![(string)p!]![0]!).ToArray();
                return new JObject
                {
                    ["fps"] = Fps,
                    ["pixels"] = true,
                    ["pivot"] = new JArray(feetX, feetY),
                    ["frame_size"] = sprites[0]["size"]!.DeepClone(),
                    ["atlases"] = new JArray(((JObject)places["atlases"]!).Properties().Select(a => new JObject { ["file"] = a.Name, ["size"] = a.Value.DeepClone() })),
                    ["actions"] = new JObject
                    {
                        ["idle"] = new JObject
                        {
                            ["frames"] = sprites.Length * each,
                            ["loop"] = true,
                            ["hits"] = new JArray(),
                            ["effects"] = new JArray(),
                            ["sprites"] = new JArray(sprites.SelectMany(s => Enumerable.Repeat(s, each)).Select(s => new JObject { ["atlas"] = s["atlas"]!.DeepClone(), ["rect"] = s["rect"]!.DeepClone(), ["offset"] = s["offset"]!.DeepClone() })),
                        },
                    },
                }.ToString();
            }
            catch (Exception e) when (e is Newtonsoft.Json.JsonException || e is NullReferenceException || e is ArgumentException || e is InvalidCastException || e is IndexOutOfRangeException)
            {
                throw new FormatException(string.Format(CultureInfo.InvariantCulture, "there is no standing drawing in these files: {0}", e.Message), e);
            }
        }
    }
}
