# The folder for artists, sound designers and voice studios (T-233)

The person hires (ruling R112); this gives them one folder to hand over, and takes what comes back.

| Command | What it does |
|---|---|
| `tools/handover/make.sh` | Makes `client/Build/handover/for-artists-<day>-<commit>` and a zip of it, some 170 MB. Hand over the zip |
| `python3 -I tools/handover/drop.py check <folder>` | Says what is right in a delivery and what is not, in plain words. Changes nothing |
| `python3 -I tools/handover/drop.py take <folder>` | The same, and when nothing is wrong each file takes the place of ours. Then commit, and a build has it. No code changes |
| `python3 tools/handover/screens.py` | Fetches the real screens anew from Unity's last drawing on main. Do it when the look has changed |

**The lists are not in the repo.** They are made each time, so they are true, and nobody who adds a page or a picture has to do anything for them, or gets a red check or a clash because of them.

- Where a picture stands comes from the running code: `client/Dotnet/Tests/HandOverFacts.cs` walks through every page that a test writes for the preview (`EveryPage`), and through one fight.
- Size from the file, corners from `look.json`, safe area from the `pictures.json` of a feature (`BattleOverlay`, `Units`) or from how the pages cut the picture.
- Who makes it, and what it is: `pictures.json` here, by patterns. What fits none is part of the skin, and a person makes it.
- Sounds: the three lists in the code (`Cue`, `Sound`, `Track`), and the words in `sounds.json`. One without words there gets the sentence above it in the code.
- Voices: every hero of `config/units.json`, with the words in `voices.json`. A new hero stands there as "to be written".
- The texts of the briefs and the style page: `docs/handover`. Names, colors and sizes in the style page come from `look.json`.

**Without the large pictures.** Most pictures lie in Git LFS, and the check on every push fetches none of them. There the tests run with `--without-large`: names, pages, makers and texts are proved for all, size and safe area for those that are there, and the log says how many were not. `make.sh` has no such way out: it runs the same tests with all pictures, and refuses to make a folder when one is absent.

Loudness is measured after ITU-R BS.1770 by `files.py`, held against ffmpeg's `ebur128`: within 0.1 LUFS.

**Not there yet:** blows, break and portal are played by code (`Impact/Speaker.cs`, `SummonScreens/PortalSound.cs`) and look for no file. Nothing plays a voice. `drop.py` says so and takes none.
