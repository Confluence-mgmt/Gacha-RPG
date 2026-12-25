## T-021 Battle controls and overlay

**User:** Taps, swipes, and always knows what is ready

**Lane:** serial

**Read:** This file is enough. The spec sections 14.3, 14.4, 6.1, 6.3, 6.7, 4.2 and the laws are copied below. Rulings that apply:

- R6: A solo cut-in is a pause of the display. The sim does not tick during it, so length and skipping never change a result or a replay
- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity builds run in their own GitHub workflow, so the fast check stays under 5 minutes (19.1)

**Borrows:** Layout ideas from the best games of this kind, our own drawing. uGUI, as 3.2 says

**Owns:** `client/Assets/Game/BattleOverlay/`

**Stays out of:** `client/Assets/Scenes/` (T-020 owns Battle.unity), `client/Assets/Game/BattleView/`

**Blocked by:** T-020

**Done when:**
1. Tap for skill, tap the item for equipment, swipe up once, twice, three times for the Arts levels → `GestureTests.AllActions`
2. A swipe that is let go too early does nothing → `GestureTests.EarlyRelease`
3. Everything listed in 14.3 is on the screen, fed by events → `OverlayTests.ShowsEverything`
4. Critical, super critical, weak and resisted differ by shape or word, not only by color → `OverlayTests.NotOnlyColor`
5. Results, defeat and Continue screens → `OverlayTests.EndScreens`
6. Small phone, large phone and tablet: nothing overlaps or is cut off → `ScreenshotTests.Battle`

**Must-hold:** 3

**Notes:** Texts come from `/strings`.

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

##### 14.3 Battle overlay

- Bottom: four unit cards. Each shows health, gauge in 100-point segments, skill ring, three equipment buttons, status icons.
- Top: boss name, health with number of bars left, break bar, 5 orbs, status icons.
- A ready Arts card pulses. The swipe has a clear pull and release feel.
- Top right: auto, speed, pause.
- Big damage numbers. Critical, super critical, weak and resisted each look different, not by color alone.

##### 14.4 Comfort settings

Text size, reduced flashes, reduced shake, color-blind safe element shapes, battery saver at 30 frames, separate volume for music, effects and voice.

**Done when:** every screen is captured by the screenshot test on a small phone, a large phone and a tablet in all five states, and nothing overlaps or cuts off.

##### 6.1 Shape

- Real time, side view. Players' units on the left, enemies on the right [GS].
- **4 units, all yours.** There is no borrowed fifth unit [GS].
- Usually 3 waves, with the boss in the last [GS]. Config allows 1 to 5.
- Skills are fully charged at the start of every wave [GS].
- Defeat offers Continue: 5 crystals, full heal, price never rises. Continuing fails the stage's bonus goals.

##### 6.3 What a unit can do

| Action | Cost | Input | Typical power |
|---|---|---|---|
| Basic attack | None | Automatic | 100% |
| Skill | Cooldown, 10 to 18 s | Tap | 1,800 to 3,500% [GS] |
| Arts | 100 gauge | Swipe up | 15,000 to 30,000% [GS] |
| True Arts, Awoken units | 200 gauge | Swipe up twice | 30,000 to 100,000% [GS] |
| Super Arts, Ascended units | 300 gauge | Swipe up three times | 100,000 to 180,000% [OURS] |
| Equipment 1 to 3 | Own cooldown, 20 to 60 s | Tap the item | Varies |

- Using a skill cancels the unit's basic attack in progress.
- Arts play a cut-in of 0.8 s. True Arts 1.2 s. Super Arts 2.0 s. In solo play the battle pauses for the cut-in. In co-op it does not pause, and only the caster sees the full cut-in.
- Cut-ins can be shortened or turned off in settings.

##### 6.7 Break and the boss gauge

- Bosses have a **break bar** separate from health. Every action has its own break value: skills 600 to 1,800, Arts 1,000 to 3,000, True Arts 2,000 to 4,000, equipment 0 to 1,500 [GS].
- At zero the boss is **Broken for 10 seconds**, cannot act, and takes more damage. The bar then refills.
- Bosses also fill **5 orbs** over time. At 5 orbs they cast their big attack [GS]. Breaking the boss or hitting it with Paralysis, Freeze or Faint cancels the cast and empties the orbs.
- Base orb time is 5 seconds each. The big attack shows a 2-second warning.
- Some bosses take damage only while Broken, or only from one kind of damage. This is how bosses become puzzles.

##### 4.2 Unity rules for parallel agents

- Force Text serialization and Visible Meta Files are on. Every `.meta` file is committed with its asset.
- One git worktree per agent. `Library/` is never committed.
- **Scenes, prefabs and shared assets have one owner at a time.** Only integration tickets touch them.
- There are four scenes: Boot, Home, Battle, ArtLab. Everything else is built from code, UI files and config, so most tickets only add new files.
- Each feature folder has its own `.asmdef`.
- Logic lives in plain C# classes with tests. MonoBehaviours stay thin.
- Use Unity's official command line tool and its built-in MCP mode first. Community bridges are a fallback.
