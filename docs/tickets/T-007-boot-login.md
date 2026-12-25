## T-007 Boot: log in and show a server value

**User:** Opens the app, is signed in, and sees a value from the server

**Lane:** serial

**Read:** This file is enough. The spec sections 4.2, 14.2 and the laws are copied below. Rulings that apply:

- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity builds run in their own GitHub workflow, so the fast check stays under 5 minutes (19.1)

**Borrows:** MagicOnion client with YetAnotherHttpHandler

**Owns:** `client/Assets/Game/Boot/` `client/Assets/Game/Net/` `client/Assets/Scenes/Boot.unity` `client/Assets/Scenes/Home.unity`

**Stays out of:** Battle and ArtLab scenes

**Blocked by:** T-005, T-006

**Done when:**
1. Cold start logs in and Home shows the player rank and server time from the server → `BootFlowTests.ShowsServerValue`
2. No network: a clear offline screen with Retry, and Retry works → `BootFlowTests.OfflineThenRetry`
3. Lost answer: the retry uses the same request id → `NetTests.RetryKeepsRequestId`
4. The device secret is in Keychain or Keystore, never in PlayerPrefs → `NetTests.SecretStorage`
5. All text comes from `/strings` → `StringsTests.TermsOnlyInStringsFile`

**Must-hold:** 4

**Notes:** Plain stand-in screens: the real look comes with T-039 and T-040. Portrait only. Only Boot, Home, offline and update required of 14.2 are in this ticket, plain but tidy. From T-004: the server remembers a request id for 7 days, so the app drops a waiting request older than one day instead of sending it again. A retry sends exactly the same bytes, never a newly built message, because the server compares a checksum of what it received (see `server/README.md`).

**From T-048:** after each `Login` the app calls `Open` of the daily service: it settles the energy and answers with the whole screen.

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

##### 4.2 Unity rules for parallel agents

- Force Text serialization and Visible Meta Files are on. Every `.meta` file is committed with its asset.
- One git worktree per agent. `Library/` is never committed.
- **Scenes, prefabs and shared assets have one owner at a time.** Only integration tickets touch them.
- There are four scenes: Boot, Home, Battle, ArtLab. Everything else is built from code, UI files and config, so most tickets only add new files.
- Each feature folder has its own `.asmdef`.
- Logic lives in plain C# classes with tests. MonoBehaviours stay thin.
- Use Unity's official command line tool and its built-in MCP mode only. No community bridge (add-on C8).

##### 14.2 Screens

Boot, title, age question, starter choice. Home. Story map, stage detail. Team builder. Battle, pause, results, continue. Unit box, unit detail with tabs (stats, growth, equipment, story). Level, evolve, awaken, ascend, limit break, boost. Equipment box, detail, enhance, craft. Banner list, banner detail, odds, reveal, summary. Giant Bosses, Weekly Raid, room list, room, room results. Arena home, opponents, defense team, shop. Event home, event shop. Friends, guild. Missions, mail, news, shop, purchase history. Settings, account link, delete account, support, licences. Offline, maintenance, update required.

Every screen needs five states designed: normal, loading, empty, error, and locked with the reason.
