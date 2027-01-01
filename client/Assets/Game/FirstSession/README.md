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
| `Finished` | once: what Auto does | `AutoView` | its button |

- **Home** asks `HomePage.Session` whether the session runs, and shows nothing until phone or server has said it. So a new player never sees Home for a moment.
- **Continue** on Home is the place `Continue` (`SessionPlaces`): the stage of `NextInfo`, whatever its kind. It is there for every player, for ever.
- **What the phone keeps** (`first-session/<player>.txt`, it goes with the account): the session is over, the first fight is over, which draw was seen. Losing it shows something once more, nothing else.
- **After a battle** the page asks the server how it stands before it shows anything: what the phone knew is from before the win.
- **A tap before the answer is there** is kept: the button says that it waits, and the fight begins with the answer.
- **An answer that gives nothing** says 0 crystals (`PassStep`, `DrawFree`). `SessionPage.Take` puts in what there is.
- **Nothing to grow with** (sold, used): the first battle is offered again, it always brings both items.
- **No energy** is a time to wait and never an offer.

## Nobody gets stuck (T-255)

- **Every state leads on by itself.** `NoDeadEndTests` (client/Dotnet/Tests) walks a player who taps only what he sees from the first page to Home, and lets each kind of trouble happen at every single
  tap. `DeadEndDays` (client/Dotnet/RealServer) does it against the real server with Gifts in the middle and the app closed after it. A new page or step needs nothing but to be on that way.
- **A sign that waits goes away when nothing is on its way any more.** What a view shows while it has sent or asked something ends in every case: an answer, a no, no answer that he closed, an answer
  nobody can read. A page that draws itself right after sending does so before the answer: `PaperMenu.Late` shows that.
- **No lesson needs a way of the finger.** The second touch of the bright card counts, whatever it was: a mouse pulls too short or too slowly (WCAG 2.2, 2.5.1). And a lesson that cannot be done now lets
  go of the fight.
- **The way out** (`WayOut`) is the small button in the lower right corner, in front of everything in the menus: Try again (the Home scene anew), Start page (the Boot scene, with a new connection), and
  before the first hero on to him. It changes nothing on the server. On pages of others it comes only when nothing has answered for 5 s. In a fight the same is Menu, then Leave.

## The first fight

`config/opening.json` has its numbers, `config/schemas/opening.schema.json` says what they mean. It is made like every fight, then the giant gets the health, the
blow and the Break bar of that file, and the gauges fill faster. Only the phone plays it: it gives nothing. Always the same dice, and between the lessons no control answers, so each lesson comes at the
same tick for everybody: Skill at 2 s, Arts when the gauge is full, Break when the five orbs are full and the giant is about to strike.

A lesson holds the clock (`Hold.Reading`), leaves one card bright and lets the player touch the real one. The sentence lies under the cards, never over the card, the giant or its
bars. **It waits with a clean field** (T-266): first no tick comes any more while the display runs on (`FightClock.RunsOut`) and all that flies ends (`Fight.HasFlying`), and only then the time stands
(`CleanLessonTests`). Afterwards the fight is his. Who taps nothing for 8 s gets Auto, and after 16 s everybody does: so the giant falls about 20 s after the lessons, and nobody loses it
(`OpeningFightTests.NobodyLosesIt`, seven kinds of players). The heroes are not awakened there: so there is one Arts, and the two higher ones are still to come.

## The three battles after it (T-266)

They are led by hand: `TeamView` starts them without Auto, and `AutoView` explains it after the third one. Whoever does nothing would lose them, so `FirstFightHints` lights a card that can do something
after 4 s, and turns Auto on after 15 s, also for whoever taps now and then and lets 11 s go by in all, each wait counted from its fourth second on (`FirstFightsTests.ByHandNobodyIsLost`). An empty place for an item says what belongs there (`Overlay.EmptyPlace`).

**A team stands there painted**, all on one line and true to each other: `Stand` knows the size of each head. A new hero needs a line there (`TeamStageTests`). Halden's own picture is an arch, so he has
`whole_u14`, cut out of his key picture by `Preview~/whole.py`.

## Pictures

Unity makes a picture of each page for every change: `first-*` in `client/ci/screens.txt`.

`Preview~/figures.py` enlarged our own battle stills for these pages; since T-266 everybody stands here painted. Tamsin (`u06`) has none: she stands there as her own shadow out of `art-src/outlines`, until she is painted. See the pages without Unity: run
`ScreenshotTests`, copy the pictures of `Menu/` and `Home/` and `SummonScreens/` beside those of a copy of the look, then `UiKit/Preview~/preview.mjs shots <folder>`.

## How long it takes

`RealFirstSessionTests.TheWholeWay` walks through all of it against the real server with `/config` as it is and writes the seconds of each step: 7.1 minutes, with 4 s before
each tap, 25 s for the choice, the free summon drawn twice and nothing skipped. The seconds of a person in it are a guess; five new people measure them.
