## T-272 The pages Unity really draws

**User:** No page of the real app has a black hole, a cut number or a mark on a face, and nobody has to wait for Unity to hear of one

**Lane:** serial

**Read:** This file, rulings R117 and R120, `tools/ui/README.md`, `client/ci/pictures.py`, the Unity run 53198181740 on be8f5286

**Borrows:** The measuring (`tools/ui`), the preview and the kit's own script for plates (`Paint~/calm.py`) are ours. Nothing is bought or fetched

**Owns:** `tools/ui/uicheck/`, `tools/ui/tests/test_ui.py`, `client/Assets/Game/UiKit/Logic/Parts.cs`, `client/Assets/Game/UiKit/Tests/Logic/PlateLight.cs`, `client/Assets/Game/UiKit/Tests/Logic/PreviewFile.cs`, `client/Assets/Art/UiKit/`, `docs/pictures/T-272/`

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
