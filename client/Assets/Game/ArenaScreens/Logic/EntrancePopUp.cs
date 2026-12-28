using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.ArenaScreens
{
    /// <summary>
    /// Both teams come in and stand against each other, a second and a half, or until a tap. Meanwhile the fight is put together. It stays until
    /// the Battle scene is there, so nothing below it takes a tap.
    /// </summary>
    public sealed class EntrancePopUp : MenuPopUp
    {
        /// <summary>So long they stand (design add-on, "Arena"), of which they walk in for the first part.</summary>
        public const float StandsMs = 1500, WalksMs = 450;

        private const float Aside = 1100;

        private readonly ArenaFightInfo _info;
        private readonly long _untilMs;
        private readonly bool _goesOn;
        private ArenaReady? _ready;
        private bool _asked, _gone;
        private float _ran;

        public EntrancePopUp(ArenaFightInfo info, long untilMs, bool goesOn) => (_info, _untilMs, _goesOn) = (info, untilMs, goesOn);

        public override bool HasClose => false;

        public override async Task LoadAsync()
        {
            if (_asked) return;
            _asked = true;
            try
            {
                var ready = await ArenaFights.PrepareAsync(Desk.Config, _info, _untilMs, _goesOn);
                if (Stands) _ready = ready;
            }
            catch (Exception e) // a fault of ours. Nobody may be locked in here
            {
                if (!Stands) ArenaFights.Report(e);
                else
                {
                    Desk.Close(this);
                    Desk.Trouble(e);
                }
            }
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var left = Math.Max(0, 1 - _ran / WalksMs);
            var aside = Aside * left * left;
            yield return Make.Part("Anywhere", "art", "fill", 0, 0, 1080, 2340, e =>
            {
                (e.Art, e.Form) = ("place", "cover");
                e.HitNumbers = new[] { 0f, 0, 1080, 2340 };
            });
            yield return Make.Part("Theirs/Name", "name-plate", "top", 140 - aside, 420, 800, 88, e => (e.Text, e.Role, e.Tint) = (ArenaPlaces.NameOf(Desk, _info.Against), ArenaPlaces.RoleOf(Desk, _info.Against, "title", 788), "danger"));
            yield return Make.Text("Theirs/Power", "top", 140 - aside, 516, 800, 56, words.Text(TextIds.Power, ("power", Written.Number(_info.Against.Power))), "number", "center");
            foreach (var e in ArenaPlaces.Team(Desk, "Theirs", _info.Theirs.Select(u => u.Unit).ToArray(), 590, null, -aside)) yield return e;
            yield return Make.Part("Versus/Strip", "art", "top", 0, 1010, 1080, 150, e => (e.Art, e.Tint) = ("band", "shade"));
            yield return Make.Text("Versus", "top", 340, 1010, 400, 150, words.Text(TextIds.Versus), "title", "center");
            foreach (var e in ArenaPlaces.Team(Desk, "Mine", _info.Mine.Select(u => u.Unit).ToArray(), 1216, null, aside)) yield return e;
            yield return Make.Part("Mine/Name", "name-plate", "top", 140 + aside, 1600, 800, 88, e => (e.Text, e.Role) = (words.Text(TextIds.Yours), "title"));
        }

        public override void Tick(float milliseconds)
        {
            var walks = _ran < WalksMs;
            _ran += milliseconds;
            if (_ran >= StandsMs) Go();
            if (walks) Show();
        }

        public override void Tapped(string id)
        {
            if (id != "Anywhere") return;
            _ran = Math.Max(_ran, StandsMs);
            Show();
            Go();
        }

        private void Go()
        {
            if (_gone || !(_ready is { } ready) || !Stands) return;
            _gone = true;
            var words = Desk.Words;
            switch (ready.How)
            {
                case ArenaStart.Fights:
                    if (!ArenaFights.Open(ready)) Desk.Close(this);
                    break;
                case ArenaStart.IsOver:
                    var end = ArenaFights.Keep(ready, ready.Fight!);
                    Desk.Close(this);
                    Desk.Go(new ArenaEndPage(end));
                    break;
                case ArenaStart.Busy:
                    Desk.Close(this);
                    Desk.Open(new MessagePopUp(words.Text(TextIds.Open), words.Text(TextIds.Busy), words.Text(Menu.TextIds.Close)));
                    break;
                default:
                    var isOther = ready.How == ArenaStart.OtherGame;
                    Desk.Close(this);
                    Desk.Open(new MessagePopUp(words.Text(isOther ? TextIds.OtherGame : TextIds.Open), words.Text(isOther ? TextIds.OtherGameAbout : TextIds.Broken), words.Text(Menu.TextIds.Close), words.Text(TextIds.Quit), () => OpenFightPopUp.AskToQuit(Desk, _info.Token)));
                    break;
            }
        }
    }
}
