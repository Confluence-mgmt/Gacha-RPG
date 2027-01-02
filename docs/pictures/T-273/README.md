# T-273: the pages are light and full

Drawn by `UiKit/Preview~/preview.mjs`, not by Unity. Each picture: small phone, tall phone, tablet, and of each before (left, main `fa023cda`) and after (right).

Measured on the tall phone: mean brightness (0 to 255), and how much of the page is darker than 40. Marks: the last two blind judges, before / after.

| Page | Mean before | after | Dark % before | after | Marks before / after |
|---|---|---|---|---|---|
| Exploring | 39.9 | 59.4 | 72.9 | 34.6 | 5, 5 / 7, 7.5 |
| Stage list | 48.9 | 62.1 | 61.3 | 38.9 | 5, 5 / 7, 7 |
| Chapter | 41.0 | 61.1 | 73.8 | 28.9 | 6, 7 / 7, 7.5 |
| Missions | 56.7 | 66.9 | 47.8 | 30.8 | 6, 6 / 7, 7 |
| Not enough energy | 16.8 | 67.0 | 91.1 | 11.4 | 4, 5 / 6, 6.5 |
| Shop | 39.7 | 62.4 | 72.6 | 34.3 | 5, 5.5 / 7, 7 |
| Items | 45.7 | 61.7 | 55.2 | 25.8 | 5, 6 / 7, 7 |
| Menu | 39.9 | 60.5 | 60.3 | 21.6 | 4, 4.5 / 7, 7 |
| Unit list | 52.1 | 69.3 | 55.4 | 24.9 | 5, 6 / 6, 7 |
| Item list | 33.3 | 67.7 | 73.9 | 21.4 | 3, 4 / 6, 6.5 |
| Forge | 35.7 | 60.1 | 72.3 | 32.5 | 5, 5.5 / 6, 6.5 |
| Friends | 41.8 | 61.1 | 67.1 | 30.4 | 5, 6 / 7, 6.5 |
| Raid | 55.2 | 55.4 | 46.2 | 46.1 | keeps the dark |
| Gifts | 38.5 | 41.9 | 73.8 | 69.8 | keeps the dark |
| News | 44.7 | 44.8 | 64.2 | 64.0 | keeps the old one |
| Player | 34.6 | 37.9 | 73.3 | 67.9 | keeps the old one |
| Summon, the poster | 59.9 | 59.9 | 48.6 | 48.6 | keeps the old one |

Most that lay empty at the foot of a page on any glass: exploring 31 % before, 0 % after; not enough energy 56 and 16; stage list 25 and 4; item list 35 and 23.

**What the first nine blind judges taught** (fresh ones each time, sides mixed, they saw only the pictures):

1. Full pages beat half empty ones, every time. So do missions with their kind and a large reward.
2. Grounds pressed into one color beat near black on most pages, but look like a print. They were the state of `a423e735`.
3. The paintings as sharp and as bright as they are (mean 74 to 105) lost to near black on most of 14 pages: they fight with what lies on them.
4. A place one knows again, in its own colors, at dusk and a little out of focus: better than main with both judges on 12 of 14 pages, and than `a423e735` on 13 of 14 in the sum of both.
5. Raid and Gifts lost on every bright ground with all five judges who saw them, News and Player with the last two: these four have their old grounds back.

**With the largest words** (review of `fcb14a79`): the picture above a few stages had pushed the Missions banner out of sight. Now it takes only the room that is free: `largest-words.jpg`, stage list on a tall phone, event and help on a small one. `EmptyEnd` asks for the largest words too.

**Pages with a scene of their own** (hero and item growing, team, Equip with its columns, one item, Auto) keep the dark around it, as T-245 left them: two more blind judges saw twelve of these and their neighbours on both grounds. The painting won clearly where a page is open (choosing material or an item), and where a stage covers most of it, it looked like strips of another place.

**Every height of a glass** (second review): on 1080 x 2400 the banner under two stages was missing, and the page of an event with one stage ended in nothing. Now `StageListTests.NoHeightLeavesAHole` goes from 1800 to 2640 in steps of 20, and 1080 x 2400 is the fourth glass of all page tests. It found nine faults on pages of other tickets; `PaperMenu.WithoutHigh` names them.
