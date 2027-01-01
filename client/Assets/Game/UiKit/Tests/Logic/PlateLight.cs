using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// A color is multiplied onto a plate. On one that is painted dark already hardly anything is left: the drawer of a room was plain black, in our own pictures too, and nobody saw it before Unity's long run (T-272).
    /// So each page is held against this while it is written for the preview, in every part of the check. Most parts have no pictures (Git LFS): what the pictures hold stands here, and where they are EachPlateIsAsItSays compares.
    /// </summary>
    public sealed class PlateLight
    {
        /// <summary>What is darker than this and has no lighter or darker place by this much is a hole and no plate. Found by all pages: the faults reach 25, the darkest good one has 28.</summary>
        private const float Least = 26;

        /// <summary>Each picture that is stretched between its corners: the brightest 20th of its points less the darkest one, and the middle of all. 0 to 255, the strongest of the three colors of a point. What can be seen through everywhere has none.</summary>
        private static readonly Dictionary<string, (int Apart, int Middle)> Plates = new Dictionary<string, (int, int)>(StringComparer.Ordinal)
        {
            ["bone"] = (0, 0),
            ["edge_down"] = (0, 0),
            ["arch"] = (99, 150),
            ["arch-danger"] = (228, 81),
            ["arch-danger_down"] = (121, 42),
            ["arch_down"] = (51, 77),
            ["arch_flat"] = (53, 122),
            ["back"] = (101, 99),
            ["back-button"] = (101, 99),
            ["back-button_down"] = (84, 54),
            ["back-button_flat"] = (80, 84),
            ["back_down"] = (84, 54),
            ["back_flat"] = (80, 84),
            ["band"] = (0, 255),
            ["band_points"] = (222, 185),
            ["band_points-danger"] = (163, 134),
            ["band_points-defense"] = (158, 127),
            ["band_points-heal"] = (112, 88),
            ["band_points-magic"] = (175, 144),
            ["band_points-off"] = (111, 76),
            ["band_points-physical"] = (155, 129),
            ["band_points-support"] = (122, 104),
            ["band_points-title"] = (111, 91),
            ["bar"] = (100, 28),
            ["bar_bottom"] = (12, 29),
            ["bar_bottom-bar"] = (12, 29),
            ["bar_fill"] = (110, 204),
            ["bar_top"] = (51, 42),
            ["bar_top-bar"] = (51, 42),
            ["bar_top-panel"] = (51, 42),
            ["button"] = (157, 146),
            ["button-arena"] = (177, 76),
            ["button-arena_down"] = (97, 39),
            ["button-boots"] = (201, 118),
            ["button-boots_down"] = (105, 59),
            ["button-button"] = (113, 97),
            ["button-button_down"] = (95, 54),
            ["button-check"] = (218, 100),
            ["button-check_down"] = (112, 51),
            ["button-chosen"] = (162, 108),
            ["button-chosen_down"] = (154, 63),
            ["button-console"] = (91, 99),
            ["button-console_down"] = (88, 55),
            ["button-console_main"] = (91, 99),
            ["button-console_main_down"] = (88, 55),
            ["button-console_quiet"] = (85, 65),
            ["button-console_quiet_down"] = (65, 36),
            ["button-danger"] = (148, 123),
            ["button-danger_down"] = (91, 68),
            ["button-friend"] = (229, 115),
            ["button-friend_down"] = (116, 58),
            ["button-heal"] = (113, 97),
            ["button-heal_down"] = (95, 54),
            ["button-home"] = (175, 69),
            ["button-home_down"] = (95, 35),
            ["button-physical"] = (140, 118),
            ["button-physical_down"] = (92, 65),
            ["button-support"] = (113, 97),
            ["button-support_down"] = (95, 54),
            ["button_down"] = (106, 82),
            ["button_flat"] = (125, 141),
            ["call-main"] = (182, 195),
            ["call-main_down"] = (163, 154),
            ["card"] = (68, 35),
            ["card-element_dark"] = (192, 50),
            ["card-element_earth"] = (167, 46),
            ["card-element_fire"] = (193, 50),
            ["card-element_light"] = (194, 50),
            ["card-element_water"] = (189, 50),
            ["card-waiting"] = (36, 31),
            ["card_podium"] = (243, 119),
            ["card_ready"] = (237, 116),
            ["disc"] = (144, 137),
            ["disc-button"] = (120, 102),
            ["disc-button_down"] = (104, 57),
            ["disc-heal"] = (120, 102),
            ["disc-heal_down"] = (104, 57),
            ["disc-main"] = (219, 196),
            ["disc-main_down"] = (132, 106),
            ["disc-map"] = (220, 141),
            ["disc-map_down"] = (135, 79),
            ["disc-support"] = (120, 102),
            ["disc-support_down"] = (104, 57),
            ["disc_down"] = (109, 76),
            ["disc_flat"] = (127, 128),
            ["edge_chosen"] = (222, 156),
            ["edge_metal"] = (246, 192),
            ["element_dark-element_dark"] = (199, 146),
            ["element_earth-element_earth"] = (207, 125),
            ["element_fire-element_fire"] = (199, 166),
            ["element_light-element_light"] = (189, 191),
            ["element_water-element_water"] = (199, 166),
            ["flag"] = (211, 152),
            ["flag_down"] = (144, 121),
            ["icon_arena-skill"] = (238, 103),
            ["item"] = (102, 95),
            ["item-defense"] = (128, 111),
            ["item-heal"] = (99, 75),
            ["item-magic"] = (155, 135),
            ["item-physical"] = (128, 113),
            ["item-support"] = (116, 88),
            ["jewel_round"] = (208, 77),
            ["jewel_stone"] = (250, 126),
            ["land-banner"] = (219, 127),
            ["land2-banner"] = (94, 43),
            ["land3-banner"] = (201, 89),
            ["line"] = (0, 255),
            ["main"] = (157, 146),
            ["main-main"] = (206, 210),
            ["main-main_down"] = (177, 162),
            ["main_down"] = (106, 82),
            ["main_flat"] = (125, 141),
            ["panel"] = (50, 29),
            ["panel-bar"] = (50, 29),
            ["panel-button"] = (50, 29),
            ["panel-chosen"] = (50, 29),
            ["panel-danger"] = (50, 29),
            ["panel-heal"] = (50, 29),
            ["panel-hue_equip"] = (50, 29),
            ["panel-hue_fight"] = (50, 29),
            ["panel-hue_people"] = (50, 29),
            ["panel-hue_quests"] = (50, 29),
            ["panel-hue_shop"] = (50, 29),
            ["panel-hue_summon"] = (50, 29),
            ["panel-hue_units"] = (50, 29),
            ["panel-off"] = (39, 36),
            ["panel-panel"] = (50, 29),
            ["panel-support"] = (50, 29),
            ["panel-title"] = (50, 29),
            ["panel-well"] = (54, 25),
            ["pill"] = (161, 145),
            ["pill-chosen"] = (162, 117),
            ["pill-defense"] = (162, 127),
            ["pill-heal"] = (109, 88),
            ["pill-magic"] = (179, 144),
            ["pill-physical"] = (159, 129),
            ["pill-support"] = (124, 103),
            ["pill-title"] = (110, 89),
            ["pill-well"] = (79, 26),
            ["pill_down"] = (109, 98),
            ["place-banner"] = (164, 187),
            ["popup"] = (164, 54),
            ["popup-raised"] = (164, 54),
            ["ribbon"] = (233, 177),
            ["ribbon-danger"] = (167, 129),
            ["ribbon-defense"] = (158, 123),
            ["ribbon-heal"] = (132, 86),
            ["ribbon-magic"] = (178, 139),
            ["ribbon-physical"] = (160, 124),
            ["ribbon-support"] = (129, 101),
            ["row"] = (58, 59),
            ["row-bar"] = (40, 48),
            ["row-button"] = (76, 64),
            ["row-chosen"] = (67, 66),
            ["row-danger"] = (74, 70),
            ["row-heal"] = (63, 60),
            ["row-hue_equip"] = (59, 58),
            ["row-hue_fight"] = (71, 68),
            ["row-hue_people"] = (60, 60),
            ["row-hue_quests"] = (76, 64),
            ["row-hue_shop"] = (66, 66),
            ["row-hue_summon"] = (75, 66),
            ["row-hue_units"] = (61, 57),
            ["row-off"] = (49, 40),
            ["row-panel"] = (58, 59),
            ["row-support"] = (72, 68),
            ["row-title"] = (58, 59),
            ["speech"] = (195, 154),
            ["speech_down"] = (141, 121),
            ["sticker"] = (31, 237),
            ["sticker_down"] = (160, 161),
            ["tab"] = (107, 65),
            ["tab-book"] = (226, 97),
            ["tab-book_down"] = (124, 53),
            ["tab-equip"] = (215, 84),
            ["tab-equip_down"] = (123, 46),
            ["tab-home"] = (171, 71),
            ["tab-home_down"] = (97, 39),
            ["tab-shop"] = (215, 76),
            ["tab-shop_down"] = (123, 42),
            ["tab-summon"] = (230, 98),
            ["tab-summon_down"] = (127, 54),
            ["tab-tab"] = (107, 65),
            ["tab-tab_down"] = (67, 36),
            ["tab-units"] = (181, 74),
            ["tab-units_down"] = (105, 41),
            ["tab_on"] = (116, 116),
            ["tab_on-book"] = (221, 113),
            ["tab_on-chosen"] = (116, 116),
            ["tab_on-equip"] = (213, 102),
            ["tab_on-home"] = (161, 95),
            ["tab_on-shop"] = (211, 93),
            ["tab_on-summon"] = (224, 107),
            ["tab_on-target_all"] = (161, 95),
            ["tab_on-units"] = (178, 95),
            ["title"] = (139, 93),
            ["title-hue_equip"] = (138, 90),
            ["title-hue_fight"] = (156, 135),
            ["title-hue_people"] = (138, 91),
            ["title-hue_quests"] = (152, 136),
            ["title-hue_shop"] = (142, 123),
            ["title-hue_summon"] = (165, 143),
            ["title-hue_units"] = (138, 97),
            ["title-panel"] = (139, 93),
            ["title-title"] = (139, 93),
            ["title-title_down"] = (116, 49),
            ["title_down"] = (116, 49),
            ["well"] = (26, 251),
            ["window"] = (142, 47),
        };

        /// <summary>The plates of a page that their color has made one dark field. What is one field by itself, such as a band, is meant so.</summary>
        public static IEnumerable<string> Lost(IReadOnlyList<Piece> pieces, Look look)
        {
            if (look.Name != Look.Plain) yield break; // the look of the tests has pictures of its own
            foreach (var p in pieces.Where(p => p.Kind == PieceKind.Picture && p.Tint != "" && !p.Cover && look.Slice(p.Picture) > 0))
            {
                if (!Plates.TryGetValue(p.Picture, out var has))
                {
                    yield return p.Id + ": nobody has measured " + p.Picture + ", see PlateLight.EachPlateIsAsItSays";
                    continue;
                }
                var c = look.Color(p.Tint);
                var left = Math.Max(c.R, Math.Max(c.G, c.B));
                if (has.Apart > 0 && has.Apart * left < Least && has.Middle * left < Least) yield return p.Id + ": " + p.Picture + " in the color " + p.Tint + " is one dark field. Paint it in that color (" + p.Picture + "-" + p.Tint + ", UiKit/Paint~/calm.py)";
            }
        }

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
                var (apart, middle) = points.Length == 0 ? (0, 0) : (points[points.Length * 19 / 20] - points[points.Length / 20], (int)points.Average());
                if (!Plates.TryGetValue(name, out var says) || Math.Abs(says.Apart - apart) > 1 || Math.Abs(says.Middle - middle) > 1) wrong.Add($"[\"{name}\"] = ({apart}, {middle})");
            }
            CollectionAssert.IsEmpty(wrong, "write these lines into the list above");
        }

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
