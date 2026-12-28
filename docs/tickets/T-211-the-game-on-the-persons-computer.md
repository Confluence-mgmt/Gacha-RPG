## T-211 The whole game in BlueStacks

**User:** I double click one file on my Windows computer, start the app in BlueStacks, and play the whole game

**Lane:** serial

**Read:** This file, `server/README.md` ("Run", "Admin"), `tools/phone/README.md`, `docs/tickets/T-173-the-first-android-build.md`, `client/Assets/Game/Net/Logic/AppSettings.cs`, rulings R3, R24, R99, R101

**Borrows:** Our own server as it is, Postgres 16 for Windows as its makers or Maven hand it out, `dotnet publish`

**Owns:** `tools/playtest/`, `.github/workflows/playtest.yml`, `.github/workflows/phone.yml`, `tools/phone/`, `client/Assets/Game/Net/Logic/AppSettings.cs`, `client/Assets/Game/BuildInfo/`, `client/Assets/Game/TestBuild/`, `client/Assets/Editor/`

**Stays out of:** the rules of the server, anything that costs money or needs an account, the build for the stores, the internet

**Blocked by:** T-202, T-210

**Done when:**
1. One zip for Windows holds the server, its config and Postgres. No installation, no administrator, no account, no programming. A double click on `Start` starts all of it, says in plain words when it is ready, and a second one ends it cleanly. What was played is still there the next day → tried on a Windows machine of GitHub in `playtest.yml`
2. That run starts the zip as a person would, signs in as a new player, plays and finishes a story fight, pulls once and is asked for its state after a restart → `playtest.yml`
3. The test version of the app reaches this server from BlueStacks and from a phone in the same house. If the usual address does not answer, the start page lets the player type another one and keeps it. The build for the stores holds neither that page nor http → a test for each
4. The server listens only on this computer and in the house, never to the internet; the page says what the Windows firewall may ask and what to answer. No password or key is in the repo, in the zip or in the log: made on the computer at the first start
5. A tester gets what is needed to try everything: a double click on `Gifts` gives the newest player crystals, energy, materials and all ten heroes, through the server's own way for gifts; `Start over` begins with a fresh player and asks first. Neither exists for a real server
6. Buying with real money stays closed and says so
7. If the app and the server do not fit together (another version), the app says it in words a player understands
8. One page in plain words, with every click from the download to the first fight, and what to do when it does not work → `tools/playtest/README.md`, and `tools/phone/README.md` says the same

**Must-hold:** 2, 3, 4

**Notes:** Until now the app for tests offers one fight and "No connection". A cloud server costs money and is not needed for this. The licence of each file in the zip is checked and lies beside it. A made file stands behind a link of GitHub for 7 days; the newest pair of app and server must always be of the same commit.
