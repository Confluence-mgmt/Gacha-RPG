# Server

.NET 10, MagicOnion, Postgres 16, plain SQL through Npgsql. The calls are declared in `shared/Game.Contracts`, which Unity compiles too.

- **Run:** `GAME_DB="<Postgres connection string>" dotnet run --project server/Game.Server`. Address: `ASPNETCORE_URLS`, by default this machine only. It brings the database up to date and starts. No connection string is in any file.
- **Test:** `dotnet test server/Game.Server.Tests`. It starts its own Postgres 16 and removes it. If the programs are somewhere unusual, set `PG_BIN`.
- **Config:** the build puts a copy of `/config` beside the program. Another folder: `Game__ConfigFolder`. A bad config is named with all its problems, and the server does not start.
- **Limits:** section `Game` in `appsettings.json`, or for example the environment variable `Game__SessionHours`.

## One change, one transaction

`Data/ChangeHandler.cs` is the only way to change anything for a player. Connections are read-only until somebody calls `BeginWriteAsync`, so a plain `UPDATE` elsewhere fails in the database. That stops forgetting, not intent: whoever calls `BeginWriteAsync` gets through. A test allows that only to `ChangeHandler`, `RequestCleanup` and declared jobs (see "A new feature").

1. Begin (read committed). Login only: find or make the player.
2. Lock the player's row. All changes of one player now happen one after the other, on every server.
3. Look up the request id. Known, same content: give back the first answer, stop. Known, other content: refuse with `request_id_reused`.
4. Do the change.
5. Store the answer under (player, request id), with a hash of the call's name and the received bytes.
6. Commit, then answer.

Whoever hangs up ends the wait in steps 1 to 3. After that nothing outside ends a change, only the server's own deadline (see "A change that hangs").

| What goes wrong | What happens |
|---|---|
| The same id twice at one moment | The second waits at step 2 and finds the answer at step 3 |
| The same id from two players | Two separate requests |
| A crash or refusal before the commit | Nothing happened, the id is free again |
| A crash after the commit | The repeat gets the stored answer |
| The connection breaks during the commit | The app gets `try_again` and repeats with the same id: one of the two lines above |

## What the app must do

- **A repeat is the same bytes.** Make the request once, with a new random id, and send that same object again until an answer comes. Never fill it in anew: another content under the same id is refused with `request_id_reused`. Comparing a checksum of the whole request is the example of the IETF draft "Idempotency-Key" and close to what Stripe does.
- After an update of the app the bytes may differ. So a request without an answer is not kept across an update: drop it and ask for the state.
- The same after a day. Ids are kept for 7 days (spec 17.2), then a repeat would count as new.
- Repeat on `try_again` and `too_many_requests`, after a pause that grows. Not on `bad_request` or `not_found`.
- Do not compress messages. The server refuses packed ones.

## Lock order

Always take locks in this order, so that two transactions never wait for each other:

1. The advisory lock on a login secret (Login, and signing in on a new phone: `Linking/`).
2. Rows of `players`. The handler takes the caller's. A call that changes two players takes both in one statement, in the order of their ids: `ChangeAsync(call, request, findOther, change)`, see `Game.Server/AccountChoice/README.md`. Never lock a second player inside a change.
3. Everything else that belongs to the player. The player's lock already covers it, no more locks needed.
4. Rows shared by many players (a guild, a raid), last, sorted by table name and then by id.
5. The advisory locks 63 of the admin page (one gift, or the list of gifts), after the player's lock and never before it.

What a battle writes is all of its own player, so the lock of step 2 covers it. These are the tables in their order. Rooms keep to it, because
there one row is of several players: the one in `drop_fights`, for which the others wait until the first has committed. Rows of a guild come after all of it.

