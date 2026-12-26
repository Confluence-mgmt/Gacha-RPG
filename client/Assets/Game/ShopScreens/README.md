# Shop, menu pages, friends, guild and town

Three folders of one ticket: `ShopScreens`, `MenuPages`, `Town`. How a screen is made and tested: `Menu/README.md`. The recording and its
frames are not in the repo; the seconds are those of the full tour. Our captures for the comparison are made without Unity: run the tests
(`--filter "FullyQualifiedName~ShopScreens|FullyQualifiedName~MenuPages|FullyQualifiedName~Game.Town"`), then
`node client/Assets/Game/UiKit/Preview~/preview.mjs shots [folder outside the repo]`.

## Beside the recording

| Capture | Second | The same | Not the same, and why |
|---|---|---|---|
| `Shop` | 386 to 393 | dark head with one button at the left and the two counts of crystals, a pill with the name of the group, a wide card, arrows at both sides, dots, a line, step from group to group | Two buttons of the head and the large banner sell for real money: not there, their room is free. The card is drawn from what the server says (things, how often, price, end), because we have no painted offers |
| `Shop-buy`, `Shop-room` | - | not shown there | a question before anything is paid |
| `Menu-Menu` | 454 to 457 | width, height, step and order of the buttons, the first one's place, no Back | Help, moving the account and gift codes: the server has none, their rooms stay free. Personal data stands at the end. Credits, licenses and back to the title are not there yet either |
| `Menu-Player` and the other pages behind it | - | not shown there | rows and panels of the kit |
| `Town`, `Town-2` | 296 to 310 | each house, its name and the arrows at the same share of the picture, no top bar, no title, no Back, the parts slide sideways | plain buttons until the town is painted. The third part of the recording has no house of ours. Mines and diner come after launch: no button, no name. No red mark at the shrine: the server has nothing that waits there |
| `Town-Forge`, `Town-Alchemist`, `Town-Shrine`, `Town-Craft` | - | not shown there | long list with a row for each thing, a question before anything is paid |

`ShopPictureTests`, `MenuPagesPictureTests` and `TownPictureTests` hold these places on three kinds of glass. The pictures out of Unity
come from the three `...SceneTests` after each merge.

## Rules worth knowing

- **OpenShops** has all open shops with all their lines. It hides a shop the moment it closes, and asks again once, some time within
  30 seconds, because many phones see the same end. A page calls `Closed` and `Due` in its `Tick`.
- **BuyPopUp** is the only way to buy, also in the town. What the player saw goes back as `Seen`. Another price, other things or something
  else instead are laid over the box as a message, and the player taps anew. It says how much is missing for the chosen number, "Most"
  goes to what the player can pay, and it stays while it is being paid. What did not fit into the box is said after it.
- **The shop** shows every open shop. One that only sells room in the box stands behind the button at the top. **The alchemist** has the
  exchanges that never end, **the shrine** those that do. Nothing that costs crystals is an exchange. No id of a shop is written down here.
- **The forge** asks the server for each count what it would do, and gives the mark of that answer back. While it waits nothing can be made. Another price for the same count is said, as in BuyPopUp.
- **Guild house** and **Arena** open the places `Guild` and `Arena`, whoever brings them.
- **SurePopUp** before anything that is gone for good. Its yes is deaf for 0.8 s, so a double tap never says yes.
- **SocialPage** asks for the month of birth when it is open, and shows a closed door once, without lists and without asking again.
  Other players are a number of six digits, as the server gives it. Nothing here shows an id.
- **Here** tells the server that the player is there, as often as the server wants, from the Home scene.
- **After the account is deleted** `GameConnection.IsSignedOut` is true: token and secret are forgotten, nothing is sent and nothing logs
  in, whoever asks (Here, coming back to the front, the page below). The connection finds it out from the answer, or when that one was
  lost and the session is gone, before any login; also a call beside a deletion that is still under way logs nobody in. `MenuDesk`
  then opens the place `SignedOut` (`GonePopUp`) by itself, wherever the player is, and the start screen stays away (`StartFlow`).
  Only its button "New game" ends it. When that login gives the same
  player, the deletion had never arrived, and the player is told. After the app was closed Boot still logs in by itself: T-089.
- **The month and year of birth** are nowhere on the phone but in memory: until the server has answered, so that a repeat has the same
  bytes, and at the longest as long as the app runs. When the app ends before, the question is simply open again. The age band that the
  server gives is not kept for a new installation yet (T-089).
- **The file with the own data** cannot be asked for in the app yet, the page has no row for it. The player has to choose where it goes,
  and that needs the window of the phone (Android `ACTION_CREATE_DOCUMENT`, the share sheet of iOS): T-090. The asking and loading in
  `PersonalDataPage` is done and tested; T-090 sets `PersonalDataPage.Save`. Nothing is written or copied until then.
- **Options that are not shown**, because no screen reads them yet: the size of the letters (`ComfortSettings.TextScale`) and the elements
  by their shape (`ElementShapes`). Whoever reads one of them first puts its row into `OptionsPage`; the words are there.
- **Typing** is the keyboard of the phone; on a computer the real one.
