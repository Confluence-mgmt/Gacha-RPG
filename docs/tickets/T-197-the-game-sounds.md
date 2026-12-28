## T-197 The menus sound

**User:** Every tap, reward and big moment has a sound

**Lane:** parallel

**Read:** This file, spec 16, T-023, `client/Assets/Game/Impact/Logic/Sounds.cs`, `client/Assets/Game/SummonScreens/PortalSound.cs`, `QUESTIONS.md`

**Borrows:** The stand-in sounds made by our own code (T-023) and the sliders of Options, which move nothing in the menus

**Owns:** `client/Assets/Game/Sound/`, `strings/text/sound.en.json`

**Stays out of:** music that is bought or generated for money, voices: the person decides

**Blocked by:** T-189, T-194, T-195

**Done when:**
1. One quiet set of sounds made by our own code: tap, back, page, claim, level up, refused, open → `SoundTests.EveryMomentHasOne`
2. The sliders for music, effects and voice work everywhere, and a muted phone stays mute → `SoundTests.Sliders`
3. Places for the 12 tracks with a soft change between them; without a file it is silent and nothing breaks → `MusicTests.WithoutAFile`
4. Not more than so much memory and work on the phone as the budget allows → report
5. Also sounds for: counting up, a coin arriving, a chest opening, the flash and the word of growing, healing and strengthening, the warning of a boss. One event, one sound; volume zero is silent. The recordings we have carry no sound: nothing can be compared, so say in the report which sounds the person should hear first

**Must-hold:** none

**Notes:** Found on 28 December 2026 by comparing the spec with the app: nothing covered it. 