| | Order |
|---|---|
| A battle begins | `battles` (an old one ends, with `energy_payments` and `energy`), `progress...`, `energy`, `energy_payments`, `event_fights`, `battles` |
| A battle or a room is won | `battles`, `drop_fights`, `drop_clears` and `drop_counters`, `units`, `event_fights`, `missions`, `progress...`, then all gifts at once: `wallet`, `units`, `equipment`, `mail`, and last the rank: `rank_xp`, with a new rank also `players`, `energy`, `progress_features` |
| The reward of a mission, or one of the pass, is claimed | All of the own player: `missions`, `pass_seasons` with the points, `pass_rewards`, then the gifts: `wallet`, `equipment`, `mail` |
| A room starts | The player is the host. `logins` of the guests `FOR KEY SHARE`, `energy`, `energy_payments`, `event_fights`, `room_fights`, `room_fighters`, `guild_wins`. This is the one place that holds rows of others: a guest's account cannot be deleted before the start is through (`AccountEraser` takes the logins first). It waits for no lock on a row of `players`, so nobody waits in a circle. A login of a guest waits for the commit |
| Linking, signing in on a new phone, signing out | `logins`, `privacy_players`, `account_links` (its trigger writes `link_days`), `link_phones`, `link_news`. All of the own player, but one: the unique index of `account_links` lets two accounts that link one login wait for each other. Whoever links writes only that one row, also when it is one of another account that has run out (`kept_until`), then at most the row in `link_left` that remembers it, and waits for nothing after that. So nobody waits in a circle. The job for them takes the locks of the players first and skips those that are held. An account that goes removes its links first and `link_left` after them |
| Going on with another account | The own account and the other one, both locked. `account_choices` of the own one, then the other one's as when signing in. `ChoicesJob` skips rows that are held. An account that goes locks all rows that name it first, in the order of `login_id` |
| A name is reported | The player who reports and the one who is reported, both locked, then `name_reports`. Support locks the one who was reported, then `player_names`, `name_reports`. The job skips rows that are held |
| Crystals come or are taken back | Wherever `wallet` stands in this table, `crystals_owed` and `crystals_taken_back` come right with it. All of the own player |
| A purchase is booked | The player whose it is, and the one who brings it, both locked. `purchase_payments` first: of two who bring the same one, the second waits there for the first and then finds it. Then `purchase_starts`, `privacy_purchases`, `wallet`, `crystals_owed` if there is a debt, `purchase_closings`. `ClosingJob` skips rows that are held |
| Days of a card or a ticket | The own player. `monthly_cards` or `starter_packs`, then `wallet` or `units` and `mail`. At a purchase and a refund they come right after `purchase_starts` and `privacy_purchases`, or after `refunds` |
| A pull that was paid with money | As a purchase, and in the place of `wallet`: `missions`, `equipment` or `units`, `mail`, `summon_counters` and `pulls`, `direct_pulls`. If its banner is over: `wallet`, `mail`. All of the own player |
| A refund is settled | The player. `refunds` first, held until the end, then `wallet`, `crystals_owed` and `crystals_taken_back`, `refund_parts`, `mail`, `privacy_purchases`. A word of the store writes only its row in `refunds` and holds nothing else, so it waits a moment at most. When support says that refunds do not count: the player, then their `refunds`. `RefundJob` skips rows that are held |
| A notice of a store | Kept: only its rows in `store_notices`, in the order of their ids. Handled: `NoticeJob` skips rows that are held and gives its row back before it asks the store. Then a word in `refunds` and a purchase that is booked, each as above, and last the row again. `CatchUpJob` holds one row of `store_marks` for a moment at a time |
| A room ends | Nobody's change, for everybody in it: `logins` `FOR KEY SHARE`, `room_fights`, `room_fighters`, `weekly_raid_weeks` in the order of the players. No row of `players`, as at the start |

A lock is waited for 5 seconds at most, a statement runs 10 at most. Then the app gets `try_again`.

## One connection at a time

Whoever holds a connection to the database never opens another one before the first is given back. That is a call, a job, or a part of one. Else as many of them at once as the pool has connections stop the whole server: each has one and waits for a second, for 15 seconds, and then all of them fail (T-086: the page of a guild did that).

- Hand `command` on (`change.Command`, or that of your look) to whatever has to ask something too. A feature that offers a question to others takes a `Func<string, NpgsqlCommand>` for it.
- Whatever has to open its own, such as `RoomDoor` or `ConfigArchive`, is asked before or after, not in between.

