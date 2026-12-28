namespace Game.Boot
{
    /// <summary>Every text of these screens, by its id in /strings. A test looks up all of them.</summary>
    public static class TextIds
    {
        public const string Title = "boot.title";
        public const string Connecting = "boot.connecting";
        public const string LoggingIn = "boot.logging_in";
        public const string OfflineTitle = "offline.title";
        public const string OfflineBody = "offline.body";
        public const string Retry = "offline.retry";
        public const string UpdateTitle = "update_required.title";
        public const string UpdateBody = "update_required.body";
        public const string UpdateButton = "update_required.button";
        public const string TroubleTitle = "trouble.title";
        public const string TroubleBody = "trouble.body";
        public const string SecretLaterTitle = "secret_later.title";
        public const string SecretLaterBody = "secret_later.body";
        public const string SecretLaterGiveUp = "secret_later.give_up";
        public const string SecretLostTitle = "secret_lost.title";
        public const string SecretLostBody = "secret_lost.body";
        public const string SecretLostBodyClosed = "secret_lost.body_closed";
        public const string SecretLostPlayer = "secret_lost.player";
        public const string SecretLostStartNew = "secret_lost.start_new";

        public const string Start = "boot.start";
        public const string GoOn = "boot.go_on";
        public const string GoneTitle = "account_gone.title";
        public const string GoneBody = "account_gone.body";
        public const string UnsureLastDay = "boot.last_day";
        public const string UnsureTitle = "account_unsure.title";
        public const string UnsureBody = "account_unsure.body";
        public const string UnsureDay = "account_unsure.body_day";
        public const string StillThereTitle = "still_there.title";
        public const string StillThereBody = "still_there.body";
        public const string StillThereDay = "still_there.body_day";
        public const string StillThereDelete = "still_there.delete";
        public const string NewGameTitle = "new_game.title";
        public const string NewGameBody = "new_game.body";
        public const string LeavingTitle = "leaving.title";
        public const string LeavingBody = "leaving.body";
        public const string LeavingNoWay = "leaving.body_no_way";
        public const string GoneTrouble = "account_gone.trouble";
        public const string PhoneLocked = "account_gone.phone_locked";
        public const string AgeYear = "boot.age_year";
        public const string AgeErase = "boot.age_erase";
        public const string Back = "boot.age_back";

        public const string FirstTitle = "boot.first_title";
        public const string FirstBody = "boot.first_body";
        public const string NewGame = "boot.new_game";
        public const string HaveAccount = "boot.have_account";
        public const string LoginTitle = "boot.login_title";
        public const string LoginBody = "boot.login_body";
        public const string NothingTitle = "boot.nothing_linked_title";
        public const string NothingBody = "boot.nothing_linked_body";
        public const string OtherLogin = "boot.other_login";
        public const string NewGameUnasked = "boot.new_game_unasked";

        // The same words as on the page in the menu: strings/text/move_account.en.json.
        public const string WithApple = "move_account.with_apple";
        public const string WithGoogle = "move_account.with_google";
        public const string MoveAccount = "menu_pages.button.linking";

        // The words of the menus for the same things: strings/text/menu_pages.en.json.
        public const string Keep = "menu_pages.keep";
        public const string Age = "menu_pages.age";
        public const string AgeMonth = "menu_pages.age_ask";
        public const string AgeBoth = "menu_pages.age_again";
        public const string AgeChosen = "menu_pages.age_chosen";
        public const string Change = "menu_pages.change";
        public const string Next = "menu_pages.next";
        public const string Send = "menu_pages.send";
        public const string Menu = "menu_pages.menu";
        public const string PersonalData = "menu_pages.personal_data";
        public const string Delete = "menu_pages.delete";

        // Beginnings: a number, a code of the server or the name of an end follows.
        public const string LoginEnds = "move_account.end.";
        public const string Months = "menu_pages.month.";
        public const string Refused = "refused.";
    }
}
