## T-276 The summon page shows him at once, and small finds of the fourth build

**User:** Whoever looks at a banner sees the hero from the first picture on, taps an ability to see it, and finds nothing cut off and nothing twice

**Lane:** serial

**Read:** This file, rulings R85 and R120, `docs/pictures/T-254/fourth-build/README.md` with the pictures 04, 07 and 08 (branch `claude/T-254-first-play`), `client/Assets/Game/SummonScreens/README.md`

**Borrows:** Nothing is bought or fetched. Halden is cut out of a key picture that we own

**Owns:** `client/Assets/Game/SummonScreens/`, `client/Assets/Game/Home/Logic/MissionsPage.cs`, `client/Assets/Game/Home/Logic/HomePlaces.cs`, `ClaimAllMissionsRequest` in `shared/Game.Contracts/Daily/IDailyService.cs`, `ClaimAll` in `server/Game.Server/Daily/`, `figure_u14.png` and `client/Assets/Art/Heroes/Paint~/whole.py`, `client/Dotnet/Tests/StageGlassTests.cs`, `client/Dotnet/Tests/StageFlashTests.cs`, `client/Dotnet/Tests/StagePictures.cs`, `docs/pictures/T-276/`, and one check in `hygiene.py`, which belongs to T-008

**Stays out of:** Units, the columns of Equip and `UiKit/Logic/Parts.cs` (T-245), the grounds of the pages (T-273), Results (T-274)

**Blocked by:** none

**Done when:**
1. In each picture from the tap on he is there, as his painting or on the stage that has drawn him, and there is one change at most -> `SummonScreenTests.HeIsThereInEachPicture`
2. Painted fire goes on to the edges of the stage on a tall phone, a usual one, a small one and a tablet -> `StageFightTests.TheFieldIsAsLargeAsTheGlass`, `StageGlassTests.TheFightFitsTheGlass`
3. The four abilities are buttons of the kit, as large as a finger needs, and a tap plays that one at once, or a second after the last light when something shone. However fast a finger taps there is no fourth flash within a second, and the name of every ability of every hero stands inside its button -> `SummonScreenTests.ATapOnAnAbilityPlaysIt`, `SummonScreenTests.TheNamesOfEveryHeroFit`, `StageFightTests.AFingerNeedNotWait`, `StageFlashTests.HoweverFastAFingerTaps`
4. "Starter" and "Missions" each show their own, both have "Claim all", and it takes what its page shows -> `MissionsPageTests.EachPageShowsItsOwn`, `MissionTests.ClaimAllTakesOnlyWhatWasNamed`, `MissionServiceTests.ClaimAllOfAPage`
5. Whoever is new is new the first time he is shown -> `RevealTests.WhoIsNewIsNewTheFirstTime`
6. Halden stands whole wherever a whole figure stands -> `HeroArtTests`, `CutOutTests`
7. The message of the scene test says how many pixels are not the bare ground, and the fast rule finds each way to ask `style` for the picture of a camera -> `StageGlassTests.NobodyAsksStyleForThePictureOfACamera`
8. Second part: the poster has no straight ends, and a fast test hears of it when the next stage is not set up in advance -> `SummonScreenTests.ThePosterHasNoStraightEnds`, `StageGlassTests.TheFadeIsSoft`, `StageGlassTests.TheNextStageIsSetUpWhileOnePlays`, `StageFightTests.APreparedStageIsThereAtOnce`
9. Each file of Git LFS is in the repo as its pointer -> `python3 -I tools/hygiene/hygiene.py pointers`, `test_hygiene_rejects_a_picture_that_went_past_lfs`
10. After: `docs/pictures/T-276/`. Before: the pictures 04, 07 and 08 named above

**Must-hold:** An older app that names no missions still claims all. One hero is kept in memory at most

**Notes:**
- Why bare ground: the painting went as soon as the app knew that he has score sheets, and not when the stage was drawn. Loading him and the shapes took 1.5 s. Now he loads while the poster stands.
- Why the straight line: the field of the stage was always 983 high, and painted fire is cut where the field ends. On a phone of 1080 x 2400 the stage is 1,282 high. T-264 had repaired the same for the battle alone.
- A finger is felt where a part lay when its page was built. A button that waits beside the glass and comes in later is seen and dead in the app, and no fast test said so: `PaperMenu.Finger` tells it now.
- What the two pages are for: "Starter" is the first steps of a new player, there once. "Missions" is what comes again each day and week, and the days of play. It showed the steps too, and they filled the glass. When the last step is claimed "Starter" goes, and what was claimed there is kept under "Missions".
- Halden had a whole figure since T-266, for the pages of the team alone. It takes the place of the one in the arch, so there is one picture less.
- The pictures of the stage are drawn without Unity (`StagePictures`) and laid under the page. Below the field, behind the buttons, the ground there is its own mirror image.
- **The review (round one)** refused two things. A tap computed the rest of the move unseen, up to 12 s of it, and the gate of the light took that time as seen: so "Skill" four times a second flashed too often (R85), and the picture stood still for up to half a second. Now a tap sets up a new stage, made beside the main thread, and nothing shines on it until the last light is 1.05 s old: the worst is a fourth flash on 32,767 square units of the allowed 97,000. And six names were wider than their buttons: they stand on two lines, and the page's tests look at all eleven heroes.
- Why the poster ended in hard lines: the fade at its foot was painted for a page that was purple. Since the grounds of the pages are nearly black its purple end was the line itself. The new one is white and takes the color of the page from the look.
- How a whole picture came into the repo: Halden lay in `Assets/Game`, which has no Git LFS, and `git mv` took the entry along into `Assets/Art` as it was. The filter runs at `git add` alone. After such a move: `git add --renormalize <file>`.
- **The blind judge** (five pictures of the page, before the last change): nothing cut at the top, and the four read as buttons. Marks from 3 to 7 of 10, so not the 7 that VISUAL.md asks for. Repaired: the painting's boots stood behind the buttons, and a strip of fire was seen below them. Not repaired, because it is the battle's own art and would change every fight: the pale outline of the giant while he is struck, the red of the Super Arts, which looks coarse when it stands still, and a small hero beside a large giant. It also asks for a word at "12/90, Sure at 90".