**The tests find it by themselves.** `OneConnection` in `Game.Server.Tests/Data` listens to Npgsql in every test server. A second connection fails there at once, however large the pool is, and the message names who holds the first one and who opens the second. The test also fails when somebody caught that error. It sees what the tests run, and nothing else. A connection that the test method itself takes does not count: with it a test plays the others who use the pool.

The one exception is the job of the Arena (`Arena/README.md`, "Seasons"). It is in the list `Known` there. Another one needs the same three reasons: never more than one at a time on a server, those it waits for wait for no further one, and a pool that is larger than the number of exceptions. The list `OtherLoop` is something else: jobs with two loops side by side, where one loop holds and the other opens, which the watcher cannot tell from one that does both.

## A change that hangs

A whole change may take `MostChangeSeconds` (20), counted from asking for a connection. No call can move that. Then it is undone, the log has one error with the name of the call, the app gets `try_again`, and a repeat with the same id is a new try. Only the commit has no deadline: whoever stops waiting for it does not know whether it happened.

| What hangs | What ends it | After |
|---|---|---|
| A statement, or a wait for a lock | Postgres: `statement_timeout`, `lock_timeout` | 10 s, 5 s |
| A statement whose caller is gone, and the request to cancel it got lost | Npgsql hangs up, and Postgres looks: `client_connection_check_interval` | 2 s, then 1 s |
| Many short statements | `change.Cancel` ends, and `change.Command` makes no new one | 20 s |
| Our own code, between two statements | Postgres ends the session, so the player is free: `idle_in_transaction_session_timeout`. The connection and the place come back at the deadline | 10 s, then 20 s |
| Our own code, and it ignores `change.Cancel` | It gets 4 more seconds. Then a critical line, its session in Postgres is ended, its connection is closed, and the change is over without it | about 24 s, 29 at most |

What is left:

- **The code itself.** .NET cannot stop code that ignores its token. It has nothing of the database any more, but a thread that it blocks and memory that it holds stay until it ends or the server starts anew. That is why the critical line must reach a person.
- **The connection** is taken away from outside: Npgsql cannot close it while a statement runs on it, and the code may start one at any moment. So the session is ended first, over a short connection outside the pool and on a thread outside .NET's pool, which the stuck code may keep busy too (`pg_terminate_backend`; a role may end its own sessions, and the time at which this one was seen keeps it from hitting another one with the same number). Npgsql then also throws away the idle connections of the pool, and they are opened anew.
- **No free connection to end the session** (`max_connections`), or no way to the database: the app has its answer after 29 seconds, there is an error in the log, and it is tried again every second. Until then the pool has one connection less, and the player is locked until one of the limits above ends the session.
- **Two statements at once in one change** are never allowed: `await` each one before the next. Npgsql allows one at a time on a connection. If several threads start very short ones at the same moment, Npgsql itself can break (measured with 11.0.0 and none of our code: "Received unexpected backend message"), and then others who share the pool get errors and a place in it can be lost. No clean-up of ours can mend that.
- **A commit** that gets no answer is given up by Npgsql after 30 seconds (`Command Timeout`). The app repeats and learns what happened.
- **Postgres 16 has no limit for a whole transaction.** `transaction_timeout` came with 17 (postgresql.org/docs/17/runtime-config-client.html). The plan, the tests and GitHub have 16, which refuses a connection with a setting it does not know. When the plan moves to 17, add `-c transaction_timeout=30s` in `Database.cs`: then the database itself ends what our server forgot.

## Adding a call that changes something

