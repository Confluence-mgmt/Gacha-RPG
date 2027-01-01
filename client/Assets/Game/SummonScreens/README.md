# Summon: banners, chances, price, the portal

How a screen is made and tested: `Menu/README.md`. Places and times: `docs/REFERENCE_TOUR.md`, "Summon". The reveal: `docs/DESIGN_ADDON.md`, 8.

## Who decides what

- The server decides every pull, price, chance and counter. The app never works out a chance: each percentage on the screen is the text
  that came with `GetBanner` (`SummonScreenTests.Chances` compares all of them both ways).
- **Lost answer**: `PullMemory` writes a pull to a file of the phone before it is sent, and throws it away when the player has seen what
  came. `PullsBefore` looks into it whenever the list or a banner opens. It sends the very same request again only when the count of the
  server says that something was pulled since. So the player sees the same pull, or, if it never happened, nothing. It never begins one.
  After six days it is forgotten, one day before the server forgets its answer. Only a no of the server about this very pull removes the
  file before (`PullsBefore.Final`). A clock that moved, a switch or a broken server prove nothing. A portal from before opens only when
  nothing is in front, and only on the page that asked. A page may look twice at the same time, as after the way back: right before it
  opens `PullsBefore` asks the memory whether the player has seen that one meanwhile (`BannerViewTests.ShownOnce`).
- **What the box says is what is bought**: price, version and count go from the question to the server as the player saw them, even when
  the page learns of others meanwhile. The server refuses if they are no longer right.
- **Bought crystals**: `GetPrivacy` says whether they may buy a pull. If not, a pull that needs them is dull and says why. Free crystals
  always work. The server asks the same once more (`NeedPullAsync`).

- **One hero on the banner** (ruling R83): the server marks his line with `TierChance.OfBanner`. He has 5 stars like others, but the count, the sure
  one and the first sentence are about him by name, and the line of the others reads "Other 5-star heroes". The page of chances says when he
  comes to the standard banner, which players know as "Always here", and that he is not stronger (`RatesPageTests`).
  A promise from an older banner ("the next one is the featured one") says nothing here, so its sentence is left out (`ChancesTests`).

## The portal

`Reveal` is the whole order without a picture: it waits, opens 0.4 s, rings and color 1.2 s, landing 1 s, whole picture of a new one 1.5 s.
Of many, each runs by in 0.35 s, one of 5 stars or more stops the run and the portal opens for it alone, the best comes last. A tap goes on,
Skip stops only at a new 5-star and at every Ascended. `RevealPopUp` moves the same parts all the time, so nothing is built while it is open.
A sentence for a unit: `summon.line.[unit]` in `strings/text/summon.en.json`; without one there is none.

- **Under the finger**: the crystal is pulled down 400 units, the ring makes a third of a turn, its eight jewels light up one by one. Let go
  before, and it turns back. A tap, or the button, does the same by itself in 0.35 s.
- **Told without color**: three, four or five rings of light. An Ascended one has five, and the portal tears the air open to both sides.
- **Eyes**: one burst of 0.16 s in the middle of the ring, the rings are thin lines, and the shine leaves the dark arms of the light dark
  (rulings R85, R87). With "Less shaking" (`RevealPopUp.Still`) nothing turns.
  With "Fewer flashes" (`RevealPopUp.Calm`) nothing bursts: a soft light comes and goes in 0.4 s.
- **Sound**: `Blows/portal`, .42 s of deep grinding, then air and light as the rings begin; no note and no bell. No louder
  than a Break. Later portals of the same pull, and one he skips to, have `PortalShort`, the later ones at about half.
  `PortalSound` plays both, as loud as effects are set. `SummonFeature` tells `RevealPopUp` once, at the start of the app: a test that
  puts something else there puts back what it found, or the scene tests after it have a silent portal (`WhatUnityToldThePortalStays`).

## A unit on the stage

As soon as a unit has art, `FigureOnStage` plays its own actions `skill`, `arts`, `true_arts`, `super_arts`. Until then a plain figure
makes a stand-in move in the measured time. Nothing has to be switched. Pictures of this folder: the arrows are drawn by `Preview~/pictures.mjs`,
all others are put together by `Preview~/portal.py` from our own painted sheets (ring and light from `signs_4`, crystal from `emblem_shard`, sky from
`field_a_far2`, field from the look). A better one with the same name in `Resources/Looks/Plain/Pictures` takes its place.

## Beside the recording

The recording is not in the repo, and neither is a frame of it. Seconds are those of the full tour. The preview is made without Unity:
run the tests (`--filter FullyQualifiedName~SummonScreens`), copy the pictures of this folder beside those of a copy of the look, then
`preview.mjs shots [folder outside the repo]` (`UiKit/Preview~`).

| Capture | Second | The same | Not the same, and why |
|---|---|---|---|
| `Summon` | 395 | first banner 966 x 440, the next 1016 x 255, one every 325, ends at the right corner, over the first picture and on the edge of the others (an exception for `overlap` in `SummonSceneTests`), no Back | no flag for trying a unit out and no tickets: we have neither. An end is told as the time that is left |
| `Banner` | 396.5 | stage from edge to edge, 383 to 1137, words about what is sure at its foot, arrows that blink, dots, room and crystals, counter, bought and free, both pulls, end and Details | no try-out, no pull for bought crystals only: their places are free. The counter says how near the sure one is, or the free choice; there is no exchange. `Counter` and `Details` are larger on purpose (240 x 124 and 200 x 124, there 170 x 95 and 135 x 67): each has to be hit with a finger and holds a word beside its sign |
| `Banner-draws`, `-moves`, `-arts` | 402 to 415 | name and kind at the top left, small figure on a floor that goes back, note at the foot, moves one after the other for as long as there, page stays until the player turns it | a plain figure until there is art. No name of the move: there are none in `strings/` yet, `skill.[id]` in the names shows one |
| `Banner-slides` | 401 | a page goes out sideways, the next one comes after it | in the time of the look, 0.25 s, there about 0.3 |
| `Banner-values` | 434 | element and stars on top, name under them, values left, figure right | what the moves do is not there: no such texts yet |
| `Chances`, `Pulls` | not opened there | - | specification, 9.4 |
| `Ask`, `Choice` | not opened there | - | specification, 9.3 and 9.4 |
| `Portal`, `-pulled`, `-opens`, `-3-rings`, `-runs`, `-Ascended`, `-steps-out`, `-lands`, `-art`, `-all` | not shown there | - | add-on 8: ours alone |

Measured there: the poster turns after 4.4 s, the arrows change every 0.6 s, Skill 2.7 s, then the three others 2.0, 2.3 and 4.9 s.
The portal has the only sound of these pages (above). The music is `summon`.

`ScreenshotTests.Places` holds the places on three kinds of glass without Unity. The pictures `summon`, `banner`, `chances`,
`summon-price` and `portal` come from Unity after each merge.
