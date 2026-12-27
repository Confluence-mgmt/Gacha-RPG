## T-102 The full test of the app: what the review of T-099 left over

**User:** The Unity licence never stays taken by a test, and right tests are never refused

**Lane:** parallel

**Read:** This file, `client/README.md`, `client/ci/licence.sh`, `client/Dotnet/Tests/Assert.cs`

**Borrows:** T-097, T-099

**Owns:** `client/ci/` `client/Dotnet/Tests/Assert.cs` and its tests, `client/Assets/Game/UiKit/Tests/` (only the category in `ScreenshotTests`), the picture tests of gifts and pulls

**Stays out of:** `.github/workflows/ci.yml`, all pages of the game

**Blocked by:** T-099

**Done when:**
1. The return of the licence is left out only when the sign-in took nothing at all: no file AND no line "activated the entitlement license" in the log of the sign-in. In doubt it gives back → `UnityJobTests.HalfTakenIsGivenBack`
2. A sign-in that hangs, is ended after its limit and left no file counts as "unknown", not as "took nothing" → `UnityJobTests.ADeafSignInWithoutAFileIsGivenBack`
3. No loop in these tests can run for ever when the tests are cut off, `Cancel()` too → `UnityJobTests.EveryLoopEnds`
4. `Assert.cs` refuses two tuples only where the newer NUnit calls them the same and Unity's does not: lists with two kinds of tuple, lists that can be read only once, tuples of another length and an own comparer pass → `AssertTests.RightTestsAreNotRefused`
5. Behaviour runs without a screen: only the gallery has the category of the pictures, the five tests of behaviour in `ScreenshotTests` do not; the README says the same → `UnityJobTests.OnlyPicturesNeedAScreen`
6. The arrows in gifts and pulls are held by a test → `GiftsPictureTests.TheArrowsAreAPair`, `PullsPictureTests.TheArrowsAreAPair`

**Must-hold:** 1, 2

**Notes:** All points with places are in the review of T-099. The order in the log of run 52014358896 shows that the entitlement is taken before the `.ulf` file is written. Known gaps that stay (write them into `client/README.md`): `Within` on tuples, `Has.Property(...).EqualTo(tuple)`, `IsNotEmpty(null)`, `IsOrdered` with nulls, `AllItemsAreUnique`. If a class of the pictures has another name, use the real one and say so.
