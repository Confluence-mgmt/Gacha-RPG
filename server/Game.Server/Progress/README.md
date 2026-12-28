# Stages, unlocks and the first session

| Class | What it does |
|---|---|
| `ProgressBook` with `StageBook`, `DailyStages`, `UnlockBook`, `FirstSession`, `FirstSummon` | the rules. No database, no clock |
| `ProgressTerms` | what /config says |
| `ProgressContent`, `ProgressContents` | the rules with one config, proved to fit it. One for each config, because a battle keeps the one it began with |
| `ProgressStore` | all SQL. One statement reads everything, one writes what is new |
| `PlayerProgress` | read under the lock, ask the rules, save. `IPlayerUnlocks` is its face for other features |
| `StageEntry`, `StageWins` | the seams of Battles/: the door and the win |
| `EventRelease` | since when players may know a stage: `IStageRelease` for the page of the odds and the door |
| `StageWinners`, `StoryChapters` | who has won a stage, for friends. The last chapter that was won together with all before it, for recipes. It is written down in `progress_chapters`, so it never goes back when a stage comes into a chapter or moves |
| `WonBefore` | whether a stage was won before this change (ruling R57): the one place, for the rank XP of a battle and for event currency |
| `ProgressService` | the calls of the app |
| `SavedAge` | whether the age question is answered, from Privacy/ |
| `ProgressTables` | what the export shows. All five tables go with the account |

## For the app

1. `Open` once after `Login` and the login reward. Usually that is one look. It writes only when something has opened.
2. `GetProgress` for every screen that is opened again, such as after a battle: the map, the daily stages, the unlocks and the one next goal.
3. Each step of the first session sends `FirstSessionInfo.Seen` back. It stands for all that the screen showed: the step, the starters, the draw, the redraws and the chances. A refused step brings the screen as it is now in `ProgressRefused.Of(exception)`. `progress_changed`: draw it and let the player tap again, never tap for them.
4. The step `AgeQuestion` is passed after `IPrivacyService.AnswerAge`, whatever the answer is. Before it: `progress_age_not_answered`.
5. A draw is saved before the answer goes out. After a restart `FreeSummonInfo` has it. Show it as new only when its `Roll` is higher than the last one that this phone has shown. Not `Draws`: a draw that replaces a lost one keeps that number.
6. A stage that cannot be played now is not in the answer. An event stage that is not out, the Weekly Raid (it begins only in a room) and a stage that is for nothing are refused with `not_found`, like one that does not exist. One whose event is over: `events_over`.
7. **"Newly opened":** remember for each player what was announced, and compare it with `Unlocks[].Open` after every answer. Most things open at the end of a battle or in another feature, whose answers do not say so. `ProgressReply.Opened` is only what that one call wrote down.
8. `try_again` (`Unavailable`), from every call here and from a battle: a newer server has moved the player to a step that this one does not know. It passes when the deploy is over. A battle stays open until then.

## One line for each feature

A locked feature is refused by the feature itself, with `IPlayerUnlocks unlocks`. `UnlockTests` calls each of these for real, locked and open. **A new value of `Feature` is red there, by its name, until somebody asks for it and it has a line in `UnlockWorld.Cases`.**

| Feature | Who asks | What a locked player hears |
|---|---|---|
| `DailyMissions` | Daily/, `ClaimMission` and `ClaimAllMissions`, first in the change. Not the login rewards and not `Open` | `progress_feature_locked`, as in every row without another word |
| `Awakening`, `Ascension` | Growth/, `Step.Needs`: the step and its preview | with the screen in the trailer. In the preview `Refused` |
| `EquipmentUpgrade` | Equipment/, `EquipmentReader.OrLockedAsync` for `Enhance`, `LimitBreakItem` and their previews. Not wearing, and not crafting, which has its chapters | with the screen in the trailer. In the preview `Refused` |
| `Shop` | Shops/, `Buy`. In `GetShop` each line has it as `Refused` | |
| `Friends` | Social/ asks `IStageWinners` for the stage of the row, for both sides, or that it was open once | `social_stage_not_won` |
| `Guilds` | Social/ asks for the rank of the row, or that it was open once. Only to come in | `social_rank_too_low` |
| `Coop`, `GiantBosses` | `StageEntry`: Rooms/ asks for each player when a room is made, joined, gets another raid, and at the start. A Giant Boss alone: the door of the battles, `GiantBosses` only, also when raids.json has a line for its room | in a room the host hears of a guest only `rooms_somebody_locked` |
| `Arena` | Arena/, the first `OpenArena` of a player. All other calls need that one | |
| `WeeklyRaid` | WeeklyRaid/, through the room, and its page | |

