## T-127 Open the shop

**User:** Players in the countries we chose can buy

**Lane:** serial

**Read:** `docs/PURCHASES_AND_LINKING.md` 2.4; `docs/FOR_THE_LAWYER.md` with the answers; `config/regions.json`

**Borrows:** Our own switches and regions

**Owns:** `config/regions.json`, `server/Game.Server.Tests/OpenShop/`

**Stays out of:** everything else

**Blocked by:** T-183, T-184, T-112, T-115, T-122, T-123, T-124, T-125, T-126, T-204, the lawyer's answers, and the founder's yes

**Done when:**
1. The eight tests of spec 18.2 have one place that names them, and all are green → `EightRulesTests.AllEight`
2. The list of countries is the lawyer's; a country that is not on it is closed → `OpenShopTests.OnlyListedCountries`
3. The admin page can close buying for all or for one country at once, while purchases already paid are still booked → `OpenShopTests.CloseWithoutLosingMoney`
4. The privacy answers in both stores agree with what the app and Unity's package send; the list is in the report → `OpenShopTests.PrivacyListIsComplete`
5. The first real purchase and refund with real money, by a person, stand in the report → `OpenShopTests.FirstRealPurchaseIsBooked`

**Must-hold:** 1, 2, 4, 5

**Notes:** Opening is public and involves money: only after the founder's yes. Can be undone at once with the switch of line 3. Strict review (R11).
