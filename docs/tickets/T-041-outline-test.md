## T-041 Outline test for 23 characters (D06)

**User:** Tells every character apart at a glance

**Lane:** parallel

**Read:** This file is enough. The laws and the sections of the design add-on it needs are copied below. Rulings that apply:

- R10: Prepaid fal.ai credits with automatic top-up off are the budget cap. Every job logs its cost in its `asset.json`
- R18: All paid jobs run from one work folder, one at a time, started by the orchestrator only
- R24: No third-party skill, agent plugin, prompt pack or community MCP server or bridge. Ordinary well-known libraries from the official package source, pinned, are allowed
- R2: Unit ids are those of spec section 21

**Borrows:** none

**Owns:** `art-src/outlines/` `docs/style/outline-test.md`

**Stays out of:** `art-src/u01/`

**Blocked by:** T-030

**Done when:**
1. A one-page design brief for each of the 22 units and the event unit: one big idea from its kit, body shape, age group, face type → `art-src/outlines/briefs.md`
2. Across all: at least 5 body shapes, 4 age groups, 6 face types → `outline_roster_range`
3. All 23 as black shapes in one row at 120 px → `art-src/outlines/row.png`
4. Someone who has seen each once names at least 20 of 23; pairs that get confused are redesigned → `docs/style/outline-test.md`

**Must-hold:** 2

**Notes:** Look at the real screenshots first: `docs/REFERENCE_SCREENS.md` says where they are and what to see. Read section 21 of `docs/GACHA_RPG_SPEC.md` for names and kits: the one exception to "this file is enough". Fresh judges test first; the person has the last word. Before any final art of u02 and later.

**Levels in the add-on:** [GS] and [STD] build as written. [GS~] allow a few percent. [OURS] build it, keep the value in a token or config file.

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


---

# Copied from docs/DESIGN_ADDON.md, version 1.1

It wins over the spec text above in the eight points of its section 1. Pictures named here are in `docs/design-reference/`: position, size, order and time only, never their look.

#### 1. Corrections to the spec that apply here

| # | Spec section | The spec says | Correct version |
|---|---|---|---|
| C6 | 15.3 | No facing direction given | Battle figures are drawn **facing left**. Light comes from above and slightly in front, so a mirrored figure still looks right |

##### 9.1 Design

- **Outline test.** All 23 units as black shapes in one row at 120 px. A person who has seen each once must name at least 20. Any two that get confused are redesigned.
- **One big idea each,** taken from the unit's fighting idea, not from decoration. u01 grows stronger while the boss is Broken, so her weapon shows it. u03 spends health, so the costume shows it.
- **Quiet and busy areas.** About 70% of the figure is calm shapes, 30% carries detail. Detail sits at the face, the weapon and one more place. Even detail everywhere is the clearest sign of generated art.
- **Everything connects.** Straps go somewhere. Belts hold something. Armor could be taken off. Hands really hold the weapon.
- **Asymmetry with a reason.**
- **A range of people.** Across the roster: at least 5 body shapes, 4 age groups, 6 face types. If two heads could be swapped, one changes.
- **One light, one line.** Same light direction, line weight and number of shades as the master.
- **Words that produce sameness.** Do not use "epic", "highly detailed", "masterpiece", "trending" or artists' names in prompts. Describe shape, material, use and personality.

##### 11.4 Rules for any screenshot of another game

- Kept in a folder named `gs-reference` **outside the repo**, and listed in `.gitignore`.
- Opened only by design and review agents, to study layout, order, size and density.
- Never uploaded to an image or video generator, traced, cropped, color-picked, committed or shown in the store.
- **Final check:** our screen beside theirs. Same job and equal quality, clearly different look. If a GS player could mistake ours for GS, it fails.
