# What each direction covers

The numbers live in `art-src/style/tokens.json` (colors), `a.css`, `b.css`, `c.css` (shapes) and `kit.js` (motion).
Sizes are points on a phone 390 wide. All of it can still change until the founder picks.

| Asked for | A: Bronze and Glass | B: Paper Sky | C: Clear Tone |
|---|---|---|---|
| Colors, with a job for each | [sheet](a/sheet.webp) | [sheet](b/sheet.webp) | [sheet](c/sheet.webp) |
| Danger, and nothing else on our side | Crimson `#a81f35` | Red `#b8303a` | Raspberry `#b3264a` |
| Type | Grenze Gotisch 54, 29, 21. Alegreya Sans 15, 13 | Londrina Solid 50, 35, 22. Nunito 15, 13 | Unbounded 31, 19, 15. Albert Sans 14, 13 |
| Smallest text | 11 | 11 | 11 |
| Spacing | 4, 8, 12, 16, 24 | the same | the same |
| Buttons: main, second, danger, pressed, locked | Lit glass in bronze | Two sheets, the upper one drops when pressed | Pills, a ring runs out when pressed |
| Rarity frames, told apart by shape | Square, arch, spire, side panes, crown of rays | 1 sheet, 2, 3 with ribbon, scallops, the figure steps out of a star | 1 ring, 2, broken third ring, four stones, sounding sun |
| Icons | Filled | Filled | Lines, filled when chosen |
| Elements | Curl, wave, broken block, rays, smear | The same, each on its own cut-out | The same |
| Motion, thousandths of a second: press, panel, screen, number, swipe, pulse | 90, 240, 280, 160, 200, 1200 | 70, 220, 260, 180, 160, 900 | 80, 200, 240, 140, 180, 1000 |
| Battle overlay | [battle](a/battle.webp) | [battle](b/battle.webp) | [battle](c/battle.webp) |
| Character | Stand-in, [brief](a/brief.md) | Stand-in, [brief](b/brief.md) | Stand-in, [brief](c/brief.md) |

The enemy's health and its charging attack use a red too, in all three: it is the danger on the screen.
Every screen change stays under the 300 of spec 14.1. The pulse is about once a second, far below the limit of 3 flashes a
second in 15.5. With "reduced flashes" on, the ready card keeps its raised place and loses the pulse.

## The battle overlay

- Bottom: four cards. The portrait is the skill button with its ring or bar, a swipe up on it lets the big attack go. Beside
  it health, the gauge in three parts of 100, status icons, three equipment buttons.
- Top: boss name, health with bars left (x12), break bar, 5 charges, status icons. Top right: auto, speed, pause.
- Numbers differ by size, shape and word: plain, CRITICAL, SUPER CRITICAL on a burst, WEAK with arrows up, RESIST with a shield.
- **Known limit:** four cards with three equipment buttons each leave about 34 points of width for a button, not the 44 we want.
  In the real overlay the touch area must reach above and below the picture. T-021 has to try this on a phone.

## What we took from other games: only where things sit

No picture was downloaded, copied or traced, and nothing of Grand Summoners was looked at.

- Player and settings in the top corners, money in a bar on top, notices at the left edge, the way to play large and near the
  thumb, a character in the middle: [Arknights wiki, Home Screen](https://arknights.wiki.gg/wiki/Home_Screen) for the groups.
- Main places in a bar at the bottom, the player's level and money on top of every menu: search summary of the
  [Dragalia Lost wiki](https://dragalialost.fandom.com/wiki/Basics) (the page itself could not be opened).
- Fixed places for each unit's bars and a boss bar in parts: common in the genre and asked for by spec 14.3. We found no good
  written source, so this part rests on the spec.

## Checks

- `style_contrast_check` and `asset_records_complete` run in `scripts/check.d/62-style.sh`.
- Contrast is measured on the finished screens, not only on the palette: the drawing script hides each text, looks at the
  pixels behind it, and keeps the weakest tenth. Outlined text is measured against its outline. Results: [contrast.json](contrast.json).
- Draw again: `scripts/turn.sh node art-src/style/render.js all`. It needs Playwright.

## Open

- The character pictures. They need the image key.
- The blind judge. The orchestrator starts one with fresh eyes and writes `judge.md`.
- The founder's choice. After that it becomes rulings.
- Tablet, small phone and the five states of each screen (spec 14.4) belong to the menu tickets.
