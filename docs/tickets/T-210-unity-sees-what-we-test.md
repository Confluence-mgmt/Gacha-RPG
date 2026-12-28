## T-210 Unity is green again, and says no sooner than we do

**User:** What works in the check also works in the real app

**Lane:** parallel

**Read:** This file, `docs/tickets/T-192*.md`, `docs/tickets/T-194*.md`, `client/Assets/Game/Quests/README.md`

**Borrows:** The stand-in server of the tests

**Owns:** `client/Assets/Game/News/Tests/`, `client/Assets/Game/Quests/Tests/`, `client/Assets/Game/Net/Tests/`, `client/Dotnet/Tests/UnityCodeTests.cs`

**Stays out of:** `client/ci`, the picture list, every limit

**Blocked by:** T-192, T-194

**Done when:**
1. `Game.News.Tests` compiles in Unity: its asmdef names `UnityEngine.TestRunner` and `UnityEditor.TestRunner` (run 52352698018, CS0246)
2. The tests of Quests, Results, Resume and Story and the four `result` pictures are green in Unity with the real `KeptAutos` registered (run 52345394674: 209 lines "Failed", "Main takes no tap", because the stand-in server has no answer to `IAutoSettingsService/GetAutoSettings`)
3. An asmdef whose tests use `[UnityTest]` without naming the test runner turns the check red before Unity → `UnityCodeTests.SceneTestsNameTheRunner`
4. The tests of the menus also run once in the check with everything registered that a feature registers in Unity, so that a new question to the server without an answer in the stand-in is red there → a test that is red without the repair of line 2
5. Said in the pull request: what a real player sees when that question gets no answer (old server, lost line): the page may show the fault, but must not lock the fight

**Must-hold:** 1, 2, 3, 4

**Notes:** The check without Unity was green for both. Only a Unity run on main proves lines 1 and 2.
