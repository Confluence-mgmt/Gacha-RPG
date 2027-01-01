using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;

namespace Game.SummonScreens
{
    /// <summary>What the server says about a banner, in words. Every number in them comes from the server: nothing is worked out here.</summary>
    internal static class Say
    {
        public static string Tier(MenuDesk desk, SummonTier tier) => desk.Words.Text(tier switch
        {
            SummonTier.Star3 => TextIds.Star3,
            SummonTier.Star4 => TextIds.Star4,
            SummonTier.Star5 => TextIds.Star5,
            SummonTier.Ascended => TextIds.Ascended,
            _ => TextIds.TierOther,
        });

        /// <summary>The best of a banner, as the sentences about it name it: the hero of the banner by name, else the tier.</summary>
        public static string Best(MenuDesk desk, BannerInfo info, TierChance best) => best.OfBanner && info.Featured != null ? Things.Name(desk.Words, info.Featured) : Tier(desk, best.Tier);

        /// <summary>A line of the table. With a line for the hero of the banner, the one of the same stars holds only the others.</summary>
        public static string Line(MenuDesk desk, TierChance line, TierChance[] all) =>
            line.OfBanner ? desk.Words.Text(TextIds.TierHero) : line.Tier == SummonTier.Star5 && all.Any(t => t.OfBanner) ? desk.Words.Text(TextIds.Star5Others) : Tier(desk, line.Tier);

        /// <summary>When the featured one comes to the standard banner. Null: the server says nothing about it.</summary>
        public static string? Standard(MenuDesk desk, BannerInfo info)
        {
            if (info.StandardFromMs == 0 || info.Featured == null) return null;
            var name = Things.Name(desk.Words, info.Featured);
            if (info.StandardFromMs <= desk.Now.ToUnixTimeMilliseconds()) return desk.Words.Text(TextIds.StandardNow, ("name", name));
            var day = DateTimeOffset.FromUnixTimeMilliseconds(info.StandardFromMs);
            return desk.Words.Text(TextIds.StandardFrom, ("name", name), ("day", day.Day), ("month", desk.Words.Text(Menu.TextIds.PlayerMonth + day.Month)), ("year", day.Year));
        }

        public static string Kind(MenuDesk desk, SummonKind kind) => desk.Words.Text(kind switch
        {
            SummonKind.Limited => TextIds.KindLimited,
            SummonKind.Equipment => TextIds.KindEquipment,
            _ => TextIds.KindStandard,
        });

        /// <summary>A name of its own (names, "banner." and the id), else whom it is about, else the portal itself.</summary>
        public static string Banner(MenuDesk desk, BannerInfo info) =>
            desk.Words.HasName("banner." + info.Id) ? desk.Words.Name("banner." + info.Id) : info.Featured is { } id ? Things.Name(desk.Words, id) : desk.Words.Text(TextIds.Portal);

        public static string Ends(MenuDesk desk, BannerInfo info) =>
            info.EndsAtMs == 0 ? desk.Words.Text(TextIds.NoEnd) : desk.Words.Text(TextIds.Ends, ("time", desk.Left(info.EndsAtMs)));

        public static bool IsOver(MenuDesk desk, BannerInfo info) => info.EndsAtMs != 0 && desk.Now.ToUnixTimeMilliseconds() >= info.EndsAtMs;

        public static string Percent(MenuDesk desk, string percent) => desk.Words.Text(TextIds.Percent, ("percent", percent));

        /// <summary>The best tier that a pull here can bring. Null: the server sent no chances.</summary>
        public static TierChance? Best(BannerInfo info) => info.Next.Tiers.OrderByDescending(t => t.OfBanner).ThenByDescending(t => t.Tier).FirstOrDefault();

        /// <summary>The first thing to know before a pull: what the next one can bring, in the number of the server. The hero of the banner is not named again:
        /// his name stands right above. Null: it sent no chances.</summary>
        public static string? OnTheCard(MenuDesk desk, BannerInfo info) =>
            !(Best(info) is { } best) ? null : info.Next.Sure ? best.OfBanner ? desk.Words.Text(TextIds.CardHeroSure) : desk.Words.Text(TextIds.CardSure, ("tier", Tier(desk, best.Tier)))
            : best.OfBanner ? desk.Words.Text(TextIds.CardHero, ("percent", best.Percent)) : desk.Words.Text(TextIds.CardChance, ("tier", Tier(desk, best.Tier)), ("percent", best.Percent));

        /// <summary>What holds for this player now, and the worst case (docs/GACHA_RPG_SPEC.md, 9.4). For the poster and for the details.</summary>
        public static IEnumerable<string> Promises(MenuDesk desk, BannerInfo info)
        {
            var words = desk.Words;
            if (!(Best(info) is { } best)) yield break;
            var tier = Best(desk, info, best);
            var name = info.Featured == null ? "" : Things.Name(words, info.Featured);
            // Where the next one is always sure, as now while every hero has five stars, there is nothing to count: one line says all of it.
            if (info.SureAt == 1)
            {
                yield return words.Text(TextIds.SureEach, ("tier", tier));
                if (info.Featured != null && !best.OfBanner && info.FeaturedWithin > 0 && !info.Next.FeaturedSure) yield return words.Text(TextIds.FeaturedWithin, ("name", name), ("count", info.FeaturedWithin));
                if (info.Featured != null && !best.OfBanner && info.Next.FeaturedSure) yield return words.Text(TextIds.FeaturedNext, ("tier", tier), ("name", name));
                yield break;
            }
            yield return info.Next.Sure ? words.Text(TextIds.SureNow, ("tier", tier)) : words.Text(TextIds.ChanceNow, ("tier", tier), ("percent", best.Percent));
            if (info.SureAt > 1) yield return words.Text(TextIds.SureAt, ("tier", tier), ("count", info.SureAt));
            if (info.Featured == null || best.OfBanner) yield break; // that is the featured one already
            if (info.Next.FeaturedSure) yield return words.Text(TextIds.FeaturedNext, ("tier", tier), ("name", name));
            else if (info.FeaturedWithin > 0) yield return words.Text(TextIds.FeaturedWithin, ("name", name), ("count", info.FeaturedWithin));
        }

        /// <summary>Why bought crystals buy no pull. For an age it is kind and says nothing about ages.</summary>
        public static string Closed(MenuDesk desk, DoorReason why) => desk.Words.Text(why switch
        {
            DoorReason.Age => TextIds.ClosedAge,
            DoorReason.Country => TextIds.ClosedCountry,
            DoorReason.AccountLeaves => TextIds.ClosedLeaves,
            _ => TextIds.Closed,
        });

        /// <summary>The time that has gone by, in the words of the frame for one that is left.</summary>
        public static string Ago(MenuDesk desk, long atMs)
        {
            var now = desk.Now.ToUnixTimeMilliseconds();
            return desk.Words.Text(TextIds.PulledAt, ("time", desk.Left(now + Math.Max(0, now - atMs))));
        }
    }
}
