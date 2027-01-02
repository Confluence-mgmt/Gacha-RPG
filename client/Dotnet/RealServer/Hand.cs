using System.Globalization;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Home;
using Game.Menu;
using Game.Quests;
using Game.Results;
using Game.Sim;
using Game.Story;
using Game.SummonScreens;
using Game.UiKit;
using Element = Game.UiKit.Element;

namespace Game.Client.RealServer;

/// <summary>What a player does with a phone, step by step.</summary>
public static class Hand
{
    /// <summary>From the first start to Home: the first fight, the scene, a hero, the free summon, 1-1 to 1-3 with one level and one item between them.</summary>
    public static void FirstSession(this Phone phone)
    {
        phone.Until(() => phone.HasFight, "the first fight");
        phone.Fight();
        phone.Until(() => phone.Desk.PopUp is ScenePopUp, "the scene");
        phone.ReadScenes();
        phone.Until(() => phone.Has("Hero/u08"), "three heroes");
        phone.Tap("Hero/u08");
        phone.Tap("Go");
        phone.Tap("Yes");
        phone.Until(() => phone.Sees("Portal"), "the portal");
        phone.Tap("Chances");
        Assert.True(phone.Desk.PopUp != null, "no chances: " + phone.Where);
        phone.Tap("Close");
        phone.Tap("Go");
        phone.SeeReveal();
        phone.Tap("Go");
        phone.Tap("Yes");
        phone.Until(() => phone.Desk.Player.Team.Count > 1 && phone.Sees("Member/" + phone.Desk.Player.Team.Count), "a team by itself");
        // Eleven draws from seven heroes: about one player in 750 gets no more than two others by them.
        Assert.Equal(Math.Min(4, phone.Desk.Player.Units.DistinctBy(u => u.Unit).Count()), phone.Desk.Player.Team.Count);
        phone.Battle("Go");
        phone.Until(() => phone.Sees("Level/Now"), "books of the first battle");
        phone.Tap("Go");
        phone.Until(() => phone.Sees("Item/Name"), "an item that fits");
        phone.Tap("Go");
        phone.Until(() => phone.Sees("Stage"), "the next battle");
        phone.Battle("Go");
        phone.Until(() => phone.Desk.Player.Progress.Next.Stage == "s1_3" && phone.Has("Go"), "1-3");
        phone.Battle("Go");
        phone.Until(() => phone.Sees("Says"), "what Auto does");
        phone.Tap("Go");
        phone.Until(() => phone.Desk.Page is HomePage, "Home");
        phone.GoHome();
        Assert.Equal(SessionStep.Finished, phone.Desk.Player.Progress.Session.Step);
    }

    /// <summary>Battle, and the scene that comes with it where the stage has one: its end leads into the fight (T-267).</summary>
    public static void TapBattle(this Phone phone)
    {
        phone.Tap(MenuFrame.Main);
        phone.ReadScenes();
        phone.Settle();
    }

    public static void ReadScenes(this Phone phone)
    {
        for (var i = 0; i < 400 && phone.Desk.PopUp is { } box && IsScene(box); i++)
        {
            phone.Pass(1);
            if (phone.Desk.PopUp is ScenePopUp) phone.Tap("Anywhere");
        }
        Assert.False(phone.Desk.PopUp is { } still && IsScene(still), "the scene has no end: " + phone.Where);
    }

    /// <summary>A scene, or the breath after it in which the page takes no tap yet.</summary>
    private static bool IsScene(MenuPopUp box) => box.GetType().Namespace == typeof(ScenePopUp).Namespace;

    /// <summary>Opens the portal and sees all that comes out.</summary>
    public static void SeeReveal(this Phone phone)
    {
        phone.Until(() => phone.Desk.PopUp is RevealPopUp, "the portal");
        phone.Tap("Open");
        phone.Until(() => phone.Desk.PopUp is not RevealPopUp portal || portal.AllStand && phone.Has("Close"), "what came out", 120);
        if (phone.Desk.PopUp is RevealPopUp) phone.Tap("Close");
    }