1. **Table:** a new file `Migrations/<number>_<what>.sql`. The number stands in your ticket. Never edit one that is on main.
2. **Contract:** a request class with `IChangeRequest`, `[Key(0)] RequestId`, then what the player chose. Never a `PlayerId`, never a price or a result. The reply holds the new state of what changed. Later you may add keys at the end, never move or reuse one: servers of both versions still know each other's repeats. One request class for each call, never two parameters.
3. **Service:** a class on `PlayerServiceBase<...>`:

   ```csharp
   [Switch]
   public async UnaryResult<LockReply> Lock(LockRequest request) =>
       await ChangeAsync("Units.Lock", request, async change =>
       {
           await using var update = change.Command(
               "UPDATE units SET locked = @locked WHERE id = @unit AND player_id = @me RETURNING locked");
           update.Parameters.AddWithValue("locked", request.Locked);
           update.Parameters.AddWithValue("unit", request.UnitId);
           if (await update.ExecuteScalarAsync(change.Cancel) is not bool locked) throw RefusedException.NotFound();
           return new LockReply { UnitId = request.UnitId, Locked = locked };
       });
   ```

   - `[Switch]` on the call says what the admin page closes it with, or why nothing may (`Hosting/ICallGate.cs`). `SwitchCallTests` is red without.
   - Every statement on something a player owns has `player_id = @me`. A miss is `not_found`, also when it belongs to someone else.
   - To refuse, throw `RefusedException`, with a code of your own if the app must react to it (see "A new feature"). Everything is undone. Check what the player has inside the change, never before it.
   - `change.Cancel` for everything that waits, no other token and never none.
   - Inside a change: no calls to other companies, no second `ChangeAsync`, no mail or push. Those cannot be undone, and they hold the lock.
   - Never put a secret or token in a reply that goes through the handler: replies are stored. Login adds its token afterwards.
4. **Tests:** a repeat gives the first answer and changes once, another player's row is refused, a refusal leaves nothing behind.

A call that only reads is named `Get...` or `List...` and uses the `NpgsqlDataSource` directly. By that name it gets its limit (see "Limits"). `OwnershipTests.ContractsFollowTheRules` checks the names and requests.

## A new feature

One folder for each side: `server/Game.Server/<Feature>/`, `server/Game.Server.Tests/<Feature>/`, `shared/Game.Contracts/<Feature>/`. **No shared file is edited.** The server finds by itself:

| What | How |
|---|---|
| Services and nightly jobs | Every class with `IFeature`, public or not, made with its empty constructor |
| Migrations | Every `Migrations/*.sql`, in the order of the numbers. Do not count on a table of a ticket that is not on main: a lower number may arrive after yours |
| Calls | Every class on `PlayerServiceBase<...>` |
| Contracts | Every file in `shared/Game.Contracts` |
| What a player may see and delete | `services.AddPlayerTables(...)` for **every new table and column**: what the export shows and what becomes of it when the account is deleted. Without it nobody can delete an account, the log says so and tests are red. See `Privacy/README.md` |
| Age, country, purchases | `[Asks(Feature.X)]` on a call that asks `PlayerAccess`, `[AsksNobody("why", ...)]` on the service for the others. A test goes over all calls. See `Privacy/README.md` |

```csharp
internal sealed class SummonFeature : IFeature
{
    public void AddServices(IServiceCollection services) => services.AddScoped<Roller>();
}
```

- **Config:** take a `GameConfig` in the constructor. It is the live version, the same one for the whole call. Such a class is `AddScoped`, never `AddSingleton`: the server refuses to start if a singleton takes one, because it would keep that version for ever.
- **Nightly jobs:** `services.AddHostedService<...>`. A job is a singleton, so it takes an `IServiceScopeFactory` and asks for the config anew each time it runs. Take a `TimeProvider` for the time, so that a test can turn the clock (`WalletMistakeTests.ProofRunsEveryNightAndSaysWhatIsWrong`). **Every server runs every job.**
- **The request id of a job is a UUID of version 8, and no phone may use one** (R45). Anybody can work these ids out: this repository is public, and a phone knows its player, the day and often the job. Whoever used one first could stop that job for days. So `RunAsync` and `RunForLoginAsync` refuse version 8 with `bad_request` before anything else. Apps make version 4 or 7, as every library does.
- **A job that rewards players** goes through `ChangeHandler.RunForJobAsync`, there is no other way. It gives once for each job name, day and player, however many servers run it:

  ```csharp
  await using var scope = scopes.CreateAsyncScope();
  var config = scope.ServiceProvider.GetRequiredService<GameConfig>();
  var wallet = scope.ServiceProvider.GetRequiredService<PlayerWallet>();
  foreach (var player in winners)
      await changes.RunForJobAsync("Arena.SeasonReward", lastDayOfTheSeason, player, (change, request) =>
          wallet.GiveAsync(change, request, "Arena.SeasonReward", new Amount(WalletItems.Crystals, reward)), stop);
  ```

  - The day is what the reward is for, not when the job runs. It may be at most `RequestDays` - 2 days ago (5), then the job is refused: the first answer may be forgotten, and a repeat would give again.
  - Everything one player gets from one job goes into one such change. A second one under the same name and day gives nothing: it gets the first answer.
  - It is a change like any other: the answer is stored, and all rules of "Adding a call that changes something" hold. An error for one player must not stop the rest: catch it outside `RunForJobAsync`, log it, go on, and run again later.
