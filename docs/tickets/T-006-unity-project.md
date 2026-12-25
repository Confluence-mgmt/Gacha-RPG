## T-006 Unity project and four scenes

**User:** The app opens

**Lane:** serial

**Read:** This file is enough. The spec sections 4.1, 4.2, 19.3 and the laws are copied below. Rulings that apply:

- R3: Unity 6000.3.31f1, .NET SDK 10.0.405, MagicOnion 7.12.0, LogicLooper 1.7.0, MasterMemory 4.0.0, Npgsql 11.0.0. A MagicOnion call was run on .NET 10 before choosing. No previews
- R4: Code shared with Unity (`/sim`, `/shared`) is netstandard2.1 and C# 9, because that is what Unity 6.3 compiles
- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity builds run in their own GitHub workflow, so the fast check stays under 5 minutes (19.1)

**Borrows:** Unity URP 2D template settings, YetAnotherHttpHandler (MIT, spec 3.2). C# packages come through `dotnet restore` and our own small copy script, not through an editor plugin. Unity runs with its own command line, not with a community action

**Owns:** `client/` `scripts/check.d/50-client.sh` `.github/workflows/client.yml`

**Stays out of:** `server/`, `sim/`, `shared/`: reference them, never copy them

**Blocked by:** T-003, T-004, T-064

**Done when:**
1. The project opens in 6000.3.31f1 in batch mode with no compile error → `ClientBuildCheck.Compiles`
2. Boot, Home, Battle and ArtLab exist, are in the build list, and load → `SceneTests.FourScenesLoad`
3. Force Text and Visible Meta Files are on, and a file without its `.meta` makes the step red → `ProjectRulesTests.MetaFilesComplete`
4. `Game.Sim` and `Game.Contracts` compile inside Unity from the one source → `SharedCodeTests.SimRunsInUnity`
5. Each feature folder has its own `.asmdef`, and a new feature needs no change to a shared file → `ProjectRulesTests.FeatureRegistersItself`
6. IL2CPP builds for iOS (Xcode project) and Android finish → `client.yml`

**Already on main (PR 28 and two before it):** the project, the four scenes, the scripts and the log filter `client/ci/redact.py`. What is left waits for the Unity sign-in (QUESTIONS 1): the first run in Unity and the files that Unity makes. `licence.sh` goes on when the filter stops: make it fail too.

**If GitHub's sign-in fails (the person, 25 Dec 2026):** use Unity on the person's own PC. It is only there while they are at the office: when they say that they go away, everything that needs their PC pauses, and all other work goes on.

**Must-hold:** 1, 3

**Notes:** From the design add-on (C1): one shared safe area component, so nothing ever sits under the notch or the home bar. Battle opens in portrait on 1080 x 1920, 1080 x 2340 and a tablet: add `SceneTests.PortraitAndSafeArea`. Bundle settings: iOS 16 and Android 10 as minimum, ARM64, the whole app locked to portrait. Features register themselves, so two agents can add two features with no shared edit: T-010 and T-011 test exactly this. Needs the Unity licence secrets. Until they exist, prepare everything `dotnet` can compile and say what was not run.

**From the review of T-064:** add names near the limits of the filter to the fixed list in `PublicLogTests.ShowsWhatIsWrong`, or it lets a too strict filter pass: `GaugeTests.APassiveThatLostToATimedOnePaysAgainAfterAFall`, `GuildRulesTests.DeadInvitationsCountWhileTheInviterIsHere`, `StartTests.OnlyABackgroundJobMayDeclareThatItWrites`, `EquipRulesTests.AnotherUnitsItemIsTakenOnlyWhenThePlayerAgreed`.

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

##### 4.1 Repository

```
/client            Unity project
  /Assets/Game     our code, one assembly per feature folder
  /Assets/Art      imported atlases and effects only
/sim               Game.Sim (combat) and Game.Sim.Tests
/shared            Game.Contracts: API types used by app and server
/server            Game.Server (API and live rooms) and Game.Server.Tests
/config            all game data as JSON, with JSON schemas
/strings           names.en.json and text.en.json, the only home of display text
/art-src           masters, prompts, raw clips, asset records (Git LFS)
/tools             config validator, balance simulator, art pipeline, bot player
/docs              this file and the work notes
```

##### 4.2 Unity rules for parallel agents

- Force Text serialization and Visible Meta Files are on. Every `.meta` file is committed with its asset.
- One git worktree per agent. `Library/` is never committed.
- **Scenes, prefabs and shared assets have one owner at a time.** Only integration tickets touch them.
- There are four scenes: Boot, Home, Battle, ArtLab. Everything else is built from code, UI files and config, so most tickets only add new files.
- Each feature folder has its own `.asmdef`.
- Logic lives in plain C# classes with tests. MonoBehaviours stay thin.
- Use Unity's official command line tool and its built-in MCP mode only. No community bridge (add-on C8).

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


---

# Copied from docs/DESIGN_ADDON.md, version 1.1

It wins over the spec text above in the eight points of its section 1. Pictures named here are in `docs/design-reference/`: position, size, order and time only, never their look.

#### 1. Corrections to the spec that apply here

| # | Spec section | The spec says | Correct version |
|---|---|---|---|
| C1 | 14.1 | Battle is landscape | **Battle is portrait** [GS]. The whole app is locked to portrait |
| C5 | 3.2 | UI Toolkit for all menus, uGUI for the battle | Keep UI Toolkit for ordinary menus. Build **battle, summon reveal, results, and level-up or evolve celebrations in uGUI**. Unity's 6.3 manual recommends uGUI for in-game UI and lists animation clips and Timeline as supported there and not in UI Toolkit |
| C8 | 4.2, 15.3, 15.5 | Start from Agent Sprite Forge. Try `effekseer-vfx-skill`. Community Unity bridges as a fallback | **No third-party skills, agent plugins or community MCP servers. Founder decision.** We write our own. Section 13 has the replacement for each |
