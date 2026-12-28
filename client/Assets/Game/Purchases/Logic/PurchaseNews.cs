using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Strings;

namespace Game.Purchases
{
    /// <summary>How a purchase stands, for the player. Only Arrived says that something came.</summary>
    public enum PurchaseEnd
    {
        /// <summary>Another start or another window is open. Nothing began, and it is no news.</summary>
        Busy,
        /// <summary>The server has booked it. Ask for the wallet again.</summary>
        Arrived,
        /// <summary>The store has the money and our server has not answered yet. The app goes on by itself.</summary>
        NotConfirmed,
        /// <summary>For cash or for a parent.</summary>
        Waits,
        /// <summary>It waits no longer, and the app did not hear how it ended.</summary>
        WaitOver,
        Cancelled,
        Declined,
        NoStore,
        /// <summary>Our server cannot be reached, or does not answer. The store was not opened.</summary>
        NoAnswer,
        /// <summary>The app is too old for the server. The store was not opened.</summary>
        UpdateNeeded,
        /// <summary>The server said no, and Code says why. The store was not opened.</summary>
        Refused,
        /// <summary>An earlier one of the same pack is paid and not settled. The store was not opened.</summary>
        Unsettled,
        /// <summary>The window ended and nobody knows how.</summary>
        Unknown,
        NotPaid,
        Held,
        MoneyBack,
        /// <summary>It went to the account that started it.</summary>
        OtherAccount,
        /// <summary>The server does not take it for a purchase in this app.</summary>
        NotGood,
    }

    public enum StoreAnswer
    {
        /// <summary>There is none on this phone.</summary>
        NoStore,
        /// <summary>It did not say what it has.</summary>
        Silent,
        Looked,
    }

    /// <summary>What "Deliver again" found.</summary>
    public sealed class StoreLook
    {
        public StoreLook(StoreAnswer answer, IReadOnlyList<(PurchaseNews News, string Offer)>? found = null) => (Answer, Found) = (answer, found ?? Array.Empty<(PurchaseNews, string)>());

        public StoreAnswer Answer { get; }

        /// <summary>How each of them stands, and its id in money.json by the word of the store, also when our server said none. Empty: not known. Call Read for what was shown.</summary>
        public IReadOnlyList<(PurchaseNews News, string Offer)> Found { get; }
    }

    /// <summary>One thing to tell the player.</summary>
    public sealed class PurchaseNews
    {
        public PurchaseNews(PurchaseEnd end, string offer = "") => (End, Offer) = (end, offer);

        public PurchaseEnd End { get; }

        /// <summary>The id in money.json. Empty: not known.</summary>
        public string Offer { get; }

        /// <summary>With Arrived. 0 for what gives no crystals.</summary>
        public long Crystals { get; set; }

        public bool WasDouble { get; set; }

        /// <summary>With Waits: from then on the pack is free again. Null: nobody knows.</summary>
        public long? UntilMs { get; set; }

        /// <summary>With Refused: the word of the server.</summary>
        public string? Code { get; set; }

        /// <summary>With Refused, when somebody has closed this for a while: his words for the player, as they are.</summary>
        public string? FromTheOperator { get; set; }

        /// <summary>Whose news it is. A newer one takes the place of an older one.</summary>
        internal string About { get; set; } = "";

        /// <summary>How a purchase went on, and not only what came of a tap.</summary>
        internal bool IsOfAPurchase => End == PurchaseEnd.Arrived || End == PurchaseEnd.NotConfirmed || End == PurchaseEnd.Held || End == PurchaseEnd.NotPaid || End == PurchaseEnd.MoneyBack
            || End == PurchaseEnd.OtherAccount || End == PurchaseEnd.NotGood || End == PurchaseEnd.WaitOver;

        /// <param name="time">Writes a time for the player. Null: day, hour and minute where the phone is.</param>
        public string Text(StringTable words, Func<long, string>? time = null)
        {
            switch (End)
            {
                case PurchaseEnd.Arrived when Crystals > 0: return words.Text(TextIds.ArrivedCrystals, ("count", Crystals.ToString("N0", CultureInfo.InvariantCulture)));
                case PurchaseEnd.Waits when UntilMs is { } until: return words.Text(TextIds.WaitsUntil, ("time", (time ?? Here)(until)));
                case PurchaseEnd.Refused when !string.IsNullOrEmpty(FromTheOperator): return FromTheOperator!;
                case PurchaseEnd.Refused when Code != null && words.HasText("refused." + Code): return words.Text("refused." + Code);
                default: return words.Text(TextIds.Of(End));
            }
        }

        private static string Here(long atMs) => DateTimeOffset.FromUnixTimeMilliseconds(atMs).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }
}
