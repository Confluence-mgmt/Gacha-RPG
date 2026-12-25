## T-005 Strings: names and text

**User:** Every word a player sees can be changed in one place

**Lane:** parallel

**Read:** This file is enough. The spec sections 15.9 and the laws are copied below. Rulings that apply:

- R2: Real units use the ids of section 21 (`u01` ... `e01`). `u_fire_attacker_01` in 15.6 and 17.1 is a format example. Section 21 says "Ids are final"
- R4: Code shared with Unity (`/sim`, `/shared`) is netstandard2.1 and C# 9, because that is what Unity 6.3 compiles
- R7: Each ticket adds its own file in `scripts/check.d/`. Nobody edits `scripts/check.sh`

**Borrows:** Looked at Unity Localization: it ties the text to Unity assets, and 4.1 wants plain JSON files

**Owns:** `strings/` `shared/Game.Strings/` `shared/Game.Strings.Tests/` `scripts/check.d/25-strings.sh`

**Stays out of:** `config/` (T-002), all other code

**Blocked by:** none

**Done when:**
1. A missing id shows a visible marker in tests and never crashes → `StringsTests.MissingIdIsVisible`
2. Placeholders such as `{amount}` are filled, and a missing one is reported → `StringsTests.FillsPlaceholders`
3. A GS display term in any code or config file outside `/strings` makes the step red → `StringsTests.TermsOnlyInStringsFile`
4. The banned words list exists as data, ready for the Phase 9 test, and is not switched on yet → `StringsTests.BannedListLoads`

**Must-hold:** 2

**Notes:** Scan only `/client`, `/sim`, `/shared`, `/server`, `/config`. Notes in `/docs` may use the terms.

**Tags in the spec:** [GS] build as written. [OURS] build it, the number may be tuned in config. [CHECK] build it behind a config value.

---

# Copied from docs/GACHA_RPG_SPEC.md, version 3.0

#### 2. Laws

Breaking one of these makes the game wrong, not just unfinished. Each has an automated test.

1. **The server decides everything of value.** Rolls, drops, currency, ownership, battle results. The phone shows and asks.
2. **Combat code exists once.** `Game.Sim` runs in the app and on the server. Nobody writes a second version.
3. **Same input, same result.** The same seed and the same player inputs give the same battle on every device.
4. **No balance number in code.** Every tunable number lives in `/config` and is checked by a validator.
5. **Nothing is granted or charged twice.** Every request that changes something carries a request id. A repeat returns the first answer.
6. **The odds shown are the odds rolled.** The odds screen and the roller read the same config. A test proves it.
7. **No GS files, ever.** No GS art, sound, story text, screenshots or extracted data in the repo, in AI prompts, or as AI reference images. GS terms are allowed only in the strings file, until Phase 9.
8. **Every generated asset has a record.** Tool, model, prompt, date, licence terms, and what a person changed (15.8).

##### 15.9 Working names

Code and config use plain ids that players never see: `ether`, `arts`, `true_arts`, `boost_atk`. Display names live only in `/strings/names.en.json`. While we build, that file uses the GS terms. In Phase 9 one ticket replaces the file. A test then fails the build if any word on the banned list appears in text, images or audio that a player or store reviewer can see or hear, including the store page.

**Banned list:** Grand Summoners, Battle Ether, True Arts, Super Arts, Awoken, Awakening Soul, Dream Awakening, Summoners' Road, Rainbow Gem, Soulgem, Tasmon, Kilmon, Tufmon, Defmon, Golcat, Metal Chicken, Crest Palace, Lucky Apple, True Weapon, Alchemy Stone, Secret Weapon.

Plain genre words such as skill, arena, raid, luck, limit break, evolve and energy stay.
