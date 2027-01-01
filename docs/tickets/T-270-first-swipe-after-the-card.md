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

Second part, after the first is in main:
4. Every other screen still swallows a second tap while it goes, above all where he buys, pulls or spends. `PaperMenu` is red in every test of a menu when one lets a finger through; what only Unity compiles is read by `FirstTouchTests`
5. A quick second tap on "Tap to begin", or any while the card still fades after a tap, spends no item and no skill; a swipe counts at once, and so does the tap of a player who did not tap the card (`SecondTap`)
6. The field takes fingers before the card in front of it goes, and not one picture later
7. In a lesson a finger that rests on the card opens no box that contradicts it ("Nothing works on this unit now.")
8. No half number while a Break slows the time. T-266 had looked only for a time that stands still

Third and last part:
9. Each finger is a second tap for itself: two thumbs in that moment spend nothing either, and none of it stays for the next tap (`Gestures`)
10. The second tap switches no button: not Auto, not the pace, not the menu
11. The test that looks for a screen that lets fingers through sees every spelling, and not only `Close(true)`

**Must-hold:** A screen that leaves still takes no second tap itself. Nothing is skipped and no limit gets wider

**Notes:** It adds one word to the kit (`KitScreen.Close`, letsThrough) and uses it at one place in `BattleScreen`; the pull requests that are open on 1 January 2027 do not touch these files. What a player noticed. (1) A tap or a swipe in the first 0.15 s of a fight did nothing, and the whole finger was lost, until he lifted it. (2) Nothing by itself: the Image is clear. It is the thing that took the finger in (1). (3) Nothing: only the test reads the file while it is written. The app asks first whether its own writer still holds the file (`SavedFights.IsHeld`) and says "still busy", and after the app was killed there is no writer any more.
