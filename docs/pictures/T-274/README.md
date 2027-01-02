# A win feels like a win (T-274)

Before: main `69823055`. After: this branch. **None of these pictures comes from Unity**, which runs on main only: pages are drawn by `UiKit/Preview~/preview.mjs`, films by `Results/Preview~/film.mjs`.

| | What was wrong | What it is now | Held by |
|---|---|---|---|
| [1](1-win.jpg), film [win](win.mp4) | The word 40 % wide on a grey band | 84 % wide, letter by letter, with body, rays and rings, 2.3 s | `MomentTests`, `FeedTests` |
| [1](1-win.jpg), film [drops](drops.mp4) | Small things at the top of an empty dark page | The largest size that fits, the place behind, a rare one before all with its name | `ChestTests`, `FilledPagesTests` |
| [2](2-wave.jpg), film [wave](wave.mp4) | Two small lines on a flat red bar | One line, 84 % wide, over a painted band, and it bursts into rays | `MomentTests` |
| [3](3-pages.jpg) | Result about 70 % flat and dark, drops 84 % | The hero half of the glass high on the place he won. Three sizes: 1080 x 2340, 1080 x 1920, 1440 x 1920 | `ResultPlaceTests`, `FilledPagesTests` |

The last three pages of picture 3 are the first win of 1-5: 1,000 gold from a chest and 1,500 for the first win, together the 2,500 of the page before. Without that row the two pages said two numbers
(`GoldOfAWinTests` asks the purse at the real server). "Last battle" waits for a cut-in (`MomentTests`). Both came after the judges had looked, as did the row "Goals".

## What only Unity can prove

How the two lights of the word, the rays and the breathing look on a phone, and that the larger pictures cost no frames.

## Two blind judges, pictures only (look/feel, before to after)

| | Judge 1 | Judge 2 |
|---|---|---|
| Win word | 5/5 to 7/6 | 4/5 to 6/7 |
| Result | 3/3 to 7/6 | 3/3 to 6/5 |
| Drops | 4/5 to 7/7 | 4/6 to 6/7 |
| Last battle | 3/3 to 6/5 | 3/4 to 6/6 |

What both still miss: the fight and its numbers already run under "Last battle", the boss has no entrance, the heroes do not cheer, the letters are plain yellow, and the foot of the result is tight.

`4-first-win.jpg`: the drops after the first win of 1-5 on a small phone, a tall one and a tablet. What came for the first win (1,500 gold and 3 Smith's Powder) and for the goals stands in two groups with their names. Drawn after the judges had looked.

`5-result.jpg`: the result as it is now, on a small phone, a tall one and a tablet. In picture 3 slivers of the coat and the fire still showed between the goals: now the hero ends behind one plate (`ResultPlaceTests.HeEndsBehindOnePlate`, for every painted hero). Drawn after the judges had looked.

`6-sky.jpg`: the large words in the sky, over every head (R120), on a small phone, a tall one and a tablet, "Victory" and then "Last battle" on each. Where the sky is low the letters are lower and stand further apart, and the two buttons at the top step back. Every hero, every giant and the people of every last battle: `SkyTests`.

`7-sold.jpg`: the gold of sold copies is named on the page of the drops too, with and without a reward for goals.
