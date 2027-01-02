# UiKit: the parts all screens are made of

A screen is a layout file and a few lines of code. It never names a color, a size of letters or a font: `scripts/check.d/64-tokens.sh`
goes red if it does (the list `NOT_YET` in `Check~/tokens_only.py` names the old code that is still allowed to).

```csharp
var layout = ScreenLayout.Parse(json, words);                       // words: what {name:arts} stands for
var screen = KitScreen.Open(frame, layout, KitSystem.Menu);         // Battle: uGUI. Way.Fade and Way.PopUp: other ways to come and go
screen.Tapped += id => { if (id == "Quests") screen.Close(); };     // open the next screen in screen.Closed
screen.Swiped += (name, way) => { if (name == "Team") Show(team += way); };  // 1: the next one, -1: the one before
screen.Change("Quests", e => e.State = State.Loading);
```

While a screen fades it swallows fingers: a second tap must not hit what comes behind it. Where that is played already, as the field behind the card before a fight, it goes with `Close(letsThrough: true)` and keeps no finger from it (T-270).

- **Layout**: `Resources/UiKit/home.layout.json` and the other samples: `id`, `part`, `rect`, `at`, `text` and so on. Each field is
  explained in `Logic/Screen.cs`. Every part and form, once each: `Resources/UiKit/gallery.json`.
- **Measures**: a rect is drawn for a glass of 1080 x 2340 with 140 above and 100 below that are not ours. Numbers of
  `docs/REFERENCE_TOUR.md` that hang at the top get 140 more, those that stand at the bottom 369 more. `Placing` does other glasses.
  `"at"`: `tall` hangs at the top and grows down to the foot, `over` stands at the foot like `bottom`, but a list goes on under it (`Logic/Screen.cs`).
- **Layers**: `KitScreen.Open(..., layer: 20)` lies over every lower one, whenever it was opened. `ListAt` is how far a list was pushed
  up. `Held` on an element: it stood there already, on the screen before, so it does not come in again.
- **Tests of scenes**: `Tests/Finger.cs` taps and reads parts, `Tests/TestGlass.cs` puts a scene on the glass of another phone.
- **Frames** (T-250, `KitTests`), all of one family of metal (`Art/UiKit/Paint~/metal.py`): cells, rows and boxes have one thin edge. Color stands only in a band behind the name, strongest at the left and above, and runs out into a nearly black blue body; longer text has a darker inset, and the edge is a thin line of metal. A `panel` with a title has such a band too, and with `form` head a narrow one. Frames, head, foot and grounds are one dark blue steel (`STEEL_` in `shine.py`). Buttons are enamel with a lit rim, a shadow and a `_down` picture: they glow at the upper third and the foot and are darker where the letters stand. The way back is the brightest blue, an ordinary one a quieter blue, `magic` violet for summoning alone; orange and gold are for the main call; gold is only for "press here" and round what is chosen.
  Windows (`pop-up`, with a stone at the top) and large `panel`s have the one rich frame. The one main call of a page has end pieces of the same metal (`call-main`), or a ring with gems when it is round: `Jewel` finds it, the largest `main-button` outside a list, of two alike the last one. Nothing lies on its end pieces. No page asks for it.
- **Letters**: title, button, text, small. Small words in a box of the kit are bare, words on a picture keep the outline of their role (`Under`, `Piece.Bare`). Titles, buttons and values keep it everywhere (`Role.Firm`), their color falls to another one at the foot (`Role.Fall`), and a value leans when it is a number (`Role.Slant`), and a star or an orb under a number is a picture too. `hp`, `atk`, `def` are the roles for those three values, and `count` is for a label with its number ("Battles 3"): they stand on a colored mark (`Role.Mark`).
- **The color of a page** stands under `page` in `look.json`, by the name of its class. A new page needs a line there. The title and the bands have it, no body; a row says with `tint` how things stand (new `danger`, done `button`, shut `off`), and the page of a hero has the color of his element (`element_fire`). Plates and colors are painted by `Art/UiKit/Paint~/calm.py` and over it `shine.py` (T-282): change them there, not by hand, and run `calm.py`, which calls the other.
- **States**: Normal, Pressed, Disabled, Loading, Selected, New. Every part has all six. Disabled and Loading take no taps.
- **Frame of the menus**: mark top bar, bottom bar and tabs with `"still": true`, then they stand while pages change.
- **Swipe**: `"swipe": "Team"` on every part that a finger may go over to turn the page. They still take taps, also in a list that
  moves up and down. A picture (`art`) takes a tap or a swipe where its `hit` says so: nothing else may lie there.
