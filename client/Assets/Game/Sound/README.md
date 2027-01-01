# Sound: what is heard outside of a blow

The namespace is `Game.Audio`, because `Sound` is a type of Impact. The blows of a fight stay in `Impact`, the portal in `SummonScreens`.

```csharp
using Game.App;                   // Cues, Cue and Track are there, so no page needs this assembly
Cues.Say(Cue.Claim);              // once, when it happens, on the main thread
public override Track? Music => Track.Summon;   // of a page or a pop-up. Without it the music goes on
```

**A page does nothing for**: taps, dull buttons, pages, back, boxes, refusals (`LiveScreen`, `MenuDesk`), a claim and its arrival (`MenuDesk.Fly`, `RewardFlight`), a number that runs with `Roll`,
and everything on a `GrowPage`. A page that counts by itself says `Cue.Count` with every picture; the board thins it out.

- `App/Logic/Cues.cs`: the events, in the order of how much they matter. `SoundBoard`: one picture, one sound, the most important one. Pauses, climbing numbers and levels, and small differences between taps are there too.
- `CueFiles`: where a sound comes from: `Resources/Cues/[name].wav`, and `[name]_2` to `_4` for its other versions. **A better file** under the same name takes its place, without a change in code. The names: `count`, `gold_ball`, `tap`, `back`,
  `open`, `page`, `refused`, `coin`, `chest`, `claim`, `chest_open`, `heal`, `strengthen`, `skill_called`, `arts_ready`, `enemy_falls`, `hero_falls`, `swipe`, `grow`, `flash`, `grow_word`, `level_up`, `defeat`, `warning`, `roar`. What each is
  for: `App/Logic/Cues.cs`. A cue without a file is silent, and swallows no other one.
- The files are built out of free recordings (CC0, each in `docs/BORROWED.md`) by `tools/sounds/make.py`, and heard in `tools/sounds/sounds.html`. They are good in-between ones; final ones by a person come under the same names. What is missing or
  weak: `tools/sounds/gaps.json`.
- `SoundKeeper`: the only part with Unity. It holds the ear of the game (`AudioListener`), so nobody else needs one, and `AudioListener.volume`, so it silences blows and portal too.
- `FightCues` in `BattleOverlay`: a Skill is called, an Arts is ready, a swipe, a gold ball at a card (`Balls.Arrived`), who falls, heal, strength, warning, the roar of a giant, defeat and the music of a fight.

## The mix

`App/Logic/Mix.cs`, plain code: an `AudioMixer` of Unity can only be made in the editor, and no test could play a fight through it. Four buses: music, menu, blows, arts. Who matters makes room for himself:

| When | Music | Ordinary blows | Menu | How long |
|---|---|---|---|---|
| A reward, a level, a swipe, a warning | -4 dB | | | .3 s, then back in .7 s |
| A cut-in | -4 dB | -5 dB | | .5 and .3 s |
| The hush before an Arts (70 ms) | -9 dB | -14 dB | -9 dB | as long as it lasts |
| An Arts lands | -8 dB | -9 dB | -6 dB | .45 s, back in .7 and .35 s |
| A Break, the last blow | -12 dB | -9 dB | -9 dB | .9 and .6 s |
| The portal | -10 dB | | | .9 s, back in 1.2 s |

How loud a file is (LUFS of its loudest 400 ms) stands in `tools/sounds/make.py`: plain blow -25, Skill -22.6, cut-in -17, critical -18.5, Arts -10.6, Break -8.5; tap -29, claim -22, chest opens -19.5, warning -13. All of it together between -18 and -14 LUFS,
the middle of what makers of phones and consoles ask for, and never over -1 dB, also between two numbers of the wave: `Limiter`, the last thing before the speaker, on the object with the ear. The voices sit on a child of it: beside it each would have a limiter of its own.
With the effects at zero nobody makes room, and the music stays up.

**Silent when**: a slider is at zero, the app is in the back, an iPhone is switched to silent, an Android phone is set to silent (not to vibrate), it rings, or somebody is on the phone. Talking over the internet is no reason.

**Music**: put `Resources/Music/[name].wav` into `Art/Sound`, or let `tools/handover/drop.py` do it, names in `MusicMix.FileOf`: `title`, `home`, `story_calm`, `story_tense`, `battle_1` to `battle_3`, `giant_boss`, `weekly_raid`, `summon`, `victory`, `defeat`. The
second layer of a giant is `giant_boss_upper`, as long as the first. `Editor/SoundFiles.cs` sets each file to Load Type Streaming, quality .7 (so do the `.meta` of ours), or a track would take some 40 MB. Now there: free in-between tracks as `.ogg` in `Resources/Music` here, by `tools/sounds/make.py`. Not there yet: `giant_boss_upper` and `story_tense`. **Who puts a file into `Art/Sound` takes ours of the same name away here, with all its versions**, or Unity may play that one; `drop.py` names them. Nobody plays `story_tense` yet: the scenes do not say how tense they are.
