using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.ArenaScreens
{
    /// <summary>A fight was begun and never ended, as after the app was closed in the middle: go on with it, or give it up.</summary>
    internal sealed class OpenFightPopUp : MenuPopUp
    {
        private ArenaFightInfo? _fight;
        private long _until;
        private bool _late;

        public override async Task LoadAsync()
        {
            var open = await Desk.Server.Service<IArenaService>().GetArenaFight();
            if (!Stands) return;
            if (open.Fight != null && ArenaFights.End is { } end && end.Request.Token == open.Fight.Token)
            {
                Desk.Close(this);
                Desk.Go(new ArenaEndPage(end)); // it has ended on this phone, and only the answer is missing
                return;
            }
            _fight = open.Fight;
            _until = Desk.Now.ToUnixTimeMilliseconds() + (_fight?.FinishWithinMs ?? 0);
            if (_fight == null || _fight.FinishWithinMs <= 0) Late();
            else Show();
        }

        /// <summary>It is over meanwhile. The page asks anew, and the server says what became of it.</summary>
        private void Late()
        {
            if (_late) return;
            _late = true;
            Desk.Close(this);
            Desk.Load(Desk.Page!);
        }

        public override void Tick(float milliseconds)
        {
            if (_fight != null && Desk.Now.ToUnixTimeMilliseconds() >= _until) Late();
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Box", "pop-up", "middle", 60, 800, 960, 640, e => (e.Text, e.Text2) = (words.Text(TextIds.Open), _fight == null ? words.Text(Menu.TextIds.Wait) : words.Text(TextIds.OpenAbout, ("time", Desk.Left(_until)))));
            if (_fight == null) yield break;
            yield return Make.Part("Close", "icon-button", "middle", 880, 820, 124, 124, e => e.Icon = "close");
            yield return Make.Part("Quit", "second-button", "middle", 110, 1270, 410, 130, e => e.Text = words.Text(TextIds.Quit));
            yield return Make.Part("GoOn", "main-button", "middle", 560, 1270, 410, 130, e => e.Text = words.Text(TextIds.GoOn));
        }

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
            if (_fight == null || _late || id != "GoOn" && id != "Quit") return;
            Desk.Close(this);
            if (id == "GoOn") ArenaFights.Enter(Desk, _fight, _until, true);
            else AskToQuit(Desk, _fight.Token);
        }

        /// <summary>It is lost then, so nobody does it with one tap.</summary>
        internal static void AskToQuit(MenuDesk desk, Guid token) => desk.Open(new MessagePopUp(desk.Words.Text(TextIds.Quit), desk.Words.Text(TextIds.QuitAbout), desk.Words.Text(Menu.TextIds.Close), desk.Words.Text(TextIds.Quit), () => ArenaFights.GiveUp(desk, token)));
    }
}
