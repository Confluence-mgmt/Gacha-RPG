# The shop for real money

The place `Crystals` (`MoneyShopPage`), the price in money at a banner (`DirectDoor`, `DirectPopUp`), and `MoneyWatch`, which tells what came for money wherever the player is
in the menus. How a purchase runs: `Purchases/README.md`. The limit and the own purchases: `MoneyPages/README.md`. The server has the last word on everything here.

## Rules worth knowing

- **A price is what the store wrote** (`MoneyBook.PriceOf`). Without it there is nothing to tap, and no other price stands there. US dollars are shown only for the monthly limit.
- **What a part of a price comes to** (one summon, the worst case) says `StoreMoney`: it finds the store's own number in the store's own words and writes the new one the same way,
  rounded up, for whole summons only. When the words and the number do not agree it says nothing.
- **Pictures**: `Pile` puts crystals, chest and gift that we have before a piece of the painted world. `Preview~/pictures.mjs` draws two soft edges, which lie in `Menu/Resources` now: the Auto page uses one.
- **How many summons a pack is** counts single ones on the dearest banner. Eleven at once cost less, so nobody gets fewer.
- **The ticket**: whom he can choose stands above the numbers, and the server says the Luck and who comes as tokens. All of it is said before he pays, and again before he takes one.
- **A refunded summon that is still owed** stands at the price of each summon ("First pay what you owe"). A tap opens no store and says why.
- **A pause after too many refunds** stands above the packs, with its end and the way to support. Every price is dull then, and a tap opens no store.
- **One table, one size** for its words (`Rows`), and a pile never leaves its picture (`Pile`).
- **Gone, not dull**: what age, country, config or "only once" closes is not in `MoneyBook.OnSale`, and with nothing left the ways here are not there (`MenuPlace.IsThere`). A switch of
  the operator is something else: then the way is dull and a tap says his words. Whoever has an unused ticket always finds the way.
- **In the first session** (`SessionStep` before `Finished`) nothing is offered, and neither the store nor the country is asked. What was paid for still comes.
- **Crystals fly only out of `NewsPopUp`** and only with `PurchaseEnd.Arrived`. What a debt takes does not fly.
- **News are read when the player closes the box**, not when it opens. If the app ends in between he is told again. "My purchases" tells what it found itself, so the watch is quiet there.
- **A summon for money** is told by the portal, not by a box. It is said to be seen when the player has seen all of it. With crystals in the receipt it came as its price, and the box says why.
- **At every start and every new day of the game** `MoneyWatch` takes the days of the card and asks for summons that nobody saw. Each question by itself: one that fails holds up no other.

## Beside the recording

| Ours | There | Not the same, and why |
|---|---|---|
| The large banner and the plus in `ShopScreens` | the same places | "Restore" is "Deliver again" in My purchases |
| Rows with a price on the button | offers that swipe sideways | what one summon costs has to be read beside each price (`docs/PURCHASES_AND_LINKING.md`, 2.4) |
| One button above the two for crystals at a banner | the pull for bought crystals only | ours is for money. Both prices stand on it, the worst case and all chances behind it |

See it: run the tests of this folder, then `node client/Assets/Game/UiKit/Preview~/preview.mjs shots [folder]`. The pages of a banner need pictures that lie in `SummonScreens/Resources`, which
the preview does not look into yet.
