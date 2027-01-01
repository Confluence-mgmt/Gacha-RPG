using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Menu;
using Game.Menu.Tests;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>R120: nobody without a drawing reaches a player. A new file of the config that names a hero is asked too, without being named here.</summary>
    public sealed class NobodyUndrawnTests
    {
        /// <summary>What heroes are and can do. Everything else in config/ says where they come from: pools, gifts, packs, starters, stages, teams that are lent, opponents, the story.</summary>
        private static readonly string[] WhatTheyAre = { "units.json", "skills.json", "effects.json", "power.json" };

        [Test]
        public void NobodyComesWithoutADrawing()
        {
            var asked = 0;
            foreach (var file in Directory.GetFiles(Path.Combine(PaperMenu.Repo, "config"), "*.json").Where(f => !WhatTheyAre.Contains(Path.GetFileName(f))))
            {
                var named = Regex.Matches(File.ReadAllText(file), "\"(u\\d\\d)\"").Select(m => m.Groups[1].Value).Distinct().ToArray();
                asked += named.Length;
                CollectionAssert.IsEmpty(named.Except(HeroArt.Painted), Path.GetFileName(file) + " leads to somebody who would be an empty shape");
            }
            Assert.That(asked, Is.GreaterThan(30));
            var starters = JObject.Parse(File.ReadAllText(Path.Combine(PaperMenu.Repo, "config/units.json")))["units"]!.Where(u => (bool?)u["starter"] == true).Select(u => (string)u["id"]!).ToArray();
            Assert.IsNotEmpty(starters);
            CollectionAssert.IsSubsetOf(starters, HeroArt.Painted);
        }

        /// <summary>Painted means painted: each has his four pictures as files.</summary>
        [Test]
        public void EachDrawingIsThere()
        {
            var pictures = Path.Combine(PaperMenu.Repo, "client/Assets/Art/Heroes/Resources/Looks/Plain/Pictures");
            foreach (var unit in HeroArt.Painted)
                foreach (var kind in new[] { HeroArt.Figure, HeroArt.Face, HeroArt.Bust, HeroArt.Head }) Assert.IsTrue(File.Exists(Path.Combine(pictures, HeroArt.Of(kind, unit) + ".png")), unit + " " + kind);
        }
    }
}
