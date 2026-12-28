## T-074 An old app is told to update before a battle begins

**User:** With an app that is too old I am asked to update, and I lose no try and no energy

**Lane:** serial

**Read:** This file, `sim/README.md`, `server/Game.Server/Battles/README.md`, `server/Game.Server/Arena/README.md`. Rulings that apply:

- R11: Strict mode: a reviewer who did not write it. A real Postgres in the tests
- R51: One form for refusals and previews
- R19: Look the standard way up first and name the source

**Borrows:** `SimInfo` in `sim/Game.Sim`, the golden files of `sim/Game.Sim.Tests`, the app version that a battle report has already

**Owns:** `sim/Game.Sim/SimInfo.cs`, one test in `sim/Game.Sim.Tests/`, the start requests in `shared/Game.Contracts/Battles/` and `shared/Game.Contracts/Arena/`, the start in `server/Game.Server/Battles/` and `server/Game.Server/Arena/`

**Stays out of:** the rules of the fight, `config/`, `client/Assets/`, every other feature of the server

**Blocked by:** T-050, T-071

**Done when:**
1. The sim has a version number, and a test turns red when a golden hash changes and the number does not → `SimVersionTests`
2. The app sends its number at the start of a battle, a raid room and an arena fight. With another one than the server's it is refused with one code, `update_needed`, before a try, energy or a place is taken → `OldAppTests`, for all three
3. A fight that began before a server update can still be ended with the version it began with, or it costs the player nothing → `OldAppTests.TheUpdateComesInTheMiddle`
4. The config has its own check already (`config_hash`): both stand side by side, and the README says which one is for what

**Must-hold:** 2, 3

**Notes:** In a rollout old and new servers run side by side, and app stores bring an update to some players later than to others. So plan for the time when the server is new and the store does not have the new app yet: write in the README how an update is released.

**From the review of T-070:** the config did not change with the new defenders, so an old app can still start an arena fight, sees another game and can only quit, which loses. This ticket has to be on main before real players. Old and new servers must not judge arena fights side by side: the old one calls a new fight "differs", a loss. Write it into the release steps.
