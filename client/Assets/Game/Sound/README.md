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
- `CueSounds` and `Synth`: the sounds, made by our own code when the app starts, beside the main thread. All **stand-ins**, record in `Art/Placeholder/asset.json`. To hear them: `tools/sounds/sounds.html`.
  Levels are set as a small speaker plays them, in `Done(decibels)`. A real recording can take the place of one: give `SoundKeeper` a clip instead of the wave.
- `SoundKeeper`: the only part with Unity. It holds the ear of the game (`AudioListener`), so nobody else needs one, and `AudioListener.volume`, so it silences blows and portal too.
- `FightCues` in `BattleOverlay`: heal, strength, warning, defeat and the music of a fight.

**Silent when**: a slider is at zero, the app is in the back, an iPhone is switched to silent, an Android phone is set to silent (not to vibrate), it rings, or somebody is on the phone. Talking over the internet is no reason.

**Music**: put `Resources/Music/[name].ogg` here, names in `MusicMix.FileOf`: `title`, `home`, `story_calm`, `story_tense`, `battle_1` to `battle_3`, `giant_boss`, `weekly_raid`, `summon`, `victory`, `defeat`. The
second layer of a giant is `giant_boss_upper`, as long as the first. Set each file to Load Type Streaming, or a track takes some 40 MB. Nobody plays `story_tense` yet: the scenes do not say how tense they are.
