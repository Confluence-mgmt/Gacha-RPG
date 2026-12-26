## T-094 Art tools for key poses in pixels

**User:** The person sees the first real hero in three ways, without a wasted dollar

**Lane:** parallel

**Read:** This file, `docs/ART_RESEARCH.md`, `tools/art/jobs/README.md`, `tools/art/post/README.md`. Rulings that apply:

- R66: Figures are true pixel art, 96 to 110 pixels high on 256 x 256. One approved still, key poses made as pictures and edited from that still, one grid, one palette, one foot line, held poses. No light or slash painted into the body
- R24: No third-party skills or packs. Written from the official pages of the two sellers. The project named in the research may be read for ideas, nothing is copied
- R10: Prepaid credit is the cap. Every job writes its cost
- R26: Frames count from 1
- Law 7: No picture, name or file of the reference game goes into a prompt, a reference slot or the repo. Law 8: every picture has its record

**Borrows:** T-036, T-037, T-028

**Owns:** `tools/art/`

**Stays out of:** `client/`, `server/`, `config/`, `docs/`

**Blocked by:** T-036, T-037

**Done when:**
1. A job of the kind "pose" sends the approved still and one change in words ("the only change: ..."), always starting from the still and never from the pose before. It refuses a still without papers or without approval → `test_pose_starts_from_the_approved_still`
2. fal.ai: the picture models of Google (Nano Banana 3), OpenAI (GPT Image 2.6) and FLUX 3.1 edit, with fields and prices read from their own pages today. A model that bills by tokens holds a safe highest price before it runs → `test_token_priced_model_holds_its_ceiling`
3. PixelLab as a second seller, from its official description at `https://api.pixellab.ai/v2/openapi.json`: change one picture, poses by skeleton, repair under a mask, fixed palette. Same ledger, same limits, same records, key `PIXELLAB_KEY` → `test_pixellab_job_is_held_and_recorded`
4. Grid reader: finds the pixel grid of a large picture, takes one color a cell, removes the background without a colored edge, sets the palette of the still and the foot line. A picture without a clear grid is refused with the reason → `test_grid_reader_gives_back_a_drawn_figure` (draw a figure, enlarge, blur, noise, read back: at least 98% of the cells right), `test_picture_without_grid_is_refused`
5. Checks against the still: height, weapon length by its two anchor points, palette, stray pixels, second weapon or limb as a warning. They never say "good", only "look here" → `test_longer_weapon_is_reported`
6. Holds: `unit.json` gives each action a list of poses with their lengths, by default from table 9.2 of the add-on. A pose that is held is stored once in the atlas and named in many frames. The pack opens in the app's FramePlayer without changing the app → `test_held_pose_is_stored_once`, `test_pack_keeps_the_players_format`
7. A comparison for the person: several ways side by side, moving with their real holds at phone size, on one quiet and one busy background, as an animated picture and a contact sheet → `test_comparison_shows_all_ways`
8. The whole way runs for free with a drawn figure and pretend sellers → `test_demo_runs_without_key_or_money`
9. Keys: both sellers also work when a proxy adds the real key and the variable holds a dummy; a dummy never counts as "no key" and no key is ever printed → `test_key_is_never_printed`

**Must-hold:** 1, 2, 3

**Notes:** No paid call in this ticket. The spending limits stay: 40 dollars a unit, 120 in all, plus a new one: 20 dollars for the trial. The old way (clips) stays usable for idle, move and as a guide.
