# Friends and guilds

- `FriendBook`, `FirstBattles`, `GuildHall`, `NameFilter`, `SocialGates`: the pure rules, no clock and no database.
- `FriendTerms`: the numbers that the config cannot say yet. The one place to change with T-055. Those of guilds are in `GuildTerms`.
- `FriendService`, `FriendStore`, `FriendPair`: the calls, the only SQL that writes the tables of `0010_friends.sql`, and the way between rows and rules.
- `GuildService`, `GuildStore`, `GuildNow`, `GuildReplies`: the same for guilds, tables in `0018_guilds.sql`. `GuildKeeper` counts wins and replaces leaders, `GuildMail` sends the rewards.
- For other features: `PlayerFriends`, `PlayerGuild`, `GuildNames` for the admin page, and two questions that they answer: `IPlayersWho` and `IStageWinners`.

## What friends wait for

| What | Who brings it |
|---|---|
| `IPlayersWho`: age, countries and deletion of a list of players, from the database, at every call | The feature that saves them (T-062), in its `IFeature` |
| `IStageWinners`: who of a list has won a stage | The feature that saves the story (T-058) |

| `IGuildRooms`: open rooms of a guild | The feature with rooms (T-050). Without it the list is empty |
| The item `guild_mark` in the config | T-055. Without it guilds are closed |

Until the first two are there, friends are closed for everybody, and the log says so at the start. Register them with `AddScoped`, no line here changes.

## For a battle or a room

```csharp
// In the change of each player who fought to the end, once. Put it into the reply: the results screen asks with People[].Id.
reply.People = await friends.BattleOverAsync(change, request, others);
// A room for friends, and nobody comes in to somebody who blocks. The answer is that of a room that is not there.
if (await friends.IsBlockedAsync(change.Command, me, inside, cancel) || !await friends.AreFriendsAsync(change.Command, me, host, cancel)) throw RefusedException.NotFound();
// "Join an open room of a friend with one tap": the phone sends the id of an entry of Friends, only the server knows whose it is.
if (!(await friends.FriendsAsync(change.Command, me, cancel)).TryGetValue(request.FriendId, out var friend)) throw RefusedException.NotFound();
```

## For the deletion of an account (T-062)

```csharp
// In the change that saves that the deletion begins.
await friends.AccountLeavesAsync(change);
```

Friendships, requests, the friend code and the place in the guild end for good, **also when the player changes their mind**. The page of the deletion must say so before the player says yes. Blocks stay. For the tables of T-062:

- Rows of `friend_met` and `friend_rewards` can be deleted only after the logins of the player.
- Paid rows of `friend_met` that a **living** player has about the deleted one stay, else that player could be paid again. So do not put `other_id` among the columns by which rows of others are removed.
- Requests to and from the account are worth nothing from the start of the deletion. Whoever asked still has the entry until T-062 removes the row or it runs out. That an entry goes early is accepted (below).
- Rows of `guild_pays` can be deleted only after the logins too. All other `guild_*` rows with the player can go at any time, except the row of `guild_members` while it has a guild: `AccountLeavesAsync` has ended that. An invitation or request that goes early is accepted in the same way.

## Guilds for other features

```csharp
// A raid begins, in the change of the host. "fight" is a new id of the server, one for each fight.
await guild.BeginAsync(change, fight, others);
// It is won: in the change of each player who did enough for it (T-061). False: it counts for no guild, or it was told before.
await guild.WonAsync(change, fight);
// The guild of a room, or whether the guild shop is open. Null: no guild.
var mine = await guild.GuildOfAsync(change.Command, me, cancel);
```

- **The guild shop** is one more shop of T-060, with lines priced in `guild_mark`: only config. It has to ask `GuildOfAsync` whether it is open, or stays open for everybody who has marks.
- **The admin page** (T-063): `GuildNames.OpenReportsAsync`, `CloseReportAsync` and `ResetAsync` with the mark of the words the admin saw. It checks the admin itself.

## What a phone never learns

