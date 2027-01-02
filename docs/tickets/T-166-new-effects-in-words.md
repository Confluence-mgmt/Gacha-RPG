## T-166 The unit page says what the new effects do

**User:** I read on the unit page exactly what an ability does, and see it in the fight

**Lane:** serial

**Read:** This file, `config/README.md` (table of effects), the README of the unit pages and of the fight view, report of T-128 in its PR 162

**Borrows:** The wording and the signs of the effects that are there today

**Owns:** `client/Assets/Game/Units/` (words of effects and their tests), `client/Assets/Game/BattleView/` (signs and words of effects only), `strings/text/units.en.json`

**Stays out of:** `sim/`, `config/`, `server/`

**Blocked by:** T-133, T-134, T-137, T-149, T-153, T-192, T-212, T-218, T-225, T-241, T-245, T-252, T-279, T-280, T-285

**Done when:**
1. Every kind of effect in the config has a full sentence, with target, strength and time; a kind without one turns the test red → `EffectWordsTests.EveryKindIsSaid`
2. A resistance names the kind of damage it is against → `EffectWordsTests.NamesTheKindOfDamage`
3. A heal over time says "each second" and for how long → `EffectWordsTests.SaysEachSecond`
4. The sign points up when something is good for the one who carries it, down when it is bad ("takes more Break" is down) → `EffectWordsTests.SignsPointTheRightWay`
5. A break bar that starts shorter is told once at the start of the fight → `EffectWordsTests.TheShorterBarIsTold`

**Must-hold:** 1, 4

**Notes:** From the report of T-128, which only knows the fight itself.
