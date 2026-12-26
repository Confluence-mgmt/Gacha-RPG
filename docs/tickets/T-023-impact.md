## T-023 Impact: pause, shake, flash, cut-in, sound

**User:** Every hit feels heavy

**Lane:** serial

**Read:** This file is enough. The spec sections 15.5, 6.3, 14.4, 16, 4.2 and the laws are copied below. Rulings that apply:

- R6: A solo cut-in is a pause of the display. The sim does not tick during it, so length and skipping never change a result or a replay
- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity builds run in their own GitHub workflow, so the fast check stays under 5 minutes (19.1)

**Borrows:** Unity particles and shaders. The starting values of 7.2 and 7.3 below. Placeholder sounds made by our own code

**Owns:** `client/Assets/Game/Impact/` `client/Assets/Art/Placeholder/`

**Stays out of:** `client/Assets/Game/BattleView/`: use its events

**Blocked by:** T-021

**Done when:**
1. Freeze, shake, flash and extras for each row of the table in 7.2, all from config → `ImpactTests.EveryStrike`
2. Only attacker and target freeze. In co-op the screen never freezes → `ImpactTests.FreezesOnlyTheTwo`
3. Cut-ins of 0.8, 1.2 and 2.0 seconds with the steps of 7.3, a still beat of 0.2, 0.3 and 0.4 s, controls stay visible → `ImpactTests.CutInSteps`
4. Another cut-in waiting: the first stops at 0.45 s. After the tenth time half length, unless turned off. Can be shortened or turned off → `ImpactTests.CutInQueue`
5. Never more than 3 flashes a second and never more than 2 full-screen layers, however crowded → `ImpactTests.FlashAndLayerLimit`
6. Reduced flashes and reduced shake are obeyed → `ImpactTests.ComfortSettings`
7. The battle hash is the same with everything on or off → `ImpactTests.NoEffectOnResult`

**Must-hold:** 3

**Notes:** **R59 (new, wins over the layouts below):** Places, sizes, ways and times follow `docs/REFERENCE_TOUR.md` one to one. Our own pictures, frames, names. Measure the cut-ins, the dark background and the win letters in `20_fight_recording.mp4` picture by picture before you set the numbers. Look at the real screenshots first: `docs/REFERENCE_SCREENS.md` says where they are and what to see. Sounds are stand-ins and are called so.

**Also touched, with leave:** `config/impact.json` with its schema, `shared/Game.Config/` (`Impact.cs`, `ConfigFiles`, `ConfigLoader`, `GameConfig`), `shared/Game.Config.Tests/`, `tools/validator/` (`ImpactCheck.cs`, one line in `LinkCheck.cs`), `config/README.md`: the numbers of 7.2 and 7.3 had no place (law 4). `BattleView`: `Fight.Waiting`, `Fight.Passed`, `Figure.Late`, `AsideX`, `AsideY`, `BattleScreen.HidePlainHits`, `BattleScreen.Field`, the ground goes on 90 beyond the glass, and the plate under the controls no longer hangs in the field that shakes, and `FlashGuard` with `Fight.Flashes`, the one guard for all light of the screen. `BattleOverlay`: `OverlayScreen.OverTheField`, `BigWord` and `Overlay` ask that guard, and `Tests/AssemblyInfo.cs`. `UiKit/AssemblyInfo.cs`: one line. A line in the README of the first two.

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
- No Effekseer and no skill for it: Unity particles, flipbooks and shaders only (add-on C8).
- Each element has its own shape language. Fire curls, Water arcs, Earth breaks, Light rays, Dark smears.
- Every strike has a hit pause, a flash, a shake and a sound. The times are in add-on 7.2.
- At most 2 full-screen layers at once. Never flash more than 3 times a second.

##### 6.3 What a unit can do

| Action | Cost | Input | Typical power |
|---|---|---|---|
| Basic attack | None | Automatic | 100% |
| Skill | Cooldown, 10 to 18 s | Tap | 1,800 to 3,500% [GS] |
| Arts | 100 gauge | Swipe up | 15,000 to 30,000% [GS] |
| True Arts, Awoken units | 200 gauge | Swipe up twice | 30,000 to 100,000% [GS] |
| Super Arts, Ascended units | 300 gauge | Swipe up three times | 100,000 to 180,000% [OURS] |
| Equipment 1 to 3 | Own cooldown, 20 to 60 s | Tap the item, or drag it onto the column of an ally. Hold to read it (add-on C4) | Varies |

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
- Use Unity's official command line tool and its built-in MCP mode only. No community bridge (add-on C8).


---

# Copied from docs/DESIGN_ADDON.md, version 1.1

It wins over the spec text above in the eight points of its section 1. Pictures named here are in `docs/design-reference/`: position, size, order and time only, never their look.

