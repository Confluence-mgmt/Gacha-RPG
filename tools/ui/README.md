# Screen checks

Every screen of the game is measured by this script before a fresh judge scores it (design add-on 12, ruling R25).
Unity writes the captures. This folder only reads them.

```
tools/ui/run.sh check <screen folder>            the whole screen: 3 sizes, 5 states
tools/ui/run.sh check <screen folder>/tall-normal   one capture, while you build
tools/ui/run.sh check --project                  every screen in the repo that has a captures.json. scripts/check.sh runs this
tools/ui/run.sh judge <screen folder> <new folder outside the project>
tools/ui/run.sh --test
```

It ends with 0 when all is well, 1 when it found faults, 2 when it could not start. One capture takes about a fifth of a second, a whole screen one to two seconds.

## The folder of a screen

```
home/
  captures.json        name, token file, exceptions
  brief.md             for the judge
  clip/001.png ...     pictures of the 3-second clip, in order. Only the judge gets them
  tall-normal/
    picture.png        the screen as the player sees it
    bare.png           the same moment, all letters invisible
    layout.json        what is where
  tall-loading/ ...
```

The other names are `small-`, `tall-` or `tablet-` and one of `normal`, `loading`, `empty`, `error`, `locked`.

- **Sizes.** small is 1080 x 1920, tall is 1080 x 2340. tablet: the canvas is 1080 to 1440 wide and width / height is 0.6 to 0.8. Its picture may have more pixels than the canvas, never fewer.
- **bare.png.** Set the alpha of every text to 0, change nothing else, draw the same frame again. The outline and the shadow of the letters go too. The two pictures together show what is letter and what is ground, so contrast is measured and not guessed.

## layout.json

One unit is one unit of the 1080 wide design canvas. A rectangle is `[x, y, width, height]`. x and y are its **top left** corner, y grows **downwards**. Unity counts from the bottom: `y = canvas height - yMax`.

```json
{
  "version": 1,
  "canvas": [1080, 2340],
  "safe": [0, 140, 1080, 2100],
  "elements": [
    {"id": "Back", "kind": "art", "rect": [0, 0, 1080, 2340]},
    {"id": "Play", "kind": "box", "part": "main-button", "rect": [340, 1990, 400, 160], "hit": [340, 1990, 400, 160],
     "color": "#F27A45", "tokens": {"color": "color.molten"}},
    {"id": "Play/Label", "kind": "text", "rect": [360, 2040, 360, 60], "text": "Play", "size": 46, "font": "Barlow Semi Condensed",
     "color": "#101B26", "lines": [[492, 2048, 96, 42]],
     "tokens": {"color": "color.night", "size": "size.button", "font": "font.text"}}
  ]
}
```

| Field | Meaning |
|---|---|
| `version` | 1 |
| `canvas` | Width and height |
| `safe` | The safe area. On tall at least 100 at the top and 60 at the bottom are not safe |
| `elements` | Everything that is drawn or can be pressed, in drawing order, the first one at the back |
| `id` | The path in the hierarchy, `Parent/Child`. Each only once: write `Row 1`, `Row 2`. The checks read from it who belongs to whom |
| `kind` | See below |
| `rect` | The box the layout gives it, scale included |
| `hit` | The area that takes a tap. Everything that can be pressed has one, disabled buttons too |
| `part` | Which part of the kit it is, see below. Leave it out for anything else |
| `color` | `#RRGGBB`. For text the full color without its alpha: how much is left is measured |
| `tokens` | The names of the tokens for color, size and font. A value without its name is a loose value, and red |
| `clip` | The mask around it (RectMask2D, the window of a ScrollRect). With several: what all of them leave free |
| `scroll` | `x`, `y` or `xy`: it can be scrolled that way, so being cut there is fine. Needs `clip` |
| `text` | Only text, needed: the words |
| `size` | Only text, needed: the size as drawn, after auto-size and scale |
| `font` | Only text, needed: the family name |
| `lines` | Only text, needed: one box around the visible letters of each line, without the padding of the glyphs. Not cut by a mask |
| `cut` | Only text: `true` when words were shortened (TextMeshPro: `isTextTruncated`, or an ellipsis was put in) |

