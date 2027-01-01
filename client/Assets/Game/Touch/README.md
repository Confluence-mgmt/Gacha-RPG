# Touch: the phone shakes at a few great moments

```csharp
using Game.Comfort;              // everybody who draws a fight knows it already: no new line in an .asmdef
Feels.Say(Feel.HeavyHit);        // once, when it happens, on the main thread
```

| Moment | Say it when | Android's effect |
|---|---|---|
| `Feel.ArtsReady` | the Arts of a hero of this player has just become ready, once | click |
| `Feel.HeavyHit` | the great blow of an ability lands, or the boss breaks; not each hit of a row | heavy click |
| `Feel.RareReward` | the best thing of a chest or a summon shows itself | double click |

Nothing else is needed. Behind it: the switch "Vibrate at great moments" in the options (`ComfortSettings.Vibration`), the limit of two a second (`FeelGate.MostInASecond`), one shake in a
picture, and the phone's own setting, which Android asks for itself. `TouchRulesTests.NeverInAMenu` names the folders that may say it: `BattleOverlay`, `Impact`, `Results`, `SummonScreens`.

- **Why the call is in Comfort** and not here: every screen of a fight names `Game.Comfort` already.
- **Which phones**: those whose maker built these effects in. One that can only buzz stays still (`PhoneMotor.CanFeel`), and so does BlueStacks.
- **The permission** `android.permission.VIBRATE` comes from `Plugins/Touch.androidlib`. No player is asked for it. Without it nothing shakes, and the log says so once.
- **The iPhone** has nothing yet. It needs a class with `IMotor` (`UIImpactFeedbackGenerator` in a `.mm` in `Plugins`) and its line in `TouchKeeper.OfThisPhone`. Until then the switch does nothing there.
- The namespace is `Game.Haptics`, because `Touch` is a type of Unity.

Only a real phone proves that it is felt, and how it feels.
