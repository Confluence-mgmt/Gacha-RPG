## T-009 Server on AWS

**User:** The phone reaches the server from anywhere

**Lane:** serial

**Read:** This file is enough. The spec sections 3.2, 4.1 and the laws are copied below. Rulings that apply:

- R3: Unity 6000.3.31f1, .NET SDK 10.0.405, MagicOnion 7.12.0, LogicLooper 1.7.0, MasterMemory 4.0.0, Npgsql 11.0.0. A MagicOnion call was run on .NET 10 before choosing. No previews

**Borrows:** Terraform or OpenTofu with official AWS modules, the official .NET 10 container image

**Owns:** `infra/` `server/Dockerfile` `.github/workflows/deploy.yml`

**Stays out of:** `server/` code

**Blocked by:** T-004

**Done when:**
1. The image builds and passes the login test against a clean Postgres → `container_login_smoke`
2. The plan is one container and one managed Postgres with daily backups, nothing else that costs → `infra_plan_check`
3. A test call over TLS from outside answers `Login` → `deploy_smoke`
4. The database cannot be reached from the internet → `deploy_smoke_db_closed`
5. GitHub signs in to AWS with short-lived OIDC roles, not stored keys → `infra_plan_check`
6. Restoring a backup was done once and written down → `infra/README.md`
7. Before the public can reach it: a limit for each address on every call, on made-up tokens and on new guests, at the balancer → `deploy_smoke_limits`
8. Logs have a size limit, not only a date: one guest can cause up to 2 GB a day → `infra_plan_check`
9. Changes per player and day are limited (config value, far above honest play), because one account at full speed fills `requests` with 0.4 GB a day → `LimitTests.ChangesPerDay`
10. Migrations run with a database user of their own; the server's user owns no table and cannot switch a trigger off → `RolesTests.ServerCannotTouchTheGuard`

**Must-hold:** 2, 4

**Notes:** Generated database passwords use letters and digits only, 32 or more: the secret scan can miss some with symbols. Write the monthly cost estimate into `infra/README.md` first. Applying it spends money, so the orchestrator starts it only after the person approved the account and the budget. From T-004, all needed here: TLS, the real address of the caller behind the load balancer (login limits count by address), a limit on made-up session tokens, a separate database user for migrations, a separate limit on new accounts for each address, and a daily clean-up of guests that never played.

**Server image:** the official .NET 10 image on plain Ubuntu. Alpine, and chiseled without `-extra`, lack ICU, and then the name filter (T-056) refuses to start. Never set `InvariantGlobalization`.

**Tags in the spec:** [GS] build as written. [OURS] build it, the number may be tuned in config. [CHECK] build it behind a config value.

---

# Copied from docs/GACHA_RPG_SPEC.md, version 3.0

#### 2. Laws

Breaking one of these makes the game wrong, not just unfinished. Each has an automated test.

1. **The server decides everything of value.** Rolls, drops, currency, ownership, battle results. The phone shows and asks.
2. **Combat code exists once.** `Game.Sim` runs in the app and on the server. Nobody writes a second version.
3. **Same input, same result.** The same seed and the same player inputs give the same battle on every device.
4. **No balance number in code.** Every tunable number lives in `/config` and is checked by a validator.
5. **Nothing is granted or charged twice.** Every request that changes something carries a request id. A repeat returns the first answer.
6. **The odds shown are the odds rolled.** The odds screen and the roller read the same config. A test proves it.
7. **No GS files, ever.** No GS art, sound, story text, screenshots or extracted data in the repo, in AI prompts, or as AI reference images. GS terms are allowed only in the strings file, until Phase 9.
8. **Every generated asset has a record.** Tool, model, prompt, date, licence terms, and what a person changed (15.8).

##### 3.2 The stack

| Part | Choice | Why |
|---|---|---|
| Engine | **Unity 6.3 LTS**, URP 2D | The studio's own engine family. Supported until December 2027. Mature store, purchase and device support |
| Later upgrade | Unity 6.7 LTS, considered once at the start of Phase 9 | Reported as released this month. Too new to start on |
| Language | C# everywhere | One language, shared code |
| Combat | `Game.Sim`, a plain .NET Standard 2.1 library with no Unity references | Runs in the app and on the server |
| Server | **.NET 10 LTS**, ASP.NET Core | Supported until 14 November 2028 |
| Networking | **MagicOnion 7** with YetAnotherHttpHandler on the phone | MIT licence. Built for Unity with .NET servers. Normal calls and live rooms in one tool. Supports iOS and Android builds |
| Live battle loop | **LogicLooper** (MIT), same authors | Made for server game loops |
| Game data | **MasterMemory** (MIT), built from `/config` | Fast typed tables in app and server |
| Database | PostgreSQL | Transactions protect currency |
| Cache | None at launch | Add Redis only when a second battle server is needed |
| Hosting | One container and one managed Postgres on AWS | GS's cloud. Simple to start |
| Purchases | Unity IAP 5, verified on our server with Apple and Google | Section 18 |
| Text and UI | UI Toolkit for menus, uGUI for the battle overlay | Text files that agents can read and edit |
| Animation playback | Our own small frame player over sprite atlases | Matches GS's method. No licence |
| Effects | Unity Particle System, sprite flipbooks and shaders | Runs on phones. Effekseer is a Phase 1 option (15.5) |

##### 4.1 Repository

```
/client            Unity project
  /Assets/Game     our code, one assembly per feature folder
  /Assets/Art      imported atlases and effects only
/sim               Game.Sim (combat) and Game.Sim.Tests
/shared            Game.Contracts: API types used by app and server
/server            Game.Server (API and live rooms) and Game.Server.Tests
/config            all game data as JSON, with JSON schemas
/strings           names.en.json and text.en.json, the only home of display text
/art-src           masters, prompts, raw clips, asset records (Git LFS)
/tools             config validator, balance simulator, art pipeline, bot player
/docs              this file and the work notes
```

**From the reviews of T-074:** one more "Done when" before this is built: all servers are switched at once (standard blue and green), never one after the other, and the first time every server from before T-074 is stopped first (`server/README.md`, `sim/README.md`).
