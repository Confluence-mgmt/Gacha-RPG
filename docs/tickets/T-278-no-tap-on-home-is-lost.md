## T-278 No tap on Home is lost

**User:** Each button answers the first time I touch it

**Lane:** serial

**Read:** This file, `client/Assets/Game/UiKit/README.md`, `docs/pictures/T-254/fifth-build/README.md` on branch `claude/T-254-first-play`

**Borrows:** `Layer.Show` and its tests, the slides of Home as they are

**Owns:** `client/Assets/Game/Menu/Logic/Layer.cs`, `client/Dotnet/Tests/LostPressTests.cs`, `docs/pictures/T-278/`

**Stays out of:** the look of Home and of every other page, results (T-274), the summon page (T-276), hero pages (T-245)

**Blocked by:** T-250

**Done when:**
1. A press that begins before, in or after any change of Home reaches its button, for every button and at each moment of both slides. `LostPressTests.APressLivesThroughASlide` and `APressLivesThroughAChange`, red on main of 2 January. The cause is gone too: `AtRestHomeIsNeverOpenedAnew`
2. The same for every page that changes by itself while a finger may be down: counters, countdowns, slides, answers of the server. The list is made by the test and not by hand. `LostPressTests.NoPageLosesAPress`
3. One rule in the kit and no repair for each page: a page that is really opened anew keeps the finger that is down, and only for the button that was pressed: the same identity, given by the page, and the same words, picture, target and price. Else the press does nothing. `OnlyWhatWasPressed`, `AnOfferOpensItselfOrNothing`, `AHouseThatLeftIsNotAnother`, `ReadyDoesNotBecomeStart`
4. Nothing is tapped twice, and a press that left its button still does nothing. `LostPressTests.APressThatLeftDoesNothing`
5. No more time and garbage for each picture than before

**Must-hold:** Home and all other pages look as before, pixel for pixel, in a standing moment

**Notes:** The robot tapped 35 times on Home of build 6b958180; 4 taps did nothing, each at the beginning or end of a slide of the banner or the hero. While one slides, Home has one part more (`HomePage.cs`, about line 147), so `Layer.Show` does not change the page but opens a new one, and once more at the end. A finger that is down goes with the old page. That happens about three times in four seconds. The tests stand in `client/Dotnet/Tests`, for only there all features are together. In Unity: `HomeSceneTests.NoPressIsLostWhileHomeSlides`.
