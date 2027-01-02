# T-282: surfaces that shine, two strengths to choose from

Left today, in the middle "bold", right "bolder". The same page in the same state, drawn by the browser preview of the kit from the real parts (not by Unity).

| Picture | Page |
|---|---|
| `stage-list.jpg` | Stages of a chapter: one new, one complete |
| `arena-ranking.jpg` | Ranking of the arena |
| `hero-page.jpg`, `hero-page-water.jpg` | A hero of fire, and one of water for the light of the element |

Both have: plates in the color of the page, outlined titles and buttons, colored marks behind labels, leaning numbers, tags over the edge, a shield from the fourth place on, the light of the element behind the hero.

| | Bold | Bolder |
|---|---|---|
| Rows | one deep color, no band of light | lighter, falls from a neighboring color, a band of light, a broad bright rim |
| Boxes | nearly black in the color of the page | clearly colored |
| Buttons | rim in their own color, soft band | rim of gold, hard band |
| The one gold button | dark letters | white letters with an outline, amber foot |
| Words to read | without an outline | with an outline |
| Ground of a page without a painting | as today | dusk violet, as dark as today |

Painted by `client/Assets/Art/UiKit/Paint~/shine.py` (`SHINE=bold`, or without it the bolder one).

## Second round

`round-2-*.jpg`: before, the bolder one as it was chosen, and what became of it: rows with a head in the strong color (the relief of our own stone in it) over a darker field that lets a little through; new red, done blue, shut gray, the own place blue; larger shields over the end of the row; the boxes of a hero in the color of his element; orange for special buttons; a violet head and foot of every page; larger tags.

The band of light: one blind judge saw a hard line and a short soft step, sides mixed. Close by he gave the soft one 7 and the hard one 6, on whole pages he saw no difference. So it is the soft one, and `KitTests.ThePicturesKeepTheTiers` stays as it was. `BAND=hard` paints the other.

## The state before the third round

Four blind judges liked main better on 7 or 6 of 8 pages, with about 7 against 6 for "a finished game": every row was filled with one strong color, and every page shouted. That led to the third round.

**Nothing got lost:** 187 pages were held piece by piece against main (`UiKit/Preview~/lost.py`). What is gone has its reason: the line across a stage row (its head instead), the words "3 stars" (stars), and from T-281 and T-283 the lit tab, costs with signs and own pictures. An earlier sheet, of 2812ba00, showed the page of a material and the button Enhance from before T-280 was joined; the card and the gray button were never gone.

## Third round: color only in a band

`round-3-*.jpg`: main, the state before this round, and the new one. Three pages only. A row is nearly black blue; the color lies in a band behind the name and runs out to the right; longer text has a darker inset; the edge is a thin line of metal. Frame, head, foot and ground are one dark blue steel. In the ranking the color tells the place: gold, silver, bronze, then a cool green-blue, and blue for the player.

Two blind judges, pictures only, sides mixed, main against new: **the new one is better on all three pages for both.**

| | Judge 1, main and new | Judge 2, main and new |
|---|---|---|
| Arena ranking | 6.5 and 7 | 6.5 and 7 |
| Stage list | 5.5 and 7 | 5.5 and 7 |
| Columns of the equipment | 6.5 and 7.5 | 6.5 and 7 |

After they had judged, two things changed: the band of a list row ends softly and no longer in a hard line, which both had named as a fault, and the bands became a little darker at their left end for the contrast of words.


## All pages

`all-1` to `all-5`: above main, below the new one, 40 pages.

Small things went in with them: the bands glow at their left and upper end, where no letter stands; a line of metal along the upper edge of each row; green-blue shields from place 4 on and a blue one for the player; violet only for summoning and the dark element; gold and orange only for the main button (and for the four colors of the units page).

**Two blind judges, pictures only, sides mixed, each of the 40 pages by itself:**

| | New is better | Equal | Main is better | Mark for "a finished game", main and new |
|---|---|---|---|---|
| Judge 1 | 39 | 1 (Town) | 0 | 5.4 and 6.4 |
| Judge 2 | 37 | 1 (Town) | 2 | 5.3 and 6.6 |

- The two that lost were mended after that: the stars of the filter in the unit list were small and dull, and the dark field for longer text on the quest list looked like a leftover. Nobody has judged them again
- **The ticket asks for 7 or more on each page. That is not reached everywhere:** the new one has 5 to 8. What holds it down is mostly layout: empty halves of lists, the plain column of buttons on the page Menu, small cards before a fight. That is for the next pull request
- Both still dislike: many bright blue buttons beside each other, the shields that hang over the frame, a thick outline on small words
