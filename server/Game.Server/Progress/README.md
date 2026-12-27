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
6. A stage that cannot be played now is not in the answer. An event stage that is not out, a raid and a stage that is for nothing are refused with `not_found`, like one that does not exist. One whose event is over: `events_over`.
7. **"Newly opened":** remember for each player what was announced, and compare it with `Unlocks[].Open` after every answer. Most things open at the end of a battle or in another feature, whose answers do not say so. `ProgressReply.Opened` is only what that one call wrote down.
8. `try_again` (`Unavailable`), from every call here and from a battle: a newer server has moved the player to a step that this one does not know. It passes when the deploy is over. A battle stays open until then.

## One line for each feature

A locked feature is refused by the feature itself. These lines are not there yet, each belongs to the owner of the folder. All take `IPlayerUnlocks unlocks`.

| Where | Line |
|---|---|
| Daily/, `ClaimMission` and `ClaimAllMissions` | `await unlocks.NeedAsync(change, Feature.DailyMissions);` first in the change. Not for `Login` rewards |
| Growth/, `StepAsync` when the call is `Growth.Awaken` / `Growth.Ascend` | `NeedAsync(change, Feature.Awakening)` / `Feature.Ascension`. In the preview `WhyClosedAsync` |
| Growth/, end of `StepAsync` | `await unlocks.SettleAsync(change);` so that a unit that is awakened or at its cap opens things before it is gone |
| Whoever calls `IPlayerEnergy.RankUpAsync` | `await unlocks.SettleAsync(change);` after it |
| Equipment/, upgrade | `Feature.EquipmentUpgrade` |
| Shops/ (T-060), every purchase and trade | `Feature.Shop` |
| Social/, friends | asks `IStageWinners` for its own stage, for both sides. That stage has to be the one of `Feature.Friends` in the config, or the unlocks show another one than the feature uses |
| Guilds | `Feature.Guilds` |
| Rooms, making and joining one | `Feature.Coop`, then `IStageGate` for the stage, for each player |
| Arena, raid | `Feature.Arena`, `Feature.WeeklyRaid` |

Giant Bosses are refused here, at the door: a stage with a boss that is in no other list. The first session needs no line anywhere: a level up is read from `box_history` (reason `GrowthService.LevelUpCall`: its value is saved, so it never changes) and a worn item from `equipment`.

The row of `Feature.Ascension` may have `closed` in the config, as at the launch, and no other: Arena/ and Social/ read their own part of their row, so the validator refuses it there. It is then refused for everybody and is not in `ProgressInfo.Unlocks`, also for a player for whom it is written down as open. Growth/ refuses the step by itself with `growth_last_tier`, because no unit of the launch goes further than Awakened.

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