`SettleAsync` is called by Ranks/ after a new rank, and by Growth/ at the end of each step and before a unit is used up: that one can have reached its cap in a battle.

**What a player has is never taken by a lock.** It can happen that somebody has something and not its feature: the config asks for more than before, or the feature got its lock later.

| The player | What happens |
|---|---|
| had it open once | It stays open (`progress_features`), whatever the config asks for later. Also for friends and guilds |
| is in a guild | Stays, sees it and does everything in it, and can leave. Only coming in asks |
| has friends | If it was never written down as open: the list is closed and nobody sees them, but every friendship is there when it opens. Blocks too |
| sits in a room | A lost phone comes back, and leaving is always possible. No new fight begins, nobody pays, and the host is told that somebody has not unlocked it |
| is in a fight, alone, in a room or in the Arena | It goes on to its end and its reward. Only the beginning asks |
| has opened the Arena | Goes on with it: tries, defense, the reward of the season |
| has mail | The mailbox asks for nothing |
| has an awakened unit or an upgraded item | Keeps all of it, wears it, and every other step goes on |
| has finished a mission | It is counted while it is locked and can be claimed once it opens. The reward of a day or week waits as long as anybody's |
| has currency of an event | When its shop closes the rest comes as gold in the mail, as for everybody |

The first session needs no line anywhere: a level up is read from `box_history` (reason `GrowthService.LevelUpCall`: its value is saved, so it never changes) and a worn item from `equipment`.

The row of `Feature.Ascension` may have `closed` in the config, as at the launch, and no other: Social/ reads its own part of its row, so the validator refuses it there. It is then refused for everybody and is not in `ProgressInfo.Unlocks`, also for a player for whom it is written down as open. Social/ reads only the stage of friends and only the rank of guilds: `FriendTerms.Check` refuses a config in which one of these rows asks for anything else.

Tests of other features have no story. There `TestUnlocks` stands in for all of this and everything is open but what the test locks (`ProgressKnobs.Locked`).

`NeedAsync` is one statement, and a second one only when something is new. Without `SettleAsync` nothing is lost but the case that the unit is gone before the next battle or `Open`.

## When the others are on main

- **A battle that uses everything (T-067)**: this folder takes no energy. Which stages are `EnergyUse.Story` and free in the first days says `ProgressContents.Of(config).UseOf(stage) == StageUse.Story`, all others are `Battle`. The door has refused a closed stage and an event that is over before `IStageCost` is asked. `StageWins` already reports `StageWon` or `BossWon` to the missions, once for each battle: do not do it again. Goals are in its gifts.

## What the config says

`stages.json`: at each stage of the story its `story` (chapter, number, `hardOf`, after which stages it opens, goals), at each daily stage its `daily` with an element or none, and in `rules` the table of unlocks, the first session with the free summon, and the elements of each day. `units.json`: `starter`. `regions.json`: `ages`. `ProgressTerms.From` reads them, `ShippedStoryTests` changes each once to see that it counts, and plays the first session with /config as it is. A version from before has none of it, and then the story is closed.

- **Something is missing:** all of it is closed. Every call and every battle is refused with `progress_closed`, and the log has one error at the start that names what is missing. The numbers of the spec are not in the code.
- **Something is there and wrong:** the server does not start, also when something else is missing. If such a config goes live later, the story closes, the log has a critical line, and nothing that was saved is lost.
- **Never use an id again** for another stage, or within a stage for another goal. A stage that leaves the config stays won for whoever won it.
- A stage of the story or a daily one cannot be in an event or a raid.
- **The ages of the bands** (Privacy/) have to be there with the story, the validator holds that. Without them nobody can answer the age question, so no new player gets past the first step.

## What could go wrong

| Case | What happens |
|---|---|
| Two phones keep, draw or choose at one moment | The player's lock, and `Seen` is compared under it. The second gets `progress_changed` |
| The phone dies between draw and keep | The draw is in `progress`, the next look has it |
| A unit of the draw leaves the config | `Lost`. It cannot be kept, and the next draw uses up no redraw |
| Two servers with two configs, each without a unit of the other | Each draw keeps the number of its config (`config_versions.version`, ordered by when a config was first the newest). Only a server with a higher number can call a draw lost, and its own draw has that number then. So a config loses a draw once, however often a phone changes servers. An older server gives a draw that it knows and replaces none: `progress_changed`. The guard in the database holds the same |
| The box is full | The units wait in the mail |
| One battle is finished twice, or a stage is won again | A goal is a row with a key, so a second payment breaks the whole change |
| The config changes in a battle | The win counts by the config it began with, then today's unlocks are written down too |
| The stage was not open when it was won | Nothing is written down and the log has an error. The battle ends all the same, or the player could never begin another one |