- **A job that tidies up**, such as deleting old rows, uses `BeginWriteAsync` and says so in its own file: `[WritingJob("why it may happen twice")]` on a sealed `BackgroundService`, in a file with the name of the class. A test refuses it anywhere else. It cannot reach the wallet: only `ChangeHandler` can make the `Change` that `PlayerWallet` asks for.
- **Error codes:** a class `<Feature>ErrorCodes` in your contracts folder, each code starting with the feature's name: `SummonErrorCodes.BannerClosed = "summon_banner_closed"`. A test holds everyone to it, so two features can never choose the same code. Throw `new RefusedException(StatusCode.FailedPrecondition, SummonErrorCodes.BannerClosed)`.
- **Tests:** `phone.Service<ISummonService>()` calls yours. Rows that `/config` does not have yet: `TestServer.StartAsync(database, TestConfig.With(("banners", "{ ... }")))`. Goods, rules and prices that you leave out of `shop`, `growth` or `equipment` are filled in from `/config`.
  A test that takes all threads for more than a second (`Parallel.For`, a measurement) gets `[Collection(Alone.Name)]`. Beside others it starves those with a database until their connections time out.

## Taking and giving

Everything that is counted (crystals, gold, materials, tokens) is a row in `wallet`, with its history in `wallet_ledger`. `Wallet/PlayerWallet.cs` is the only way to change it, always inside a change. A test refuses SQL that writes these tables elsewhere, and later migrations that name them. Units and pieces of equipment are not counted things: each has a row of its own, see `Game.Server/Box/README.md`.

```csharp
public sealed class SummonService(ChangeHandler changes, PlayerWallet wallet) : PlayerServiceBase<ISummonService>(changes), ISummonService
{
    public async UnaryResult<PullReply> Pull(PullRequest request) =>
        await ChangeAsync("Summon.Pull", request, async change =>
        {
            var left = await wallet.TakeAsync(change, request, "Summon.Pull", new Amount(WalletItems.Crystals, banner.CrystalsSingle));
            ...
            return new PullReply { Balances = left, ... };
        });
}
```

- `TakeAsync` takes all or refuses with `wallet_not_enough`. After any error in the wallet the whole change is undone, also when you catch it. The same if you do not `await` it. `GiveAsync` gives. `ExchangeAsync` does both in one step, take first, and one answer covers both.
- Put the returned `Balances` into the reply. It holds what there is now of everything touched, and both kinds of crystals. All of it: `IWalletService.GetWallet`.
- Say `crystals`, never which kind. Free ones are spent first, and given ones are free. Only purchases (Phase 7) make paid ones.
- An item is the id of a currency in `shop.json` or a material in `growth.json`. Any other name is a fault of ours: the call fails and nothing changes. `WalletItems` has crystals and gold.
- Counts are whole numbers. Zero does nothing, below zero is a fault. An empty list of costs is a fault too: something free costs zero.
- A sum that does not fit is an error and undoes the change: the server is built with `CheckForOverflowUnderflow`. Code that wants to wrap (a hash, a random number) says `unchecked`.
- The reason is a fixed name, best the name of the call. `Wallet.` at its beginning belongs to the wallet itself and is refused.

**Crystals owed.** When money goes back, its crystals go too: bought ones, then free ones, and what is already spent is owed. The debt is a row in `crystals_owed` with a history that only grows, because the wallet never goes below zero. While something is owed the wallet has no crystals, and each new one, from whatever feature, pays first. A feature does nothing for that: `Balances.CrystalsOwed` in the answer says what is left. In the ledger the gain stands whole, and behind it a line `Wallet.DebtPaid`.

