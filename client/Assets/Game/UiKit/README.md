# UiKit: the parts all screens are made of

A screen is a layout file and a few lines of code. It never names a color, a size of letters or a font: `scripts/check.d/64-tokens.sh`
goes red if it does (the list `NOT_YET` in `Check~/tokens_only.py` names the old code that is still allowed to).

```csharp
var layout = ScreenLayout.Parse(json, words);                       // words: what {name:arts} stands for
var screen = KitScreen.Open(frame, layout, KitSystem.Menu);         // Battle: uGUI. Way.Fade and Way.PopUp: other ways to come and go
screen.Tapped += id => { if (id == "Quests") screen.Close(); };     // open the next screen in screen.Closed
screen.Change("Quests", e => e.State = State.Loading);
```

- **Layout**: `Resources/UiKit/home.layout.json` and the other samples: `id`, `part`, `rect`, `at`, `text` and so on. Each field is
  explained in `Logic/Screen.cs`. Every part and form, once each: `Resources/UiKit/gallery.json`.
- **Measures**: a rect is drawn for a glass of 1080 x 2340 with 140 above and 100 below that are not ours. Numbers of
  `docs/REFERENCE_TOUR.md` that hang at the top get 140 more, those that stand at the bottom 369 more. `Placing` does other glasses.
- **States**: Normal, Pressed, Disabled, Loading, Selected, New. Every part has all six. Disabled and Loading take no taps.
- **Frame of the menus**: mark top bar, bottom bar and tabs with `"still": true`, then they stand while pages change.
- **A list with a button in each row**: `list-row` with form `button`, or `stage-row`, and the button as an element of its own on top.
- **Another look**: a folder `Resources/Looks/[name]` with `look.json` and `Pictures`. What it leaves out comes from Plain. The tests
  wear one, `Tests/Resources/Looks/Tiny`. Drop a better picture with the same name into `Art/UiKit` and every screen has it.
- **New picture or part**: pictures are drawn by `node Preview~/preview.mjs pictures`, parts are built in `Logic/Parts.cs`. A new part
  needs a line in `gallery.json`, or `GalleryTests` goes red.
- **See it without Unity**: `dotnet test client/Dotnet/Tests --filter FullyQualifiedName~UiKit` writes the pieces, then
  `node Preview~/preview.mjs shots [folder]` draws every page with a browser, and `tools/ui` can check that folder. It is the same
  layout and the same pictures, but not Unity's own drawing.
