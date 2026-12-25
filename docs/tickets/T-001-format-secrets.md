## T-001 Format and secret scan

**User:** No key or password can ever reach the repo or the app

**Lane:** parallel

**Read:** This file is enough. The spec sections 19.1 and the laws are copied below. Rulings that apply:

- R7: Each ticket adds its own file in `scripts/check.d/`. Nobody edits `scripts/check.sh`

**Borrows:** gitleaks (MIT) for secrets, `dotnet format` for style. Pin versions and check the download by hash

**Owns:** `scripts/check.d/10-hygiene.sh` `.gitleaks.toml` `.editorconfig` `tools/hygiene/`

**Stays out of:** `scripts/check.sh`, all product code

**Blocked by:** none

**Done when:**
1. A file with a planted fake key makes the step red, and removing it makes it green → `hygiene_rejects_planted_key`
2. Badly formatted C# makes the step red → `hygiene_rejects_bad_format`
3. The scan covers the whole git history, not only the working files → `hygiene_scans_history`

**Must-hold:** 2

**Notes:** Section 18.2 test 8: "No keys or passwords in the repo or the app. A scan runs on every check." Plant test keys at run time in a temp folder. Never commit one.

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

##### 19.1 The one command

`scripts/check.sh` runs, in order: formatting, secret scan, config validator, `Game.Sim` tests, server tests on a real temporary Postgres, client build check, client tests, banned words test (from Phase 9). Fast mode finishes in under 5 minutes. Full mode adds device builds and runs before each merge to a phase branch.
