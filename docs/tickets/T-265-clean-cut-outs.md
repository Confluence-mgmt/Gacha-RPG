## T-265 Clean cut-outs

**User:** I see my heroes and the town without white holes, rings, pasted signs or a build number: nothing looks cut out and glued on

**Lane:** serial

**Read:** This file, `docs/tickets/round-3-look.md` (causes 5, 6 and 9, rules 7, 11 and 12), R74, R82, R115 to R120

**Borrows:** Our own paintings and scripts. Hair: closed form matting and the estimate of the true color, both from PyMatting, as in T-215. Light: smooth falloff with grain, the usual answer to steps in an 8 bit picture

**Owns:** `client/Assets/Art/Heroes/`, `client/Assets/Art/Banners/Paint~/town.py`, `client/Assets/Art/Banners/Paint~/banners.py`, `client/Assets/Art/Places/`, `client/Assets/Game/App/ShownBuild.cs`, `client/Assets/Game/BuildInfo/BuildInfoPanel.cs`, `client/Assets/Game/BuildInfo/BuildInfoFeature.cs`, `client/Assets/Game/BuildInfo/Logic/BuildInfoLine.cs`, `client/Assets/Game/BuildInfo/Tests/BuildInfoSceneTests.cs`, `client/Assets/Game/Story/Preview~/figures.py`, `tools/art/post/cutouts.py`, `tools/art/post/cutouts.json`, `tools/art/post/tests/test_cutouts.py`, `client/Dotnet/Tests/CutOutTests.cs`, `client/Dotnet/Tests/BuildLineTests.cs`, `client/Assets/Game/SummonScreens/Preview~/portal.py`, `docs/pictures/T-265/`, and one line of the page in `client/Assets/Game/MenuPages/Logic/OptionsPage.cs`

**Stays out of:** the kit (Parts, look.json, frames: T-250), the cut edges of effect pictures (T-264), enemies, pixel figures, any purchase, any download of a picture or model

**Blocked by:** T-218, T-230, T-246, T-247, T-249

**Done when:**
1. No old ground stands between the locks of any of the ten heroes, in figure, face, bust, head, banner, story figure and fight card -> `test_ground_between_the_locks`, `test_ground_mixed_with_another_color`, `test_a_pale_ring_round_the_body`, `test_a_broken_pale_line_on_the_outline`, `test_flames_that_lose_their_light`, `test_every_spot_has_a_reason`, `test_a_place_once_looked_at_frees_no_other`, `CutOutTests.NothingIsOverALimit`
2. The light behind a hero ends at zero inside its picture, without a straight edge, a step or a line round the body -> `test_a_light_that_ends_in_a_straight_line`, `test_a_light_in_steps`, `test_a_line_of_light_round_the_body`
3. Nobody and no sign is pasted before a house; all houses have their light from the same side and a soft shadow on their rock, and the pictures are what `town.py` made -> `CutOutTests.NothingIsPastedBeforeAHouse`
4. The seams of both fight grounds stand out at most 0.07 from the stone round them (before: 0.17 at dusk) -> `test_glowing_seams`
5. The build number stands at the end of the options and nowhere else, and only in a test build -> `BuildLineTests`
6. Every picture in scope, also a new one, has to be measured as it is now, or the check is red; that needs no Git LFS -> `CutOutTests.EveryPictureWasMeasuredAsItIsNow`
7. Two fresh blind judges see only the pictures, in changed order

**Must-hold:** none

**Notes:** What `cutouts.json` leaves out or excepts stands there with its reason. `BuildLineTests.ItLiesOverNoWord` and `BuildInfoSceneTests.SmallAndNotInTheWay` measured the strip over the top bar; the strip is gone, so both gave way to tests that no page carries the number.
