## T-241 The enemies are drawn: no more orange stand-ins

**User:** I fight a war hound, a shield bearer, a burned mage and a crimson knight, not orange shapes

**Lane:** serial

**Read:** This file, R58, R75, R89, R115, `docs/MOTION.md` (whole, "Buying"), `docs/CAMPAIGN.md` parts 2, 4, 5 and its list of names (`en_ember_hound` is the War Hound and so on), `tools/art/jobs/README.md`, `client/Assets/Game/BattleView/README.md`, `client/Assets/Game/Motion/Enemy/README.md`

**Borrows:** The way Kaeda's drawings were bought and read into pixels; the enemy's part of T-163

**Owns:** `art-src/worlds/`, `client/Assets/Art/Enemies/`, `client/Assets/Game/BattleView/`

**Stays out of:** the sim, the balance, heroes, the Fire Giant, menus

**Blocked by:** T-163

**Done when:**
1. The four bodies of world 1 as pixel figures of the one size of pixel: hound, shield bearer, mage, knight; each with standing, wind-up, strike, struck and falling -> `figure_sizes`
2. Every enemy of `config/enemies.json` with one of these four bodies is drawn, in the lights of his element by palette, and nobody without a drawing is left without a clear stand-in -> `EveryEnemyHasAFigure`
3. The captain with his crest, from the knight
4. They stand on the ground, wind up when the orb warns and fall when beaten, from the same events as today -> `EnemyFigureTests`
5. Memory and draw calls inside the budget with three waves; the limits of light hold
6. Two fresh blind judges beside Kaeda: "same game"; the person sees the picture
7. The true cost stands in the report

**Must-hold:** 1, 2, 4, 5

**Notes:** Limit 4 dollars in all, one try before a series, two tries for a drawing. If the names in `config` still differ from the campaign, the picture follows the campaign and the words stay out of this ticket. Takes over point 2 of T-142.
