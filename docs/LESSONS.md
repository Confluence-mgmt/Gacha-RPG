# Lessons

The first list was paid for in one earlier project. Read it once at kick-off. The second is this project's own.

## Traps already paid for

| Trap | What it cost | What stops it now |
|---|---|---|
| Many agents used up the weekly limit | 31 hours of standstill. Five had work that was not committed | `save-work.sh` after every step, `docs/addons/RECOVERY.md`, the dial |
| An archive's "free" mark was wrong | 62 sounds taken back from a public place | `docs/BORROWED.md`: the maker's own page, before the download |
| A pull request was aimed at another branch. It "merged" and reached nothing | Marked done, others built on it | `merge-pr.sh` refuses it and looks on main afterwards |
| Two changes were each green and red together | A broken main | `merge-pr.sh` checks the state joined with main, again if main moved |
| A merge command named a change nobody had reviewed | Caught just in time | `merge-pr.sh` wants the approved commit |
| Squashed merges | Work that stood on them clashed with itself for hours | History stays |
| `git stash` with many work folders | Two agents got each other's work | Nobody uses it: commit to your own branch |
| `cd folder` failed, the next line ran in the wrong place | A commit on main with a wrong title and missing files | `cd folder && ...` in one line. Scripts stop at the first error |
| Two agents used the same file in /tmp | One ran the other's script | A temp folder of its own for each agent |
| Eighteen agents on two cores | One minute of building took ten | `turn.sh`, `remote.sh` |
| A lock was inherited by a helper program that lived on | Everybody waited for nothing | `turn.sh` does not hand its lock on |
| A test measured time on a busy machine | Red for no reason | Count work, not seconds |
| A project file left out a whole folder of tests | Green without testing | `ran` in `check.sh` wants to see tests in the output |
| A schedule opened a second chat | Two chats ran one project | Wake-ups only into the same chat |
| Two agents took the same rule number | Rulings that contradict | The orchestrator hands out numbers, the lint finds doubles |
| Tools read numbers out of the code's text | Moving a number broke a tool nobody thought of | Whoever moves one searches the whole project for readers |
| Every commit was checked twice, for the branch and for the pull request | Long waits | One check for each commit |

## This project

When the same mistake has happened twice, add a row and add the check. The check goes in `scripts/check.sh` or the tests.

| Mistake | Happened on | The check that now stops it |
|---|---|---|
| A note in a file outside the list of notes (`NOTES` in `scripts/lib.sh`) restarted the check of a waiting merge | T-052, twice | None yet: while a merge waits, save only files on that list. Collect questions for the lawyer in the ticket, and move them over when no merge waits |
| A run with `turn.sh --long` waited 26 minutes and never started: only lane 0 is for long ones, and short runs take that lane too | T-063 | None yet: split a long series into short turns (`TURN_SECONDS=900` for each step). The repair: short runs leave lane 0 alone while a long one waits |
| `x?.Invoke(list[i++])`: when x is null, C# leaves out the whole call, `i++` too, so the loop never ends. It hung Unity for hours, and I searched the fault in Unity | T-028 | `FramePlayerTests.NobodyHasToListen`, stacks in the Unity log. Count on a line of its own |
| Two tests were green in dotnet and red in Unity with the same printed values: Unity's NUnit 3.5 never finds a tuple of `int` equal to one of `long` or `float` | T-020 | `client/Dotnet/Tests/Assert.cs` refuses such tuples. It found two the next day |
| A test was red on GitHub and green here, twice, and was repaired in the wrong place: the stand-in for the server wrote calls from two threads into a plain list and lost one | T-077 | `NetTests.TheFakeServerLosesNoCall`. Whatever a test counts while the app works in the background needs a lock |
| All of it compiled here and not in Unity: there each .asmdef sees only what it names, `dotnet` builds everything as one | T-077 | `EachAssemblyNamesAllItReaches` in `client/Dotnet/Tests/ProjectRulesTests.cs` |
| Summon screens: the yes box showed one price and Yes paid the newest one after a refresh under it. And a phone clock set back made the app forget a paid pull, because a refusal of its own was read as the final no of the server | T-080 | Tests in `SummonScreens`: what is paid is what the box was opened with; only named codes prove that nothing happened. Reviewers of every page that costs something look for both |
| Two reviewers used the same names for their break scripts in the shared scratch folder. One ran the script of the other and changed files in a folder that was not theirs for a minute; the other lost a script | T-085, T-089 | Nothing checks it. Each agent works in a scratch subfolder with the name of its ticket and role, and a break script names its work folder at the top and stops when it is not there |

**28 December: builders on cloud machines of their own.** Two of three stood still after three minutes: their `send_message` waits for an approval in the app. Tell every one of them from the start to write questions and the report as normal text and to go on; the orchestrator reads them with `list_events`.

**28 December: main was red in Unity and nobody looked.** `NonParallelizable` compiles in dotnet and not in Unity's NUnit. After each merge that touches `client/`, look at the newest `client` run before the next one starts. T-173 brings the rule that refuses such attributes.

**28 December: nine helpers for cloud machines started here.** The Agent tool's `isolation: "remote"` works only for the general agent type; `reviewer` and `worker` start on this computer without a word, and one switched the branch of the orchestrator's folder. Start cloud machines with `create_session`, and after a start look whether they are in the session list.

**28 December: a picture that Unity takes for a cube map.** Our .meta files hold only a guid, so every import rule for pictures must name `textureShape`. PR 216 has the test.

- 28 December 2026: NUnit's adapter runs the whole project when more than 2,000 tests are chosen, and leaves the others out of the report. When a part suddenly doubles, look for time that no test accounts for.
- 28 December 2026: words after `--` in `dotnet test` swallow every logger behind them. A settings file in the project does the same without that.
- 1 January 2027: Unity on main did not compile twice in one morning, for a name that exists twice (`Box`, `Piece`). Our test had seen the second one and kept quiet, because it kept quiet about everything it could not explain. A guard names what it lets pass; all else is red (`AssemblyWallsTests`, PR 368 and 371).
