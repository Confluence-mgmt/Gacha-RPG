# For the lawyer

One list for the one review before launch (spec, Phase 9). Whoever finds a question adds it here. Nothing here is legal advice.

| Question | What the game does until then | From |
|---|---|---|
| From which age (13 to 16) may a player agree to the use of their data themselves, by EU country? | One age for all, as a config value | T-062 |
| May a child under 13 play as a guest without the consent of a parent? | Plays without purchases, chat, friends and public rooms | T-062 |
| Which rights do parents have to see and delete the data of a child? | Deletion in the app, export planned | T-062 |
| Is the wait before an account is deleted (at most 28 days, can be undone) fine for Apple, Google and the law? | Built that way, the days are config values | T-062 |
| May the ledger of purchases stay without a name after deletion? | Stays, without name and login | T-062 |
| What happens to bought crystals when an account is deleted, or when a new law closes paid pulls in a country? | They end with the account. They stay, but cannot be used for paid pulls | T-062 |
| The app-store age laws of some US states | Age is asked by month and year only. The signals of the stores can be added in one place | T-062 |
| Where may players of 16 and 17 buy random items? In which countries are paid pulls allowed at all? | Closed everywhere until the list of countries is filled | T-062 |
| May we keep the country of the last visits for some days? | Yes, about 3 days, nothing finer than the country | T-062 |
| May we use the numbers of the FIDE rating table? | Only the numbers, no text | T-057 |
| Final names, terms, privacy text, patents | Working names in the strings file | spec, Phase 9 |
| May players from 13 to 15 buy anything with real money without a parent? | No purchase under 16 | T-062, R46 |
| Is "delete at once, or after 14 days with a way back" fine for Apple, Google and GDPR 12(3)? While a login at Apple or Google is linked, or was taken off and is still kept, there is no "at once", only the 14 days: whoever holds the phone may be a thief | Built that way. A deletion at once is then a case for support | T-062, R46, T-118, R94 |
| Apple tells us that a player stopped using their Apple login for the game (`consent-revoked`). Its technical note TN3194 speaks of deleting the player's data then. May we keep the game account? | It stays, and the login is kept 14 days as a way back. Only the player deletes the account | T-118, R93 |
| May we store when a player last signed in with Apple or Google? | Yes, only the last time. It shows which of two messages about the login is the newer one. It is in the export and goes with the account | T-118 |
| May the guest account be made before the age question is asked? | Yes today, with nothing personal in it | T-062 |
| How is a wrong or outgrown age band corrected, and which proof may support ask for? | Only support can do it | T-062 |
| May we sell crystals in a country where paid pulls are closed? | Yes, they cannot be used for pulls there | T-062 |
| A spending limit counted in US dollars for a player who pays in another currency | By the US price in the shop | T-062 |
| May we keep the age band of a deleted account, so that a child cannot answer again by deleting it? | The server keeps it for the device, under a hash, for a limited time | T-062 |
| Are histories of rewards and battles under a random id enough after a deletion? | They stay without name, login or device | T-062 |
| Must server logs be part of the export and the deletion? | No, they run out by themselves | T-062 |
| Is an export in English only enough? | English only | T-062 |
| Is the country from the store together with that of the connection the right measure? | Paid pulls only if both allow them | T-062 |
| Are backups of the database part of a deletion, and after how long must a deleted player be gone from them too? | They run out by themselves, the time is set with the backups | T-062 |
| Google asks for a web page where an account can be deleted without the app. What must it say? | Not built yet, it needs a web address (your step) | T-062 |
| The random id of an account tells when it was made, and histories keep it after a deletion. Does that make them pseudonymous, so that they are still personal data? | They stay, see above. The id leads to no name, login or device | T-062 |
| The list of payments keeps Apple's transaction id or Google's purchase token for ever, also after the account is deleted. We cannot see from it who paid, but the store can. May we keep it, for how long, and must the text of the deletion name it? | It stays, so that late money is recognised and nothing is given twice. The reason in the export says so | T-105 |
| The two lists of refunds (`refunds`, `refund_parts`) keep the same number of the store for ever, also after the account is deleted. `refunds` keeps it even for a purchase that we never booked, because a store can tell of a refund before the purchase reaches us, or of one that never does; then we know no player for it. May we keep them, for how long, and must the text of the deletion name them? | They stay with the list of payments, so that nothing is taken twice and a refund that is taken back can be undone. The reason in the export says so | T-108 |
| The list of pulls that were begun with money (`direct_pulls`) stays after the account is deleted: which banner with which chances was shown, and what was rolled. It leads to the payment. May we keep it, and for how long? | It stays, as proof of what was shown and that it was rolled once | T-111 |
| The page of a banner says the price of a direct pull in the money of the player, but the worst case only in pulls and in US dollars. Is that enough, or must it be in the player's money too? | US dollars, for the dearest way to buy | T-111 |
| After a refund, crystals that were already spent are owed. May crystals that a player earns by playing, or buys later, pay that debt? | Every new crystal pays it first, earned or bought. Units, items and gold are never taken | T-104, T-108 |
| The paid days of a Monthly Card that are still to come, and the unused ticket of a Starter Pack, end when the account is deleted. The page before the deletion names both. Is that enough, or is money owed for them? | They end with the account, without money back | T-110, T-183 |
| After the money for a Starter Pack went back, that player can never buy it again, because its materials and its unit stay. May we refuse that? | No second one | T-110, T-183 |
| Whoever got the money for a direct pull back, and has not paid its price in crystals yet, cannot buy another direct pull until then. Packs stay open. May we refuse that? | Refused before the store opens, with the reason | T-183 |
| Apple tells us that a parent took back the permission for a child to use the game (`RESCIND_CONSENT`, from the age laws of Texas and others). It does not say which player that is. What do we have to do, and how fast? | It is kept and shown to support. Nothing happens to any account | T-109 |
| Before a refund Apple asks how much the player has used, and Google asks for a review of a chargeback. May we stay silent? | We answer neither, and no data about the play leaves | T-109 |
| Words that support took away from a guild (name, text) stay with us as proof, also after the player who typed them deleted the account. We do not keep who typed them. For how long may we? | They stay | T-056 |
| A player who chose a name counts as a child later. May the name stay stored? | No player sees it any more, not even its owner. It stays until the account is deleted or support takes it away: until then support still sees it, and the export of the account contains it | T-164 |
| Players can report the name of another player. Must the file with the data of the reported one say that somebody reported it, when that can lead to whoever did? | The file says in general that it leaves such reports out. The one who reported finds the own reports in theirs, without the name of the other | T-174 |
| How long may we keep a report about a name after support has closed it? | 90 days, or until one of the two accounts is deleted. An open one stays until support has looked at it | T-174 |
| For support we keep on which days a login at Apple or Google was linked, taken off and came back, without the user number there, until the account is deleted. The export names the logins but leaves the days out, because support asks for them to tell the owner from a thief. May we leave them out, and may we keep them so long? | Built that way, and the export says why | T-168 |
| Apps made with Unity may send Unity some data about the phone by themselves. What must the privacy text say about it? | Reports to Unity we find are switched off where that is possible (T-008) | T-006 |


## The first ten units (R69)

| Question | What the game does until then |
|---|---|
| Ten launch units follow the function of one kit each of a known game, with our own names, texts, looks and numbers. Is the sum of them a problem, in the US, the EU and Japan? | Built that way, each with parts of its own |
| Does it get worse together with screens in the same places as in that game? | Pictures, frames, words and colours are ours |
| Are there patents on the mechanics we use (gauge, break, chains of Arts, raids), above all in Japan? | Not searched |
| May tickets, notes and old commits in a public repo name the other game and its characters? | Names stay out of the product; the repo names the game in many places |
| Our first tank is a huge northern strongman with one giant shield and bare fists, inspired by a character of another game. How far must he be from it? | Own face, hair, shield, colours, story; no picture of the other one used |
| Would Apple see 4.1 in it, and can we ask before we hand it in? | Nobody asked yet |
| The game is to be called "Fragments of Infinity". The stores hold a card game "Shards of Infinity" and a mobile RPG "Chronicle of Infinity". Is our name free enough in the US, the EU, the UK and Japan, in the classes for games, and should we register it? | Used as the working name; a web search on 27 December 2026 found no game with exactly this name |
