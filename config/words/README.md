# Words that no name may have

For content moderation, and for nothing else. The server refuses the name of a guild, and what a guild says about itself, when one of these
words is in it. Names of players come through the same filter (`server/Game.Server/PlayerNames/`). **The files contain insults and sexual words.**

- **Written by ourselves.** The well-known lists are under CC BY (LDNOOBW), or do not say where their words come from. None is copied.
- One file for each language. The filter always uses all of them, whatever language the player has.
- Only the server has them. They are built into its program (`Game.Server.csproj`), do not go into the app like `config/*.json`, and are no part
  of the version of the config: a new word needs a new server, but no phone notices.
- `badWords` and `allowedWords` in `config/social.json` still work, beside these. Leave them empty: that file goes to every phone.

## A file

`#` begins a remark. Each part has words, and a line can have many of them:

| Part | What is refused |
|---|---|
| `[inside]` | The word, also as a part of a longer one. Only for words that no harmless word has in it |
| `[whole]` | The word alone. A space, a mark, a digit or a big letter in the middle ends a word: "Word7", "BigWord" |
| `[names]` | As `[whole]`, but only in names: in a sentence of some language it is ordinary |
| `[accents]` | As `[whole]`, but only with its accents, because the word without them is harmless |
| `[harmless]` | Nothing: these pass although a bad word is found in them. With commas between, and they may have spaces |

Write small letters without accents (except in `[accents]`), and leave spaces out: "two words" is found as `twowords`. The filter finds by itself:
capitals, accents, digits for letters, `v` for `u`, `q` for `g`, repeated letters, spaces and marks between letters, an x around a name ("xXWordXx"),
wide and other fancy letters. In a name a word in two pieces counts too. In a text only one from `[inside]` does, or when it is the whole text.
What it does and why: `server/Game.Server/Social/NameFilter.cs`.

**Russian, Japanese, Korean and Chinese** stand here in Latin letters, in the ways players write them. The game has only Latin letters in names, so
anything else is refused before the lists are asked. The day names may have other scripts, these languages need lists in their own script. Japanese and
Chinese have no spaces, so `[whole]` finds nothing there: their words belong into `[inside]`, with more `[harmless]` ones.

## What is left out on purpose

- Words for who somebody is (a religion, a country, whom somebody loves) are no insults and are not here.
- Words that are bad in one language and ordinary in another, when the ordinary use is common: the names of birds, vegetables and towns,
  the French word for "late", the Spanish word for "black". Reports of players are for these.
- `kkk`: one letter only, and Brazilians laugh so.

## What is refused on purpose

A sentence against bad things is refused like one for them: "No nazis allowed", "No porn please". The filter knows words, not what somebody means.

## Changing a list

`WordListTests` in `server/Game.Server.Tests/Words/` holds a sample of each language that must be refused and more than 2,000 ordinary words that must
pass. When a player complains about a harmless name, add it to `ordinary.txt` first, see the test turn red, then add it to `[harmless]`.
