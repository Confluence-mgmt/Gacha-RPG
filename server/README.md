# Server

.NET 10, MagicOnion, Postgres 16, plain SQL through Npgsql. The calls are declared in `shared/Game.Contracts`, which Unity compiles too.

- **Run:** `GAME_DB="<Postgres connection string>" dotnet run --project server/Game.Server`. Address: `ASPNETCORE_URLS`, by default this machine only. It brings the database up to date and starts. No connection string is in any file.
- **Test:** `dotnet test server/Game.Server.Tests`. It starts its own Postgres 16 and removes it. If the programs are somewhere unusual, set `PG_BIN`.
- **Limits:** section `Game` in `appsettings.json`, or for example the environment variable `Game__SessionHours`.

## One change, one transaction

`Data/ChangeHandler.cs` is the only way to change anything for a player. Connections are read-only until somebody calls `BeginWriteAsync`, so a plain `UPDATE` elsewhere fails in the database. That stops forgetting, not intent: whoever calls `BeginWriteAsync` gets through. A test allows that only to `ChangeHandler` and `RequestCleanup`.

1. Begin (read committed). Login only: find or make the player.
2. Lock the player's row. All changes of one player now happen one after the other, on every server.
3. Look up the request id. Known, same content: give back the first answer, stop. Known, other content: refuse with `request_id_reused`.
4. Do the change.
5. Store the answer under (player, request id), with a hash of the call's name and the received bytes.
6. Commit, then answer.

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

1. The advisory lock on a login secret (only Login; later also linking an account).
2. Rows of `players`. The handler takes the caller's. A call that changes two players needs both locks taken by the handler in one statement, `WHERE id = ANY(...) ORDER BY id FOR NO KEY UPDATE`. The first ticket that needs it adds that to the handler. Never lock a second player inside a change.
3. Everything else that belongs to the player. The player's lock already covers it, no more locks needed.
4. Rows shared by many players (a guild, a raid), last, sorted by table name and then by id.

A lock is waited for 5 seconds at most, a statement runs 10 at most. Then the app gets `try_again`.

## Adding a call that changes something

1. **Table:** a new file `Migrations/0002_<what>.sql`. Take the next free number. Never edit one that is on main.
2. **Contract:** a request class with `IChangeRequest`, `[Key(0)] RequestId`, then what the player chose. Never a `PlayerId`, never a price or a result. The reply holds the new state of what changed. Later you may add keys at the end, never move or reuse one: servers of both versions still know each other's repeats. One request class for each call, never two parameters.
3. **Service:** a class on `PlayerServiceBase<...>`:

   ```csharp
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

   - Every statement on something a player owns has `player_id = @me`. A miss is `not_found`, also when it belongs to someone else.
   - To refuse, throw `RefusedException`. Everything is undone. Check what the player has inside the change, never before it.
   - Inside a change: no calls to other companies, no second `ChangeAsync`, no mail or push. Those cannot be undone, and they hold the lock.
   - Never put a secret or token in a reply that goes through the handler: replies are stored. Login adds its token afterwards.
4. **Tests:** a repeat gives the first answer and changes once, another player's row is refused, a refusal leaves nothing behind.

A call that only reads is named `Get...` or `List...` and uses the `NpgsqlDataSource` directly. `OwnershipTests.ContractsFollowTheRules` checks the names and requests.

## Login and sessions

- The phone makes a secret of 32 random bytes once and keeps it in its secure storage. The first `Login` with it makes a guest. There is no form.
- We store SHA-256 of the secret and of the session token. Both are 256 random bits, so slow password hashing adds nothing.
- The token is worked out from the secret and the request id. So a repeated login returns its first token, although we never stored it.
- A session lasts 24 hours. A new login of the same device ends the one before. On `not_logged_in` the app logs in again with a new request id, then repeats its call with the old one.
- Every call needs a session unless it says `[AllowAnonymous]`. Only `Login` does.

## Limits

| What | Where | Source |
|---|---|---|
| Slow or endless senders: data rate, header time, streams, pings, body size | `Hosting/ConnectionLimits.cs`, Kestrel's own | learn.microsoft.com/aspnet/core/fundamentals/servers/kestrel/options |
| Message size 64 KB, login 256 bytes, no packed messages | `Hosting/ServerApp.cs`, gRPC's own | learn.microsoft.com/aspnet/core/grpc/security |
| Logins per minute and address, calls per second and player | `Hosting/RateLimits.cs`, ASP.NET Core's middleware | learn.microsoft.com/aspnet/core/performance/rate-limit |
| Logins, session lookups and changes of one player at once | `Data/DatabasePlaces.cs`, the same library, only around the database work | the same page |

- A place is taken after the message has arrived and given back before the answer is sent. So a slow phone holds none.
- gRPC switches the data rate and body size off for live connections. A quiet co-op room stays open; a test holds one open while a stalled login is cut off.
- The counters live in the memory of each server. With two servers a player gets up to twice as much. That is fine at launch, because 3.2 has no shared cache.

## For the ticket that puts this online

- **Connections:** each server opens up to 100 by default, and a Postgres for 200 is then full with two of them, with nothing left for a deploy or an admin. Set `Maximum Pool Size` in `GAME_DB` so that all servers together, one more during a deploy included, stay well below `max_connections`. Keep it above `LoginsAtOnce` plus `SessionLookupsAtOnce`.
- A connection that breaks in the middle of a message leaves one error with a stack trace in the log. The limits above bound how many. Rotate the log anyway.

- The server speaks plain HTTP/2. Secrets and tokens travel in it, so TLS in front is a must.
- Login limits count by caller address. Behind a load balancer, set up forwarded headers for that balancer only. Otherwise all players share one address.
- Made-up session tokens cost one indexed look in the database each. At most `SessionLookupsAtOnce` run, but a flood of them still makes real players wait in the same line. The balancer should limit calls per address.
- Migrations run at the start with the same database user. A separate user without rights to change tables is safer.
