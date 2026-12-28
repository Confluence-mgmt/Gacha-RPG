using System;
using System.Collections.Generic;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.MoneyPages
{
    /// <summary>One purchase: what became of it in whole sentences, and where there is help. Each sentence must be true in every case that leads to it.</summary>
    public sealed class OnePurchasePage : MenuPage
    {
        private readonly MyPurchaseInfo _one;

        public OnePurchasePage(MyPurchaseInfo one) => _one = one;

        public override string? Title => Desk.Words.Text(TextIds.One);

        /// <summary>For the row in the list.</summary>
        internal static string Short(MyPurchaseInfo one) => one.State switch
        {
            MyPurchaseState.Begun => TextIds.ShortBegun,
            MyPurchaseState.Waiting => TextIds.ShortWaiting,
            MyPurchaseState.NotPaid => TextIds.ShortNotPaid,
            MyPurchaseState.Given => one.Refund == MyRefund.All ? TextIds.ShortRefunded : one.Refund == MyRefund.Part ? TextIds.ShortPart : TextIds.ShortGiven,
            MyPurchaseState.Held => one.Refund == MyRefund.All ? TextIds.ShortRefunded : TextIds.ShortHeld,
            MyPurchaseState.MoneyBack => TextIds.ShortMoneyBack,
            MyPurchaseState.Forgotten => TextIds.ShortForgotten,
            _ => TextIds.ShortUnknown,
        };

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var story = string.Join(Said.Gap, Story());
            var high = Said.High(Desk, story, 896);
            var name = Said.Pack(Desk, _one.Offer, _one.Pieces);
            yield return Said.AboveBack();
            yield return Make.Part("What", "panel", "list", 60, 563, 960, 236 + high, e => e.Text = name);
            yield return Make.Text("When", "list", 92, 563 + 104, 896, 54, Said.Time(_one.AtMs) + (MoneyPlaces.RefundsAt(_one.Store) == null ? "" : "  " + Said.Store(Desk, _one.Store)), "quiet");
            foreach (var e in Said.Paragraphs(Desk, "Story", "list", 563 + 184, 896, story)) yield return e;
            var y = 563 + 256 + high;
            if (CanBeRefunded)
            {
                var text = words.Text(_one.Store == PurchaseStore.Apple ? TextIds.RefundAboutApple : TextIds.RefundAboutGoogle) + (_one.State == MyPurchaseState.Given ? " " + words.Text(TextIds.RefundTakes) : "");
                var about = Said.High(Desk, text, 896);
                yield return Make.Part("Refund/About", "panel", "list", 60, y, 960, about + 294, e => e.Text = words.Text(TextIds.Refund));
                yield return Make.Text("Refund/Words", "list", 92, y + 112, 896, about, text, "body", "left", true);
                yield return Make.Part("Refund", "second-button", "list", 140, y + about + 136, 800, 130, e => e.Text = words.Text(TextIds.RefundOpen, ("store", Said.Store(Desk, _one.Store))));
                y += about + 314;
            }
            if (MenuPlaces.Find(MenuPages.MenuPagesPlaces.Support) != null)
                yield return Make.Part("Support", (_one.State == MyPurchaseState.Held && _one.Refund != MyRefund.All) || _one.State == MyPurchaseState.Forgotten ? "main-button" : "second-button", "list", 188, y, 704, 130, e => e.Text = words.Text(TextIds.Support));
        }

        /// <summary>Somebody paid, and not all of it went back or is on its way.</summary>
        private bool CanBeRefunded => !_one.IsTest && _one.Refund != MyRefund.All && (_one.State == MyPurchaseState.Given || _one.State == MyPurchaseState.Held || _one.State == MyPurchaseState.Forgotten) && MoneyPlaces.RefundsAt(_one.Store) != null;

        private IEnumerable<string> Story()
        {
            var words = Desk.Words;
            if (_one.IsTest) yield return words.Text(TextIds.SaysTest);
            var until = ("time", (object)Said.Time(_one.UntilMs ?? 0));
            switch (_one.State)
            {
                case MyPurchaseState.Begun: yield return words.Text(TextIds.SaysBegun, until); break;
                case MyPurchaseState.Waiting: yield return words.Text(TextIds.SaysWaiting, until); break;
                case MyPurchaseState.NotPaid: yield return words.Text(TextIds.SaysNotPaid); break;
                case MyPurchaseState.MoneyBack: yield return words.Text(TextIds.SaysMoneyBack); break;
                case MyPurchaseState.Forgotten:
                    yield return words.Text(TextIds.SaysForgotten);
                    if (_one.Refund == MyRefund.Part) yield return words.Text(TextIds.SaysPart);
                    break;
                case MyPurchaseState.Held:
                    yield return words.Text(_one.Refund == MyRefund.All ? TextIds.SaysHeldRefunded : TextIds.SaysHeld);
                    if (_one.Refund == MyRefund.Part) yield return words.Text(TextIds.SaysPart);
                    break;
                case MyPurchaseState.Given:
                    yield return _one.Crystals > 0 ? words.Text(_one.WasDouble ? TextIds.SaysGivenDouble : TextIds.SaysGivenCrystals, ("count", Written.Number(_one.Crystals))) : words.Text(TextIds.SaysGiven);
                    if (_one.Refund != MyRefund.None) yield return words.Text(_one.Refund == MyRefund.All ? TextIds.SaysAll : TextIds.SaysPart);
                    if (_one.RefundSettles) yield return words.Text(TextIds.SaysSettles);
                    else if (_one.RefundedCrystals > 0) yield return words.Text(TextIds.SaysTaken, ("count", Written.Number(_one.RefundedCrystals)));
                    break;
                default: yield return words.Text(TextIds.SaysUnknown); break;
            }
        }

        public override void Tapped(string id)
        {
            if (id == "Support") Desk.Go(MenuPages.MenuPagesPlaces.Support);
            else if (id == "Refund" && MoneyPlaces.RefundsAt(_one.Store) is { } address) MoneyPlaces.OpenAddress(address);
        }
    }
}
