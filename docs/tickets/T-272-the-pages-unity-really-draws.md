## T-272 The pages Unity really draws

**User:** No page of the real app has a black hole, a cut number or a mark on a face, and nobody has to wait for Unity to hear of one

**Lane:** serial

**Read:** This file, rulings R117 and R120, `tools/ui/README.md`, `client/ci/pictures.py`, the Unity run 53198181740 on be8f5286

**Borrows:** The measuring (`tools/ui`), the preview and the kit's own script for plates (`Paint~/calm.py`) are ours. Nothing is bought or fetched

**Owns:** `tools/ui/uicheck/`, `tools/ui/tests/test_ui.py`, `client/Assets/Game/UiKit/Logic/Parts.cs`, `client/Assets/Game/UiKit/Tests/Logic/PlateLight.cs`, `client/Assets/Game/UiKit/Tests/Logic/PreviewFile.cs`, `client/Assets/Game/UiKit/Preview~/`, `client/Assets/Art/UiKit/`, `client/Assets/Game/Menu/Logic/Things.cs`, `client/Assets/Game/Menu/Logic/MenuDesk.cs`, `client/Assets/Game/RoomScreens/Logic/ResultPopUp.cs`, one line each in the pages of the Arena, the raid, energy, Equip, Units and drops, `grow_glow.png`, `client/Dotnet/Tests/SignsAndGlassTests.cs`, `docs/pictures/T-272/`

**Stays out of:** portal, what came, bag and town (T-271), the pages of a fight (T-264, T-270)

**Blocked by:** none

**Done when:**
1. Each real fault that Unity's pictures show is repaired in the app, in the style of the kit, and not silenced in the tool
2. What the tool says wrongly is repaired there, each time with a test that stays red for the real fault -> `tools/ui/tests/test_ui.py`
3. The reason why our fast pictures let a flat black drawer through is known, and a fast test is red for it from now on -> `PlateLight`
4. Every page of the newest run with pictures was looked at once at full size, with the five mistakes of R120 in mind: the list stands below
5. Before and after: `docs/pictures/T-272/`

**Must-hold:** No check becomes weaker

**Notes:**
- Why nobody saw the drawer: our pictures without Unity showed it just as black, and `tools/ui` is red on them too. But it ran on Unity's pictures alone, after an hour on main, and the run that had it was cut off before. The kit's panel is painted dark since T-250, and two colors, `well` and `off`, were still multiplied onto it.
- Do our fast pictures draw the same as Unity? The places, the words and what is opaque: yes. The light: no, until now. Unity mixes colors as light, our preview mixed the numbers of the file, so each half transparent dark was up to 30 of 255 too dark with us, and a soft light weaker than in the app. `paint.js` mixes as Unity does now: of 1,884 boxes on the pages that are the same on both sides 233 were more than 6 of 255 apart, now 18 of 1,444, six of them because this ticket repaired them. `Preview~/same.py` compares again after any run of Unity.

**The list: all 128 screens of run 53198181740 (be8f5286), the 100 pages on the small phone, then the menu pages on the tablet, the 28 pages of parts**

| Page | Found | Now |
|---|---|---|
| room-stickers, its words and its log | A black hole for a drawer | `panel-well`, a painted plate that lies deeper |
| parts-7, parts-26 | A dull panel was one dark field | `panel-off` |
| parts-2 | The ring with the stones lay on "10" and on both ends of "Quests" | The words lie on the ring |
| room-result | "Victory" stood out of its plate, the jewel lay on it | As large as its plate, in gold |
| unit-evolve and every card of stones, fragments and books of an element | Two things with one picture: five gray ones alike. The color was left to each page, and the cards forgot it | One file for each element, in its color and with its badge |
| arena | The medals had the star, which is the Echo Token | Their own sign |
| raid | The cores had a skull, and a disc on the next page | The disc |
| prepare-energy | The refill was a vial here and a bolt under Items | The bolt |
| equip, units | "Break" and "Limit break" had the portal, which is Summon | A chain that gives way |
| equip-item, also the Forge and growth | A light that ends in an edge | It fades out in a curve |
| result-lost | The foot of the hero on the buttons. The page is right on a low phone, but it had been built for another glass and did not hear of the new one. A phone that is unfolded would show the same | `MenuDesk` asks the page again |

**What the tool said wrongly:** "Continue" on Home (the outline of "2-4" has the color of its letters), the last bit of a row at the end of a list (my-purchases, options), and a plate of which a soft light leaves only a hair (first-starter, my-purchases). On the pictures of that run it is red now for the drawer, the dull panel and the "10", and for nothing else. A plate is let go only when a light or a shadow that reaches over its edge lies on it, or when less than 30% of a row is left at the end of its list: of the 3,129 painted boxes on the small phone that were judged before, 14. A board full of rows and a card with its picture are judged as before.

**Left, for whoever decides:**
- Heroes who are not painted yet (Tamsin Reyk and others) are still a dark shape in the Arena, the exchange and the list of heroes: R120 calls that a stand-in. It needs paintings.
- The star stands for Echo Tokens, Favorite, Evolve, Arts in the rules of Auto and "All goals reached", and the bolt for energy and for Skill. Each is a decision about the signs of the whole game, not a slip of one page.
- room-borrowed: "The fight starts" stands close under the chin of the giant, on his chest. 60 lower it lies on "2P is here", so it stays.
- Help: the small arrow at the end of the list lies on a line that is cut there. Unity makes no picture of Help.
- In a fight nothing was changed (T-264, T-270): the names of items lie on their pictures, and two floating names on heads in `battle-fight`.
- Unity's pictures of the tall phone and the tablet are taken after everything else in the scene was put to sleep, so there a page does not hear of the new glass. The app does.
