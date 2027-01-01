# Story: two heroes, a few short lines, and always a way on

What a scene may say: `docs/CAMPAIGN.md`, part 7. Its limits are a test (`SceneTests.ShortEnough`).

| Tall | Small | Tablet |
|---|---|---|
| ![tall](Preview~/scene-tall.jpg) | ![small](Preview~/scene-small.jpg) | ![tablet](Preview~/scene-tablet.jpg) |

Our own preview without Unity (`ScreenshotTests.Places`, then `UiKit/Preview~/preview.mjs shots`; it looks for pictures only in the folder of the look, so copy
those of this feature there in a copy of the project). The same from Unity comes after each merge as `story-scene`.

## A new scene

No code. One more entry under `scenes` in `config/story.json`, and its words in `strings/text/story.en.json`:

- `stage`, and `when`: `before` or `after` the fight.
- `left` and `right`: who stands there, one or two of `speakers`.
- `lines`: who says it, and the id of the words.

A new speaker is one more entry under `speakers`: his element, and his picture if there is one. The picture lies in `Resources/Looks/Plain/Pictures`; `from` and `to` say where he begins and ends above the waist, and then all of that is kept on the glass. `leftBehind` of a scene
puts whoever stands at the left behind the other one, smaller and higher: so Kaeda looks over the shield of Dorrin. The giants have neither: they are larger than the glass. In no scene lies anything on a face (`SceneFitsTests`, which knows where each face is). `width` and
`height` are its size on a screen 1080 wide, `middle` says how far from its left edge the body stands. **Everybody who speaks needs one of his own** (`SpeakerTests`, T-266): only when the app
cannot load it the sign of the element and the name stand there. The three marshals are three giants that we own, each with an outline of his own and the color of his element (`Preview~/marshals.py`), until T-261 paints them; `SpeakerTests` compares the outlines, so nobody is somebody else in another color.

**Names.** A unit of `config/units.json` has the name that every screen calls it. For anybody else `story.name.[id]` is a stopgap. When he becomes a unit,
`SceneTests.NobodyHasTwoNames` is red until that line is gone. Dorrin (`u07`) is such a case today. A boss points at his
name as an enemy, `{name:enemy.…}`, so it also stands in one place.

## When it comes

- `before`: with the tap on Battle, once, as long as the stage was not won: first the team, then the story, and its end leads into the fight (T-267). Nothing is begun or paid before its end, and then everything is asked once more.
- `after`: by itself on the list that OK on the result leads to, once, for who saw that stage unwon on this phone.
- **Skip**, and the back gesture of the phone, end it at once. It counts as seen then, for the player who was there when it opened. For the next 0.6 s
  the page is dark and takes no tap (`BreathPopUp`): a tap anywhere lies over Battle too, and a quick tapper taps once too often. When the app closes in the middle it does not, and it comes again.
- **Skip all story**: the tick on every scene. No scene comes by itself any more. **To take it back**, open any scene with the book button and take the tick off there.
  It is not on the Options page yet.
- **The book** on the page with Battle reads the scenes of that stage again, the one after the fight only when it was won. A stage without a scene has no book.
- A fight that begins without that page never meets a scene: Again on the result, and later auto-advance.

## It is never in the way

The scene knows nothing of fights, energy or rewards, and asks the server nothing. The pages of the quests only call `QuestPlaces.Scenes` and `ReadAgain`; without
this feature both are null and nothing is different. A file that is slow opens nothing meanwhile. One that is broken, or a line that cannot be shown, is reported once, and
the story is quiet until the app starts again (`SceneTests.NeverInTheWay`). All lines of a scene are tried before it opens. A picture that
the app does not bring is told once, and the sign and the name stand there.

What was seen lies in `story/[player].txt` on the phone: it belongs to the player, not to the phone, and goes with a deleted account (`AccountPlaces`). On a new phone the
scenes of stages that are not won come once more.

`config/story.json` counts into the version of the config like every file there: a new scene is a new version, for the app and the server.

## Pictures

Both figures are cut out of our own key pictures in `art-src` (`Preview~/figures.py` says which and how). Kaeda smiles in hers, though the scene is a grave one: there is no other
painted one of her yet. The ground is the gate of the menus.

They are smaller than they are shown (1240 high, shown 1400 and 1560) and take about 11 MB of memory while they are loaded. `UiKit/Editor/LookPictures.cs` takes in every picture of
a look uncompressed, and has no setting for a single one. When more figures come, that file is the place to compress them.