- **A picture that turns**: `"turn": 30` on an `art`, degrees around its middle, clockwise. Its place, its tap area and `tools/ui` do not turn. Keep it at 0
  for a player who has "Less shaking" on.
- **A rope**: `"pull": true` on a part that a finger pulls down. `Slid` says how far below its start the finger is, and 0 when it
  lets go; the tap comes after that. Not in a list, which would walk too.
- **A list with a button in each row**: `list-row` with form `button`, or `stage-row`, and the button as an element of its own on top. Form `still`: a row that takes no taps, among others that do.
- **A row that ends in a sentence**: `list-row` with form `words`. `"text3"` gets two lines there; without the form it has room for a number.
- **Rows that walk**: `Change` with another rect moves a row of a list, and another picture or tint is only painted over: nothing is
  built. `Game.Menu.LongList` makes a list of a thousand out of a few rows with it. Another state or a sign more builds that row again.
- **Five beside each other**: `unit-card` with form `list`, 168 x 168: element, level, orbs, `"on"` for the lock. `item-card` takes `"on"` too.
  In a list these cards always have room for all their signs, so that a card that walks is never built again.
- **Chosen out of many**: a card in the state `Selected` with a `"text3"` says that word across its middle. The role `full` is for MAX beside a value.
  `icon_before` and `icon_next` are a pair; `icon_back` is the sign for going back.
- **A button that cannot be used now** has `"tint": "off"`: it looks dull, and a tap still says why. It is heard as a refusal; with `"leads": true` as a tap, for one that leads to what is missing. `Disabled` takes no taps. A `unit-card` in the form `list` does the same: face and frame go dark. In the form `still` it looks like `team` and only shows.
- **Standing before a strip**: `unit-card` with form `stand` is a figure on a lit platform without a box, `Units/Logic/TeamStrip.cs` makes the strip behind it. A `currency-chip` with form `info` has the sign for a word about it instead of a plus.
- **Another look**: a folder `Resources/Looks/[name]` with `look.json` and `Pictures`. What it leaves out comes from Plain. The tests
  wear one, `Tests/Resources/Looks/Tiny`. Drop a better picture with the same name into `Art/UiKit` and every screen has it.
- **Painted plates**: every picture is gray and gets the color of its tint. A look may also bring one painted in full color, which is drawn as it is:
  `[picture]-[tint]` for one color (`button-heal`, `card-element_fire`), and `[plate]-[icon]` for one sign (`button-arena`, `disc-map`, `tab-home`), which has the
  sign painted in, so the sign is not drawn again. `_down` and `_flat` come last. Each needs its line under `slice` in `look.json`, or it is not found. What a screen
  tints itself while it runs (`BattleOverlay`, effects) does not look for them, so the colors in `look.json` stay real colors: hits and cut-ins shine in them.
- **Portraits** (`face`) are square, with the middle of the head at 49 of 100 from the top and the head 34 high. Every card covers its place with them, so no head is cut off.
- **Larger words** (`Logic/Larger.cs`, spec 14.4): a page does nothing for them. A list that a finger moves and a pop-up get up to 1.3 times as
  high, and then each word is as large as the player wants, or as its place lets it be, never smaller than drawn. So give words the whole place
  they may have, put long ones in a list, and let no two texts share a place: they stay small then. `ListAt` stays in units as drawn.
  `client/Dotnet/Tests/LargeTextTests` runs every test that writes a page for the preview with the largest words: a new page is in it by itself.
- **A picture that words stand on**: `art` with form `plate` and a line under `slice`. It gets taller with its list for larger words. Any other picture keeps its shape.
- **Shapes of the elements**: a thing whose `tint` is `element_...` (`item-card`, or `art` with an `icon_`) gets the badge of the element in a corner when the
  player wants it. Any other picture in such a color is red in `client/Dotnet/Tests/ShapeTests` until its badge or its reason is there.
