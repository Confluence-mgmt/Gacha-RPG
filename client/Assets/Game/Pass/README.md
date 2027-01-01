# The pass

A season with steps, and two rewards at each: free at the left, paid at the right (T-231). Rules and numbers: `server/Game.Server/Pass/README.md`, `config/pass.json`.

| File | Does |
|---|---|
| `PassWatch` | Asks the server after each start, when the missions have changed, when a season ends, and every ten minutes. Quietly, and not during the first session. Button and page read from it |
| `PassPage` | The page. Five steps at a time, and it opens where a reward waits, else at the step that comes next |
| `PassPlaces` | The round button on Home, at the place that `HomePage` keeps for it. Without a season there is none. "!" while something can be claimed |

**Borrowed** from good passes of other games in portrait: the current step large at the top with the points to the next one, the next prize in large, two rows with the numbers between them, "Claim all".
**Left out on purpose:** a button to buy, a price, a countdown in hours, red, "last chance", steps that money skips. How long the season lasts stands there in the quiet blue, in days.

**The paid row** can be seen and is locked. A tap on its head says that it is not for sale. Who sells it one day (T-127) has to change that text, `pass.paid_about`.

**Pictures**: each thing has the sign that `Things.Icon` gives it. Better ones with the same names need no change here.

**See it**: run the tests (`--filter FullyQualifiedName~Game.Pass`), then `UiKit/Preview~/preview.mjs shots [folder] Plain '^Pass'`.
