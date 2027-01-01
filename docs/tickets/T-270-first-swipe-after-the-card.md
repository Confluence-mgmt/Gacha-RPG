## T-270 The first swipe after the card counts

**User:** When a fight begins, my very first tap or swipe does what I want, even if the card before the fight is still fading

**Lane:** serial

**Read:** This file, `client/Assets/Game/UiKit/README.md`, `client/Assets/Game/BattleView/README.md` (the card before a fight), `client/Assets/Game/Resume/README.md`, the Unity run 53177535238 (job 164673494288)

**Borrows:** A page that leaves and lets the fingers through to what stands behind it already is usual in every UI system (`blocksRaycasts` in Unity, `pointer-events: none` on the web)

**Owns:** `client/Dotnet/Tests/FirstTouchTests.cs`, `client/Assets/Game/Resume/Tests/`

**Stays out of:** the swipe itself and the look of an Arts (T-264: `OpeningLessons.cs`, Impact), the pages for summon, equipment and shop (T-250, T-267), how Unity's run is divided (T-269)

**Blocked by:** T-266

**Done when:**
1. `SwipeSceneTests.FiftyOfFiftyByRealEvents` understands fifty of fifty again. Found: since T-266 the card before the fight goes softly, and for these 150 ms its "tap anywhere" still lay over the whole glass and took the finger. A test outside Unity is red before
2. `OverlaySceneTests.FingersPlayTheRealScene` finds no Image without a picture. Found: it is the same card, each place for a finger is an Image without a picture. A test outside Unity holds it, and that every empty place for an item has its sign
3. `ResumeTests.WholeWhileTheDiskIsFull` does not fall over when it reads in the very moment in which the writer takes a half block back. Whether the app can meet that is answered here, and held by a test

**Must-hold:** A screen that leaves still takes no second tap itself. Nothing is skipped and no limit gets wider

**Notes:** It adds one word to the kit (`KitScreen.Close`, letsThrough) and uses it at one place in `BattleScreen`; the pull requests that are open on 1 January 2027 do not touch these files. What a player noticed. (1) A tap or a swipe in the first 0.15 s of a fight did nothing, and the whole finger was lost, until he lifted it. (2) Nothing by itself: the Image is clear. It is the thing that took the finger in (1). (3) Nothing: only the test reads the file while it is written. The app asks first whether its own writer still holds the file (`SavedFights.IsHeld`) and says "still busy", and after the app was killed there is no writer any more.