    /// <summary>Taps the button that begins a fight, plays it on auto and reads its result.</summary>
    public static BattleOutcome Battle(this Phone phone, string button = MenuFrame.Main)
    {
        phone.Tap(button);
        // The scene before it, and what the page still asks for. Until gives a slow machine its time.
        phone.Until(() => phone.HasFight || phone.Desk.PopUp is ScenePopUp, "the fight");
        phone.ReadScenes();
        phone.Until(() => phone.HasFight, "the fight");
        var end = phone.Fight();
        phone.ReadResult();
        return end;
    }

    public static void ReadResult(this Phone phone)
    {
        for (var i = 0; i < 60 && phone.Desk.Page is EndPage; i++)
        {
            phone.Pass(2);
            if (phone.Has("Ok")) phone.Tap("Ok");
            else if (phone.Has("Next")) phone.Tap("Next");
            else if (phone.Has(EndPage.Anywhere)) phone.Tap(EndPage.Anywhere);
            phone.Settle();
        }
        Assert.True(phone.Desk.Page is not EndPage, "the result stays: " + phone.Where);
    }

    /// <summary>To Home, by the back gesture of the phone.</summary>
    public static void GoHome(this Phone phone)
    {
        phone.Settle();
        for (var i = 0; i < 40 && (phone.Desk.PopUp != null || phone.Desk.Way.Depth > 1); i++)
        {
            phone.Settle();
            if (phone.Desk.Page is EndPage) phone.ReadResult();
            else if (phone.Desk.PopUp is LoginPopUp && phone.Has("Claim")) phone.Tap("Claim"); // the reward of the day comes by itself
            else phone.Desk.BackPressed();
            phone.Settle();
        }
        Assert.True(phone.Desk.Page is HomePage && phone.Desk.PopUp == null, "no way home: " + phone.Where);
    }

    /// <summary>A button of Home. What opens by itself there, such as "Now open for you", is read and closed first.</summary>
    public static void FromHome(this Phone phone, string button)
    {
        for (var i = 0; i < 5; i++)
        {
            phone.GoHome();
            phone.Pass(1.5f);
            if (phone.Has(button)) break;
        }
        phone.Tap(button);
    }

    /// <summary>All that lies in the mail.</summary>
    public static void TakeGifts(this Phone phone)
    {
        phone.GoHome();
        phone.Desk.Refresh(); // the app came back to the front
        phone.Settle();
        phone.FromHome("Gifts");
        for (var i = 0; i < 20 && phone.Has("All") && phone.Own.Single(e => e.Id == "All").Tint != "off"; i++) phone.Tap("All");
        phone.GoHome();
        Assert.Equal(0, phone.Desk.Player.Box.MailWaiting);
    }

    /// <summary>The best free items for the team, by one button. Where nothing better is free, it says so.</summary>
    public static void WearTheBest(this Phone phone)
    {
        phone.FromHome("Tabs/Units");
        phone.Tap("Columns");
        phone.Tap("Auto");
        if (phone.Desk.PopUp is MessagePopUp) phone.Tap("Close");
        phone.Tap("Finish");
    }

    /// <summary>This hero in a list of all of them, wherever in it.</summary>
    public static bool TapCard(this Phone phone, UnitInfo unit)
    {
        for (var at = 0f; at < 40_000; at += 300)
        {
            if (phone.Own.FirstOrDefault(e => e.Id.StartsWith("Card/") && Parts.Answers(e) && e.Text == "Lv " + unit.Level.ToString(CultureInfo.InvariantCulture) && e.Art == Game.Units.UnitCards.Face(unit.Unit)) is { } card)
            {
                phone.Tap(card.Id);
                return true;
            }
            phone.Push(at);
        }
        return false;
    }

    /// <summary>Each of the team gets the books that fit, as "Use what I have" lays them down.</summary>
    /// <returns>How many got a level.</returns>
    public static int Grow(this Phone phone)
    {
        var grown = 0;
        foreach (var unit in phone.Desk.Player.Team.ToArray())
        {
            phone.FromHome("Tabs/Units");
            phone.Tap("Units_enhance");
            var before = phone.Desk.Player.Unit(unit.Id)!.Level;
            if (!phone.TapCard(phone.Desk.Player.Unit(unit.Id)!)) continue;
            for (var i = 0; i < 12; i++)
            {
                if (!phone.Has("Fill") || phone.Own.SingleOrDefault(e => e.Id == "Line/0/Now")?.Text?.Split('/') is [var now, var cap] && now == cap) break; // then it would go on with boosts
                phone.Tap("Fill");
                if (phone.Desk.PopUp != null || !phone.Has(MenuFrame.Main) || phone.Own.Single(e => e.Id == MenuFrame.Main).Tint == "off") break;
                phone.Tap(MenuFrame.Main);
                if (phone.Desk.PopUp != null) break;
            }
            if (phone.Desk.Player.Unit(unit.Id) is { } after && after.Level > before) grown++;
        }
        phone.GoHome();
        return grown;
    }