- **A finger outlives its screen, but only for what it pressed** (T-278): when the same page is opened anew, `Layer` lets the screen before keep its fingers until the next one is built, and then hands them over (`LiveScreen.HandTo`, `Hand.Take`): same part, same start, same time. When it lifts, `Element.SaysTheSame` asks whether the button is still what it was when the finger came down: `Target`, `Means`, words, price, picture, dull or not. Else it does nothing, also where the page only changed in place: "Ready" that became "Start" is another button.
  For a page: what stands at a numbered place (`Card/3`) says whose it is in `Means`, or a press on it does not outlive a change (`LostPressTests.NoPageLosesAPress` demands it of every page). `MenuPage.Target` says what all of its buttons are about, if that can change (the hero, the team, how many); `MainMeans` what the main button takes, if its word does not say it. `Follows`: two places between which a thing goes by itself, as an offer of Home; the finger follows it. `Runs`: the second line is a time that runs down. `Lives`: the picture is one of several drawings of the same figure.
- **Fingers**: what is smaller than 144 x 144 (48 dp on a phone 360 wide) is hit beside its edges too, up to the middle to the next one: `Touches`. No page does anything for it. What is still smaller stands in `TouchesTests.Smaller` with its reason.
- **Nothing got lost**: `Preview~/lost.py <shots of main> <shots of the branch>` names each piece that stood on a page before and is gone now. For a change of the kit that must take nothing away (T-282).
- **Contrast without Unity**: `ReadableWords.Of(pieces, look, pushed up)` in `Tests/Logic` says how well each word stands out in its weakest row: on its outline, its
  plate or the brightest backdrop, and under what lies over it. `EveryWordOnAutoIsReadable` asks it at every place of a list. A fade over words needs it.
- **On a phone**: a development build, Art Lab on Home, then Parts. A build for players has none of it (`ArtLab/`).
- **New picture or part**: pictures are drawn by `node Preview~/preview.mjs pictures`, parts are built in `Logic/Parts.cs`. A new part
  needs a line in `gallery.json`, or `GalleryTests` goes red.
- **See it without Unity**: `dotnet test client/Dotnet/Tests --filter FullyQualifiedName~UiKit` writes the pieces, then
  `node Preview~/preview.mjs shots [folder]` draws every page with a browser, and `tools/ui` can check that folder. `Largest` as the look shows the largest words, and an expression after it only the pages it fits. It is the same
  layout and the same pictures, but not Unity's own drawing.

## Pictures: one line for each screen

Unity draws every registered screen after each merge, on three sizes, for `tools/ui` and for people (`client/README.md`, "Pictures of every screen"). In
the tests of your own feature, with `"Game.UiKit.Tests"` in their asmdef, and in no shared file:

```csharp
[UnityTest, Category(Captures.Category)] public IEnumerator HomePicture() => Captures.Of("home", OpenHome);
```

- `OpenHome` is your `IEnumerator`: it loads the scene and ends when the screen stands. It is called once, and then the same page is
  drawn in the three sizes, with every clock of the game stopped. A fight says `eachAnew: true` and is opened for each size. Whoever lays screens out by the size of the glass is an `ILooksAgain`: he is asked between the sizes, or a small phone is drawn with the page of a tall one.
  Wait with an end, never `while (!ready)`: a test has three minutes.
- All `KitScreen`s of the scene are found, brought to rest and measured together. What moves by itself, such as a fight, you hold still.
- **Its name is a new line in `client/ci/screens.txt`** (sorted), or `UnityJobTests.NoPictureIsLost` goes red. What it costs: `client/README.md`.
- The menus remember the page from one test to the next as long as the phone is the same one, and in the frame in which a page is drawn anew it is deaf.
  So go Home first and tap until the next page is there: `Go` and `OpenHome` in `Home/Tests/HomeSceneTests.cs`.
- The pages of the gallery are called `sample-home` and so on. Two tests that write the same name overwrite each other.
- Another state: a second line with the same name and `state: "loading"`, `"empty"`, `"error"` or `"locked"`.
- `exceptions:` is the list of `captures.json` in `tools/ui/README.md`, each with its reason.
- A scene without a `KitScreen` gets its picture too, but nobody measures it. The example is `BattleView/Tests/BattleSceneTests.cs`.
- Made-up players only. Everybody can download the pictures.
