# Menu: the frame all menu screens stand in

Top bar, title plate, Back, main button, six tabs, quest bar, pop-ups, waiting sheet and flying rewards are here, once. A screen says
what is on it. `Logic/` is plain C# and runs in a test without Unity, `MenuRoot` and `KitGlass` put it into the Home scene.

## Add a screen: only files of your own

Nothing here, in `Home`, `App`, `Boot`, `UiKit` or in another feature's folder needs a change. A shop would be:

| What | Where |
|---|---|
| Page | `Assets/Game/Shop/Logic/ShopPage.cs`, `Game.Shop.asmdef` with `Game.App`, `Game.Menu`, `Game.Net`, `Game.UiKit`, `Game.Contracts`, `Game.Strings` |
| One line that makes it known | `Assets/Game/Shop/ShopFeature.cs` |
| Words | `strings/text/shop.en.json`, names in `strings/names/shop.en.json`, ids beginning with `shop.` |
| Stand-in answers | `Assets/Game/Shop/Tests/Logic/ShopCalls.cs` |
| Tests | `Assets/Game/Shop/Tests/Logic/`, `Game.Shop.Tests.asmdef` as that of Home |

```csharp
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
private static void Register() => MenuPlaces.Add(new MenuPlace("Shop", () => new ShopPage()) { Feature = "Shops", Mark = p => ... });

public sealed class ShopPage : MenuPage
{
    private GetShopsReply? _shops;
    public override string? Title => Desk.Words.Text("shop.title");
    public override async Task LoadAsync()                      // each time it comes up; what fails is told to the player
    {
        _shops = await Desk.Server.Service<IShopsService>().GetShops();
        Show();
    }
    public override IEnumerable<Element> Parts() { ... yield return Make.Part("Buy/" + id, "main-button", "list", 700, y, 260, 120, e => e.Text = ...); }
    public override void Tapped(string id) => _ = Desk.ChangeAsync(new BuyRequest { RequestId = Guid.NewGuid(), ... },
        (server, request) => server.Service<IShopsService>().Buy(request),
        reply => { Desk.Fly(reply.Received, id); Desk.Player.Take(reply.Received); Show(); });
}
```

- **Show** as often as you like: what is new comes in as rows do, what was there only changes, the list stays where it is.
- **LoadAsync runs while the page before still slides out** (T-251): with the first picture after the tap, after `Parts` was called once, so the answer is often there when the page comes.
  `Desk.Go`, `Desk.Back` and `Desk.Open` work in it as ever. Who turns back meanwhile drops the answer: `Stands` is false, `Covered` and `Left` are called though the page never showed.
- **Rows that wait for an answer** are called `Coming ...` and have `State.Loading`. They show only after .3 s, and then the real rows take their place without a slide.
- **Tabs and swipes** need no call: show other parts when a part `tab` outside the list was tapped and is `Selected` now, or in `Swiped`, or after a tap on `Before` or `Next`. What is gone leaves, what is new comes
  from the side of the finger (for a swipe both have the same `Swipe`), and parts with the same id stand. What a page moves itself is `Still`. `MenuDesk.Still`: a player who wants less movement.
- **A tap that was meant for the picture before does nothing** (T-281, `Haste`): what has only just come to lie under a finger takes none yet: a window, a page, what a window lay over, the row that moved up, a button
  with another word or another `Means`. After a tap that is .35 s from when the finger lifted, for what comes by itself .3 s. The same button again and again, and Back, always count. No page does anything for it, except where another
  picture comes under the same part: let its `Means` say so, as the page of a result does while its numbers run. The next line of the same story is no other thing: each tap there counts, however fast. In tests `PaperMenu.Tap` looks first, and `Hurry` is the finger that does not; in Unity `Finger.Tap` says false.
- **Measures**: UiKit/README.md. A list ends above the tabs by itself. End it with `Make.Room` so that its last row clears Back. With a main button it ends above that one: `SocialPage.EndOfList`.
- **Short lists**: `LeadsTo => "Missions"` puts a banner under rows that fill less than half of their room. The places it can lead to, with their pictures and what must be open for them: `MenuFrame.Leads`. A picture there belongs to nothing else, and no banner leads to a closed place. While it is closed the page fills itself with what belongs to it and only shows (`QuietPagesTests`, T-280): free places (`GridPage`), how there get to be more (`SocialPage.More`) or its own house (`Houses.Under`). Where one chooses what to play the story takes its turn, which is always open (`MenuFrame.LeadOr`). A picture shown higher than it was painted loses its sides: `BannerArt.MainParts` names what stays whole, and `Highest` how high that lets it get.
- **Few rows get higher** by themselves, up to `MostStretch` (a third; banners of places more). A page does nothing for it: `Placing` in the kit does it on each glass. `EmptyEnd` is red when more than a quarter of the glass stays empty at the foot.
- **The ground** (`HasScene`: none around a stage of its own) comes from the color of the page in `look.json`: `BannerArt.GroundOf`. The raid, the news and pages of mere facts keep a dark one. `LightPagesTests` measures the pages and the grounds.
- **Long lists**, five units a row and more than a screen: `LongList`, with an example in its file. Its cards walk while a finger moves
  the list, so a box of 1,000 has 60 cards. `Pushed` is how far the list was pushed up, `Change(element)` changes one part alone.
