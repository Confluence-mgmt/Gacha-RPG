# Stages, unlocks and the first session

| Class | What it does |
|---|---|
| `ProgressBook` with `StageBook`, `DailyStages`, `UnlockBook`, `FirstSession`, `FirstSummon` | the rules. No database, no clock |
| `ProgressTerms` | what /config has to say. `From` is the one place for T-055 |
| `ProgressContent`, `ProgressContents` | the rules with one config, proved to fit it. One for each config, because a battle keeps the one it began with |
| `ProgressStore` | all SQL. One statement reads everything, one writes what is new |
| `PlayerProgress` | read under the lock, ask the rules, save. `IPlayerUnlocks` is its face for other features |
| `StageEntry`, `StageEnergy`, `StageWins` | the seams of Battles/: the door, the price, the win |
| `StageWinners` | who has won a stage, for friends |
| `ProgressService` | the calls of the app |

## For the app

1. `Open` once after `Login` and the login reward. Usually that is one look. It writes only when something has opened, and says what. A repeat after a lost answer can come without that message.
2. `GetProgress` for every screen that is opened again, such as after a battle: the map, the daily stages, the unlocks and the one next goal.
3. Each step of the first session sends `FirstSessionInfo.Seen` back. It stands for all that the screen showed: the step, the starters, the draw, the redraws and the chances. A refused step brings the screen as it is now in `ProgressRefused.Of(exception)`. `progress_changed`: draw it and let the player tap again, never tap for them.
4. A draw is saved before the answer goes out. After a restart `FreeSummonInfo` has it with its number. Show it as new only when this number has not been shown on this phone.
5. A stage that cannot be played now is not in the answer. An event stage that is not out, a raid and a stage that is for nothing are refused with `not_found`, like one that does not exist.

## One line for each feature

A locked feature is refused by the feature itself. These lines are not there yet, each belongs to the owner of the folder. All take `IPlayerUnlocks unlocks`.

| Where | Line |
|---|---|
| Daily/, `ClaimMission` and `ClaimAllMissions` | `await unlocks.NeedAsync(change, Feature.DailyMissions);` first in the change. Not for `Login` rewards |
| Growth/, `StepAsync` when the call is `Growth.Awaken` / `Growth.Ascend` | `NeedAsync(change, Feature.Awakening)` / `Feature.Ascension`. In the preview `WhyClosedAsync` |
| Growth/, end of `StepAsync` | `await unlocks.SettleAsync(change);` so that a unit that is awakened or at its cap opens things before it is gone |
| Whoever calls `IPlayerEnergy.RankUpAsync` | `await unlocks.SettleAsync(change);` after it |
| Equipment/ (T-045), upgrade | `Feature.EquipmentUpgrade` |
| Shops/ (T-060), every purchase and trade | `Feature.Shop` |
| Social/, friends | asks `IStageWinners` for its own stage, for both sides. That stage has to be the one of `Feature.Friends` in the config, or the unlocks show another one than the feature uses |
| Guilds | `Feature.Guilds` |
| Rooms, making and joining one | `Feature.Coop`, then `IStageGate` for the stage, for each player |
| Arena, raid | `Feature.Arena`, `Feature.WeeklyRaid` |

Giant Bosses are refused here, at the door: a stage with a boss that is in no other list. The first session needs no line anywhere: a level up is read from `box_history` (reason `Growth.LevelUp`: do not rename it) and a worn item from `equipment`.

`NeedAsync` is one statement, and a second one only when something is new. Without `SettleAsync` nothing is lost but the case that the unit is gone before the next battle or `Open`.

## When the others are on main

- **Equipment (`IChaptersWon`)**: the last chapter whose Normal stages are all won, from `progress_stages`. Beware: a new Normal stage in an old chapter would make it fall. Write such a chapter down before that is allowed.
- **Events (T-060)**: `StageEntry` asks `IStageRelease` of Drops/ for every stage, as the page of the odds does. Until T-060 registers its own, no event stage has an answer, so nobody enters one. That interface knows no end. So in the same change `EventEarnings.BeginAsync(change, token, stage.Id)` has to go into `StageEnergy.TakeAsync` after the energy (it refuses an event that is over), and `WonAsync(change, won.Token)` into an `IWinReport` of its own. Else an event would stay open for ever.
- **Privacy (T-062)**: register an `IAgeAnswer`. Until then the step of the age question is passed without an answer, and the log warns at the start. The export and the deletion need `progress`, `progress_stages`, `progress_goals` and `progress_features`, each by `player_id`. Their triggers stop changes, not deletes.

## Until the config has it (T-055)

Missing: for each stage of the story its chapter, `hardOf`, after which stages it opens and its goals (what is counted, how much at most, the reward); the table of unlocks; units with `starter`; the stages of the two steps of the first session; the banner of the free summon without `hardAt`, and its redraws; the daily stages with their elements and the elements of each day.

- **Something is missing:** all of it is closed. Every call and every battle is refused with `progress_closed`, and the log has one error at the start that names what is missing. The numbers of the spec are not in the code.
- **Something is there and wrong:** the server does not start, also when something else is missing. If such a config goes live later, the story closes, the log has a critical line, and nothing that was saved is lost.
- **Never use an id again** for another stage, or within a stage for another goal. A stage that leaves the config stays won for whoever won it.
- A stage of the story or a daily one cannot be in an event or a raid.

## What could go wrong

| Case | What happens |
|---|---|
| Two phones keep, draw or choose at one moment | The player's lock, and `Seen` is compared under it. The second gets `progress_changed` |
| The phone dies between draw and keep | The draw is in `progress`, the next look has it |
| A unit of the draw leaves the config | `Lost`. It cannot be kept, and the next draw takes its number, so no redraw is lost |
| The box is full | The units wait in the mail |
| One battle is finished twice, or a stage is won again | A goal is a row with a key, so a second payment breaks the whole change |
| The config changes in a battle | The win counts by the config it began with, then today's unlocks are written down too |
| The stage was not open when it was won | Nothing is written down and the log has an error. The battle ends all the same, or the player could never begin another one |
| A battle has no payment of energy | It came from before this server took any. Nothing comes back, and it can be ended |
