# Three directions, two screens each

The founder picks one (QUESTIONS.md). Both screens have the same order, the same sizes and the same stand-in fighter in all three, so
that only the look differs. Pictures and clips of screens are not in the repo (ruling R31). Anybody can make them again:

```
node docs/style/draw/draw.mjs shots /tmp/three-looks          tall, small and tablet with layout.json for tools/ui, and six clips
node docs/style/draw/draw.mjs shots /tmp/three-looks a.home.clip   one of them
```

| | A Bell Foundry | B Sky Chart | C Island Festival |
|---|---|---|---|
| Made of | cast bronze with green age, night blue enamel, rivets, sparks | paper, ink that wavers, watercolor, hatching, compass rings | thick ink lines, dots of a print shop, bunting, enamel signs |
| Light | the glow of the furnace against night | a bright morning, no shine | noon, everything in full color |
| Letters | Grenze Gotisch, Barlow Semi Condensed | Almendra, Barlow Semi Condensed | Galindo, Saira Condensed |
| Main action | molten metal, the only orange on the screen | sealing-wax red | poster orange |
| Ready for a big attack | the edge of the card burns | red and gold rays of a compass | a paper star behind the card |
| A blow | a spark flower and a white-hot cut | an ink sun and a crescent | a comic star |
| Strong at | depth, metal and icons look expensive. Faces and skill colors stand out from the dark | its own look, nobody else in this kind of game has it. Calm to read for hours | loudest first impression, easiest for a small team to keep the same |
| Weak at | needs care that dark does not become dull | the quietest: big attacks have less room to get louder | busy when much happens, looks younger |

**The worker would pick A.** The bell, the metal and the glow tell the story of the game in one look, the fight stays readable because the
ground is dark and only what matters glows, and there is most room above it: a big attack can always be brighter. B is the second
choice, if the game should look like no other.

## Tapping, the same in all three

From design add-on 7.1. The numbers are tokens (`time.*`), Unity and the clips use the same curves
(`client/Assets/Game/StyleLab/Logic/Answer.cs`, `docs/style/draw/screen.html`).

- **Press:** 96% of the size and 18% darker, in 80 ms.
- **Release:** back in 120 ms, 3.5% over and then exact.
- **Ring:** one ring from the button outwards, 420 ms, in the color of the direction.
- **The Play bell:** hangs on its yoke, swings out within 900 ms, and a ring runs over the whole screen.
- **In battle:** an item is pressed, a ring shows whom it reaches, then a card: the field gets dark, the boss flashes and shudders, the
  numbers pop up. Items that wait fill up from below and show the seconds.

Each clip has 3 seconds and 30 pictures per second. Home: Play at 0.6 s, Raid at 2.0 s. Battle: an item at 0.4 s, a card at 1.2 s, the
blow at 1.75 s.

## In Unity

The scene `ArtLab` shows the same screens from the same files: `client/Assets/Game/StyleLab`. The menu button of Home and the pause
button of Battle open the choice: which look, which screen. Home is UI Toolkit, Battle is uGUI (C5).
