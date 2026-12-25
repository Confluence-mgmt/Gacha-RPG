# The admin page

A private web page for the founder. It can see every player and hand out everything, so it is the most dangerous part of the server.

Built: login, the log, finding a player, gifts by mail. Second part of T-063: switches, maintenance, names and reports, the numbers of spec 19.4.

## Turning it on

Without a secret there is no page and nothing listens. The server never makes one up.

1. Make a secret: `openssl rand -base64 32`. The server takes nothing weaker: at least 32 random bytes in base64, or it does not start. Keep it in a password manager, never in a file of the project.
2. Give it to the server as the environment variable `Admin__Secret`, never as an argument: everybody on the machine can read those.
3. The page then listens on `127.0.0.1:5900`, for this machine only. From elsewhere, use a tunnel: `ssh -L 5900:127.0.0.1:5900 <server>`, then open `http://localhost:5900`.

**Never open its port to the internet**, not in a firewall and not in a load balancer. The server refuses to start if it is the port of the game.
To let other machines in without a tunnel, something in front must speak HTTPS: set `Admin__Address`, `Admin__BehindHttps=true` and `Admin__Hosts` to the name in the browser. All login tries then come from that one address and share one limit. It counts only wrong ones: the right secret always gets in, so nobody can lock you out.

If something else has the port, the game runs without an admin page and the log says so as critical. That also happens when the old server still runs while the new one starts: start the new one again.

With several servers, open the page of one of them. Sessions live in the memory of that server, gifts and the log in the database.

| Setting | Start value |
|---|---|
| `Admin:IdleMinutes`, `Admin:SessionHours` | A session ends after 15 minutes without a click, and after 4 hours in any case |
| `Admin:LoginTries`, `Admin:LoginWindowMinutes` | 5 wrong secrets in 15 minutes for one address, 20 for all together |
| `Admin:GiftLimitCrystals`, `...Gold`, `...Materials`, `...Units`, `...Equipment` | More than 3,000, 1,000,000, 1,000, 3 or 10 needs a second yes. It counts for all players of a gift together, with what the same player, or all, were given in the last 24 hours |
| `Admin:AddressDays` | The log keeps the address that a call came from for 90 days |
| `Admin:SettleSeconds` | A gift to all goes to accounts that are at least 120 seconds old, so that the number shown is the number sent |

## Rules for whoever builds here

- **A world of its own.** `AdminHost` is a second web application with its own port. Never map anything of it in the game's, never the other way round, and put nothing of it into `shared/Game.Contracts`.
- **Every action writes its line in `admin_log`**, a refused one too, in the same transaction. Only `AdminJob` writes. A line holds fixed words and ids, never anything typed: no line can ever be deleted, also not when an account is.
- **Whoever is not logged in can add only a few lines**: `AdminGuard.NoteAsync`. Of the founder every refusal is written down.
- **A page that is open to everybody does not see the session** (`AdminCookies`), so a login always makes a new one.
- **Giving goes by mail**, through `ChangeHandler.RunForJobAsync`. Never the wallet, never SQL on tables of others.
- **Pages are Razor**, which writes every value as text. Never `Html.Raw`, never a script: the headers forbid it anyway. A form with an `action` needs `@Html.AntiForgeryToken()`; without the token it is refused.
- **No id of a player in an address line.** Those stay in the browser's history. Use a form.
- Every page needs the login by itself. Only `Login` and the colours say otherwise, and a test knows both.

## Adding a part to the player's page

In your own `IFeature`:

```csharp
services.AddPlayerPanel("Guild", "The guild this player is in.", ["Since (UTC)", "Guild"],
    "SELECT number, since::text, guild::text FROM ... WHERE player_id = @me AND number < @before ORDER BY number DESC LIMIT @most");
services.AddScoped<IPlayerSearch, NameSearch>(); // the search field then finds a player by name too
```

The first column is a number to go through the rows by, the others are texts. Have an index for it. Something SQL cannot do: a class with `IPlayerPanel`. One that fails is shown as failed and hides nothing else. A title from `BasicPanels.Expected` leaves the list "Not on this page yet". A column "Why" with the fixed name of a call is shown in words: add yours to `AdminWords`.

## Gifts

An order is a row in `admin_gifts`, with the id of its form as the key, so the same form counts once. `AdminJob` runs on every server and sends one mail to each player, in a change of that player which also writes `admin_gift_players`. Its key makes "once each" true for ever.

| What goes wrong | What holds |
|---|---|
| The button is pressed twice, or on two servers | The key of the order; the second yes changes the row only once |
| The server dies in the middle | Another one goes on, or this one after its start. Who has it is left out |
| Somebody joins meanwhile | Only accounts from before the order get it, as the page says |
| It fails for one player | The others get it, that one is tried again each minute. After `Game:RequestDays` - 1 days it ends and the page says how many did not get it |
| "Stop" is pressed | Whoever is getting it right now still does. After that nobody on any server, and the page says how many have it |
| Somebody waits for help while a gift to all runs | Gifts to one player go first, and again after every 500 players of a large one |
| The config no longer knows the thing | The gift waits, the log says so, the others go on |
| A deleted account | Has no login any more, so it gets nothing and is not counted |

What was ordered can never be changed or deleted, not even with SQL. Only the times and the count at the end come in, once each.

## What is about a person

| What | How long |
|---|---|
| The address that a call came from (`admin_log_addresses`) | `Admin:AddressDays`, then `AdminJob` deletes it. The line in the log stays, without it |
| The note of a gift (`admin_gifts.note`) | Until the player deletes the account: then it is emptied (`AdminTables`), which is the only change the database allows. It is about the player, so their export shows it. A gift to all has no player, so write nothing about a person there |
| Random ids of players in `admin_log`, `admin_gifts` and `admin_gift_players` | For ever. They prove who was given what, and after a deletion they lead to nobody |

## Where it comes from

| What | Source |
|---|---|
| Login by cookie, the session kept on the server (`ITicketStore`) | learn.microsoft.com/aspnet/core/security/authentication/cookie |
| Foreign forms (CSRF): the token of ASP.NET Core and `SameSite=Strict` | learn.microsoft.com/aspnet/core/security/anti-request-forgery |
| Names under which the page answers (DNS rebinding) | learn.microsoft.com/aspnet/core/fundamentals/servers/kestrel/host-filtering |
| Headers | OWASP HTTP Headers Cheat Sheet |
| Length of sessions | OWASP Session Management Cheat Sheet: 4 to 8 hours at most, idle 15 to 30 minutes, shorter for what is dangerous |
| What goes into the log and what not | OWASP Logging Cheat Sheet |
| Constant time | `CryptographicOperations.FixedTimeEquals` |
