# Home, gifts, items, missions

How a screen is made and tested: `Menu/README.md`. Places and times: `docs/REFERENCE_TOUR.md`.

## Beside the recording

The recording is not in the repo, and neither is a frame of it. Seconds are those of the full tour. The preview is made without Unity:
run the tests (`--filter FullyQualifiedName~Home`), then `node client/Assets/Game/UiKit/Preview~/preview.mjs shots [folder outside the repo]`.

| Capture | Second | The same | Not the same, and why |
|---|---|---|---|
| `Home` | 0.5, 290 | every button of the table within 8, size of the round ones, dots under the offer, marks, another picture on the tab of Home | News, Raid, Town and so on only when their feature is there. The five buttons at the foot lie on one plate, `home_console` (T-216). The round button Starter shows the missions that are there once for each account, until the last is claimed. No name on the plate: the server has none |
| `Home-login` | none | - | ours: the login reward of the day comes up by itself, once a day, never in the first session (`LoginPopUp`). A day counts only when it was claimed |
| `Home-values` | 1.3 | band from the left edge, name, stars, luck, level, three values | it hangs at the lower buttons, so on a taller phone it is lower down |
| `Gifts` | 17.5 | box under the top bar, rows with a button each, pages, page and count in one line, Close, Claim all | no second tab for what was claimed: the server keeps no such list |
| `Items`, `Items-ask` | 25.8 | four tabs, step of the rows, picture, text beside it, count, Use, no tab at the foot shines | our kinds of things. Use is there for the energy refill, the one thing that is used here, and it asks first. On another tab the old rows go at once |
| `Missions` | 44.3 | button for what was claimed, banner, green rows with a button and the count below it | Claim all where every page has its main button. The banner says when the next day begins. The rows end over Back and Claim all, wherever the list is pushed |
| `Waiting`, `Rewards` | 45 to 52 | dark sheet after half a second, rewards fly to the top bar and the counters run | - |
| Page to page | 385.6, 23.8, 53 | the plate stands and only the content slides; from Home it is there at once, to Home it goes last | it has the new words at once. There it is empty for 0.4 s, until the page has loaded. The tab one is on shines, there none does |

Measured there: the figure changes after 5.5 s and takes .65 s for it, slow, fast, slow (6.9 to 12.6); the offer after 4.5 s, the band with the values stays 2.5 s.

The figure stands on a lit stone (`home_ground`, painted from the floor in `home_heroes`) between the round buttons. `HomePage.Filled` is the part of its
rectangle that a painting may fill: `HeroRoomTests` holds every hero to it, and `ScreenshotTests` every button, so nothing covers a head, a boot or a weapon.
Tamsin (u06) has only a shadow of another shape: `HeroArt.Stand` gives it its own frame with the feet on the same line.

The login reward (`LoginPopUp`) comes up once a day. The day is remembered in the folder `home` on the phone (`LoginNotes`), so "Later" also counts after a new start.

The first game puts "Continue" on this page for everyone, so there is one layout and not a second one without it.

`Turning` is where figure and offer are between two of them, as a number without a step: a swipe during a change goes on from there. The offers lie on each
other like cards: the upper one slides out over the edge of the glass, because nothing but a list can be cut off at a window. The figure breathes. A player
who wants less movement (`HomePage.Still`) sees no breath.

`ScreenshotTests.Home` holds the places on three kinds of glass without Unity, `HomeSceneTests` the same in Unity. The four pictures
`home`, `gifts`, `items` and `missions` come from Unity after each merge: `client/README.md`, "Pictures of every screen".

## What lives, and what it costs (T-247)

Behind the hero, and so never over a face or a word: a soft light and two layers of sparks (`Paint~/air.py` makes them by code). The far layer goes a third of the way of the near one.
Breath 3.8 s, button 2.2, light 7.1, sparks 8.9 and 11.3: none fits into another. Nothing grows brighter or darker, so nothing can flash (R85). All of it takes a step each
50 ms (`HomePage.Beat`): in two of three pictures the page makes not one byte, and no part is ever built anew (`HomeLifeTests`). In the third it makes a few small elements, because
`MenuPage.Change` takes a new one; that part belongs to Menu and UiKit. Less movement: all of it stands.

`Continue` has the line that FirstSession gives it, and the number of the stage before its word when that line names the next stage of the story. `Raid` says when the next boss comes, or the
rank that is missing. It asks the server once each time Home comes up, and again when the boss goes while Home stands open (at most once a minute); without an answer it says only its name. A `Line` that the place itself brings wins.

`HomeDay` (tests) is an ordinary day: news, an event that runs, a raid. The pictures are made with it: `Preview~/home-*.jpg`, with Pass and Expedition in their places, which other tickets bring.

## Words

What a gift is for, a mission asks for or a thing does is looked up by its id, then by the beginning of its id, then there is a plain
sentence. So new content shows something at once, and a better sentence is one line in `strings/text/home.en.json`.