- **`Foot => MenuFoot.Dark`**: the tabs stay but are dull and do not answer, as while a team is equipped.
- **Ways**: `Desk.Go("Units", with)` to a place, `Desk.Go(page)` to a page of your own, `Desk.Open(popUp)`, `Desk.Close(popUp)`,
  `Desk.Back()`. A second tap does nothing by itself. Something runs that must not end half done: `MayLeave` says false, and the page calls `Desk.GoOn()` when it is through: the player comes to where he tapped last, a tab, a button or one step back.
- **After an answer** the player may be somewhere else: `Stands` (elsewhere `Desk.Stands(page)`) says whether this page is the one shown, or
  this pop-up is open. Ask it before a window, a way or the next step. `Show` and `Desk.Load` do so by themselves. Keep no flag of your own:
  `Left` comes only when the page is gone for good or another scene comes, `Covered` each time the player goes on, for the keyboard.
  A pop-up that pays or takes something and tells what came of it takes no tap while `Desk.Busy`. `ProjectRulesTests` looks for all of it.
- **Pop-ups**: call the button that closes yours `Close`, the gesture of the phone taps it too. While your `Parts` has none, as before the
  answer is there, the frame puts one at the foot, so nobody is locked in.
- **When something fails** you do nothing: a question that failed is one message with Retry, a change without an answer has only Retry, a
  refused one says why and the player is asked for anew. Messages wait for each other, those about a change come first.
- **Title**: the plate stands still while pages change and has the words of the next page at once. `Title` must not need an answer.
- **Time**: write how long something lasts with `Desk.Left(untilMs)`. It is written anew by itself when it changes. At the end of the day
  of the game the frame asks for the player again; offers of a day that only your page knows are yours to ask for.
- **ChangeAsync** for everything that changes something: one at a time, waits, sends the very same request again on Retry, and tells a
  refusal in the words `refused.[code of the server]`. Put yours into your own file of words. When nobody can find out any more whether
  it happened (no answer, and the request got too old), all pop-ups close, the player reads that, and everything is asked for anew. That
  is no refusal: `refused` is not called then, `lost` is. Open nothing there, it would lie over that message.
- **Value**: only what the server says. Give each answer to `Desk.Player.Take`, and the top bar and the red marks follow.
- **Off or not open yet**: `Feature` (name of the part of the server) and `Needs` on the place. The button turns dull and says why.
- **Offers on Home**: `MenuPlaces.AddBanners("Shop", desk => ...)`. **Missions**: `Missions = new[] { "summoned" }` on the place, then
  GO! of such a mission leads to it.
- **Name, Art, Line, Flag** on the place: words, picture, second line and flag of its button, when they change.
- **Is the player signed in?** `Game.App.SignIn`, never Boot. **A file that is packed along**: `Game.App.PackedFiles.TextAsync(path)`.
  Words: `Game.App.Words.LoadAsync()`, but on a page they are `Desk.Words`.
- The same word id in two files is an error that names both, in the test run and in the build.

## Places

A button is there when somebody brings its place. Nobody does, and its room stays free. `StandIn` is for a plain one until then.

| Where | Ids |
|---|---|
| Tabs | `Home`, `Units`, `Equip`, `Shop`, `Summon`, `Menu` |
| Quest bar (`Foot => MenuFoot.Quests`, `Way => Way.Fade`) | `Home`, `World`, `Shrines`, `Side`, `Exploring` |
| Home | `Gifts`, `News`, `Items`, `Starter`, `Event_missions`, `Expedition`, `Pass`, `Missions`, `Event`, `Raid`, `Quests`, `Arena`, `Exploring`, `Town`, `Join` |

`IsThere` on a place says whether this player has it: Home asks (`MenuPlaces.FindThere`) and leaves the room free.

Now there: Home, Gifts, Items, Missions, and Quests, World, Exploring (`Quests/README.md`). News and Event: `News/README.md`.

When the account is deleted the menus end, and the start screen comes in front (`Boot/README.md`).

## Test it

```csharp
using var menu = new PaperMenu(new MenuPlace("Shop", () => new ShopPage()));
menu.Server.Read("IShopsService/GetShops", () => new GetShopsReply { ... });     // Change for what changes something: it checks the RequestId
menu.Start();
menu.Tap("Tabs/Shop");
menu.Pass(500);                                                                  // milliseconds; the same on every machine
Assert.AreEqual("5", menu.Part("Row/1").Text2);
```

- `menu.Player` is a player with units, teams, goods, mail and missions behind the usual calls (`Net/Tests/Logic/FakePlayer.cs`). Your
  own calls go into an extension method in your own test folder: `player.WithShops()`. A call that the real server does not have, or
  that has another type, is an error at once.
- `menu.Hold = true` keeps answers back: what does the page show while it waits? `menu.Server.Offline`, `Accidents` and
  `FakeServer.Refused(code)`: what does it say when something goes wrong?
- `PaperMenu.Glasses`: small phone, tall phone, tablet. `menu.Place(id)` is where it stands now, with every movement.
- See it: `menu.WritePieces("Shop", "tall")`, then `node client/Assets/Game/UiKit/Preview~/preview.mjs shots [folder]`.
- In Unity: `using Game.Boot.Tests` for `TestPhone` (a signed-in player and no network), `Game.UiKit.Tests` for `Finger.Tap(id)`,
  `Finger.Part(id)` and `TestGlass`, and one line `Captures.Of(...)` for the picture of your screen. Example: `Home/Tests/HomeSceneTests.cs`.
