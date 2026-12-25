## T-029 Effects kit for five elements

**User:** Attacks explode with light

**Lane:** parallel

**Read:** This file is enough. The spec sections 15.5, 15.1, 15.2, 4.2 and the laws are copied below. Rulings that apply:

- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity builds run in their own GitHub workflow, so the fast check stays under 5 minutes (19.1)

**Borrows:** Unity particles. `effekseer-vfx-skill` (MIT) only if it passes on a real phone

**Owns:** `client/Assets/Game/Effects/` `client/Assets/Art/Effects/`

**Stays out of:** `client/Assets/Game/Impact/` (T-023)

**Blocked by:** T-028, T-023

**Done when:**
1. All 6 layers for one Arts of each element used in the first fight, driven by `effects` in `animation.json` → `EffectsTests.SixLayers`
2. Each element is recognised without color by a blind judge → `docs/style/judge.md`
3. Readable at 120 px with 4 units and a boss → `ScreenshotTests.CrowdedFight`
4. The frame rate holds on the reference phone → `device check, by hand`

**Must-hold:** 2

**Notes:** none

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
- Use Unity's official command line tool and its built-in MCP mode first. Community bridges are a fallback.
