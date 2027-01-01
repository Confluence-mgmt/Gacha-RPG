# Brief: sounds and music

**Wanted:** the sounds of the menus and of the fight, twelve pieces of music, one of them in two layers. Every one is a line in `lists/sounds.csv`: moment, length, loudness, how often it is heard.

## What it should feel like

Forge at dusk: **iron, leather, wood, stone, embers, glass.** Close and dry in the menus, wide in the fight. Small things sound small. The more often it is heard, the softer and shorter it is: a tap is heard some 500 times in an hour.
No bells as the sign of the game, no slot machine, no voice in a sound, nothing that whistles. Our first set was called "generic and awful" by the owner, rightly: it was made by code. **Do not take it as the measure for taste**, only for length and moment.

## The rules

| | |
|---|---|
| File | WAV, PCM, 48 kHz, 24 bits. We make the small files for the phone from it ourselves, so please no MP3 or OGG |
| Channels | Single sounds: mono, and the game refuses a stereo one. Music: stereo. Portal and break of a guard: stereo is fine |
| Name | Folder and name as in the list: `Cues/claim.wav`, `Music/battle_1.wav`, `Fight/break.wav` |
| Start | The sound begins at once: at most 5 ms of silence. Under a finger every delay is felt |
| End | Fades to silence by itself, no click |
| Peak | At most -1 dBTP, true peak, measured between the samples too |
| Loudness, single sounds | In the list for each one: its loudest 0.4 s in LUFS (momentary), 3 more or less; farther off comes back to you. A shorter sound is measured with silence behind it, so a tap shows a low number |
| Loudness, music | -16 LUFS over the whole piece, 1 more or less. The game plays it 5 dB softer, so that warnings and big moves are always heard |
| The whole game | Aims at -18 to -16 LUFS. That is what the standards for hand-held games ask for (`sources.md`). We mix, you listen |
| Small speakers | Check everything on the speaker of a phone. It hardly plays what lies below 400 Hz: a deep blow also needs something at 500 to 2000 Hz. Then check on headphones |

## What the game does by itself

- It plays a tap a little higher or lower each time (3%), and softer by up to 15%. So one tap is enough, no set of ten.
- It lifts numbers, chests and levels step by step. Levels climb the five notes of a major scale without the fourth and the seventh. **`level_up` therefore needs a clear note of its own.**
- It never plays two menu sounds in the same moment: the more important one wins.
- Our stand-ins use D, E, F sharp, A, B. If the sounds have notes, stay in D major, or tell us your key, so that nothing clashes with the music.

## Music

- It goes round without a gap: the last sample leads into the first one. Write bars, tempo and key into the remarks. `victory` and `defeat` are played once.
- **`giant_boss` has two layers** of exactly the same length, to the sample. The lower one plays alone; below half of the giant's health the upper one comes in over 2.5 seconds. Both together must not go over -1 dBTP.
- From one piece to the next the game fades in 1.5 seconds.
- Real instruments where you can. Say beforehand if a music model or a bought loop has a part in it, and which.

## What you send

1. First: `tap`, `claim`, `warning`, and 30 seconds of `battle_1`. We put them into the game and send you a film of it.
2. Then the list in groups: menus, rewards, fight, music.
3. With the last group: the sessions or stems of the music (each group of instruments by itself), and a list of everything that is not yours, with its licence.

**Not ready on our side:** the sounds of the blows, the break and the portal are still made by code. A file cannot take their place yet ("a file takes its place: not yet"). Please deliver them all the same. We build the place for them before they come.
