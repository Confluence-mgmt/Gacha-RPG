# The admin page

A private web page for the founder. It can see every player and hand out everything, so it is the most dangerous part of the server.

Built: login, the log, finding a player, gifts by mail, switches and maintenance, reports of names, purchases, the numbers of spec 19.4, ending a login at Apple or Google for good (`LoginDesk/README.md`).

## Turning it on

Without a secret there is no page and nothing listens. The server never makes one up.

1. Make a secret: `openssl rand -base64 32`. The server takes nothing weaker: at least 32 random bytes in base64, or it does not start. Keep it in a password manager, never in a file of the project.
2. Give it to the server as the environment variable `Admin__Secret`, never as an argument: everybody on the machine can read those.
3. The page then listens on `127.0.0.1:5900`, for this machine only. From elsewhere, use a tunnel: `ssh -L 5900:127.0.0.1:5900 <server>`, then open `http://localhost:5900`.

**Never open its port to the internet**, not in a firewall and not in a load balancer. The server refuses to start if it is the port of the game.
To let other machines in without a tunnel, something in front must speak HTTPS: set `Admin__Address`, `Admin__BehindHttps=true` and `Admin__Hosts` to the name in the browser. All login tries then come from that one address and share one limit. It counts only wrong ones: the right secret always gets in, so nobody can lock you out.

If something else has the port, the game runs without an admin page and the log says so as critical. That also happens when the old server still runs while the new one starts. The page comes by itself a few seconds after the port is free.

With several servers, open the page of one of them. Sessions live in the memory of that server, gifts and the log in the database.

| Setting | Start value |
|---|---|
| `Admin:IdleMinutes`, `Admin:SessionHours` | A session ends after 15 minutes without a click, and after 4 hours in any case |
| `Admin:LoginTries`, `Admin:LoginWindowMinutes` | 5 wrong secrets in 15 minutes for one address, 20 for all together |
| `Admin:GiftLimitCrystals`, `...Gold`, `...Materials`, `...Units`, `...Equipment` | More than 3,000, 1,000,000, 1,000, 3 or 10 needs a second yes. It counts for all players of a gift together, with what the same player, or all, were given in the last 24 hours |
| `Admin:GiftLimitTimesForSingles` | All gifts to single players in the last 24 hours may come to 10 times these limits, or the next one needs a second yes, however small |
| `Admin:ShortStopMinutes` | Maintenance or a whole feature that was off for less than 15 minutes asks for no end to move |
| `Admin:NameMailGold` | 1 gold is in the mail that tells a player about a name that was taken away. The mailbox carries none without a thing in it |
| `Admin:AddressDays` | The log keeps the address that a call came from for 90 days |
| `Admin:SettleSeconds` | A gift to all goes to accounts that are at least 120 seconds old, so that the number shown is the number sent |

## Rules for whoever builds here

- **A world of its own.** `AdminHost` is a second web application with its own port. Never map anything of it in the game's, never the other way round, and put nothing of it into `shared/Game.Contracts`.
- **Every action writes its line in `admin_log`**, a refused one too, in the same transaction. Only `AdminJob` writes. A line holds fixed words and ids that exist. An id from a form goes in only after the database has found it, so nothing typed gets in: no line can ever be deleted, also not when an account is.
- **Whoever is not logged in can add only a few lines**: `AdminGuard.NoteAsync`. Of the founder every refusal is written down.
- **A page that is open to everybody does not see the session** (`AdminCookies`), so a login always makes a new one.
- **An action on tables of your own**: `AdminJob.ActAsync` gives you a command inside a transaction that also writes the line of the log.
- **An action that is a change of one player** goes through `ChangeHandler.RunForJobAsync` with the id of the form in the job's name, and writes its line in there with `AdminJob.NoteAsync`: see `LoginDesk/SupportLogins.cs`.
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

## Switches and maintenance

`/Switches` closes the whole game, a part of it, or one event, shop or banner that players can see now, with a text for them. One row in `switches` is one time that something was off; `on_at` empty means it still is.

- **One place asks**: `PlayerServiceBase.ChangeAsync`, through `ICallGate`. It reads the table in the change's own transaction, after the player's lock and after the look for a first answer. So every server knows a switch with its next call, a restart forgets none, a repeat of something that was done still gets its answer, and jobs, logins and reads never pass there. It costs one short question for each change: see "Measured".
- **A new call that changes something** says at the call which switch closes it: `[Switch]` for its feature alone, `[Switch(Feature = "Guilds")]` when that is not the first word of its name, `[Switch(Banner = nameof(...))]`, `Shop`, `Stage`, or `[Switch(StaysOpen = "why")]` when it ends something that has begun or a law wants it. `SwitchCallTests` is red without. A hub is no call of `PlayerServiceBase`: raid rooms ask by themselves (`Rooms/RoomSwitch.cs`). A new feature needs its words in `SwitchBoard.Features`.
- **An event** closes its stages and its shop. A collection event gives nothing for a battle that begins while it is off: `EventEarnings` asks, and refuses if the stage itself or the whole game went off after the gate had looked. What began before still gives what was promised.
- **The app** asks `ISwitchesService.GetSwitches` after a login and when it comes back to the front. A refusal has the code `switches_maintenance` or `switches_off`, with the text in the trailer `SwitchedOff`.
- **Cannot be read**: the change is refused with `try_again`. Nothing is guessed. A switch only ever closes, so it cannot open what an age, a law or a time keeps closed.
- **The end must move** (ruling R52): the page works out until when. It counts from the end that players could see (`switch_ends`), each time that it was off, and a time in which two switches closed it once. The time on the page is rounded up to a full minute. Upload a config with that end; the page then says "Done". Until then it ends at its old time: the server never moves an end itself. The shop of an event closes with it for good, so move the end of an event before its shop has closed.
- **Maintenance and whole features** take the time too, so the page lists every end that players could see while they were off: all of them for maintenance, those of its own things for "Summon" and "Shops", the events for "Battles" and "Rooms". A stop shorter than `Admin:ShortStopMinutes` is only mentioned. The season of the Arena is not in the list: its days come from the calendar.

