## T-266 The first ten minutes without what a player trips over

**User:** From the first tap to Home I always see what I shall strike, whole numbers, real pictures, a page that is full of what I won, something that moves while I wait, a fight that needs me, and words I understand

**Lane:** serial

**Read:** This file, rulings R117, R119, R120, `docs/pictures/T-254/README.md` (the two films), `client/Assets/Game/FirstSession/README.md`

**Borrows:** All of it is ours: the display that runs on while the ticks wait (`FightClock`), the painted figures of `client/Assets/Art/Heroes`, the places of `client/Assets/Art/Places`, the parts of the kit. Nothing is bought, downloaded or painted

**Owns:** `client/Assets/Game/FirstSession/`, `client/Assets/Game/Story/`, `client/Assets/Game/Results/Logic/DropsPage.cs`, `config/opening.json`, `docs/pictures/T-266/`

**Stays out of:** the swipe itself and the box "Nothing works on this unit now" (T-258), names, bars and buttons during a painting and the look of an Arts (T-264), frames, colours and buttons of the kit (T-250), the pictures themselves (T-265), the balance of every stage after 1-3

**Blocked by:** T-254, T-265

**Done when:**
1. A lesson waits with a clean field: first everything that flies ends, then the time stands, and nothing bright and no number lies over the giant -> `CleanLessonTests`
2. A cut-in, a lesson or a pause never leaves half a number -> `WholeNumberTests`
3. Everybody who speaks anywhere in the story has a picture of his own, and so has everybody a player can meet -> `SpeakerTests`
4. Every hero of the first ten minutes stands on the team stage as a painted figure, all on one ground line, true to each other in size and nobody cut off -> `TeamStageTests`
5. Nothing of the page "Drops" leaves the glass on any size, what one did not get is not listed, and the first finds are large -> `DropsPageTests`
6. Never more than .3 s without anything that lives: behind "Send", and before each fight a card with the place, the enemies as dark shapes, the name and the stars, which a tap ends -> `NeverBlackTests`
7. In 1-1 to 1-3 Auto starts off and is explained after them, an empty place for an item says what belongs there, and the giant falls within about 20 s of play after the lessons -> `FirstFightsTests`
8. The first weapon has one plain sentence, its exact value on a tap, one name and one picture everywhere -> `FirstWeaponTests`
9. Before and after of each point, at 1080x1920, on a tall glass and on a tablet: `docs/pictures/T-266/`

**Must-hold:** 1, 3, 5

**Notes:** Found by a robot that played the real app on 1 January 2027 with a mouse and with a thumb. Only numbers of the first fight and of 1-1 to 1-3 may change. Unity runs on main only: what it alone can prove stands in the README of the pictures.