    /// <summary>On with the story by the one button of Home, as long as it leads there.</summary>
    /// <returns>Why it stops.</returns>
    public static string Story(this Phone phone, Action<string> log, Func<bool>? enough = null, int losses = 3)
    {
        for (var lost = 0; ;)
        {
            phone.GoHome();
            var next = phone.Desk.Player.Progress.Next;
            if (enough?.Invoke() == true) return "enough";
            if (next.Kind != NextKind.Story) return $"what comes next is {next.Kind} {next.Stage}";
            phone.FromHome("Continue");
            phone.ReadScenes();
            phone.Settle();
            phone.UpToTheFight();
            if (phone.Desk.Page is not PreparePage) return $"{next.Stage}: Continue leads to {phone.Where}";
            phone.TapBattle();
            if (!phone.HasFight) return $"{next.Stage}: no fight. {phone.Where}";
            var began = phone.Seconds;
            var end = phone.Fight();
            var seconds = phone.Seconds - began;
            phone.ReadResult();
            log($"{phone.Fought} {end} {seconds:0} s, rank {phone.Desk.Player.Rank.Rank}, team {string.Join(" ", phone.Desk.Player.Team.Select(u => u.Unit + ":" + u.Level))}, energy {phone.Desk.Player.EnergyAt(phone.Desk.Now).Points}");
            if (end == BattleOutcome.Victory)
            {
                lost = 0;
                continue;
            }
            if (phone.Fought == next.Stage && ++lost >= losses) return $"{next.Stage} is lost {lost} times";
            log($"grown: {phone.Grow()}");
        }
    }

    /// <summary>Wakes a hero who stands at the highest level of five stars.</summary>
    public static void Awaken(this Phone phone, long unit) =>
        Assert.True(phone.TryAwaken(unit), $"not awake: {phone.Desk.Player.Unit(unit)!.Tier}. {phone.Where}");

    /// <returns>False: something is missing, and the page says what.</returns>
    public static bool TryAwaken(this Phone phone, long unit)
    {
        phone.FromHome("Tabs/Units");
        phone.Tap("Units_evolve");
        var hero = phone.Desk.Player.Unit(unit)!;
        Assert.True(phone.TapCard(hero));
        phone.Tap(MenuFrame.Main);
        while (phone.Desk.PopUp != null && phone.Has("Yes")) phone.Tap("Yes");
        return phone.Desk.Player.Unit(unit)!.Tier == (int)Config.Tier.Awakened;
    }

    /// <summary>A giant, alone, from Home over Exploring.</summary>
    public static BattleOutcome Giant(this Phone phone, string stage)
    {
        phone.FromHome("Exploring");
        phone.Tap("Pages/giants");
        phone.Tap("Giant/" + stage);
        phone.Tap("Stage/" + stage);
        if (phone.Has("Alone")) phone.Tap("Alone");
        return phone.Battle();
    }

    /// <summary>Eleven at once on this banner, as often as said.</summary>
    public static void Pull(this Phone phone, string banner, int times = 1, string button = "Multi")
    {
        phone.FromHome("Tabs/Summon");
        phone.Tap("Banner/" + banner);
        for (var i = 0; i < times; i++)
        {
            phone.Tap(button);
            phone.Tap("Yes");
            phone.SeeReveal();
        }
    }