| Kind | For | Must be in the safe area | May overlap |
|---|---|---|---|
| `text` | Words and numbers | yes | Nothing, except the box it stands on |
| `box` | Anything with a place of its own: panel, button, card, icon, bar | yes | Its parents and children. It may lie wholly on a larger box |
| `mark` | A small thing on the edge of its parent: a badge, a count, a level plate | yes | Its parent, and the boxes in its parent. Never a text |
| `art` | Background, figure, fill of a bar, frame, glow, shadow, the plate of a bar that runs to the edge | no | Everything. A figure behind the buttons may have a `hit` |
| `scrim` | The dark layer behind a pop-up, over the whole canvas. Nothing before it in the list can be pressed or must be read, so only its tokens are checked | no | Everything |

The parts (design add-on 4.4): `main-button` `second-button` `danger-button` `icon-button` `tab` must have a `hit`. The others: `panel` `pop-up` `bottom-bar` `top-bar` `unit-card-small` `unit-card-medium` `unit-card-battle` `item-card` `currency-chip` `progress-ring` `progress-bar` `star-row` `element-badge` `timer-flag` `banner-card` `list-row` `slider` `switch` `toast` `empty-state` `speech-box` `sticker` `number-roller`.

Tilted things get the upright rectangle around them.

## What is red

| Check | Red when | From |
|---|---|---|
| `missing` | One of the 15 captures is not there | Design add-on 12, spec 14.2 |
| `text-size` | Under 30 | Design add-on 4.3 |
| `contrast` | Under 4.5 to 1 at the weakest letter of a text, or letters that cannot be seen. An outline counts as the ground | WCAG 2.2, 1.4.3. Its easier limit for large text is not used |
| `tap` | Under 124 x 124, or two areas share a place | Design add-on 4.3, Apple's 44 points |
| `safe-area` | Something other than art leaves it | Design add-on 12 |
| `overlap` | Two things in one place, see the kinds | Design add-on 12 |
| `cut-off` | Words shortened, masked, larger than their box or sticking out of their button | Spec 14.4 |
| `token` | A color, size or font without a token, with a wrong one, or letters in another color than the file says | Design add-on 4.4 |

Contrast is what the picture shows. A hair-thin font at a small size never reaches its full color, so it can be red although its two colors are far enough apart. A text that sticks out of its button or lies on something is told once, its contrast is measured when that is repaired.

Two more have no exceptions: `format` (the files are not as described) and `picture` (nothing was drawn, the same picture for two states, or the two pictures differ where no text is listed).

It cannot see: words painted into art, an icon listed as art, whether the font in the picture is the one named, motion, taste.

## captures.json

```json
{
  "screen": "home",
  "tokens": "../tokens.json",
  "exceptions": [
    {"check": "tap", "id": "Party/Card */Equip *", "in": "small-*", "reason": "three buttons per card, tried on a phone in T-021"},
    {"check": "overlap", "id": "Toast", "with": "*", "reason": "it goes away after two seconds"},
    {"check": "missing", "id": "*-locked", "reason": "Home is never locked"}
  ]
}
```

- `tokens`: a file in the W3C Design Tokens Format 2025.10, seen from this folder. Only `color`, `dimension` in px and `fontFamily` are read, `{other.token}` works. A token is named by its path, `color.night`.
- An exception names the check, the element, and a reason of at least three words. `*` stands for anything, but alone it is no name. When two elements are in a fault, `with` names the second one. `in` limits it to some captures. One that is no longer needed is red, so none is forgotten.

## The judge's folder

`judge` first runs the check and stops at any fault. Then it writes the pictures in mixed order as `a.png`, `b.png` and so on, the clip as `clip-001.png` and so on, `brief.md`, and `table.md` with the table of design add-on 12.1. The limit for passing is not in it, so nobody scores towards it. The key is only printed. Keep it from the judge.
