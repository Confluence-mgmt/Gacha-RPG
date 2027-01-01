# Expedition

Heroes go to one of three places, and some hours later a chest stands there (T-232).

- **One row is one chest.** `expeditions` has a row for each place where somebody is. `SendHeroes` writes it, `OpenChest` deletes it in the same change that gives. The key is (player, place), everything
  runs under the lock of the player, and a repeated request id gets its first answer. So a chest is given once: in a storm of taps, from two phones, and when the server dies in the middle.
- **Only the clock of the server counts.** No request has a time in it. `NowMs` and `BackAtMs` are for the page.
- **What was promised is what comes.** The chest is written down when the heroes leave. A change in `expedition.json` is for those who leave later, and a place that leaves the config still gives its chest.
- **Heroes stay usable.** They can fight, grow, change equipment and be used up. They only cannot be at two places. Who is back is free, also when the chest still stands there.
- **The budget.** Gold and material only, no crystals (the validator refuses them). Whoever opens each chest in the second it comes gets at most a tenth of what the energy of a day gives: `ExpeditionTests.InsideTheBudget`.
  What players get in 90 days: `tools/economy`.
- Lock order: after the player only its own row, then `wallet` as in every gift.
