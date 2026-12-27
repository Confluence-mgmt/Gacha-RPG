## T-100 What the app keeps on the phone is private

**User:** Nobody reads their birth month, purchases or fights from the files of the phone, and no copy goes into a cloud backup

**Lane:** serial

**Read:** This file, `client/Assets/Game/HandOver/README.md`, `client/Assets/Game/Boot/README.md`, `client/Assets/Game/Net/README.md`

**Borrows:** T-007, T-089, T-090, T-092

**Owns:** The one place that names the folder (`client/Assets/Game/App/`), each line that says `persistentDataPath`, the settings for backup of both phones

**Stays out of:** What is written in the files, the secret in Keychain and Keystore

**Blocked by:** T-090, T-092

**Done when:**
1. Every file the app keeps lies in the folder of the app that no other app, file manager or cable reaches: on Android `getNoBackupFilesDir`, on iOS a folder that is left out of the backup. One place in the code names it → `PhoneFolderTests.OnePlaceNamesTheFolder`
2. No code beside that place says `persistentDataPath` → `ProjectRulesTests.NobodyElseNamesTheFolder`
3. A phone without that folder, or one that cannot write there, starts as it does today with a full phone → `PhoneFolderTests.AFolderThatIsNotThere`
4. After a restore of the phone from a backup the app starts clean, asks nothing twice that the server knows, and makes no second account by mistake while the secret came along → `PhoneFolderTests.AfterARestore`
5. Everything that has to go with a deleted account still goes → `StartFlowTests.EveryPlaceOnThePhoneIsKnown`
6. The Java part of the hand-over (T-090) runs in the check against stand-ins of our own for the Android classes: whole, cancelled, over a longer file, a place without "wt", a slow place, the app ended → `HandOverJavaTests.EveryEnd`

**Must-hold:** 1, 4

**Notes:** Found by the builder of T-090. Unity's page on `persistentDataPath` calls the folder public on Android, and iOS backs it up. The secret of the account is not concerned. Nothing is live, so no old files have to move. Before the first real player (T-070). Check Unity's, Android's and Apple's pages for the versions the project sets.