- **Why there is no answer.** A code that nobody has, a child, somebody who blocks, who has not won the stage, who leaves or whose lists are full: each gives "sent", and the request waits its time in the list of the one who asked (`FriendBook.AskFromOutside`). As the OWASP cheat sheet on authentication asks for forgotten passwords: the same message whether the account exists or not. So the app says "if somebody has this code, they can see your request".
- **That a friend became younger or leaves.** The friendship is gone from the list as if it had been ended. It is kept, and comes back with the age. It takes no place that is needed: with "full" the player could count that somebody is hidden.
- **Why somebody who fought along cannot be asked.** `Met` lists everybody and says nothing about them.
- **That somebody blocked them once.** Nobody has one person both in `Sent` and in `Waiting`. Whoever asks somebody who had asked them is a friend at once, also after an own block or after being closed for a while. A request of somebody who blocked since is no yes any more: a new one takes its place.
- **Why a request or friend is gone.** A request can be taken back (`TakeBack`), a friendship can be ended.
- **The id of a player.** Every entry has a random id of its own. It is also the mark of what the player saw: whoever acts on an entry that is gone gets `not_found`, as with If-Match (RFC 9110, 13.1.1).
- **Why somebody whom a guild invited does not come.** The officer gets the same answer, page and next answers for a code that nobody has, a child, a low rank, somebody who blocks, has too many invitations, waits or is in a guild (`GuildHall.InviteFromOutside`). An entry by code has no `Tag`, because that would tell that the code belongs to somebody.
- **Why a member is gone.** Somebody for whom guilds are closed now (age, rank, deletion) is out of every page and count at once, as if they had left, and for good at the next step of the guild or at night. They take no place, get no reward, and somebody else leads.
- **That a request is worth nothing.** Whoever asked and cannot come any more is not in the list.
- **A block inside a guild.** It changes nothing there and nobody is told: whoever blocks can leave. An invitation from somebody blocked is not shown.

What is left, and accepted: a request or friend that goes and later comes back tells that the other one was closed for a while. Only an age that support puts right does that. A deletion of the account does not, because it ends everything for good (above). When the rows of a deleted account are removed, a request to it is gone from the list of whoever asked before its time was over. That is accepted too.

The player's own reasons are told: too young, stage not won, account leaves.

## How it stays right

| What | How |
|---|---|
| Two players at once | One row of `friend_books` for each, locked together and in the order of the ids, after the player's own lock (lock order, 4). Everything is read again under both. No second row of `players` is locked |
| Friends on one side only | One row for two players |
| A second crystal for one person | `friend_met.paid` is never taken back, and the sum has a row of its own. Triggers refuse anything else while the account lives |
| A friend beside a block | A block ends the friendship in the same change, and a trigger refuses the two together |
| Many who ask one player | Whoever asked already is refused before the lock. For the lock of one player only a few wait on each server (`FriendPlaces`), the rest get `try_again`. By code they wait for what was typed, with an advisory lock before `friend_books`, so a code that nobody has is as busy as any other |
| Last place, two guilds, last member | One lock for each guild, on its row, after `friend_books` of the players. Membership of a guild changes only under it. One row for each player in `guild_members`, so nobody is in two |
| A raid that must not wait | It writes only a row of its own player in `guild_wins`. Whoever next has the lock of the guild counts it, a page counts it at once |
| A reward twice | One row for each player, week and step in `guild_pays`, whatever the guild. A trigger never lets it become open again. The mail and the mark are one transaction |
| Two guilds with one name | `guild_names` has the key of the name, which is the same for names that look alike |
| Something of ours is off | Then nobody is taken out of a guild, else everybody would lose theirs |
| A server with a wrong clock | The time is always that of the database |
| Guessing codes | 40 random bits and a check sign. Whoever guesses hears nothing, and each guess takes one of the `MostSent` requests until it runs out |

- The week turns at the hour of the missions (`GameCalendar`). A win counts for the week in which it was won. After the guild has begun the next week it counts for that one, so it is never lost.
- A win counts for the guild in which the player was at the beginning, if they are still there. Old wins do not go along into another guild, the steps that were paid do.
- A feature that locks guilds and friends in one change locks `friend_books` first.
- Online is the last `SayHere`, which the app repeats while it is open. Only friends see it, and only yes or no.
- Players have no names yet. `Tag` is a number that tells them apart until then.
