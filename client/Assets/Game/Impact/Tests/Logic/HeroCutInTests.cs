using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;
using Element = Game.Sim.Element;

namespace Game.Impact.Tests
{
    /// <summary>The cut-ins of all ten heroes (T-217): each from the hero's own painting, in the color of the element, with three clear steps.</summary>
    [Parallelizable(Fights.AtOnce)]
    public sealed class HeroCutInTests
    {
        private static readonly ActionSlot[] Levels = { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts };

        /// <summary>Kaeda has her Arts. Her other two are painted when the person has approved the plan, and nothing stands in for them.</summary>
        [Test]
        public void EveryHeroHasACutIn([ValueSource(typeof(Paintings), nameof(Paintings.Heroes))] string unit)
        {
            var book = Paintings.Of(unit);
            foreach (var level in Levels) Assert.AreEqual(unit != "u01" || level == ActionSlot.Arts, book.Of(level) != null, $"{unit} {level}");
            var record = JObject.Parse(File.ReadAllText(Path.Combine(Fights.Project, $"client/Assets/Art/Units/{unit}/asset.json")));
            Assert.IsNotNull(record["showcases"], "law 8: where it comes from");
            foreach (var file in book.Files) StringAssert.Contains(file, record["showcases"]!["where"]!.ToString());
            if (unit == "u01") return;
            // From the very picture that the menus show, so that nobody wears another one's.
            var heroes = JObject.Parse(File.ReadAllText(Path.Combine(Fights.Project, "client/Assets/Art/Heroes/asset.json")))["heroes"]!;
            StringAssert.Contains((string)heroes[unit]!["from"]!, record["showcases"]!["sources"]!.ToString());
        }

        /// <summary>A unit of the config without a painting is known here by name, so that a new hero is not forgotten.</summary>
        [Test]
        public void WhoHasNone() => CollectionAssert.AreEquivalent(new[] { "u06" }, Fights.Config.Tables.UnitTable.All.Select(u => u.Id).Except(Paintings.Heroes));
    }
}
