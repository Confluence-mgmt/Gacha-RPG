# News, and what runs just now

| File | Does |
|---|---|
| `NewsWatch` | Asks for news, events and banners after each start, every ten minutes and when something ends. Quietly, and not at all during the first session. The page, the card and the offers read from it |
| `NewsPage`, `StoryPage` | The list and one of them. A tap opens it, and then it counts as read |
| `OpenedPopUp` | "Now open for you": what has opened since the last visit, three at a time, each with one tap to it |
| `SeenNotes` | A small file for each player on this phone: what was read, what was told. It goes with the account |
| `Looks` | The closed lists: which picture and which place a word of the server stands for |

**New news** are rows in `config/news.json` (what may stand there: its schema). They need a start of the server, no new app. They are not in the
hash that says whether a fight is the same (`ConfigFiles.OfFights`), so no fight, no old app and no unit that is lent out notices them.

**Nothing foreign**: the server sends words, never a picture, an address or code. A picture or a place that `Looks` does not know is one of ours, or no button. The kit
draws letters without markup. The config refuses anything that looks like an address (`tools/validator/NewsCheck.cs`).

**On Home**: the card `Event` is the event that ends first. While none runs it is the next one of the config, from two weeks before, and a tap says when it begins. When its time has come but the server has not answered since, it stays there without a time, and a tap leads to Exploring. Open banners, further events and the news are offers (`MenuPlaces.AddBanners`), in this order. An event that is over leads to its shop.
An offer opens its own banner, event, shop or story: those pages look at `With`.
What is over goes in that moment, by the clock of the server, also without an answer.

**What has opened**: the first look on a phone only writes down what is open, and so does the first session, which shows it itself. After that each is told once, and it is
written down before it is shown. What is switched off waits.

**See it**: run the tests (`--filter FullyQualifiedName~Game.News`), then `UiKit/Preview~/preview.mjs shots`. It looks for pictures only in the folder of the look, so copy
those of `SummonScreens` and `Story` beside them first, in a folder outside the repo.
