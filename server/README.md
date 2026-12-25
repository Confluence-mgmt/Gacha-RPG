# Server

.NET 10, MagicOnion, Postgres 16, plain SQL through Npgsql. The calls are declared in `shared/Game.Contracts`, which Unity compiles too.

- **Run:** `GAME_DB="<Postgres connection string>" dotnet run --project server/Game.Server`. Address: `ASPNETCORE_URLS`, by default this machine only. It brings the database up to date and starts. No connection string is in any file.
- **Test:** `dotnet test server/Game.Server.Tests`. It starts its own Postgres 16 and removes it. If the programs are somewhere unusual, set `PG_BIN`.
- **Limits:** section `Game` in `appsettings.json`, or for example the environment variable `Game__SessionHours`.

## One change, one transaction

`Data/ChangeHandler.cs` is the only way to change anything for a player. Connections are read-only outside it, so a change that goes around it fails.

1. Begin (read committed). Login only: find or make the player.
2. Lock the player's row. All changes of one player now happen one after the other, on every server.
3. Look up the request id. Known, same content: give back the first answer, stop. Known, other content: refuse with `request_id_reused`.
4. Do the change.
5. Store the answer under (player, request id).
6. Commit, then answer.

| What goes wrong | What happens |
|---|---|
| The same id twice at one moment | The second waits at step 2 and finds the answer at step 3 |
| The same id from two players | Two separate requests |
| A crash or refusal before the commit | Nothing happened, the id is free again |
| A crash after the commit | The repeat gets the stored answer |
| The connection breaks during the commit | The app gets `try_again` and repeats with the same id: one of the two lines above |

Ids are kept for 7 days (spec 17.2), then a repeat would count as new. So the app must drop a request that is older than a day and ask for the state instead.

## Lock order

Always take locks in this order, so that two transactions never wait for each other:

1. The advisory lock on a login secret (only Login; later also linking an account).
2. Rows of `players`. The handler takes the caller's. A call that changes two players needs both locks taken by the handler in one statement, `WHERE id = ANY(...) ORDER BY id FOR NO KEY UPDATE`. The first ticket that needs it adds that to the handler. Never lock a second player inside a change.
3. Everything else that belongs to the player. The player's lock already covers it, no more locks needed.
4. Rows shared by many players (a guild, a raid), last, sorted by table name and then by id.

A lock is waited for 5 seconds at most, a statement runs 10 at most. Then the app gets `try_again`.

## Adding a call that changes something

1. **Table:** a new file `Migrations/0002_<what>.sql`. Take the next free number. Never edit one that is on main.
2. **Contract:** a request class with `IChangeRequest`, `[Key(0)] RequestId`, then what the player chose. Never a `PlayerId`, never a price or a result. The reply holds the new state of what changed. Later you may add keys at the end, never move or reuse one.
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

## For the ticket that puts this online

- The server speaks plain HTTP/2. Secrets and tokens travel in it, so TLS in front is a must.
- Login limits count by caller address, in each server separately. Behind a load balancer, set up forwarded headers for that balancer only. Otherwise all players share one address.
- Made-up session tokens cost one indexed look in the database each and are not limited here. The balancer should limit calls per address.
- Migrations run at the start with the same database user. A separate user without rights to change tables is safer.
