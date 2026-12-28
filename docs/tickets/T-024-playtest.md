## T-024 Playtest build

**User:** The founder plays the boss fight and wants another try

**Lane:** serial

**Read:** This file is enough. The spec sections 19.3, 14.1, 4.2 and the laws are copied below. Rulings that apply:

- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity builds run in their own GitHub workflow, so the fast check stays under 5 minutes (19.1)
- R9: Only the person or real testers close a finish line. While a gate waits, work that does not depend on its result goes on: Phase 2 to 4 server and sim logic may start before the art gate. Mass art (Phase 8) may not. This keeps section 20's rule about unfinished gates

**Borrows:** none

**Owns:** `client/Assets/Game/Playtest/` `docs/playtest/`

**Stays out of:** everything else

**Blocked by:** T-173, T-022, T-023, T-213

**Done when:**
1. One button on Home starts the fight against the server on AWS → `PlaytestTests.OneTapFight`
2. The frame rate, memory and loading time of 19.3 are measured on a real phone and written down → `docs/playtest/numbers.md`
3. A one-page sheet for testers: what to do, and the one question "again?". It never says how the art was made → `docs/playtest/sheet.md`

**Must-hold:** 1

**Notes:** Phase 1 finish line: "the founder plays the boss fight on his phone with real art and wants to play it again. At least 5 of 8 people who are not friends or family ask for another try. The same battle gives the same result on iPhone, Android and server." Only people can close it.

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

##### 19.3 Budgets

| Thing | Limit |
|---|---|
| Oldest supported | iOS 16, iPhone 11. Android 10, 4 GB memory |
| Frame rate | 60 on iPhone 12 and mid-range Android. 30 minimum on the oldest |
| Memory in battle | 900 MB |
| First download | 250 MB. Other art streams later |
| Cold start to Home | 8 seconds |
| Crash-free sessions | 99.5% |
| Battery | Under 15% per hour on iPhone 12 |

##### 14.1 Look

New and ours. Clean and modern menus around rich characters. The style guide is written in Phase 1 and approved by the founder before menu work starts. It sets colors, type sizes, spacing, buttons, frames for each rarity, icons, motion speeds, and the battle overlay.

- The whole app is portrait, the battle too (add-on C1). Everything works with one thumb.
- Any two screens are at most 3 taps apart.
- A menu opens in under 300 ms. A battle loads in under 4 seconds.

##### 4.2 Unity rules for parallel agents

- Force Text serialization and Visible Meta Files are on. Every `.meta` file is committed with its asset.
- One git worktree per agent. `Library/` is never committed.
- **Scenes, prefabs and shared assets have one owner at a time.** Only integration tickets touch them.
- There are four scenes: Boot, Home, Battle, ArtLab. Everything else is built from code, UI files and config, so most tickets only add new files.
- Each feature folder has its own `.asmdef`.
- Logic lives in plain C# classes with tests. MonoBehaviours stay thin.
- Use Unity's official command line tool and its built-in MCP mode only. No community bridge (add-on C8).
