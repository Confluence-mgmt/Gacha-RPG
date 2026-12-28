## T-188 The sentences of items, second look

**User:** An item says who gets what and until when, also in the rare cases

**Lane:** serial

**Read:** This file, `docs/tickets/T-180*.md`, `client/Assets/Game/BattleOverlay/README.md`, ruling R39

**Borrows:** `FightWordsTests.AllTheSchemaAllows`

**Owns:** `client/Assets/Game/BattleOverlay/`, `strings/text/battle.en.json`, `config/schemas/effects.schema.json`

**Stays out of:** `sim/`, the items themselves

**Blocked by:** T-180

**Done when:**
1. A revive that comes by itself says that it lifts the one who fell → `FightWordsTests.WhoFell`
2. A bonus with a time that is given under a question says "if", not "only while" → `FightWordsTests.IfOrWhile`
3. Two bonuses of one kind that do not add up are refused, or the sentence says which one counts → `FightWordsTests.WhichOneCounts`
4. A row without its amount is refused by the config check → `ConfigValidatorTests.NoEmptyAmount`
5. Better English: "All enemies take 10% more damage", "at full health" → `FightWordsTests.PlainEnglish`
6. The five breaks nobody noticed in the review of PR 235 have tests: a heal or price of exactly 1 s, "0 s left", the gauge sign at exactly 50% health, the item page and the fight's own rules (Arena heals), the empty page
7. "Heals all allies if you are under half" says so when the giver is lifted first and the others then get nothing, or the order is named as a point for the sim

**Must-hold:** 1, 2, 4
