## T-076 The look, second round

**User:** Opens the game and it looks at least as good as the one he knows

**Lane:** serial

**Read:** This file, `docs/REFERENCE_SCREENS.md`, `docs/style/options.md` and `judge.md` on branch `claude/T-039-directions` (what was shown before), sections 3, 4, 11 and 12 of `docs/DESIGN_ADDON.md`. Rulings that apply:

- R24: No third-party skill, agent plugin, prompt pack or community MCP server
- R28, R30: The real screenshots are the source of truth
- R58, R72: Why this came late, and why it starts now
- R70, R71: The look of the figures; the menus must fit them

**Borrows:** The parts and the token file of T-040, the art tool of T-036, the real figure of T-030

**Owns:** `client/Assets/Art/UiKit/` `docs/style/look2.md` `docs/style/judge.md`

**Stays out of:** Screen code, `sim/`, `server/`, `config/`

**Blocked by:** T-021, T-040

**Done when:**
1. Home and Battle with real painted art, in the running app: two proposals that differ in shape, material and light, not only in color → `docs/style/look2.md`
2. Each stands beside the real screenshot of the same screen, outside the repo, and a fresh judge who is not told which is ours says where ours is weaker. Nothing is shown to the person before ours holds up in depth, light, detail and lettering → `docs/style/look2.md`
3. Only token file and pictures changed → `TokenTests.AnotherLook`, and no screen file is in the diff
4. The person likes one, seen on his phone → `QUESTIONS.md, answered`
5. A fresh judge names no copied picture, sign or character → `docs/style/judge.md`

**Must-hold:** 3

**Notes:** **R59 (new, wins over the layouts below):** Places, sizes, ways and times follow `docs/REFERENCE_TOUR.md` one to one. Our own pictures, frames, names. The first round (T-039) failed because everything was drawn by code, with stand-in figures and the same shapes three times. So: painted pictures first, then the frames around them. Look, never copy: no pixel, color or picture of the other game goes into the repo or a generator (law 7). Effects of T-029, marks of the second blind judge (all five named right without color): Light 7, Fire 6, Earth 6, Dark 5, Water 5. When painted art comes: Fire puts its peak on the target (one tall white-hot pillar) and its flames in front change shape; Dark gets smooth black tendrils drawn into the core instead of streaked shafts; Water gets a sharp foam crest, flow lines, no step in the lower edge, and crashes down on the target; Earth gets dark tapering gaps with lit edges and raised slabs; Light gets one shape of its own (a falling lance or seal) and fewer even rays. In all five the large layer goes on developing instead of only fading. Keep: curled flames, the black hooked star, spikes round the target, white core with ring and seal, the wave curling round the target.

Also here: a touch that the phone takes away (call, system gesture) reaches buttons of UiKit as a click, because the input system reads Canceled as "not pressed". `BattleOverlay/Touchpad.IsTakenAway` shows how to tell. UiKit has no crown: the best unit in the results has a star.
