# The sounds of the game: make them and hear them

**Hear them**: open `sounds.html` in a browser, in this folder. It plays the very files of the game, each time the next version. It is not part of the app. When a sound came or went, write the list anew (or `SoundPageTests` is red):

```
SOUND_PAGE=write dotnet test client/Dotnet/Tests --filter FullyQualifiedName~SoundPageTests
```

**Hear a whole fight**: the first fight of a new player, mixed as in the game, with the list of what sounded when. Without `SOUND_MUSIC` there is no music in it. `film.sh <folder>` does all of it and makes a listening film for a person.

**Make them**: `python3 tools/sounds/make.py <an empty folder>` fetches the free packs of `sources.json` (350 MB; each has its page, its maker and its fingerprint), and writes every file and its `.meta`. Needs ffmpeg, numpy and scipy.
With names behind it, such as `skill_fire arts`, only those. Nothing in it is chance: the same sources give the same files.

- `make.py`: one line for each sound. A blow is laid out of a contact, a body, a weight and what flies off; each version takes other recordings. How loud each is, and how many versions, stands in the three tables at the end.
- `studio.py`: cutting, pitching, laying together, the room, loudness (ITU-R BS.1770).
- `gaps.json`: what is missing or weak, with the words for a paid trial ready.

**A better one from a person**: put it in the place of the file, 48,000 Hz, 16 bits, one channel (two for an Arts, a Break and the portal). It has to start with its contact, because the game starts it with the picture. Take its line out of `make.py`, or the next run
writes over it. `BlowFileTests`, `SoundTests` and `FightMixTests` measure it. Licences: `docs/BORROWED.md`, and only what its maker himself gives away as CC0.

**A new source** needs four places: `sources.json`, a row in `docs/BORROWED.md`, its lines in `client/Assets/Game/MenuPages/Resources/Licences/sounds.txt` (the page Licences of the app), and the fingerprint of that text in `LicencePageTests`. The test names what is missing.

**Paid sounds**: `trial/` buys one try at a time for T-277, see its README. Nothing of it is in the app. `heard.py` measures what was bought, `trial_film.py` makes the listening film (`docs/pictures/T-277`). **Sounds of Mirelo. No use in the game before a clear sentence from Mirelo or fal.ai** that what is bought through fal.ai may be sold.
