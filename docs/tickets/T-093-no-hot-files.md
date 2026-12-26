## T-093 No file that every ticket has to change

**User:** Nothing to see; finished parts reach the game faster

**Lane:** serial

**Read:** This file is enough. Rulings that apply:

- R65: Fewer merge conflicts. Lists that every ticket adds to become one file for each entry

**Borrows:** `git merge-tree` (part of git)

**Owns:** `shared/Game.Config/ConfigFiles.cs` `tools/validator/LinkCheck.cs` `config/README.md` `shared/Game.Config.Tests/ConfigValidatorTests.cs` `scripts/conflicts.sh` `scripts/tests/`

**Stays out of:** the values in `config/*.json`

**Blocked by:** T-055, T-085, T-087, T-091

**Done when:**
1. A new config file needs no change in a list, a count or a README that other tickets change too: the names come from `config/schemas/`, or from one small file for each → `ConfigFilesTests.ANewFileNeedsNoList`
2. A new check of the validator is one new file and is found by itself, in a fixed order, and a check that is not found turns a test red → `LinkCheckTests.EveryCheckRuns`
3. The app finds the same files in the same order as before, and the version of the shipped config does not change → `ConfigFilesTests.SameVersionAsBefore`
4. `scripts/conflicts.sh` tries every open branch against main and against each other without changing anything, and names the files → `ConflictsTests.NamesTheFile`
5. The five files that had the most conflicts since 25 December are named in the report, with what was done to each or why nothing → `by hand, in the report`

**Must-hold:** 3

**Notes:** Count the conflicts with `git merge-tree --write-tree --name-only <parent 1> <parent 2>` over all merges. So far: the README of `server/Game.Server/Battles`, `Admin/README.md`, `ReplayTests.cs`, `Directory.Packages.props`. The client reads no folder on a phone: what is found by itself has to be found when it is built. No reflection that IL2CPP strips.
