# The first ten minutes without what a player trips over (T-266)

Before: main `aea7e432`. After: this branch. Three sizes each: 1080 x 1920, a tall glass (1080 x 2340), a tablet (1440 x 1920). The same moment on both sides. Sheets 3 to 8 show the calmer kit (T-250) on the right; 1 and 2 were drawn before it came.
**None of these pictures comes from Unity**, which runs on main only. Pages are drawn by `UiKit/Preview~/preview.mjs`, fights by `Glass` with `Art/Places/Paint~/fights.mjs`. The film of the real app
with all these faults: `docs/pictures/T-254/` (branch `claude/T-254-first-play`).

| | What was wrong | What it is now | Held by |
|---|---|---|---|
| [1](1-lesson.jpg) | The lesson waited with the fire of the skill frozen over the giant | First all that flies ends, then the time stands | `CleanLessonTests` |
| [2](2-numbers.jpg) | A cut-in stopped numbers half way: "126,6" | Whole at once, and it stays so. The three blows in the picture are set up by hand, to have the same moment twice | `WholeNumberTests` |
| [3](3-speakers.jpg) | Maren and four others were a gem | Everybody who speaks has a picture of his own , the three marshals three outlines of their own | `SpeakerTests`, `SceneFitsTests` |
| [4](4-team.jpg) | Painted, in an arch and as pixels, side by side | All painted, on one line, true to each other, whole | `TeamStageTests` |
| [5](5-drops.jpg) | Empty, "x0" twice, a heading over nothing, small finds | Large finds with their names, nothing that is missing | `DropsPageTests` |
| [6](6-card.jpg) | A name on black, and black after "Send" | The place, who waits there, stars and name; the gate with its portal; and a box with "Try again" when a file cannot be read | `NeverBlackTests` |
| [7](7-first-fights.jpg) | A bare lower third, and Auto on by itself | Places say what belongs there, a light on a card for whoever does nothing, Auto is explained after 1-3 | `FirstFightsTests` |
| [8](8-weapon.jpg) | "3,942% Neutral damage (Magic), one enemy" and a staff | One plain line, the glass ball as in the fight, the numbers on a tap | `FirstWeaponTests` |

**Why no layout test saw the page "Drops" beyond the glass:** it was not too wide. It walked in from the side, and the film caught it on its way; the test measured pages only at rest. Now the pages after a fight
come up in their place, and `PlacesTests.ThePagesAfterAFightStayOnTheGlassOnTheirWay` and `DropsPageTests` look at the way too.

**The giant after the lessons**, in the simulation without cut-ins: 51 s for who plays and 55 s for who watches before, 17 and 15 s now. Cut-ins come on top.

## What only Unity can prove

- That nothing is black for longer than .3 s: how long a scene takes to load, and whether the card and the gate are there with the first picture. The tests hold the order of the calls and the motion only.
- That the card goes softly over the field, and how the packed pictures look on a phone.
- That the light on a card in 1-1 to 1-3 lets the finger through to the card below it, as the lessons do.
