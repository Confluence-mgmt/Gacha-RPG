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
            ["back"] = (84, 236, 186),
            ["back-button"] = (84, 236, 186),
            ["back-button_down"] = (16, 201, 107),
            ["back-button_flat"] = (39, 119, 84),
            ["back_down"] = (16, 201, 107),
            ["back_flat"] = (39, 119, 84),
            ["band"] = (255, 255, 255),
            ["band_points"] = (34, 240, 179),
            ["band_points-danger"] = (25, 211, 147),
            ["band_points-defense"] = (23, 210, 138),
            ["band_points-heal"] = (21, 210, 100),
            ["band_points-magic"] = (25, 211, 153),
            ["band_points-off"] = (22, 211, 99),
            ["band_points-physical"] = (25, 211, 128),
            ["band_points-support"] = (25, 211, 116),
            ["band_points-title"] = (22, 210, 137),
            ["bar"] = (6, 106, 28),
            ["bar_bottom"] = (66, 111, 86),
            ["bar_bottom-bar"] = (66, 111, 86),
            ["bar_fill"] = (145, 255, 204),
            ["bar_top"] = (19, 70, 42),
            ["bar_top-bar"] = (19, 70, 42),
            ["bar_top-panel"] = (19, 70, 42),
            ["button"] = (38, 195, 146),
            ["button-arena"] = (18, 195, 76),
            ["button-arena_down"] = (9, 106, 39),
            ["button-boots"] = (27, 228, 118),
            ["button-boots_down"] = (14, 119, 59),
            ["button-button"] = (37, 236, 197),
            ["button-button_down"] = (18, 202, 123),
            ["button-check"] = (23, 241, 100),
            ["button-check_down"] = (11, 123, 51),
            ["button-chosen"] = (51, 216, 180),
            ["button-chosen_down"] = (13, 186, 103),
            ["button-console"] = (87, 241, 183),
            ["button-console_down"] = (20, 191, 111),
            ["button-console_main"] = (84, 226, 186),
            ["button-console_main_down"] = (16, 191, 108),
            ["button-console_quiet"] = (68, 193, 126),
            ["button-console_quiet_down"] = (16, 173, 98),
            ["button-danger"] = (47, 245, 195),
            ["button-danger_down"] = (17, 202, 108),
            ["button-friend"] = (11, 240, 115),
            ["button-friend_down"] = (6, 122, 58),
            ["button-heal"] = (39, 236, 135),
            ["button-heal_down"] = (11, 202, 76),
            ["button-home"] = (11, 186, 69),
            ["button-home_down"] = (6, 101, 35),
            ["button-physical"] = (44, 237, 169),
            ["button-physical_down"] = (13, 202, 97),
            ["button-support"] = (47, 240, 204),
            ["button-support_down"] = (13, 202, 94),
            ["button_down"] = (16, 122, 82),
            ["button_flat"] = (48, 173, 141),
            ["call-main"] = (92, 255, 203),
            ["call-main_down"] = (48, 205, 148),
            ["card"] = (33, 157, 72),
            ["card-element_dark"] = (12, 204, 50),
            ["card-element_earth"] = (15, 182, 46),
            ["card-element_fire"] = (12, 205, 50),
            ["card-element_light"] = (11, 205, 50),
            ["card-element_water"] = (15, 204, 50),
            ["card-waiting"] = (29, 94, 65),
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
            ["main-main"] = (58, 255, 216),
            ["main-main_down"] = (33, 191, 146),
            ["main_down"] = (16, 122, 82),
            ["main_flat"] = (48, 173, 141),
            ["panel"] = (41, 190, 86),
            ["panel-bar"] = (41, 190, 86),
            ["panel-button"] = (43, 178, 93),
            ["panel-chosen"] = (36, 178, 65),
            ["panel-danger"] = (42, 173, 89),
            ["panel-heal"] = (26, 145, 56),
            ["panel-hue_equip"] = (32, 184, 60),
            ["panel-hue_fight"] = (44, 182, 92),
            ["panel-hue_people"] = (33, 189, 62),
            ["panel-hue_quests"] = (41, 190, 91),
            ["panel-hue_shop"] = (42, 191, 83),
            ["panel-hue_summon"] = (41, 190, 92),
            ["panel-hue_units"] = (36, 189, 65),
            ["panel-off"] = (20, 59, 36),
            ["panel-panel"] = (41, 190, 86),
            ["panel-support"] = (35, 173, 68),
            ["panel-title"] = (40, 166, 87),
            ["panel-well"] = (32, 157, 71),
            ["pill"] = (28, 189, 145),
            ["pill-chosen"] = (30, 208, 142),
            ["pill-defense"] = (28, 208, 131),
            ["pill-heal"] = (22, 208, 95),
            ["pill-magic"] = (30, 208, 145),
            ["pill-physical"] = (29, 208, 121),
            ["pill-support"] = (27, 208, 109),
            ["pill-title"] = (28, 208, 130),
            ["pill-well"] = (16, 178, 88),
            ["pill_down"] = (19, 128, 98),
            ["place-banner"] = (91, 255, 187),
            ["popup"] = (68, 189, 103),
            ["popup-raised"] = (68, 189, 103),
            ["ribbon"] = (8, 239, 174),
            ["ribbon-danger"] = (10, 211, 144),
            ["ribbon-defense"] = (10, 210, 135),
            ["ribbon-heal"] = (10, 210, 101),
            ["ribbon-magic"] = (10, 211, 148),
            ["ribbon-physical"] = (10, 211, 126),
            ["ribbon-support"] = (10, 211, 115),
            ["row"] = (46, 184, 109),
            ["row-bar"] = (49, 129, 71),
            ["row-button"] = (50, 200, 120),
            ["row-chosen"] = (33, 130, 78),
            ["row-danger"] = (49, 184, 113),
            ["row-heal"] = (30, 115, 69),
            ["row-hue_equip"] = (30, 132, 71),
            ["row-hue_fight"] = (51, 164, 97),
            ["row-hue_people"] = (30, 139, 72),
            ["row-hue_quests"] = (49, 190, 114),
            ["row-hue_shop"] = (44, 168, 101),
            ["row-hue_summon"] = (49, 191, 116),
            ["row-hue_units"] = (33, 140, 78),
            ["row-off"] = (26, 108, 56),
            ["row-panel"] = (46, 184, 109),
            ["row-support"] = (36, 143, 85),
            ["row-title"] = (47, 189, 113),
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
            ["tab-tab"] = (61, 205, 138),
            ["tab-tab_down"] = (15, 179, 96),
            ["tab-units"] = (12, 193, 74),
            ["tab-units_down"] = (7, 112, 41),
            ["tab_on"] = (87, 255, 210),
            ["tab_on-book"] = (18, 239, 113),
            ["tab_on-chosen"] = (87, 255, 210),
            ["tab_on-equip"] = (15, 228, 102),
            ["tab_on-home"] = (19, 180, 95),
            ["tab_on-shop"] = (17, 228, 93),
            ["tab_on-summon"] = (19, 243, 107),
            ["tab_on-target_all"] = (19, 180, 95),
            ["tab_on-units"] = (12, 190, 95),
            ["title"] = (31, 205, 145),
            ["title-hue_equip"] = (32, 205, 100),
            ["title-hue_fight"] = (37, 212, 150),
            ["title-hue_people"] = (30, 205, 102),
            ["title-hue_quests"] = (30, 205, 148),
            ["title-hue_shop"] = (35, 205, 136),
            ["title-hue_summon"] = (35, 205, 152),
            ["title-hue_units"] = (29, 205, 106),
            ["title-panel"] = (31, 205, 145),
            ["title-title"] = (31, 205, 145),
            ["title-title_down"] = (10, 126, 49),
            ["title_down"] = (10, 126, 49),
            ["well"] = (229, 255, 251),
            ["window"] = (65, 175, 98),
            ["button-magic"] = (46, 249, 214),
            ["button-magic_down"] = (17, 202, 123),
            ["row-gold"] = (33, 129, 77),
            ["row-silver"] = (31, 123, 73),
            ["row-bronze"] = (36, 146, 87),
            ["head-panel"] = (114, 187, 154),
            ["field-panel"] = (42, 187, 75),
            ["head-hue_units"] = (76, 132, 104),
            ["field-hue_units"] = (31, 184, 58),
            ["head-hue_equip"] = (69, 122, 94),
            ["field-hue_equip"] = (28, 177, 53),
            ["head-hue_shop"] = (104, 170, 140),
            ["field-hue_shop"] = (41, 188, 72),
            ["head-hue_summon"] = (123, 197, 164),
            ["field-hue_summon"] = (41, 186, 79),
            ["head-hue_quests"] = (120, 194, 161),
            ["field-hue_quests"] = (42, 188, 78),
            ["head-hue_fight"] = (120, 193, 159),
            ["field-hue_fight"] = (42, 173, 81),
            ["head-hue_people"] = (69, 128, 95),
            ["field-hue_people"] = (28, 185, 54),
            ["head-heal"] = (69, 116, 94),
            ["field-heal"] = (26, 141, 50),
            ["head-title"] = (120, 196, 162),
            ["field-title"] = (38, 158, 75),
            ["head-button"] = (128, 204, 170),
            ["field-button"] = (40, 169, 80),
            ["head-danger"] = (117, 189, 156),
            ["field-danger"] = (41, 165, 78),
            ["head-support"] = (86, 147, 117),
            ["field-support"] = (34, 166, 60),
            ["head-chosen"] = (78, 153, 108),
            ["field-chosen"] = (31, 172, 57),
            ["head-gold"] = (78, 138, 107),
            ["field-gold"] = (31, 159, 55),
            ["head-silver"] = (73, 129, 101),
            ["field-silver"] = (29, 151, 52),
            ["head-bronze"] = (90, 148, 122),
            ["field-bronze"] = (32, 145, 60),
            ["head-off"] = (51, 90, 72),
            ["field-off"] = (22, 119, 43),
            ["head"] = (114, 187, 154),
            ["field"] = (42, 187, 75),
            ["panel-gold"] = (33, 165, 63),
            ["panel-silver"] = (29, 156, 60),
            ["panel-bronze"] = (33, 150, 69),
            ["panel-element_fire"] = (36, 151, 91),
            ["panel-element_water"] = (40, 165, 94),
            ["panel-element_earth"] = (26, 134, 55),
            ["panel-element_light"] = (30, 151, 63),
            ["panel-element_dark"] = (40, 167, 96),
            ["title-element_fire"] = (37, 214, 154),
            ["title-element_water"] = (30, 224, 168),
            ["title-element_earth"] = (29, 205, 102),
            ["title-element_light"] = (34, 205, 114),
            ["title-element_dark"] = (34, 229, 171),
            ["pill-danger"] = (32, 208, 140),
            ["pill-element_fire"] = (24, 209, 144),
            ["pill-deep_fire"] = (22, 171, 90),
            ["pill-element_water"] = (27, 234, 160),
            ["pill-deep_water"] = (22, 182, 97),
            ["pill-element_earth"] = (17, 145, 89),
            ["pill-deep_earth"] = (14, 142, 55),
            ["pill-element_light"] = (24, 166, 103),
            ["pill-deep_light"] = (16, 163, 64),
            ["pill-element_dark"] = (28, 238, 164),
            ["pill-deep_dark"] = (22, 185, 99),
            ["mark-hp"] = (9, 207, 109),
            ["mark-atk"] = (9, 207, 143),
            ["mark-def"] = (9, 208, 143),
            ["mark-count"] = (12, 206, 94),
            ["mark-players"] = (9, 221, 157),
            ["button-defense"] = (39, 255, 208),
            ["button-defense_down"] = (20, 202, 116),
            ["head-element_fire"] = (121, 195, 161),
            ["field-element_fire"] = (39, 145, 80),
            ["head-element_water"] = (129, 208, 173),
            ["field-element_water"] = (40, 157, 80),
            ["head-element_earth"] = (70, 114, 94),
            ["field-element_earth"] = (25, 132, 49),
            ["head-element_light"] = (79, 129, 107),
            ["field-element_light"] = (29, 146, 55),
            ["head-element_dark"] = (134, 214, 178),
            ["field-element_dark"] = (40, 158, 82),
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
            foreach (var tint in new[] { "well", "shade" }) Assert.AreEqual(1, Lost(new[] { Plate("panel", tint) }, look).Count(), tint);
            foreach (var (picture, tint) in new[] { ("panel-well", ""), ("panel-off", ""), ("button", "off"), ("band", "shade"), ("card", "off") }) CollectionAssert.IsEmpty(Lost(new[] { Plate(picture, tint) }, look), picture + " " + tint);
        }
    }
}
