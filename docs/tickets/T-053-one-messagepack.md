## T-053 One MessagePack for config and server

**User:** nothing to see: the app and the server can hold the config and talk to each other

**Lane:** serial

**Read:** This file. MasterMemory 4.0.0 brings MessagePack 4.0.0, MagicOnion 7.12.0 is built for 3.1.12. In one program the first call dies with "Method not found". Found by the worker of T-006

**Borrows:** MasterMemory 3.0.4 (MIT) and MessagePack 3.1.12 (MIT). MagicOnion 8, which takes MessagePack 4, is still a preview, and R3 allows none

**Owns:** `Directory.Packages.props` `shared/Game.Config/Game.Config.csproj` `shared/Game.Config.Tests/` `tools/validator/LinkCheck.cs`

**Stays out of:** everything else

**Blocked by:** T-002

**Done when:**
1. The config tables and a real MagicOnion call work in one program, and the test was red with the old versions → `OneProgramTests.ConfigTablesAndServerCallsShareOneProgram`
2. All config tests stay green, and NuGet names no known hole in the packages → `scripts/check.sh`

**Must-hold:** 1
