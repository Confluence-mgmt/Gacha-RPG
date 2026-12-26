# Home, gifts, items, missions

How a screen is made and tested: `Menu/README.md`. Places and times: `docs/REFERENCE_TOUR.md`.

## Beside the recording

The recording is not in the repo, and neither is a frame of it. Seconds are those of the full tour. The preview is made without Unity:
run the tests (`--filter FullyQualifiedName~Home`), then `node client/Assets/Game/UiKit/Preview~/preview.mjs shots [folder outside the repo]`.

| Capture | Second | The same | Not the same, and why |
|---|---|---|---|
| `Home` | 0.5, 290 | every button of the table within 8, size of the round ones, dots under the offer, marks, another picture on the tab of Home | News, Raid, Town and so on only when their feature is there. Plain figure until there is art. No name on the plate: the server has none |
| `Home-values` | 1.3 | band from the left edge, name, stars, luck, level, three values | it hangs at the lower buttons, so on a taller phone it is lower down |
| `Gifts` | 17.5 | box under the top bar, rows with a button each, pages, page and count in one line, Close, Claim all | no second tab for what was claimed: the server keeps no such list |
| `Items`, `Items-ask` | 25.8 | four tabs, step of the rows, picture, text beside it, count, Use, no tab at the foot shines | our kinds of things. Use is there for the energy refill, the one thing that is used here, and it asks first. On another tab the old rows go at once |
| `Missions` | 44.3 | button for what was claimed, banner, green rows with a button and the count below it | Claim all where every page has its main button. The banner says when the next day begins |
| `Waiting`, `Rewards` | 45 to 52 | dark sheet after half a second, rewards fly to the top bar and the counters run | - |
| Page to page | 385.6, 23.8, 53 | the plate stands and only the content slides; from Home it is there at once, to Home it goes last | it has the new words at once. There it is empty for 0.4 s, until the page has loaded. The tab one is on shines, there none does |

Measured there: the figure changes after 5.5 s, the offer after 4.5 s, the band with the values stays 2.5 s.

`ScreenshotTests.Home` holds the places on three kinds of glass without Unity, `HomeSceneTests` the same in Unity. The four pictures
`home`, `gifts`, `items` and `missions` come from Unity after each merge: `client/README.md`, "Pictures of every screen".

## Words

What a gift is for, a mission asks for or a thing does is looked up by its id, then by the beginning of its id, then there is a plain
sentence. So new content shows something at once, and a better sentence is one line in `strings/text/home.en.json`.
