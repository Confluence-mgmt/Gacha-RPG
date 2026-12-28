## T-180 What an item says is what it does

**User:** Reads an item in the fight and can trust every word

**Lane:** serial

**Read:** This file, `docs/tickets/T-135-signs-of-kits.md`, `docs/tickets/T-166-new-effects-in-words.md`, `client/Assets/Game/BattleOverlay/README.md`

**Borrows:** The words and signs of T-135

**Owns:** `client/Assets/Game/BattleOverlay/`, `strings/text/battle.en.json`

**Stays out of:** `sim/`, `config/`, the unit page (T-166), the drawing of the signs

**Blocked by:** T-135

**Done when:**
1. A growing bonus says "up to", what works each second says "each second" (drain and healing), a bonus for this blow only is listed "in this blow" → `FightWordsTests.EveryEffectSaysWhatItDoes`
2. Conditions stand in the sentence (health, element, race, wounds), and of two bonuses of one kind both are named → `FightWordsTests.EveryConditionIsNamed`
3. Every effect, trigger and condition the schema allows gives a sentence, compared with what the sim does with it, also those no item uses yet → `FightWordsTests.AllTheSchemaAllows`
4. A sign is shown only while its effect gives something → `SignsTests.NothingForNothing`
5. With two barriers the bar never jumps up when the first is used up; "+10" and more fits its place → `SignsTests.TwoBarriers`, `SignsTests.WideNumbers`

**Must-hold:** 1, 3

**Notes:** From the review of PR 222. No row of today's config shows a wrong sentence; it must stand before T-134 gives the heroes their kits. Breaks nobody noticed there: earliest end of a cover, length of a state worked out from moments, panel without units, only the last barrier counted, Curse as "down", cover of or by a fallen ally, signs of a dead boss, drain as a buff.