- `TakeBackCrystalsAsync` takes, once for each id. `UndoTakeBackAsync` is for a refund that was taken back. Only `Purchases/` and `Refunds/` may call them, a test sees to that.
- An undo plays the whole history of the player's crystals again without that refund (`Wallet/Crystals.cs`). Adding up is not enough: whoever spent something in between would have spent other crystals. If the history does not give the balance of now, nothing is undone and the call fails: somebody changed it by hand.

How it stays right, and where that comes from:

| What | How | Source |
|---|---|---|
| Balance beside the ledger, changed in one transaction, each ledger row with the balance after it | One SQL statement writes both | pgledger, `pgledger.sql` (github.com/pgr0ss/pgledger). Ours is simpler: one side only, because nothing moves between players |
| No crystal is spent twice | The player's lock, see above. `CHECK (amount >= 0)` stands behind it | postgresql.org/docs/16/explicit-locking.html |
| Ledger rows are only added | A trigger refuses UPDATE, DELETE and TRUNCATE, also for the owner and a superuser, and `ENABLE ALWAYS` also in replica mode | postgresql.org/docs/16/sql-createtrigger.html, sql-altertable.html |
| Every balance is the sum of its ledger, and nobody has crystals beside a debt | `LedgerProof` compares all of them, also what is owed, each night at `LedgerProofHourUtc` and writes each wrong one to the log as critical. If a few hundred players at once fail or take longer than `LedgerProofBiteSeconds`, it goes one by one, each with `LedgerProofPlayerSeconds`. Whoever is still not proved is a critical line too, the rest goes on, and a last critical line says that the proof is incomplete. It repairs nothing | Spec 17.2 |

- The owner of a table can still switch a trigger off or drop the table. A database user without that right closes this, see the last section.
- **Deleting an account** (`Privacy/AccountEraser.cs`): the logins and everything that says who it was go, in one transaction. The rows of `players`, `wallet` and the histories stay under the id, so the ledger adds up as before. Without a login it leads to nobody, but it is a UUIDv7 and tells when the account was made: `Privacy/README.md` says what that means.
- To correct a balance, write a change with its own reason. Never edit rows.

## Units to borrow in a raid

- `Matching/` lends copies of units, saved when a raid begins. Each names the config it is from, and one from another config is not lent: `Matching/README.md`.

## Which config is live

The server checks the config with the same code as `scripts/check.sh`, before it touches the database. Then it gives it a number in `config_versions`: a new one if the content differs from the newest. Going back to an older content is a new number too. `GetConfigVersion` answers with the one that this server runs, also when another server has published a newer one: during a deploy two servers may answer differently, each with the truth about itself.

`config_contents` keeps the content of each version, once for each hash and exactly as it was hashed. Something that begins with one config and ends later (a battle, a room, a fight of the Arena) stores `ServerConfig.LiveHash` in a column with a foreign key to it, and gets its config with `ConfigArchive.GetAsync(hash)`, also after a restart. That one can say `ConfigGoneException`: this version of the server cannot read the old content. End the thing without a loss for the player, and log it. For whatever begins now, inject `GameConfig`.

## Login and sessions

- The phone makes a secret of 32 random bytes once and keeps it in its secure storage. The first `Login` with it makes a guest. There is no form.
- We store SHA-256 of the secret and of the session token. Both are 256 random bits, so slow password hashing adds nothing.
- The token is worked out from the secret and the request id. So a repeated login returns its first token, although we never stored it.
- A session lasts 24 hours. A new login of the same device ends the one before. On `not_logged_in` the app logs in again with a new request id, then repeats its call with the old one.
- Every call needs a session unless it says `[AllowAnonymous]`. Only `Login` does, and `BeginSignIn` and `SignIn` of `Linking/`: the way back into an account with a login at Apple or Google.
- An account can have several ways in, one row in `logins` for each phone.

## Limits

