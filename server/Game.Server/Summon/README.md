# Summoning

- `SummonRules`, `SummonBanner`, `ShownBanner`: the pure rules. What is rolled and what is shown come from the same lines of `SummonBanner`.
- `SummonBook`: makes a row of `banners.json` into those rules, or says why it must never open. The server does not start with such a banner.
- `SummonService`, `SummonStore`: the calls and the only SQL that writes `pulls`, `summon_counters` and `summon_choices`. `SummonReplies` only copies.
- `BannerPromises`, `BannerShelf`: an end that players have seen never moves earlier (ruling R52). The server does not start with such a config, and one that goes live changes no banner. `banner_books` keeps the times of the newest config that a server started with. **Whoever builds the upload of a config must call `BannerPromises.KeepAsync` after it went live, as `EventPromises.KeepAsync`:** else a later end that it promised is forgotten at the next restart.
- `SummonRoller`: the one way in which pulls are rolled, given and written down. A pull for crystals and one that is paid with money (`DirectPulls/`) both go through it.
- `SummonTerms`: times and choice of each banner, and the first Luck. A banner with `closed` in `banners.json` never begins and is not checked, the log says why.

- **The hero of a limited banner** (ruling R83) is a line of his own, `PullTier.Hero` (`ratesBp.hero`): only he ends the count. Outside the rules he is what he is, a unit of 5 stars: `SummonBook.ShownAs`.
- **A unit with `standardFrom`** is in every standard banner from that moment on, without a new config. `SummonBook` puts it into `OpenBanner.Row.Pool`: read the pool there, not in the config. The version changes with it.

| What could go wrong | What holds |
|---|---|
| The banner is another one than the player saw | The pull carries the version of the page: a hash of rules, prices, group and times. Not equal: `summon_banner_changed` |
| The guarantee on the page was used up on another phone | The pull carries the number of pulls that the page showed, compared under the player's lock. Not equal: `summon_counters_moved`. The choice needs none of this: more pulls never take it away, and a second one is refused |
| Somebody guesses the names of coming banners, or counts everybody's pulls | One that has not started is `not_found`. The number of a pull counts for each player |
| It ends while the pull is on its way or waits for the player's lock | The time is looked at inside the change |
| No answer after paying | The same request again gets the first answer, also after the end or on another server |
| Two pulls with one counter | The player's lock. Behind it a unique key on `pulls` |
| A counter goes where it must not | Its key is player, kind and carry group. Banners of one group must have the same best tier |
| The day on which a hero comes to the standard banner moves later or vanishes, also after the end of the banner | The row of that banner stays in `banners.json` for ever, with `promisedFrom`. `BannerTime.CheckFollow` holds each config to the one before it: the row is there, with the same hero and no later day, at the start and when a config goes live. So nothing told is ever lost between two configs |
| A unit that joins one day breaks a banner that day | `SummonBook.Check` makes every banner as it will be on each of these days, at the start |
| Two free choices | The key of `summon_choices` is the player |
| A banner leaves the config | Only when it is over, and never when it told a day for its hero. The counter stays for the next one of the group. The history needs no config |

**A new thing that players are shown before paying** belongs into `SummonBook.VersionOf` too.
