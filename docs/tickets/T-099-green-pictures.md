## T-099 The full test of the app is green

**User:** Sees no words cut off and nothing lying on something else; the person reads "green" when the app is well

**Lane:** parallel

**Read:** This file, `client/README.md`, `tools/ui/README.md`, `docs/LESSONS.md`

**Borrows:** T-073, T-077, T-079, T-081, T-097

**Owns:** `client/Assets/Game/Town/` `client/Assets/Game/Home/` `client/Assets/Game/ShopScreens/` `client/ci/unity-tests.sh` `client/ci/licence.sh` `client/Dotnet/Tests/UnityJobTests.cs` `client/Dotnet/Tests/UnityTestsScriptTests.cs` `client/Dotnet/Tests/LicenceTests.cs` `client/Dotnet/Tests/Assert.cs` and lines in tests of any folder that compare two kinds of tuple

**Stays out of:** `client/Assets/Game/RoomScreens/` (T-082), `client/Assets/Game/Resume/` (T-092), `client/Assets/Game/Effects/` (T-029), `client/Assets/Game/HandOver/` (T-090), the measure in `tools/ui`

**Blocked by:** T-079, T-097

**Done when:**
1. The 21 faults of run 52004880640 are gone, on all three glasses: `alchemist` ("1 of 1 this month" larger than its box), `forge` ("You can make 2", "After chapter 6 of the story"), `login-rewards` (`Day/login_month/9/Tick` on day 4), `shop` (its head leaves the safe area, also the one with paid and free), `town` (names of Forge, Alchemist, Guild on their houses). Seen red in a test without Unity first → `ShopScreenTests.TheHeadStaysInside`, `TownTests.NamesStandBesideTheirHouses`, `HomeTests.TheTickStaysInItsDay`, `TownTests.TheWordsFit`
2. All pictures come within the time, with room for thirty more, or the parts that make them share the work so that none is left out; the job as a whole does not get longer than 55 minutes. What a picture costs today is measured and stands in the report → `UnityTestsScriptTests.NoPictureIsLeftOut`
3. The two arrows beside an offer in the shop are the same arrow, mirrored → `ShopScreenTests.TheArrowsAreAPair`
4. From the review of T-097: the loops in `Cancel()` and in the helper `cut` have a limit; the 60 s of `SIGN_IN_LIMIT` and "only the Unity of this job" are each held by a test; nothing is returned when the sign-in ended by itself and took nothing → `LicenceTests.TheTimesFit`, `LicenceTests.OnlyThisUnity`, `LicenceTests.NothingTakenNothingReturned`
5. The 23 red tests of run 52006271635 are green in Unity: two tuples of different types are never the same there. The check on GitHub finds that before the merge, in every test → `ProjectRulesTests.TuplesOfTwoKindsAreNeverTheSame`

**Must-hold:** 1, 2, 5

**Notes:** Every Unity test passed in run 52004880640; only the pictures were red. The limit and the words of the measure are not made softer. Pictures of the run: scratchpad `pictures-52004880640`. More faults that the next runs show belong here too. `client/README.md` says that the next run waits only after a stop during the sign-in or the return.
