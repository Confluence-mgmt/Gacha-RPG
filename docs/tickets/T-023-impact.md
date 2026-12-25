## T-023 Impact: pause, shake, flash, cut-in, sound

**User:** Every hit feels heavy

**Lane:** serial

**Read:** This file is enough. The spec sections 15.5, 6.3, 14.4, 16, 4.2 and the laws are copied below. Rulings that apply:

- R6: A solo cut-in is a pause of the display. The sim does not tick during it, so length and skipping never change a result or a replay
- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity builds run in their own GitHub workflow, so the fast check stays under 5 minutes (19.1)

**Borrows:** Unity particles and shaders. Known values for hit pause and screen shake from published talks. Placeholder sounds made by our own code

**Owns:** `client/Assets/Game/Impact/` `client/Assets/Art/Placeholder/`

**Stays out of:** `client/Assets/Game/BattleView/`: use its events

**Blocked by:** T-021

**Done when:**
1. Every strike has 2 to 5 frames of hit pause, a flash, a shake sized to damage, and a sound → `ImpactTests.EveryStrike`
2. Cut-ins of 0.8, 1.2 and 2.0 seconds, which can be shortened or turned off → `ImpactTests.CutInLengths`
3. Never more than 3 flashes a second and never more than 2 full-screen layers, however crowded → `ImpactTests.FlashAndLayerLimit`
4. Reduced flashes and reduced shake are obeyed → `ImpactTests.ComfortSettings`
5. The battle hash is the same with everything on or off → `ImpactTests.NoEffectOnResult`

**Must-hold:** 3

**Notes:** Sounds are stand-ins and are called so.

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

##### 15.5 Effects

- Layers for each Arts: charge, travel or slash, impact, after-glow, floor light, screen effect.
- Made with Unity particles, shaders and flipbooks. Flipbooks can come from video clips on black, drawn with additive blending.
- `effekseer-vfx-skill` (MIT) lets agents build and review effects, and supports Unity 6. It does not document phone support, so test it on a real phone before adopting it.
- Each element has its own shape language. Fire curls, Water arcs, Earth breaks, Light rays, Dark smears.
- Every strike has: 2 to 5 frames of hit pause, a flash, a shake sized to damage, a sound.
- At most 2 full-screen layers at once. Never flash more than 3 times a second.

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

##### 14.4 Comfort settings

Text size, reduced flashes, reduced shake, color-blind safe element shapes, battery saver at 30 frames, separate volume for music, effects and voice.

**Done when:** every screen is captured by the screenshot test on a small phone, a large phone and a tablet in all five states, and nothing overlaps or cuts off.

#### 16. Audio

- **Music, 12 tracks:** title, home, story calm, story tense, 3 battle, giant boss, weekly raid, summon, victory, defeat. Loops cleanly. Boss music has a second layer that enters below 50% health.
- **Effects:** about 180. Each element has its own hit family. Interface sounds are short and soft.
- **Voice:** 8 short lines per 5★ and Ascended unit: summon, skill, Arts, True Arts, hurt, win, fall, home. Use only licensed synthetic voices, never a copy of a real person.
- **Terms seen in November 2026, check again on the day:** Eleven Music allows indie games under $500,000 revenue. ElevenLabs sound effects need a paid plan. Suno needs a paid plan at the time the song is made. Udio does not allow it.
- Mix so that Arts and warnings are always heard.

##### 4.2 Unity rules for parallel agents

- Force Text serialization and Visible Meta Files are on. Every `.meta` file is committed with its asset.
- One git worktree per agent. `Library/` is never committed.
- **Scenes, prefabs and shared assets have one owner at a time.** Only integration tickets touch them.
- There are four scenes: Boot, Home, Battle, ArtLab. Everything else is built from code, UI files and config, so most tickets only add new files.
- Each feature folder has its own `.asmdef`.
- Logic lives in plain C# classes with tests. MonoBehaviours stay thin.
- Use Unity's official command line tool and its built-in MCP mode first. Community bridges are a fallback.
