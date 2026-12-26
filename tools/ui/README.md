# Screen checks

Every screen of the game is measured by this script before a fresh judge scores it (design add-on 12, ruling R25).
Unity writes the captures. This folder only reads them.

```
tools/ui/run.sh check <screen folder>            the whole screen: 3 sizes, 5 states
tools/ui/run.sh check <screen folder>/tall-normal   one capture, while you build
tools/ui/run.sh judge <screen folder> <new folder outside the project>
tools/ui/run.sh --test
tools/ui/run.sh --fonts [how many] [seed]        1,000 honest and 1,000 faint texts in our two candidate fonts
```

It ends with 0 when all is well, 1 when it found faults, 2 when it could not start, for example because there is no screen in the folder. One capture takes about a fifth of a second, a whole screen one to two seconds.

**Where the captures live (ruling R31).** Not in the repo. The client workflow makes them, runs `check` on them and keeps them as build artifacts: `client/README.md`, "Pictures of every screen". In the repo are the brief, the score and at most three small pictures of an approved screen. `scripts/check.sh` runs only the tests of this folder.

**1,000 honest and 1,000 faint texts.** `--fonts` draws texts in Barlow Semi Condensed and Saira Condensed, in four weights, six sizes and many looks: outlines of 2 to 6 px around Chalk, Mist, Molten and Alarm, glow, shadow, over a painting and so on. None of them may be red. Then as many in random colors that nobody can read well, and each must be red. It ends with 1 if one is judged wrongly. Run it when you change `measure.py`, by hand: it takes one to two minutes and is not in `scripts/check.sh`. A second number after how many draws other ones: `--fonts 1000 7`. It fetches the two fonts once from the npm registry, one fixed version checked by its SHA-256, into the cache of this tool. They are under the SIL Open Font License 1.1 and never come into the repo.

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
  "sha256": {"picture.png": "0000000000000000000000000000000000000000000000000000000000000000", "bare.png": "0000000000000000000000000000000000000000000000000000000000000000"},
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
| `sha256` | The SHA-256 of the two picture files as they were written, 64 small letters and digits. So an old layout beside a new picture is red |
| `canvas` | Width and height |
| `safe` | The safe area. On tall at least 100 at the top and 60 at the bottom are not safe |
| `elements` | Everything that is drawn or can be pressed, in drawing order, the first one at the back |
| `id` | The path in the hierarchy, `Parent/Child`. Each only once: write `Row 1`, `Row 2`. The checks read from it who belongs to whom |
| `kind` | See below |
| `rect` | The box the layout gives it, scale included |
| `hit` | The area that takes a tap. Everything that can be pressed has one, disabled buttons too |
| `part` | Which part of the kit it is (design add-on 4.4), written like `main-button`. Leave it out for anything else |
| `color` | `#RRGGBB`. For text the full color without its alpha: how much is left is measured. `text` needs it, `box` and `mark` too unless they are `painted`: that color must be in the picture, see below. `art` and `scrim` may leave it out |
| `painted` | `true` for a `box` or `mark` that is a picture and has no single color, such as an icon or a painted plate. Then it has no `color`. Never for one flat color |
| `tokens` | The names of the tokens for color, size and font. A value without its name is a loose value, and red |
| `clip` | The mask around it (RectMask2D, the window of a ScrollRect). With several: what all of them leave free |
| `scroll` | `x`, `y` or `xy`: it can be scrolled that way, so being cut there is fine. Needs `clip` |
| `text` | Only text, needed: the words, without rich text tags |
| `size` | Only text, needed: the size as drawn, after auto-size and scale |
| `font` | Only text, needed: the family name |
| `lines` | Only text, needed: one box around the visible letters of each line, without the padding of the glyphs, the outline and the shadow. Not cut by a mask. The empty space a font leaves beside a 1 does not belong to it. It is compared with the picture, on all four sides |
| `cut` | Only text: `true` when words were shortened (TextMeshPro: `isTextTruncated`, or an ellipsis was put in) |

