# What Auto does with each unit (spec 6.9)

One row in `auto_settings` for each unit whose player changed something: On, Boss only or Off for the skill, the Arts and the three items, which Arts Auto
saves for, and up to five rules in their order. No row: as a new unit has it (`combat.auto`, ruling R48).

- **What may be saved** is what a start takes: `Fighters.Allows`, the same question in both places. Behind it is `AutoCheck` of the sim, and the conditions that the config offers.
- **The app** asks `GetAutoSettings` before a fight, for all units at once, and puts the answers into `StartBattleRequest.Auto`, `SetDefenseRequest.Auto` and their like, as they are.
- **A team that comes without `Auto`** has what its player saved: in the Arena for the attack and the defense, and in a raid room (`IUnitAuto`). A stage gets it from the app, which
  sends Off for every unit when the player takes the tick away. The copy of a defense is fixed when it is saved, as its equipment is: new settings count from the next `SetDefense` on.
- **Two phones:** a change brings the `Seen` of the look it was made from. An older one is refused with `auto_settings_changed`, or it would undo what the other phone did.
- **A config that offers less than before** stops no start: what does not fit any more counts as not saved, until it fits again or is saved anew.
- **A unit that is used up** takes its settings along (`ON DELETE CASCADE`: they have no history and mean nothing alone).
