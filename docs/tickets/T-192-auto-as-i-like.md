## T-192 Auto plays the way I like

**User:** I say for each hero when Auto uses what, and it does

**Lane:** parallel

**Read:** This file, spec 6.9 (Auto play), `shared/Game.Contracts/Battles/IBattleService.cs` (settings of a start), T-017, T-070, `server/README.md`, R9, R25

**Borrows:** The sim knows On, Boss only, Off and the rules, and the server takes them with a start; nobody keeps them and no page sets them

**Owns:** `server/Game.Server/AutoSettings/`, `server/Game.Server.Tests/AutoSettings/`, `server/Game.Server/Migrations/0047_auto_settings.sql`, `shared/Game.Contracts/AutoSettings/`, `client/Assets/Game/Units/`, `client/Assets/Game/AutoSettings/`, `strings/text/auto_settings.en.json`

**Stays out of:** `sim/`, `server/Game.Server/Battles/` and `Arena/` (T-074), `client/Assets/Game/Quests/` (T-190 asks for the settings there)

**Blocked by:** none

**Done when:**
1. Each hero keeps On, Boss only or Off for each of his actions, and up to five rules in their order; the server refuses what the sim would refuse → `AutoSettingsTests.OnlyWhatTheSimKnows`
2. The page is reached from the unit page, explains itself in one sentence each, and a sensible beginning is there without touching it → `AutoPageTests`
3. Every rule is a sentence with choices to tap, never a formula → `AutoPageTests.Sentences`
4. Saved on the server: another phone has the same; export and deletion know the table → `AutoSettingsTests.OnBothPhones`, `PrivacyTests`
5. What a start needs is offered to the place of T-190, and what the arena defence needs as an interface with its test; its hook in `Arena/` is a line for the report → `AutoSettingsTests.ForAStart`
6. Judged blind on the small, tall and tablet picture: 12 of 14 or more (R25)

**Must-hold:** none

**Notes:** Found on 28 December 2026 by comparing the spec with the app: nothing covered it. 
