using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// A color is multiplied onto a plate, as light and not as the numbers of a file (Unity: linear). On one that is painted dark already hardly anything is left: the drawer of a room was plain black, in our own pictures too, and nobody saw it before Unity's long run (T-272).
    /// So each page is held against this while it is written for the preview, in every part of the check. Most parts have no pictures (Git LFS): what the pictures hold stands here, and where they are EachPlateIsAsItSays compares.
    /// </summary>
    public sealed class PlateLight
    {
        /// <summary>What is darker than this and has no lighter or darker place by this much is a hole and no plate. Found by all pages: the faults reach 23, the darkest good one has 28.</summary>
        private const float Least = 26;

        /// <summary>Each picture that is stretched between its corners: the darkest and the brightest 20th of its points, and the middle of all. 0 to 255, the strongest of the three colors of a point. What can be seen through everywhere has none.</summary>
        private static readonly Dictionary<string, (int Dark, int Bright, int Middle)> Plates = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
        {
            ["bone"] = (0, 0, 0),
            ["edge_down"] = (0, 0, 0),
            ["arch"] = (81, 180, 150),
            ["arch-danger"] = (7, 235, 81),
            ["arch-danger_down"] = (3, 124, 42),
            ["arch_down"] = (39, 90, 77),
            ["arch_flat"] = (91, 144, 122),
            ["back"] = (32, 133, 99),
            ["back-button"] = (32, 133, 99),
            ["back-button_down"] = (11, 95, 54),
            ["back-button_flat"] = (39, 119, 84),
            ["back_down"] = (11, 95, 54),
            ["back_flat"] = (39, 119, 84),
            ["band"] = (255, 255, 255),
            ["band_points"] = (26, 248, 185),
            ["band_points-danger"] = (20, 183, 134),
            ["band_points-defense"] = (16, 174, 127),
            ["band_points-heal"] = (16, 128, 88),
            ["band_points-magic"] = (18, 193, 144),
            ["band_points-off"] = (17, 128, 76),
            ["band_points-physical"] = (20, 175, 129),
            ["band_points-support"] = (19, 141, 104),
            ["band_points-title"] = (17, 128, 91),
            ["bar"] = (6, 106, 28),
            ["bar_bottom"] = (24, 36, 29),
            ["bar_bottom-bar"] = (24, 36, 29),
            ["bar_fill"] = (145, 255, 204),
            ["bar_top"] = (19, 70, 42),
            ["bar_top-bar"] = (19, 70, 42),
            ["bar_top-panel"] = (19, 70, 42),
            ["button"] = (38, 195, 146),
            ["button-arena"] = (18, 195, 76),
            ["button-arena_down"] = (9, 106, 39),
            ["button-boots"] = (27, 228, 118),
            ["button-boots_down"] = (14, 119, 59),
            ["button-button"] = (25, 138, 97),
            ["button-button_down"] = (11, 106, 54),
            ["button-check"] = (23, 241, 100),
            ["button-check_down"] = (11, 123, 51),
            ["button-chosen"] = (45, 207, 108),
            ["button-chosen_down"] = (11, 165, 63),
            ["button-console"] = (44, 135, 99),
            ["button-console_down"] = (11, 99, 55),
            ["button-console_main"] = (44, 135, 99),
            ["button-console_main_down"] = (11, 99, 55),
            ["button-console_quiet"] = (34, 119, 65),
            ["button-console_quiet_down"] = (11, 76, 36),
            ["button-danger"] = (26, 174, 123),
            ["button-danger_down"] = (13, 104, 68),
            ["button-friend"] = (11, 240, 115),
            ["button-friend_down"] = (6, 122, 58),
            ["button-heal"] = (25, 138, 97),
            ["button-heal_down"] = (11, 106, 54),
            ["button-home"] = (11, 186, 69),
            ["button-home_down"] = (6, 101, 35),
            ["button-physical"] = (26, 166, 118),
            ["button-physical_down"] = (12, 104, 65),
            ["button-support"] = (25, 138, 97),
            ["button-support_down"] = (11, 106, 54),
            ["button_down"] = (16, 122, 82),
            ["button_flat"] = (48, 173, 141),
            ["call-main"] = (73, 255, 195),
            ["call-main_down"] = (48, 211, 154),
            ["card"] = (14, 82, 35),
            ["card-element_dark"] = (12, 204, 50),
            ["card-element_earth"] = (15, 182, 46),
            ["card-element_fire"] = (12, 205, 50),
            ["card-element_light"] = (11, 205, 50),
            ["card-element_water"] = (15, 204, 50),
            ["card-waiting"] = (11, 47, 31),
            ["card_podium"] = (12, 255, 119),
            ["card_ready"] = (18, 255, 116),
            ["disc"] = (35, 179, 137),
            ["disc-button"] = (34, 154, 102),
            ["disc-button_down"] = (20, 124, 57),
            ["disc-heal"] = (34, 154, 102),
            ["disc-heal_down"] = (20, 124, 57),
            ["disc-main"] = (36, 255, 196),
            ["disc-main_down"] = (21, 153, 106),
            ["disc-map"] = (34, 254, 141),
            ["disc-map_down"] = (19, 154, 79),
            ["disc-support"] = (34, 154, 102),
            ["disc-support_down"] = (20, 124, 57),
            ["disc_down"] = (21, 130, 76),
            ["disc_flat"] = (35, 162, 128),
            ["edge_chosen"] = (33, 255, 156),
            ["edge_metal"] = (9, 255, 192),
            ["element_dark-element_dark"] = (47, 246, 146),
            ["element_earth-element_earth"] = (37, 244, 125),
            ["element_fire-element_fire"] = (53, 252, 166),
            ["element_light-element_light"] = (64, 253, 191),
            ["element_water-element_water"] = (52, 251, 166),
            ["flag"] = (24, 235, 152),
            ["flag_down"] = (24, 168, 121),
            ["icon_arena-skill"] = (10, 248, 103),
            ["item"] = (33, 135, 95),
            ["item-defense"] = (34, 162, 111),
            ["item-heal"] = (24, 123, 75),
            ["item-magic"] = (37, 192, 135),
            ["item-physical"] = (36, 164, 113),
            ["item-support"] = (30, 146, 88),
            ["jewel_round"] = (17, 225, 77),
            ["jewel_stone"] = (3, 253, 126),
            ["land-banner"] = (25, 244, 127),
            ["land2-banner"] = (5, 99, 43),
            ["land3-banner"] = (16, 217, 89),
            ["line"] = (255, 255, 255),
            ["main"] = (38, 195, 146),
            ["main-main"] = (49, 255, 210),
            ["main-main_down"] = (35, 212, 162),
            ["main_down"] = (16, 122, 82),
            ["main_flat"] = (48, 173, 141),
            ["panel"] = (13, 63, 29),
            ["panel-bar"] = (13, 63, 29),
            ["panel-button"] = (13, 63, 29),
            ["panel-chosen"] = (13, 63, 29),
            ["panel-danger"] = (13, 63, 29),
            ["panel-heal"] = (13, 63, 29),
            ["panel-hue_equip"] = (13, 63, 29),
            ["panel-hue_fight"] = (13, 63, 29),
            ["panel-hue_people"] = (13, 63, 29),
            ["panel-hue_quests"] = (13, 63, 29),
            ["panel-hue_shop"] = (13, 63, 29),
            ["panel-hue_summon"] = (13, 63, 29),
            ["panel-hue_units"] = (13, 63, 29),
            ["panel-off"] = (20, 59, 36),
            ["panel-panel"] = (13, 63, 29),
            ["panel-support"] = (13, 63, 29),
            ["panel-title"] = (13, 63, 29),
            ["panel-well"] = (10, 64, 25),
            ["pill"] = (28, 189, 145),
            ["pill-chosen"] = (32, 194, 117),
            ["pill-defense"] = (16, 178, 127),
            ["pill-heal"] = (16, 125, 88),
            ["pill-magic"] = (18, 197, 144),
            ["pill-physical"] = (20, 179, 129),
            ["pill-support"] = (19, 143, 103),
            ["pill-title"] = (21, 131, 89),
            ["pill-well"] = (10, 89, 26),
            ["pill_down"] = (19, 128, 98),
            ["place-banner"] = (91, 255, 187),
            ["popup"] = (23, 187, 54),
            ["popup-raised"] = (23, 187, 54),
            ["ribbon"] = (11, 244, 177),
            ["ribbon-danger"] = (12, 179, 129),
            ["ribbon-defense"] = (12, 170, 123),
            ["ribbon-heal"] = (12, 144, 86),
            ["ribbon-magic"] = (12, 190, 139),
            ["ribbon-physical"] = (12, 172, 124),
            ["ribbon-support"] = (12, 141, 101),
            ["row"] = (35, 93, 59),
            ["row-bar"] = (31, 71, 48),
            ["row-button"] = (33, 109, 64),
            ["row-chosen"] = (37, 104, 66),
            ["row-danger"] = (38, 112, 70),
            ["row-heal"] = (33, 96, 60),
            ["row-hue_equip"] = (34, 93, 58),
            ["row-hue_fight"] = (37, 108, 68),
            ["row-hue_people"] = (33, 93, 60),
            ["row-hue_quests"] = (33, 109, 64),
            ["row-hue_shop"] = (37, 103, 66),
            ["row-hue_summon"] = (35, 110, 66),
            ["row-hue_units"] = (32, 93, 57),
            ["row-off"] = (24, 73, 40),
            ["row-panel"] = (35, 93, 59),
            ["row-support"] = (38, 110, 68),
            ["row-title"] = (35, 93, 59),
            ["speech"] = (24, 219, 154),
            ["speech_down"] = (24, 165, 121),
            ["sticker"] = (222, 253, 237),
            ["sticker_down"] = (24, 184, 161),
            ["tab"] = (20, 127, 65),
            ["tab-book"] = (13, 239, 97),
            ["tab-book_down"] = (7, 131, 53),
            ["tab-equip"] = (13, 228, 84),
            ["tab-equip_down"] = (7, 130, 46),
            ["tab-home"] = (13, 184, 71),
            ["tab-home_down"] = (7, 104, 39),
            ["tab-shop"] = (13, 228, 76),
            ["tab-shop_down"] = (7, 130, 42),
            ["tab-summon"] = (13, 243, 98),
            ["tab-summon_down"] = (7, 134, 54),
            ["tab-tab"] = (20, 127, 65),
            ["tab-tab_down"] = (10, 77, 36),
            ["tab-units"] = (12, 193, 74),
            ["tab-units_down"] = (7, 112, 41),
            ["tab_on"] = (59, 175, 116),
            ["tab_on-book"] = (18, 239, 113),
            ["tab_on-chosen"] = (59, 175, 116),
            ["tab_on-equip"] = (15, 228, 102),
            ["tab_on-home"] = (19, 180, 95),
            ["tab_on-shop"] = (17, 228, 93),
            ["tab_on-summon"] = (19, 243, 107),
            ["tab_on-target_all"] = (19, 180, 95),
            ["tab_on-units"] = (12, 190, 95),
            ["title"] = (29, 168, 93),
            ["title-hue_equip"] = (31, 169, 90),
            ["title-hue_fight"] = (26, 182, 135),
            ["title-hue_people"] = (32, 170, 91),
            ["title-hue_quests"] = (31, 183, 136),
            ["title-hue_shop"] = (27, 169, 123),
            ["title-hue_summon"] = (29, 194, 143),
            ["title-hue_units"] = (32, 170, 97),
            ["title-panel"] = (29, 168, 93),
            ["title-title"] = (29, 168, 93),
            ["title-title_down"] = (10, 126, 49),
            ["title_down"] = (10, 126, 49),
            ["well"] = (229, 255, 251),
            ["window"] = (23, 165, 47),
        };

        /// <summary>The plates of a page that their color has made one dark field. What is one field by itself, such as a band, is meant so.</summary>
        public static IEnumerable<string> Lost(IReadOnlyList<Piece> pieces, Look look)
        {
            if (look.Name != Look.Plain) yield break; // the look of the tests has pictures of its own
            // free: a place that waits for somebody is a hollow and is meant to look like one (T-280).
            foreach (var p in pieces.Where(p => p.Kind == PieceKind.Picture && p.Tint != "" && p.Tint != "free" && !p.Cover && look.Slice(p.Picture) > 0))
            {
                if (!Plates.TryGetValue(p.Picture, out var has))
                {
                    yield return p.Id + ": nobody has measured " + p.Picture + ", see PlateLight.EachPlateIsAsItSays";
                    continue;
                }
                var c = look.Color(p.Tint);
                var color = Math.Max(c.R, Math.Max(c.G, c.B));
                float Left(int v) => 255 * (float)Number(Light(v / 255.0) * Light(color));
                if (has.Bright > has.Dark && Left(has.Bright) - Left(has.Dark) < Least && Left(has.Middle) < Least) yield return p.Id + ": " + p.Picture + " in the color " + p.Tint + " is one dark field. Paint it in that color (" + p.Picture + "-" + p.Tint + ", UiKit/Paint~/calm.py)";
            }
        }

        private static double Light(double v) => v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4);
        private static double Number(double v) => v <= .0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - .055;

        [Test]
        public void EachPlateIsAsItSays()
        {
            var look = KitFiles.Plain();
            var files = Directory.GetFiles(KitFiles.Assets, "*.png", SearchOption.AllDirectories).Where(f => f.Replace('\\', '/').Contains("/Resources/Looks/Plain/Pictures/")).ToLookup(f => Path.GetFileNameWithoutExtension(f)!);
            var wrong = new List<string>();
            foreach (var name in files.Select(f => f.Key).Where(n => look.Slice(n) > 0).OrderBy(n => n, StringComparer.Ordinal))
            {
                var file = File.ReadAllBytes(files[name].First());
                if (!KitFiles.IsPicture(file)) Assert.Ignore("the pictures are not here, only their pointers (Git LFS)");
                var (_, step, rows) = ReadableWords.Rows(file);
                var points = rows.SelectMany(r => Enumerable.Range(0, r.Length / step).Where(x => step < 4 || r[x * step + 3] > 200).Select(x => (int)Math.Max(r[x * step], Math.Max(r[x * step + 1], r[x * step + 2])))).OrderBy(v => v).ToArray();
                var (dark, bright, middle) = points.Length == 0 ? (0, 0, 0) : (points[points.Length / 20], points[points.Length * 19 / 20], (int)points.Average());
                if (!Plates.TryGetValue(name, out var says) || Math.Abs(says.Dark - dark) > 1 || Math.Abs(says.Bright - bright) > 1 || Math.Abs(says.Middle - middle) > 1) wrong.Add($"[\"{name}\"] = ({dark}, {bright}, {middle})");
            }
            CollectionAssert.IsEmpty(wrong, "write these lines into the list above");
        }

        /// <summary>A plate can also be painted as a hole. What is one even field by itself is meant so when it is not dark, such as a band; what can be seen through everywhere has no points here.</summary>
        [Test]
        public void NoPlateIsPaintedAsAHole() => CollectionAssert.IsEmpty(Plates.Where(p => !(p.Key is "bone" or "edge_down") && p.Value.Bright - p.Value.Dark < Least && p.Value.Middle < Least).Select(p => p.Key));

        [Test]
        public void ADarkPlateInADarkColorIsFound()
        {
            var look = KitFiles.Plain();
            Piece Plate(string picture, string tint) => new Piece("Drawer", PieceKind.Picture, new Box(0, 0, 500, 300)) { Picture = picture, Tint = tint, Counts = "box" };
            foreach (var tint in new[] { "well", "off" }) Assert.AreEqual(1, Lost(new[] { Plate("panel", tint) }, look).Count(), tint);
            foreach (var (picture, tint) in new[] { ("panel-well", ""), ("panel-off", ""), ("button", "off"), ("band", "shade"), ("card", "off") }) CollectionAssert.IsEmpty(Lost(new[] { Plate(picture, tint) }, look), picture + " " + tint);
        }
    }
}