#### 7. Motion and impact

Everything here is drawing only. It never pauses or changes `Game.Sim`.

##### 7.1 Menus [OURS]

| Event | Time | How |
|---|---|---|
| Touch answers | Within 80 ms | Shrinks to 96%, darkens |
| Release | 120 ms | Returns with a small overshoot. One ring spreads |
| Screen opens | 250 ms | Parts arrive in reading order, 30 ms apart. Fast start, soft end |
| Screen closes | 160 ms | Faster than it opened |
| Pop-up | 200 ms | Drops in from 96% size |
| Number rolls up | 400 to 900 ms | Ticks speed up, last digit lands with a tone |
| Reward arrives | 600 ms | Flies in a curve to its counter, which bumps |

The player can always act before an animation ends. Nothing simply fades in when it could arrive from somewhere.

##### 7.2 Hits [OURS]

| Hit | Freeze of attacker and target | Shake | Flash | Extra |
|---|---|---|---|---|
| Basic | 40 ms | None | 60 ms | 6 to 10 sparks |
| Skill | 80 ms | Small, 150 ms | 60 ms | 15 to 20 sparks, light push on the target |
| Critical | 100 ms | Medium, 200 ms | 80 ms | Camera moves in 3% |
| Arts final hit | 150 ms | Strong, 280 ms | 100 ms | Background dims for 300 ms, floor light |
| Break | 200 ms | Strong, 300 ms | 120 ms | Bar shatters, sound drops out for 120 ms, then a deep bell |
| Last enemy falls | Slow motion 600 ms | Medium | White edge | Music cuts to the victory sound |

These are starting values, not GS measurements. In the GS footage checked, the battle clock kept running through normal hits, so GS does not stop the whole fight when a hit lands. Fighting games freeze for longer, about 9, 11 and 13 frames at 60 a second (150 to 220 ms), because only one hit lands at a time. We hit far more often, so ours are shorter. Tune them in D04 on a phone.

They replace the "2 to 5 frames" range in spec 15.5. In co-op, only the figures involved freeze, never the screen. Sound pitch varies by 8% so repeated hits do not sound like a machine.

##### 7.3 Arts cut-in

Picture: `07_cutin_timing.png`.

**What GS does [GS~],** from four solo cut-ins read in steps of 0.1 to 0.15 s:

- Speed lines flash across the field for 0.1 to 0.2 s.
- The art fills the field. The move's name arrives huge and shrinks into a dark band in about 0.3 s.
- The whole cut-in lasts 1.0 to 1.4 s. The battle clock is stopped. The controls stay visible.
- A still beat of 0.2 to 0.6 s follows with the clock still stopped. Then the damage lands.
- When another cut-in is waiting, the first one is cut to about half a second. Players never wait in a line.

**What we build.** The spec's lengths of 0.8, 1.2 and 2.0 s stay. They sit around the GS range.

1. **Strike, 80 ms.** Field dims, one bell note.
2. **Entry, 160 ms.** Speed lines, then the art slams in from the party's side in three layers moving at different speeds. The name lands large and settles in 0.3 s.
3. **Hold.** Slow push in. Hair, cloth and light keep moving.
4. **Exit, 120 ms.** The art tears toward the enemy and the attack starts from that same direction.
5. **Still beat** of 0.2, 0.3 or 0.4 s, then the hit.
6. **If another cut-in is waiting,** stop at 0.45 s and start the next.

After the tenth time a player sees the same cut-in, it plays at half length unless they turn that off.

##### 4.1 Where it comes from

The story is about great bells that hold the sky in place, falling islands, and a bell-keeper's apprentice (spec 21). That is our visual identity. No reference game studied here owns it.

**Direction A, "Bell Foundry". Recommended, and the default until the founder picks.**

- **Material:** cast bronze and dark night-blue enamel, with blue-green age marks where metal would really age: edges, corners, screw heads.
- **Shape:** the bell curve and the ring. Buttons have a slightly wider base, like a bell lip. Progress is shown as rings. Dividers are thin engraved lines with maker's marks.
- **Motion:** strike, then ring. A tap lands hard, then one thin ring spreads and fades.
- **Sound:** every interface sound is struck metal, wood or rope. Small buttons ring high, large ones low.
- **Break:** when a boss Breaks, the bar cracks like a bell.

**Direction B, "Sky Chart".** Navigator's maps: fine ink lines, wind marks, stamps, pale sky colors. Light and elegant. Risk: battle may feel weak.

**Direction C, "Island Festival".** Bold printed posters, cloth flags, thick shapes, bright flat color. Fun and loud. Risk: looks casual beside dark bosses.

Ticket D02 builds Home and Battle in all three, in the engine, with the same placeholder character. The founder picks one on his phone.