## Names

A feature whose players choose names registers an `INameDesk`: its open reports, taking a name away, closing a report. `IsOpenAsync` is for a button that belongs to a report: false when another supporter was faster. All of it runs in the page's transaction. Whoever `ResetAsync` names gets a mail (`name_notices`), without the old name. A name never goes into a log.

The table with the reports belongs to that feature, and so do its lines in `AddPlayerTables`: `Hide` who reported from whoever was reported, and let a report go with the account of either. When a name goes with its account, close its open reports.

- **The player who gets the mail** is locked first, before the guild or whatever has the name: `NameDesks.HoldAsync`. Else a deletion of the account at the same moment would leave the notice behind.
- **A notice that cannot be sent** is tried each minute and holds up no other. After `Game:RequestDays` - 1 days it ends (`given_up_at`) and the log says so.
- **Guilds**: `GuildNameDesk`, over `GuildNames` in `Social/`. The leader gets the mail.
- **Players**: `PlayerNameDesk` in `PlayerNames/`. The name goes and nothing comes in its place. One line for each name, what the most players reported first; closing it closes all reports about that name. Who reported stands on the page of the player, and only there. The button there needs no report. With more names than fit, half of the page is for those that wait the longest, and the rest is on further pages. What was found fine by mistake is put back from the list below.

## Purchases

`/Purchases`, and its parts of the page of a player: `PurchaseDesk/README.md`.

## Numbers

`NumbersJob` counts each finished day once, a few minutes after midnight UTC, on one server (`pg_try_advisory_lock(63, 1)`), ten minutes of the day at a time. The page only reads `daily_numbers`. A missed day is made up for while its requests are kept (`Game:RequestDays`). A number that fails is named in the log and holds up no other; ten minutes later only what is missing is counted. No row means "not counted yet", zero means nobody.

- Only sums. Who played is in the job's memory until the day is counted, and nowhere after.
- "Played" means a stored request that no job made, so a login counts.
- A feature brings its own with `services.AddDailyNumber(new("rooms_filled", "Time until ...", "A sentence for the founder.", "SELECT '', count(*), NULL::bigint FROM ... WHERE at >= @from AND at < @until"))`. The same key as in `BasicNumbers.Expected` takes that one's place. Have an index on the time.

## Measured

With 1 million players, and on one day 200,000 of them with 2.4 million changes, 1 million battles and 1 million pulls, on a busy machine with 4 cores (25 December 2026):

| What | Time |
|---|---|
| `NumbersJob` for that day and five quiet ones | 37 s in all, once a day |
| The same again, when all is counted | 42 ms |
| The pages: numbers, switches, names, start, log | 7 to 50 ms |
| The two indexes of `0019`, during which nobody can write to that table: 1 million players, 5 million pulls | 0.1 s, 1 s |
| The question for each change, whether it is switched off | 0.2 ms in the middle, 0.8 ms for 99 of 100 |

## What is about a person

| What | How long |
|---|---|
| The address that a call came from (`admin_log_addresses`) | `Admin:AddressDays`, then `AdminJob` deletes it. The line in the log stays, without it |
| The note of a gift (`admin_gifts.note`) | Until the player deletes the account: then it is emptied (`AdminTables`), which is the only change the database allows. It is about the player, so their export shows it. A gift to all has no player, so write nothing about a person there |
| Random ids of players in `admin_log`, `admin_gifts` and `admin_gift_players` | For ever. They prove who was given what, and after a deletion they lead to nobody |
| Who still has to hear that their name was taken away (`name_notices`) | Until the account is deleted. The name itself is never kept |

## Where it comes from

| What | Source |
|---|---|
| Login by cookie, the session kept on the server (`ITicketStore`) | learn.microsoft.com/aspnet/core/security/authentication/cookie |
| Foreign forms (CSRF): the token of ASP.NET Core and `SameSite=Strict` | learn.microsoft.com/aspnet/core/security/anti-request-forgery |
| Names under which the page answers (DNS rebinding) | learn.microsoft.com/aspnet/core/fundamentals/servers/kestrel/host-filtering |
| Headers | OWASP HTTP Headers Cheat Sheet |
| Length of sessions | OWASP Session Management Cheat Sheet: 4 to 8 hours at most, idle 15 to 30 minutes, shorter for what is dangerous |
| What goes into the log and what not | OWASP Logging Cheat Sheet |
| Switches | learn.microsoft.com/azure/azure-app-configuration/feature-management-dotnet-reference: `Microsoft.FeatureManagement` with an `IFeatureDefinitionProvider` is the usual way. Not used: it answers from a copy in memory, and ours has to be asked under the player's lock, in the change's own transaction |
| One question for ten minutes of a day | postgresql.org/docs/16/brin-intro.html: small indexes for tables that grow in the order of time |
| Constant time | `CryptographicOperations.FixedTimeEquals` |
