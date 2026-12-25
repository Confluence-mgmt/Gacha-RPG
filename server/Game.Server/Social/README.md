# Friends and guilds

- `FriendBook`, `FirstBattles`, `GuildHall`, `NameFilter`, `SocialGates`: the pure rules, no clock and no database.
- `FriendTerms`: the numbers that the config cannot say yet. The one place to change with T-055. For guilds there is no service yet.
- `FriendService`, `FriendStore`, `FriendPair`: the calls, the only SQL that writes the tables of `0010_friends.sql`, and the way between rows and rules.
- For other features: `PlayerFriends`, and two questions that they answer: `IPlayersWho` and `IStageWinners`.

## What friends wait for

| What | Who brings it |
|---|---|
| `IPlayersWho`: age, countries and deletion of a list of players, from the database, at every call | The feature that saves them (T-062), in its `IFeature` |
| `IStageWinners`: who of a list has won a stage | The feature that saves the story (T-058) |

Until both are there, friends are closed for everybody, and the log says so at the start. Register them with `AddScoped`, no line here changes.

## For a battle or a room

```csharp
// In the change of each player who fought to the end, once. Put it into the reply: the results screen asks with People[].Id.
reply.People = await friends.BattleOverAsync(change, request, others);
// A room for friends, and nobody comes in to somebody who blocks. The answer is that of a room that is not there.
if (await friends.IsBlockedAsync(change.Command, me, inside, cancel) || !await friends.AreFriendsAsync(change.Command, me, host, cancel)) throw RefusedException.NotFound();
```

## What a phone never learns

- **Why there is no answer.** A code that nobody has, a child, somebody who blocks, who has not won the stage, who leaves or whose lists are full: each gives "sent", and the request waits its time in the list of the one who asked (`FriendBook.AskFromOutside`). As the OWASP cheat sheet on authentication asks for forgotten passwords: the same message whether the account exists or not. So the app says "if somebody has this code, they can see your request".
- **That a friend became younger or leaves.** The friendship is gone from the list as if it had been ended. It is kept, and comes back with the age. It takes no place that is needed: with "full" the player could count that somebody is hidden.
- **Why somebody who fought along cannot be asked.** `Met` lists everybody and says nothing about them.
- **The id of a player.** Every entry has a random id of its own. It is also the mark of what the player saw: whoever acts on an entry that is gone gets `not_found`, as with If-Match (RFC 9110, 13.1.1).

The player's own reasons are told: too young, stage not won, account leaves.

## How it stays right

| What | How |
|---|---|
| Two players at once | One row of `friend_books` for each, locked together and in the order of the ids, after the player's own lock (lock order, 4). Everything is read again under both. No second row of `players` is locked |
| Friends on one side only | One row for two players |
| A second crystal for one person | `friend_met.paid` is never taken back, and the sum has a row of its own |
| A server with a wrong clock | The time is always that of the database |
| Guessing codes | 40 random bits and a check sign. Whoever guesses hears nothing, and each guess takes one of the `MostSent` requests until it runs out |

- A feature that locks guilds and friends in one change locks `friend_books` first.
- Online is the last `SayHere`, which the app repeats while it is open. Only friends see it, and only yes or no.
- Players have no names yet. `Tag` is a number that tells them apart until then.
