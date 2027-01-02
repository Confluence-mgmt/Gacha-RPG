## T-282 Surfaces that shine

**User:** Every button, row and number looks made, bright and valuable, as in the game I love

**Lane:** serial

**Read:** This file, `docs/tickets/T-250-one-calm-kit.md` (point 0), `docs/style/look2.md`, `docs/KIT.md`, R74, R85, R110, R112, R120

**Borrows:** The places of all parts, the three tiers, the four roles of letters. Pictures we already own

**Owns:** `client/Assets/Game/UiKit/Logic/Look.cs`, `client/Assets/Game/UiKit/Logic/Parts.cs`, `client/Assets/Game/UiKit/Logic/Ink.cs`, `client/Assets/Art/UiKit/`, `docs/pictures/T-282/`

**Stays out of:** the fight panel, places and sizes of pages, any purchase, new ornaments

**Blocked by:** none

**Done when:**
1. Seen on the real pictures of Unity (run 53261739801) beside the recording, 2 January: places match, the material does not. Each of these is mended in the kit, once for all pages:
   - Plates and rows are brown-black, flat and matt. Wanted: a deep, saturated color of the page, lighter above and darker below, a lit upper edge, a dark lower edge, a thin inner line
   - Buttons are one dull navy. Wanted: glossy enamel, a hard band of light over the upper half, a bright rim, a colored foot; a second family of color for what is not "Back"
   - Words are plain white everywhere. Wanted: titles and button words with a dark outline and a soft fall of color; labels (HP, ATK, DEF, Skill, Lv, Battles) as colored marks; large numbers bold, slanted, outlined; gains in their own color
   - States whisper: "Complete" is gray, a place in a ranking is a bare number. Wanted: a tag that overlaps the edge, medals in gold, silver and bronze for 1 to 3, a shield from 4 on
   - A thing lies on a flat ellipse. Wanted: light of its element behind and around it, in steps without an edge (R120)
2. First only three pages: stage list, arena ranking, hero page. Before and after in the same state, then the orchestrator compares them with the reference. Only after that all pages
3. Still calm: at most one part of the top tier on a page, no new ornament, the eye finds the main button first -> `KitTests.OneJewelForAPage`
4. Contrast 4.5 to 1, also of an outlined word on its brightest place; nothing smaller; largest text still fits -> `KitTests.NoTextIsTooSmall`
5. As quick as before: no more draw calls than 10 % over today, memory within its limit
6. Two blind judges, sides mixed: after is better on each page, and "looks like a finished game" at 7 or more

**Must-hold:** 2, 4, 5

**Notes:** The founder on 1 January 2027: "UI is probably the worst part". T-250 set the rules, the result is too timid. A hired person makes the last skin (R112); this is what stands until then, and what shows them where things go.