| Kind | For | Must be in the safe area | May overlap |
|---|---|---|---|
| `text` | Words and numbers | yes | Nothing, except the box it stands on |
| `box` | Anything with a place of its own: panel, button, card, icon, bar | yes | Its parents and children. It may lie wholly on a larger box, never on one of the same size that is not its parent |
| `mark` | A small thing on the edge of its parent: a badge, a count, a level plate | yes | Its parent, and the boxes in its parent. Never a text |
| `art` | Background, figure, fill of a bar, frame, glow, shadow, the plate of a bar that runs to the edge | no | Everything. A figure behind the buttons may have a `hit` |
| `scrim` | The dark layer behind a pop-up. It must cover the whole canvas. Nothing before it in the list can be pressed or must be read, so only its tokens are checked | no | Everything |

Shapes that show what is coming while a screen loads are `box`. At least one text, box or mark must be there, after the scrim if there is one.

A part that can be pressed must have a `hit`: `main-button` `second-button` `danger-button` `icon-button` `tab` `slider` `switch`, and every other name with "button" in it. A part is never `art`, except the plate or the fill of `top-bar` `bottom-bar` `progress-bar` `progress-ring`.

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
| `cut-off` | Words shortened, masked (also wholly, where no `scroll` brings them back), larger than their box or sticking out of their button | Spec 14.4 |
| `token` | A color, size or font without a token, with a wrong one, or letters or a box in another color than the file says, or a `painted` box that is one flat color | Design add-on 4.4 |

**A button over a list:** what scrolls (`scroll` with `y`) may go on under something that does not scroll and is drawn later, in the lowest fifth of its `clip`: Back and the main button of our menus. The screen must leave room after the last row, so that it can be pushed out from under them.

Contrast is what the picture shows. A hair-thin font at a small size never reaches its full color, so it can be red although its two colors are far enough apart. A text that sticks out of its button or lies on something is told once, its contrast is measured when that is repaired.

**The color of a box** is looked for in `bare.png`, where nothing else lies on the box: the ground at round corners or inside a border is fine, and so is a box that is half see-through over one flat ground. Name its full color then. A see-through box over a painting has no single color: `painted`. A box that lies wholly under other boxes or its own art is not looked at. A flat plate with a flat border names the color of the plate. So does a very gentle gradient of fewer than 6 steps, if it is told to be flat: name its middle color.

A button under a dark veil, or half see-through over a shade, no longer shows its color. When it is red for that and meant so, it needs an exception for `token`.

Two more have no exceptions: `format` (the files are not as described) and `picture` (nothing was drawn, the same picture for two states, the two pictures differ where no text is listed, or the letters are not where `lines` says or too small for `size`: a line with a capital or a digit is at least 0.55 x `size` high).

It cannot see: words painted into art, an icon or a flat plate listed as art, art that hides the top or the foot of only some letters of a line, whether the font in the picture is the one named, motion, taste.

Four ways to get a wrong color of a box past this check are left, so the judge looks at the pictures for them: a flat plate listed as `art` · art of the same size as the box, listed over it · an `art` over the whole screen that is not really drawn, because under it colors may be further off · a line 2 px wide in the named color, under a gradient in a wrong one.

## captures.json

```json
{
  "screen": "home",
  "tokens": "../tokens.json",
  "exceptions": [
    {"check": "tap", "id": "Party/Card */Equip *", "in": "small-*", "least": 100, "reason": "three buttons per card, tried on a phone in T-021"},
    {"check": "overlap", "id": "Toast*", "with": "*", "reason": "it goes away after two seconds"},
    {"check": "missing", "id": "*-locked", "reason": "Home is never locked"}
  ]
}
```

- `tokens`: a file in the W3C Design Tokens Format 2025.10, seen from this folder. Only `color`, `dimension` in px and `fontFamily` are read, `{other.token}` works. A token is named by its path, `color.night`.
- An exception names the check, the element, and a reason of at least three words. `*` stands for anything, but alone it is no name. When two elements are in a fault, `with` names the second one. `in` limits it to some captures. One that is no longer needed is red, so none is forgotten.
- For `tap` and `contrast`, `least` is the lowest value that is allowed. Letters that cannot be seen are never allowed. Two tap areas in one place need `with` instead.
- An allowed overlap says nothing about the children: name them too, `Toast*`.
- `missing` names one state, `*-locked`, or one capture, `tablet-locked`. `normal` is always needed.

## The judge's folder

`judge` first runs the check and stops at any fault. Then it writes the pictures in mixed order as `a.png`, `b.png` and so on, the clip as `clip-001.png` and so on, `brief.md`, and `table.md` with the table of design add-on 12.1. The limit for passing is not in it, so nobody scores towards it. The key is only printed. Keep it from the judge.