| What | Where | Source |
|---|---|---|
| Slow or endless senders: data rate, header time, streams, pings, body size | `Hosting/ConnectionLimits.cs`, Kestrel's own | learn.microsoft.com/aspnet/core/fundamentals/servers/kestrel/options |
| Message size 64 KB, login 256 bytes, no packed messages | `Hosting/ServerApp.cs`, gRPC's own | learn.microsoft.com/aspnet/core/grpc/security |
| Logins per minute and address, calls per second and player | `Hosting/RateLimits.cs`, ASP.NET Core's middleware | learn.microsoft.com/aspnet/core/performance/rate-limit |
| Logins, session lookups and changes of one player at once | `Data/DatabasePlaces.cs`, the same library, only around the database work | the same page |
| Reading calls of one player: 2 at once (`ReadsAtOncePerPlayer`), 38 in line, then `too_many_requests` | `Hosting/ReadLimit.cs`, a filter around every call, with places from `DatabasePlaces` | learn.microsoft.com/dotnet/api/system.threading.ratelimiting.concurrencylimiter |
| A whole change: 20 seconds | "A change that hangs" above | learn.microsoft.com/dotnet/standard/threading/cancellation-in-managed-threads |

- Reads and changes have places of their own. The line for reading has room for the 40 calls that a player may send at one moment, so a screen that asks for several things at once never meets this limit. `ReadLimitTests.OpeningAScreen` holds the two numbers together.
- A place is taken after the message has arrived and given back before the answer is sent. So a slow phone holds none.
- gRPC switches the data rate and body size off for live connections. A quiet co-op room stays open; a test holds one open while a stalled login is cut off.
- The counters live in the memory of each server. With two servers a player gets up to twice as much. That is fine at launch, because 3.2 has no shared cache.

## For the ticket that puts this online

- **Alarm:** a critical line in the log ("Wrong balance", "not proved", "incomplete", "The clock of this server", "does not stop") must reach a person. A wrong clock says so at once and then once a minute for each server, with the number of refused calls. It counts as wrong from `MostSecondsApart` (60) on, and that cannot be set below 30: the answer of the database can be as late as a change is long, 20 seconds at most. Every server runs the proof; that costs a little and harms nothing.
- **A new version, step by step, the first time that refunds are in it:** 1. Start the new servers; their migrations run first. 2. Take every old server out and wait until it has stopped. 3. Only then fill the settings `StoreApple`, `StoreGoogle` and `StoreNotices`: with them the notices and the job that asks for lost ones begin to settle refunds. A server from before `0024_crystals_owed.sql` knows no debt: crystals that it gives do not pay it, and the player has crystals beside a debt. The same before going back to such a version: first stop the refunds. And while a server from before `0049_loose_ends.sql` runs, close no held purchase on the admin page: it knows no closed ones, and when such a purchase is paid after all, its booking breaks on `only_held_are_closed` until a new server does it. A server from before `0050_refund_pause.sql` pauses no buying after many refunds, so the shop opens only when none runs any more.
- **Other rules of the fight:** when `SimInfo.Version` goes up, servers and app are released in a fixed order: `sim/README.md`, "A new version of the sim". The first time, no server from before T-074 may run beside a new one.
- **The door for Apple's notices** (`Game.Server/StoreNotices/README.md`, about logins `Game.Server/LinkEnding/README.md`) is a second port. Only the paths `/apple/notices` and `/apple/logins` may be reached from the internet, through the program that has the certificate, with a limit for each address there.
- **Connections:** each server opens up to 100 by default, and a Postgres for 200 is then full with two of them, with nothing left for a deploy or an admin. Set `Maximum Pool Size` in `GAME_DB` so that all servers together, one more during a deploy included, stay well below `max_connections`. Keep it above `LoginsAtOnce` plus `SessionLookupsAtOnce`. Each player who reads all day takes `ReadsAtOncePerPlayer` more, so 50 of them at one moment fill 100 connections. There is no limit for all players together: whoever has that many accounts is for the balancer to stop.
- A connection that breaks in the middle of a message leaves one error with a stack trace in the log. The limits above bound how many. Rotate the log anyway.

- The server speaks plain HTTP/2. Secrets and tokens travel in it, so TLS in front is a must.
- Login limits count by caller address. Behind a load balancer, set up forwarded headers for that balancer only. Otherwise all players share one address.
- Made-up session tokens cost one indexed look in the database each. At most `SessionLookupsAtOnce` run, but a flood of them still makes real players wait in the same line. The balancer should limit calls per address.
- Migrations run at the start with the same database user. A separate user without rights to change tables is safer, and is what makes the ledger safe from our own server.
