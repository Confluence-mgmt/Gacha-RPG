# Summon: banners, chances, price, the bell

How a screen is made and tested: `Menu/README.md`. Places and times: `docs/REFERENCE_TOUR.md`, "Summon". The reveal: `docs/DESIGN_ADDON.md`, 8.

## Who decides what

- The server decides every pull, price, chance and counter. The app never works out a chance: each percentage on the screen is the text
  that came with `GetBanner` (`SummonScreenTests.Chances` compares all of them both ways).
- **Lost answer**: `PullMemory` writes a pull to a file of the phone before it is sent, and throws it away when the player has seen what
  came. `PullsBefore` looks into it whenever the list or a banner opens. It sends the very same request again only when the count of the
  server says that something was pulled since. So the player sees the same pull, or, if it never happened, nothing. It never begins one.
  After six days it is forgotten, one day before the server forgets its answer.
- **Bought crystals**: `GetPrivacy` says whether they may buy a pull. If not, a pull that needs them is dull and says why. Free crystals
  always work. The server asks the same once more (`NeedPullAsync`).

## The bell

`Reveal` is the whole order without a picture: rope, strike 0.4 s, rings and color 1.2 s, landing 1 s, whole picture of a new one 1.5 s.
Of many, each runs by in 0.35 s, one of 5 stars or more stops the run and gets a strike of its own, the best comes last. A tap goes on,
Skip stops only at a new 5-star and at every Ascended. `RevealPopUp` moves the same parts all the time, so nothing is built while it rings.
A sentence for a unit: `summon.line.[unit]` in `strings/text/summon.en.json`; without one there is none.

## A unit on the stage

As soon as a unit has art, `FigureOnStage` plays its own actions `skill`, `arts`, `true_arts`, `super_arts`. Until then a plain figure
makes a stand-in move in the measured time. Nothing has to be switched. Pictures of this folder: `Preview~/pictures.mjs`, drawn by us; a
better one with the same name in `Resources/Looks/Plain/Pictures` takes its place.

## Beside the recording

The recording is not in the repo, and neither is a frame of it. Seconds are those of the full tour. The preview is made without Unity:
run the tests (`--filter FullyQualifiedName~SummonScreens`), copy the pictures of this folder beside those of a copy of the look, then
`preview.mjs shots [folder outside the repo]` (`UiKit/Preview~`).

@@TABLE@@
`ScreenshotTests.Places` holds the places on three kinds of glass without Unity. The pictures `summon`, `banner`, `chances`,
`summon-price` and `bell` come from Unity after each merge.
