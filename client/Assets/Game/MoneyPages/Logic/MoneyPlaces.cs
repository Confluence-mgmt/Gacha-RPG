using System;
using System.Collections.Generic;
using Game.Contracts;
using Game.Menu;
using Game.Purchases;

namespace Game.MoneyPages
{
    /// <summary>
    /// The two pages about the player's own money. They are never closed, whatever age, country or switch say: whoever paid can look
    /// after it, and nobody waits until they may spend less.
    /// </summary>
    public static class MoneyPlaces
    {
        public const string Limit = "SpendingLimit", Purchases = "Purchases";

        /// <summary>
        /// Where the makers of the stores take a request for a refund. Read on 28 December 2026: https://support.apple.com/en-us/118223 sends to the first,
        /// the second is Google's own page "Learn how to request a refund on Google Play".
        /// </summary>
        public const string AppleRefunds = "https://reportaproblem.apple.com/", GoogleRefunds = "https://support.google.com/googleplay/answer/2479637";

        /// <summary>The one flow of the app. Null: nobody was signed in yet. Set in MoneyPagesFeature, by a test in the test.</summary>
        public static Func<PurchaseFlow?> Flow { get; set; } = () => null;

        /// <summary>Opens the browser of the phone. Set in MoneyPagesFeature, by a test in the test.</summary>
        public static Action<string> OpenAddress { get; set; } = _ => { };

        public static IReadOnlyList<MenuPlace> All() => new[] { new MenuPlace(Limit, () => new SpendingLimitPage()), new MenuPlace(Purchases, () => new MyPurchasesPage()) };

        /// <summary>Null: nobody took money, or it is a store that this app does not know.</summary>
        internal static string? RefundsAt(PurchaseStore store) => store == PurchaseStore.Apple ? AppleRefunds : store == PurchaseStore.Google ? GoogleRefunds : null;
    }
}
