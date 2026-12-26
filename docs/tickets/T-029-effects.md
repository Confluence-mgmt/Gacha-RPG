## T-029 Effects kit for five elements

**User:** Attacks explode with light

**Lane:** parallel

**Read:** This file is enough. The spec sections 15.5, 15.1, 15.2, 4.2 and the laws are copied below. Rulings that apply:

- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity builds run in their own GitHub workflow, so the fast check stays under 5 minutes (19.1)

**Borrows:** Unity particles, flipbooks and shaders. No Effekseer (C8)

**Owns:** `client/Assets/Game/Effects/` `client/Assets/Art/Effects/` `client/Assets/Game/Impact/`

**Stays out of:** `client/Assets/Game/Battle/` (T-092), `client/Assets/Game/UiKit/`

**Blocked by:** T-028, T-023

**Done when:**
1. All 6 layers for one Arts of each element used in the first fight, driven by `effects` in `animation.json` → `EffectsTests.SixLayers`
2. Each element is recognised without color by a blind judge → `docs/style/judge.md`
3. Readable at 120 px with 4 units and a boss → `ScreenshotTests.CrowdedFight`
4. Effects ask the one guard of light in `client/Assets/Game/Impact/` before anything bright or dark covers a large part of the screen, also the dark behind an Arts (`Darken()` in `ImpactShow.cs`), so a player who taps one Arts after the other never sees more than three large flashes in a second, on dark and on bright ground → `EffectsTests.OneGuardForAllLight`
5. Leftovers of T-023: the last hit of a fight gets its light first; a small flare on a burning card asks the guard; plain hits return when the cut-in painter fails in the middle of a fight; the band of a big word, the dark on the way to the next battle and the bell in the silence of a Break each have a test that notices their loss; a throw in `ImpactScreen.Update` takes back once and puts the field back to its place → `ImpactLeftoverTests`
6. The frame rate holds on the reference phone → `device check, by hand`

**Must-hold:** 2

**Notes:** Until 4 is done, an arena picture may be no brighter than gray #7B7B7B. No painted art exists yet: shapes come from code (R58), and the pictures are exchangeable later. Nothing moves in a way that makes garbage. The judge gets the pictures only, without their names. Unity runs on GitHub after the merge; before it, `dotnet` tests and pictures made with the painter that `tools/ui` or `client/Dotnet` has.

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

##### 15.1 The target

GS characters are not simple pixels and not smooth cartoons. They are detailed small figures with big heads and strong shapes, animated frame by frame with bright effects on top. Our target in one line:

> A collectible figurine painted in high-detail pixels, about 2.5 to 3 heads tall, dark colored outline, 3-step shading, readable at thumb size, exploding with light when it attacks.

It must feel as good as GS. It must not look like a GS character.

##### 15.2 The key lesson, and an honest limit

GS separates the **body** from the **effects**. That also suits AI. Current guides agree that AI is good at short, simple motion and still weak at long, complex attack combos. So:

- The body does one clear action: wind up, strike, recover. Under 1 second.
- The spectacle comes from effects, camera, cut-in, hit pause, shake and sound. Those are built by code and are fully in our control.

**No source proves that today's tools can match GS for a whole roster without human artists.** Phase 1 exists to prove it on one character before anything depends on it.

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

#### 1. Corrections to the spec that apply here

| # | Spec section | The spec says | Correct version |
|---|---|---|---|
| C8 | 4.2, 15.3, 15.5 | Start from Agent Sprite Forge. Try `effekseer-vfx-skill`. Community Unity bridges as a fallback | **No third-party skills, agent plugins or community MCP servers. Founder decision.** We write our own. Section 13 has the replacement for each |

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

##### 12.2 Instant fail

Any one of these sends it back, whatever the score.

- Purple to blue gradient background, glass blur panels, or glow on everything.
- Gold frames on black used as a shortcut for "premium".
- A grid of identical rounded cards used because nothing better was designed.
- Emoji or stock icons. Icons from two different families.
- Words inside a generated image.
- A default engine button or font.
- Broken hands, straps that end nowhere, unreadable symbols, light from two directions.
- A particle effect with no cause.
- Everything fades in the same way.
- Placeholder text or a claim the game does not support.
