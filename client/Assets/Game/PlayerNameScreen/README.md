# PlayerNameScreen: the own name

`NamePopUp.Place()` is the place `PlayerName`. Only the button on the player page (`MenuPages/Logic/PlayerPage.cs`) opens it, so nobody is asked for a name.

- The window holds the typed words until the server has taken them. What the server says about a name stands below the field (`refused.player_names_*` in `strings/text/player_name.en.json`); every other refusal is told as everywhere.
- The numbers of the rule come from `config/player_names.json`, the day of the next change from the server.
- A child (`privacy_not_for_this_account`) has no button and reads no rule: it sees its number, as others do.
- How any player is written on any page: `Menu/Logic/PlayerNames.cs`. A sign that our fonts lack becomes its letter without the accent, or a question mark, so a name has no sign that nobody sees and none that turns the writing.
- Names stand in the fonts for words. The font of the headings lacks most accents.

`PlayerNameScreenTests` opens every page with a name on it and measures the widest ones. A new page with names on it belongs into its `Everywhere`.
