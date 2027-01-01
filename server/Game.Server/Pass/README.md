# The pass

Seasons, steps and rewards stand in `config/pass.json`, and so do the points for a mission.

- **Points** come when the reward of a mission is claimed, by its period, in the same change (`IMissionClaims`). So a mission that is added to `missions.json` counts by itself. A mission that waits over the end of a season counts for the season in which it is claimed.
- **Once**: the player's lock, then the key of `pass_rewards` (player, season, step, row). A repeat with the same request id gets the first answer, one with a new id is told `pass_taken`, also long after the ids are forgotten.
- **The end of a season** takes nothing away: what was reached and not claimed waits without an end, and "claim all" gives it. So a season is never taken out of the config.
- **The paid row is closed.** It opens with `pass_seasons.paid_at`, and nothing writes that column. Without it the code refuses (`pass_paid_row_closed`), and so does a trigger of the table. Who sells it (T-127) writes it in the change that books the purchase, says what a refund takes, and decides whether crystals may stand in that row: until then `tools/validator/PassCheck.cs` refuses them.
- **No power that only money gives**: each thing of the paid row also comes without it (`PassConfigTests`).
- **Crystals**: the free row gives 10 in a season of 28 days. With it a free daily player gets 236 and 234 in months 2 and 3, and 240 is the most (`tools/economy/REPORT.md`). The validator allows 20 in 30 days.
- `PassBook` has the rules without clock and database; `tools/economy` asks the same class.
