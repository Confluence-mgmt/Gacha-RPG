using System;
using System.Collections.Generic;
using System.Linq;
using Game.Menu;
using Game.UiKit;
using OfferKind = Game.Config.OfferKind;

namespace Game.MoneyShop
{
    /// <summary>The picture of a pack before a piece of the painted world: a pile of crystals that grows with the pack, the chest of the card, the gift of the starter.</summary>
    internal static class Pile
    {
        /// <summary>Where each crystal stands, from its middle, and how large, in shares of the pile. The back ones first, so that the front ones lie over them.</summary>
        private static readonly (float X, float Y, float Size)[][] Piles =
        {
            new[] { (0f, 0f, .72f) },
            new[] { (-.16f, -.02f, .66f), (.17f, .07f, .6f) },
            new[] { (0f, -.12f, .7f), (-.24f, .12f, .56f), (.24f, .12f, .56f) },
            new[] { (-.14f, -.16f, .64f), (.16f, -.14f, .64f), (-.28f, .15f, .52f), (.02f, .17f, .56f), (.3f, .15f, .52f) },
            new[] { (0f, -.24f, .7f), (-.24f, -.12f, .58f), (.24f, -.12f, .58f), (-.36f, .16f, .48f), (-.12f, .16f, .56f), (.13f, .18f, .56f), (.36f, .16f, .48f) },
            new[] { (0f, -.3f, .76f), (-.2f, -.22f, .62f), (.2f, -.22f, .62f), (-.36f, -.04f, .54f), (.36f, -.04f, .54f), (-.44f, .2f, .44f), (-.22f, .18f, .56f), (0f, .16f, .6f), (.22f, .18f, .56f), (.44f, .2f, .44f) },
        };

        /// <param name="size">Which of the packs of crystals it is, the smallest 0.</param>
        public static IEnumerable<Element> Parts(string id, string at, float x, float y, float width, float height, OfferKind? kind, int size)
        {
            yield return Make.Part(id + "/Ground", "art", at, x, y, width, height, e => (e.Art, e.Form) = ("place-banner", "cover"));
            var pile = kind == OfferKind.MonthlyCard || kind == OfferKind.StarterPack ? new[] { (X: 0f, Y: 0f, Size: .94f) } : Piles[Math.Min(Math.Max(0, size), Piles.Length - 1)];
            // Never over the edge of its picture: a large pile gets smaller signs, and stands in the middle by what it covers.
            float left = pile.Min(p => p.X - p.Size / 2), right = pile.Max(p => p.X + p.Size / 2), up = pile.Min(p => p.Y - p.Size / 2), down = pile.Max(p => p.Y + p.Size / 2);
            var high = Math.Min(Math.Min(height, width), Math.Min(width / (right - left), height / (down - up))) * .96f;
            float middleX = x + width / 2 - (left + right) / 2 * high, middleY = y + height / 2 - (up + down) / 2 * high;
            Element One(string name, float dx, float dy, float share, string art, string tint) =>
                Make.Part(id + "/" + name, "art", at, middleX + dx * high - share * high / 2, middleY + dy * high - share * high / 2, share * high, share * high, e => (e.Art, e.Tint) = (art, tint));
            if (kind == OfferKind.MonthlyCard) yield return One("0", 0, 0, .94f, "icon_chest", "sign");
            else if (kind == OfferKind.StarterPack) yield return One("0", 0, 0, .94f, "icon_gift", "sign");
            else
                for (var i = 0; i < pile.Length; i++) yield return One(i.ToString(), pile[i].X, pile[i].Y, pile[i].Size, "icon_crystal", "crystal");
        }

        /// <summary>By its place among the packs that the app knows, so that the same pack has the same pile everywhere.</summary>
        public static int SizeOf(MenuDesk desk, string offer) => desk.Config.Tables.MoneyOfferTable.All.Where(o => o.Kind == OfferKind.CrystalPack)
            .OrderBy(o => o.UsCents).Select(o => o.Id).ToList().IndexOf(offer);
    }
}