    /// <summary>As somebody who shares: each of the team gets a fourth of all books, one after the other.</summary>
    public static void GrowTogether(this Phone phone)
    {
        var team = phone.Desk.Player.Team.ToArray();
        for (var place = 0; place < team.Length; place++)
        {
            var books = phone.Desk.Player.Goods.Where(g => g.Key.StartsWith("xp_")).ToDictionary(g => g.Key, g => g.Value);
            if (books.Values.Sum() == 0) break;
            phone.FromHome("Tabs/Units");
            phone.Tap("Units_enhance");
            if (!phone.TapCard(phone.Desk.Player.Unit(team[place].Id)!)) continue;
            phone.Tap("Place/0");
            foreach (var card in phone.Own.Where(e => e.Id.StartsWith("Card/") && Parts.Answers(e) && e.Tint != "off").Select(e => (e.Id, Have: long.Parse(e.Text!.Replace(",", ""), CultureInfo.InvariantCulture))).Take(5).ToArray())
            {
                var share = card.Have / (team.Length - place);
                if (share == 0) continue;
                phone.Tap(card.Id);
                for (var i = 1; i + 10 <= share; i += 10) phone.Tap("Ten");
            }
            phone.Tap(MenuFrame.Main);
            if (phone.Desk.Page is not Units.MaterialPage && phone.Own.Single(e => e.Id == MenuFrame.Main).Tint != "off") phone.Tap(MenuFrame.Main);
        }
        phone.GoHome();
    }

    /// <summary>A stage of the first world that is won already, from the list of its place.</summary>
    public static BattleOutcome Stage(this Phone phone, string stage)
    {
        phone.ToStage(stage);
        return phone.Battle();
    }

    /// <summary>To its page with the button Battle.</summary>
    public static void ToStage(this Phone phone, string stage)
    {
        phone.FromHome("Quests");
        for (var i = 0; i < 6 && !phone.Has("Stage/" + stage); i++)
        {
            while (phone.Desk.Page is not MapPage && phone.Desk.Back()) phone.Settle();
            phone.Tap("Chapter/" + stage[1]);
            var number = int.Parse(stage[(stage.IndexOf('_') + 1)..], CultureInfo.InvariantCulture);
            foreach (var place in phone.Own.Where(e => e.Id.StartsWith("Place/")).Select(e => e.Id).ToArray())
            {
                phone.Tap(place);
                if (phone.Has("Stage/" + stage)) break;
                if (phone.Desk.PopUp != null) phone.Tap("Close");
                else phone.Tap(MenuFrame.Back);
            }
        }
        phone.Tap("Stage/" + stage);
        phone.ReadScenes();
        phone.Settle();
    }

    /// <summary>After a defeat the glowing button leads to the books first, and before a hard fight to Auto equip. Here too he only taps the main button, up to the page with Battle.</summary>
    public static void UpToTheFight(this Phone phone)
    {
        if (phone.Desk.Page is Equip.ColumnsPage)
        {
            string Main() => phone.Own.Single(e => e.Id is "Auto" or "Finish" && e.Part == "main-button").Id;
            Assert.Equal("Auto", Main()); // whatever this phone thought: the server says too that it does something
            phone.Tap("Auto");
            phone.Until(() => Main() == "Finish", "everything is put on");
            phone.Tap("Finish");
            phone.ReadScenes();
            phone.Settle();
        }
        for (var i = 0; i < 6 && phone.Desk.Page is Units.EnhancePage; i++)
        {
            phone.Tap(MenuFrame.Main);
            if (phone.Desk.PopUp is not Units.ShareBooksPopUp) continue;
            phone.Tap("Share");
            phone.Settle();
            phone.Tap(MenuFrame.Close);
        }
    }

    /// <summary>
    /// Somebody who only ever taps the one glowing button of Home, grows nobody by himself and reads nothing: up to this stage, and there so many tries.
    /// Each try begins at Home again, so whatever the button leads to by then is what he gets.
    /// </summary>
    /// <returns>Of each try whether it was won. Shorter than asked: the button led somewhere else than into a fight, or it was won and he is past it.</returns>
    public static List<bool> FollowTheGlow(this Phone phone, string stage, int tries)
    {
        var ends = new List<bool>();
        for (var fights = 0; fights < 60 && ends.Count < tries && !ends.Contains(true); fights++)
        {
            phone.FromHome("Continue");
            phone.ReadScenes();
            phone.Settle();
            phone.UpToTheFight();
            if (phone.Desk.Page is not PreparePage) break;
            var won = phone.Battle() == BattleOutcome.Victory;
            if (phone.Fought == stage) ends.Add(won); // the way there may lead by the Practice Yard
        }
        phone.GoHome();
        return ends;
    }
}
