# T-267: everything that is open early gives a new player something

Our own preview without Unity (`client/Assets/Game/UiKit/Preview~/preview.mjs`), from the pieces that the tests write: `NewPlayerPicturesTests`, `FirstPowderTests`, `SceneFitsTests`.
Each sheet shows 1080x1920, 1080x2400 and a tablet. **900x1600 is the same picture as 1080x1920:** the canvas is 1080 wide on both (`SceneFrame`). Names, rank and gold are those of the stand-in player. Not proven here: Unity itself, which runs on main only.

| Sheet | What was wrong | What it is now |
|---|---|---|
| [1](1-first-powder.jpg) | "Now open for you: Enhance equipment" led to "Not enough" | The first win of 1-5 gives 3 Smith's Powder and 1,500 gold, once for each account, booked by the server. That pays the first step of any piece, also of one with five stars |
| [2](2-shop.jpg) | The first three offers could not be paid, all with one star | First the Camp Store, for gold. Arena and Guild stand below and say from which rank. Each thing has its own sign (sheet 9) and says what it does |
| [3](3-first-steps.jpg) | Only "Days to play: 2, 14, 28" | Nine steps, each with a small reward and a GO. Days of play stand under Missions alone |
| [4](4-exploring.jpg) | Opened on "No event is on right now" | Opens on the first tab that has something |
| [5](5-enemy.jpg) | A name on an empty panel | Who waits there, as he stands in the fight. First the team, then the story, then the fight |
| [6](6-story.jpg) | Dorrin's shield and fist left the glass, Kaeda stood on the shield | Dorrin is whole, and Kaeda looks over his shield. Maren's lantern is whole too |
| [7](7-rank.jpg) | One small line | A moment of its own, with what the rank gave |
| [8](8-words.jpg) | "for sure by summon 1 since the last one", "Break 1700" and others | Plain words. The old pieces are called "Old", so "Worn" only says that somebody wears it |
| [9](9-signs.jpg) | Arena Medal and Smith's Powder were one picture, and so were other pairs | Every currency and material, large and small, and beside them Arena, Equip, Shop and the prize, which were two pairs of one file. Gray ones are drawn in the color of their element |

**Left as it is:** the giants in the story (from 1-10 on) are larger than the glass, and Oriel, who comes in chapter 2, loses a wing of her staff at the edge when she stands at the left. No face is covered in any scene (`SceneFitsTests`).
