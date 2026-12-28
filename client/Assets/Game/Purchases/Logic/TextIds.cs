using System;

namespace Game.Purchases
{
    /// <summary>Every text about a purchase, by its id in strings/text/purchases.en.json. A test looks up all of them.</summary>
    public static class TextIds
    {
        public const string ArrivedCrystals = "purchases.arrived_crystals";
        public const string WaitsUntil = "purchases.waits_until";

        public static string Of(PurchaseEnd end) => end switch
        {
            PurchaseEnd.Busy => "purchases.busy",
            PurchaseEnd.Arrived => "purchases.arrived",
            PurchaseEnd.NotConfirmed => "purchases.not_confirmed",
            PurchaseEnd.Waits => "purchases.waits",
            PurchaseEnd.WaitOver => "purchases.wait_over",
            PurchaseEnd.Cancelled => "purchases.cancelled",
            PurchaseEnd.Declined => "purchases.declined",
            PurchaseEnd.NoStore => "purchases.no_store",
            PurchaseEnd.NoAnswer => "purchases.no_answer",
            PurchaseEnd.UpdateNeeded => "purchases.update_needed",
            PurchaseEnd.Refused => "purchases.refused",
            PurchaseEnd.Unsettled => "purchases.unsettled",
            PurchaseEnd.Unknown => "purchases.unknown",
            PurchaseEnd.NotPaid => "purchases.not_paid",
            PurchaseEnd.Held => "purchases.held",
            PurchaseEnd.MoneyBack => "purchases.money_back",
            PurchaseEnd.OtherAccount => "purchases.other_account",
            PurchaseEnd.NotGood => "purchases.not_good",
            _ => throw new ArgumentOutOfRangeException(nameof(end)),
        };
    }
}
