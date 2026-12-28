## T-008 Phone builds: TestFlight and Android

**User:** The founder installs the game on a phone from a link

**Lane:** serial

**Read:** This file is enough. The spec sections 19.3, 22.2, 4.2 and the laws are copied below. Rulings that apply:

- R3: Unity 6000.3.31f1, .NET SDK 10.0.405, MagicOnion 7.12.0, LogicLooper 1.7.0, MasterMemory 4.0.0, Npgsql 11.0.0. A MagicOnion call was run on .NET 10 before choosing. No previews
- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity builds run in their own GitHub workflow, so the fast check stays under 5 minutes (19.1)

**Borrows:** Unity's own command line, Apple's own `xcodebuild` and App Store Connect upload, GitHub macOS runners

**Owns:** `tools/hygiene/` `.github/workflows/phone.yml` `client/Assets/Editor/Build/` `tools/phone/`

**Stays out of:** `.github/workflows/check.yml`, `.github/workflows/client.yml`

**Blocked by:** T-007, T-173, T-202, T-211, T-228

**Done when:**
1. One start by hand makes a signed iOS build and puts it in TestFlight for internal testers only → `phone.yml`
2. The same run gives an installable signed Android file → `phone.yml`
3. The build number always goes up, and the commit shows in the app → `BuildInfoTests.NumberAndCommit`
4. No key appears in the log or the app → `hygiene_scans_history`
5. The Xcode project is made on Linux, only the signing part runs on macOS, and the run prints its minutes → `phone.yml`

**Must-hold:** 2

**Notes:** Android comes first (R99) with T-173, which makes `phone.yml`; here the iPhone is added. Lines 2 to 4 for Android are done there. No community action or plugin gets the signing keys or the Unity login (ruling R24). From the review of T-001, do these too: the finished app files (`.apk`, `.aab`, `.ipa`) are unpacked and scanned for keys before they go to anybody; in `hygiene.py` the made-up key gets a name no file can have (one with `\0`), `-c log.showRoot=true` is added, and a test puts a key in the last file of the first commit. macOS minutes cost about ten times Linux minutes ($0.062 against $0.006), so never build iOS on every push. Internal testers only. An external test group or a store page is public, and nothing public happens before Phase 9 is done.

**From the review of T-006, in Unity's full settings file:** `applicationIdentifier` is empty; Unity's own start picture is on (say whether a Personal licence may switch it off); `submitAnalytics: 1` and `AndroidReportGooglePlayAppDependencies: 1` sound like usage statistics to Unity and a list of our libraries to Google: look both up in the official documentation, switch off what is not needed, and what stays goes into the privacy text and the store's data form. `ForceInternetPermission: 1` comes with T-007.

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

##### 22.2 Only you can do these

| Needed by | Item |
|---|---|
| Phase 0 | Apple Developer account, Unity account and licence check, GitHub repo, AWS account with a spending alert, a Mac or a cloud Mac build service |
| Phase 1 | Keys and budget caps for the image and video tools. Approve the style guide and the master character |
| Phase 3 | Google Play account. A company account is cleaner than a personal one |
| Phase 7 | Company, bank and tax forms in both stores |
| Phase 9 | Final game name and term names. One lawyer review: names, age rules, terms, privacy, patents |
| Phase 12 | Press release on the button |

##### 4.2 Unity rules for parallel agents

- Force Text serialization and Visible Meta Files are on. Every `.meta` file is committed with its asset.
- One git worktree per agent. `Library/` is never committed.
- **Scenes, prefabs and shared assets have one owner at a time.** Only integration tickets touch them.
- There are four scenes: Boot, Home, Battle, ArtLab. Everything else is built from code, UI files and config, so most tickets only add new files.
- Each feature folder has its own `.asmdef`.
- Logic lives in plain C# classes with tests. MonoBehaviours stay thin.
- Use Unity's official command line tool and its built-in MCP mode only. No community bridge (add-on C8).

**From T-007:** no build step writes the address of the real server yet (committed: localhost, so a phone shows "No connection"), and there is no store address, so the update screen shows Retry and not Update. Both belong to the phone builds.
