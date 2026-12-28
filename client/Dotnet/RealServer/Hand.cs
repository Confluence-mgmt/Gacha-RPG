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
        phone.Tap("Go");
        phone.SeeReveal();
        phone.Tap("Go");
        phone.Tap("Yes");
        phone.Until(() => phone.Sees("Member/4"), "a team by itself");
        phone.Battle("Go");
        phone.Until(() => phone.Sees("Level/Now"), "books of the first battle");
        phone.Tap("Go");
        phone.Until(() => phone.Sees("Item/Name"), "an item that fits");
        phone.Tap("Go");
        phone.Until(() => phone.Sees("Stage"), "the next battle");
        phone.Battle("Go");
        phone.Until(() => phone.Desk.Player.Progress.Next.Stage == "s1_3" && phone.Has("Go"), "1-3");
        phone.Battle("Go");
        phone.Until(() => phone.Desk.Page is HomePage && phone.Has("Continue"), "Home");
        Assert.Equal(SessionStep.Finished, phone.Desk.Player.Progress.Session.Step);
    }

    public static void ReadScenes(this Phone phone)
    {
        while (phone.Desk.PopUp is ScenePopUp)
        {
            phone.Pass(3);
            if (phone.Desk.PopUp is ScenePopUp) phone.Tap("Anywhere");
        }
    }

    /// <summary>Opens the portal and sees all that comes out.</summary>
    public static void SeeReveal(this Phone phone)
    {
        phone.Until(() => phone.Desk.PopUp is RevealPopUp, "the portal");
        phone.Tap("Open");
        phone.Until(() => phone.Desk.PopUp == null, "what came out", 120);
    }

    /// <summary>Taps the button that begins a fight, plays it on auto and reads its result.</summary>
    public static BattleOutcome Battle(this Phone phone, string button = MenuFrame.Main)
    {
        phone.Tap(button);
        for (var i = 0; i < 20 && !phone.HasFight; i++)
        {
            phone.ReadScenes();
            phone.Settle();
        }
        Assert.True(phone.HasFight, "no fight began. " + phone.Where);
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
}
