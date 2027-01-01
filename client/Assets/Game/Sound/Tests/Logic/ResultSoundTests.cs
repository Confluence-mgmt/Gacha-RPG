using System;
using System.Linq;
using Game.App;
using Game.BattleOverlay;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Results;
using NUnit.Framework;

namespace Game.Audio.Tests
{
    public sealed class ResultSoundTests
    {
        /// <summary>Three chests, one after the other, and then they open. A tap opens them at once, and once.</summary>
        [Test]
        public void ChestsLandAndOpen()
        {
            using var menu = Open();
            using var ear = new Ear();
            var heard = ear.Hear(menu.Pass, 4000);
            CollectionAssert.AreEqual(new[] { Cue.Chest, Cue.Chest, Cue.Chest, Cue.ChestOpen, Cue.Count }, heard.Where(c => c != Cue.Page).Distinct().SelectMany(c => c == Cue.Count ? new[] { c } : heard.Where(h => h == c)),
                "and when the gold has flown down, its counter runs");
        }

        [Test]
        public void ATapOpensThem()
        {
            using var menu = Open();
            using var ear = new Ear();
            for (var i = 0; i < 100 && !(menu.Desk.Page is DropsPage { Now: { Landed: 2 } }); i++) menu.Pass(PaperMenu.Picture);
            ear.Hear(menu.Pass, 0);
            Assert.IsTrue(menu.Tap(EndPage.Anywhere + "/Up"));
            CollectionAssert.AreEqual(new[] { Cue.ChestOpen }, ear.Hear(menu.Pass, 4000));
        }

        private static PaperMenu Open()
        {
            var menu = new PaperMenu();
            menu.Start();
            var things = Enumerable.Range(0, 3).Select(_ => new DropThing { Kind = DropKind.Currency, Id = "gold", Count = 5 }).ToArray();
            var fight = new FightResult(Guid.NewGuid(), "s1_3", new long[0], new FinishBattleRequest { RequestId = Guid.NewGuid() }, new UnitSums[0]);
            menu.Desk.Go(new DropsPage(fight, new FinishBattleReply { Loot = new StageLoot { Own = things, Luck = Array.Empty<DropThing>() } }));
            return menu;
        }
    }
}
