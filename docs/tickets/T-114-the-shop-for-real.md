## T-114 The shop for real money on screen

**User:** I see what a pack costs in my money, what it gives, and what a pull costs me, before I pay

**Lane:** parallel

**Read:** `client/Assets/Game/ShopScreens/README.md`; `docs/REFERENCE_SCREENS.md`; R59; `docs/PURCHASES_AND_LINKING.md` 2.4, 3.2 to 3.5; T-113

**Borrows:** The shop of the recording; the points of the FTC's proposed order and of the EU principles

**Owns:** `client/Assets/Game/MoneyShop/`

**Stays out of:** the shops for earned currency, the flow of T-113, the summon screens except the direct price

**Blocked by:** T-110, T-111, T-113

**Done when:**
1. Prices are those of the store in the player's money; without them no pack can be tapped, and no dollar price is shown in their place → `MoneyShopTests.OnlyRealPrices`
2. Each pack shows crystals, the doubling if it is still there, how many pulls that is and what one costs → `MoneyShopTests.ShowsWhatAPullCosts`
3. Paid, free and owed crystals are shown apart; with a debt the buy window says how much goes to it → `MoneyShopTests.ShowsWhatIsOwed`
4. Waiting, paid but not arrived, arrived and refused each have their picture and text; crystals fly only when the server has booked → `MoneyShopTests.NoFlightBeforeBooking`
5. On a banner the direct price stands beside the crystal price, the odds are one tap away, and the worst case is shown in pulls and money → `MoneyShopTests.DirectPriceBesideCrystals`
6. Where buying is closed by age, country or config there is no button and no empty hole → `MoneyShopTests.ClosedMeansGone`
7. In the first session nothing is offered → `MoneyShopTests.NothingInTheFirstSession`
8. No countdown that is not a real end, no text that urges to buy → `MoneyShopTests.NoFalseHurry`
9. All texts in all languages fit; pictures from the review tool for each state → `MoneyShopTests.TextsFit`

**Must-hold:** 1, 2, 4, 5

**Notes:** Entry by the crystal counter as well (add-on 5.3) and by the places kept free in `ShopScreens`. Screens go through the picture judge as usual. Few lines in `SummonScreens` and `ShopScreens`: list them. Normal review; the money rules are in T-113 and on the server.

**From the review of T-113:** `IPhoneStore` has no call for prices: this ticket may add one.

**From the last review of T-113:** `IPhoneStore` needs a call that gives each price as the store writes it, in the player's money: this ticket may add it; the screen must call `Read`. Also: a test for `_notes.Forget()` in `ForgetAccount`; the comment at `WaitNotes.Told` ("leads back to nothing") is too strong, a short number of Apple can be guessed from its checksum: correct it or add a random salt kept on the phone.

**From T-110:** call `TakeCardDays` at every start and after buying a card; `GetPacks` shows what the ticket offers before the purchase; texts for the new error codes; the warning before a deletion names an unused ticket.
