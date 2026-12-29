# The first session: from the first tap to Home

The server leads (`server/Game.Server/Progress/README.md`), this folder shows. `SessionPage` is one page with one view for each step, and nothing on it leads
away: no tab, no top bar, no Back. When the server says `Finished`, Home is there, and its one glowing button always says what is next. Before a fight
that is made for more than the team's level it leads to Auto equip first, once for the newest free item that would help (`BetterGear` in Equip, `SessionMemory`), and behind Finish lies the fight.

| Step of the server | What stands there | File | Goes on by |
|---|---|---|---|
| `AgeQuestion` | nothing: Boot has asked. Only if the server has no answer the question comes once more | `PassView` | itself |
| `OpeningFight` | the giant for 1.6 s, then the fight by itself. Who left it chooses: Fight, or Skip | `OpeningView`, `Opening`, `OpeningLessons`, `CoachScreen` | the last blow |
| `StoryScene` | the scene before stage 1-1, of `Story/`, with its Skip | `StoryView` | its end |
| `Starter` | one of three on the stone, element, role, one line; "for ever?" | `StarterView` | the choice, then 2.2 s of joy |
| `FreeSummon` | the portal, the chances, the real reveal, all eleven, Draw again, Keep | `FreeView` | Keep, asked once |
| `FirstStages` | a team made by itself, saved once; Battle | `TeamView` | the win of 1-1 |
| `Grow` | one level with the books, then one item that fits | `LevelView`, `WearView` | both |
| `LaterStages` | the same page as before 1-1, for 1-2 and 1-3 | `TeamView` | both wins |
| `Home` | nothing, it passes by itself | `PassView` | itself |

- **Home** asks `HomePage.Session` whether the session runs, and shows nothing until phone or server has said it. So a new player never sees Home for a moment.
- **Continue** on Home is the place `Continue` (`SessionPlaces`): the stage of `NextInfo`, whatever its kind. It is there for every player, for ever.
- **What the phone keeps** (`first-session/<player>.txt`, it goes with the account): the session is over, the first fight is over, which draw was seen. Losing it shows something once more, nothing else.
- **After a battle** the page asks the server how it stands before it shows anything: what the phone knew is from before the win.
- **A tap before the answer is there** is kept: the button says that it waits, and the fight begins with the answer.
- **An answer that gives nothing** says 0 crystals (`PassStep`, `DrawFree`). `SessionPage.Take` puts in what there is.
- **Nothing to grow with** (sold, used): the first battle is offered again, it always brings both items.
- **No energy** is a time to wait and never an offer.

## The first fight

`config/opening.json` has its numbers, `config/schemas/opening.schema.json` says what they mean. It is made like every fight, then the giant gets the health, the
blow and the Break bar of that file, and the gauges fill faster. Only the phone plays it: it gives nothing. Always the same dice, and between the lessons no control answers, so each lesson comes at the
same tick for everybody: Skill at 2 s, Arts when the gauge is full, Break when the five orbs are full and the giant is about to strike.

A lesson holds the clock (`Hold.Reading`), leaves one card bright and lets the player touch the real one. The sentence lies under the cards, never over the card, the giant or its
bars. Afterwards the fight is his. Who taps nothing for 8 s gets Auto, and after 45 s everybody does: so it ends after 78 to 100 s, however one plays, and nobody loses it
(`OpeningFightTests.NobodyLosesIt`, seven kinds of players). The heroes are not awakened there: so there is one Arts, and the two higher ones are still to come.

## Pictures

`Preview~/figures.py` enlarges our own battle stills. Tamsin (`u06`) has none: she stands there as her own shadow out of `art-src/outlines`, until she is painted. See the pages without Unity: run
`ScreenshotTests`, copy the pictures of `Menu/` and `Home/` and `SummonScreens/` beside those of a copy of the look, then `UiKit/Preview~/preview.mjs shots <folder>`.

## How long it takes

`RealFirstSessionTests.TheWholeWay` walks through all of it against the real server with `/config` as it is and writes the seconds of each step: 7.1 minutes, with 4 s before
each tap, 25 s for the choice, the free summon drawn twice and nothing skipped. The seconds of a person in it are a guess; five new people measure them.
