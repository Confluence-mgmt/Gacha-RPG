using System;
using System.Linq;
using Game.BattleView;
using Game.Config;
using NUnit.Framework;

namespace Game.BattleOverlay.Tests
{
    /// <summary>The moments that Unity draws for people: OverlaySceneTests. The same dice in every run, so that two pictures can be compared.</summary>
    internal static class OverlayPictures
    {
        public const ulong Seed = 7;

        /// <summary>The test fight, or the same with a party of paper, that loses.</summary>
        public static FightOrder Order(GameConfig config, bool loses = false)
        {
            var order = FightOrder.Test(config, Seed);
            return loses ? new FightOrder(order.Stage, order.Party.Select(u => u with { MaxHealth = 60, Attack = 1 }).ToArray(), Seed) : order;
        }

        /// <summary>The boss is there, and the cards say that Arts wait.</summary>
        public static bool Ready(Overlay overlay) => overlay.Bosses[0].AreRulesShown && overlay.Cards.Count(c => c.Level > 0) >= 2 && !overlay.Sheet.Groups.Any(g => g.On && g.Id.StartsWith("Last/", StringComparison.Ordinal));

        /// <summary>Of the gauges, all that lies in the one sheet and is shown now. A mark gets its picture in Unity only when it is shown for the first time, and at the start of a fight no gauge has anything.</summary>
        public static Mark[] Lit(Overlay overlay) => overlay.Cards.Where(c => c.Group.On).SelectMany(c => c.Group.Marks).Where(m => m.On && GaugeFrame.Pieces.Contains(m.Picture)).ToArray();

        /// <summary>The first battle has begun.</summary>
        public static bool Begun(Overlay overlay) => overlay.Fight.State.Tick >= 40;

        public static bool Ended(Overlay overlay) => overlay.End.Phase == EndPhase.Results || overlay.End.Phase == EndPhase.Offer;

        /// <summary>Lets it run without waiting for a clock, and holds the fight there.</summary>
        public static void Play(Overlay overlay, Func<Overlay, bool> there)
        {
            for (var i = 0; i < 12000 && !there(overlay); i++)
            {
                overlay.Fight.Pass(1f / 30);
                overlay.Draw(1f / 30);
            }
            Assert.IsTrue(there(overlay), "the fight never came there");
            overlay.Fight.Clock.Set(Hold.CutIn, true);
        }

        /// <summary>A finger rests on an item: its text.</summary>
        public static void Read(Overlay overlay)
        {
            var at = overlay.Sheet.Groups.Single(g => g.Id == "Item 5").Box;
            overlay.Gestures.Down(1, at.MiddleX, at.MiddleY);
            for (var i = 0; i < 30; i++) overlay.Draw(1f / 30); // a single long picture is no finger that rests
        }

        /// <summary>A finger carries an item for one ally over the third card. The first item that anybody may be given, or else the first.</summary>
        public static void Drag(Overlay overlay)
        {
            var i = Enumerable.Range(0, overlay.Items.Count).FirstOrDefault(k => overlay.Items[k] is { } item && Readiness.IsForOneAlly(overlay.Mine[k % overlay.Mine.Count].Unit.Config.ActionIn(item.Slot)!));
            var from = overlay.Sheet.Groups.Single(g => g.Id == "Item " + (i + 1)).Box;
            var to = overlay.Sheet.Groups.Single(g => g.Id == "Card 3").Box;
            overlay.Gestures.Down(1, from.MiddleX, from.MiddleY);
            overlay.Gestures.Move(1, to.MiddleX, to.MiddleY);
            overlay.Draw(.3f);
        }
    }
}
