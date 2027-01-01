## T-257 Real sound for the first ten minutes

**User:** From the title to the third fight there is music under everything, every tap and reward is heard, a blow sounds like steel and stone, and an Arts is the loudest and longest thing in a fight

**Lane:** parallel

**Read:** This file, `client/Assets/Game/Sound/README.md`, `client/Assets/Game/Impact/README.md` ("Sounds"), `docs/BORROWED.md`, R74 (no bells), R112 (no made-up voices), T-197

**Borrows:** Recordings and music whose maker put them under CC0 on their own page; the usual way to build a blow (contact, body, weight, tail) and to make room for it (buses, ducking, priority); loudness after ITU-R BS.1770

**Owns:** `client/Assets/Game/Sound/`, `client/Assets/Game/App/Logic/Cues.cs`, `client/Assets/Game/App/Logic/Mix.cs` (new), `client/Assets/Game/Impact/Speaker.cs`, `client/Assets/Game/Impact/Logic/Sounds.cs`, `client/Assets/Game/Impact/Logic/BlowSounds.cs` (new), the sounds in `client/Assets/Game/Impact/Logic/ImpactShow.cs`, `client/Assets/Game/SummonScreens/PortalSound.cs`, `client/Assets/Game/BattleOverlay/Logic/FightCues.cs`, the event `Swiped` in `client/Assets/Game/BattleOverlay/Logic/Hands.cs`, one line in `client/Assets/Game/Impact/ImpactScreen.cs`, `client/Assets/Game/Impact/Resources/Blows/` (new), the sounds in `client/Assets/Art/Placeholder/asset.json`, `FightMixTests` and `HeardFight` in FirstSession, `config/impact.json` (`sound`), `tools/sounds/`

**Stays out of:** voices, anything bought or made by a paid model, pictures, lengths of a cut-in, the sound buffer (T-243), `Overlay.cs` (T-221), `CutInShow.cs` (T-217)

**Blocked by:** none

**Done when:**
1. Nothing in the first session is silent: each cue and each track it says has a file -> `FirstSessionSoundTests.NothingIsSilent`
2. Buses for music, blows, Arts, menu: an Arts makes room for itself, a small blow never cuts a large one off, and at most two of the same are heard in 50 ms -> `MixTests`
3. Four versions of what comes often, never the same file twice in a row -> `BlowTests.NeverTheSameTwice`
4. In loudness: basic, skill, critical, Arts, Break, each at least 2 dB over the one before; each has an edge and a weight, and none is a bell -> `BlowFileTests`
5. The first fight as a whole: loud enough for a phone and nothing clips -> `FightMixTests`
6. A blow is heard in the picture in which it lands, and what builds up before the heavy blow of an Arts ends exactly there, also after a pause -> `FightMixTests.TheRiseEndsAtTheBlow`, `FightMixTests.EachHeavyBlowComesWithItsPicture`
7. Every file can be made again by one script from the named sources -> `tools/sounds/README.md`

**Must-hold:** 1, 2, 3, 5

**Notes:** The person played the app and called the sound horrible. What was measured: no music, 18 cues without a file, blows out of sine waves, an Arts as loud as a critical blow, one and the same sound 123 times in the first fight. These sounds are good in-between ones: a person who is hired replaces file by file under the same name. What was not good enough for free stands as a gap in `tools/sounds/gaps.json`, with the words to order it. Nobody who built this can hear: numbers find what is broken, dull, late or too soft, not what is ugly.
