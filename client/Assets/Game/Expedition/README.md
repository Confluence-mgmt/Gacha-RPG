# Expedition

The round button on Home (`Expedition`, its place is in `HomePage`), the map behind it, the page on which the player chooses who goes, and the chest. The rules are on the server: `server/Game.Server/Expedition/README.md`.

| Class | What it does |
|---|---|
| `ExpeditionWatch` | what the server said last, for the button and its sign. It asks when the menus come up and every ten minutes, and knows by itself when a chest is due |
| `ExpeditionPage` | the map: three islands, the heroes on their way, a plate for each |
| `SendPage` | who goes. The strongest free heroes are chosen already, so it takes two taps |
| `ChestPopUp` | the chest. The player has everything before it falls; a tap ends the show; the counters run up when he takes it |

- **Time** is always `Desk.Now`, the clock of the server. Nothing here may ask the phone: a test reads the files for it.
- **Measures.** The map is not in the recording, so the places are ours: three rows between the title and Back, an island 560 wide on one side and a plate of 500 x 372 on the other, in turns. On a low glass
  the rows come closer and the islands get smaller. The heroes are the paintings of Home, small. The pixel figures of the fights may
  never be smaller than there (ruling R75), and two rounds of judges saw them as pasted on the painted islands, which they hid.
- **Pictures** are all borrowed: the islands and clouds of the world map, the paintings and the ground of Home, the chest and the light of the summoning. Another one with the same name takes its place without a change here.
- **Less movement** (`Still`): nobody walks, nothing glows or turns, and the chest is open at once.
- **The light of the chest** comes up once and stays, so it is no flash (ruling R85).
- T-223 builds chests for the results. When it is on main, its falling chest can take the place of the one in `ChestPopUp.Moving`.
- **A new place**: a row in `config/expedition.json`, its name in `strings/names/expedition.en.json`, its island in `ExpeditionPlaces`. The map has room for three.
