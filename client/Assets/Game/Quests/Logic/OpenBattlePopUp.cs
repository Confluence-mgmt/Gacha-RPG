using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.Quests
{
    /// <summary>A fight was begun and never ended, as after the app was closed in the middle. Only one can be open: go on with it or give it up.</summary>
    public sealed class OpenBattlePopUp : MenuPopUp
    {
        private BattleInfo? _battle;
        private long _until;
        private bool _late, _left;

        public override async Task LoadAsync()
        {
            var open = await Desk.Server.Service<IBattleService>().GetOpenBattle();
            if (_left) return;
            if (open.Battle != null && QuestFight.Result?.Invoke(open.Battle.Token) is { } result)
            {
                Desk.Close(this);
                Desk.Go(result); // it is not open for the player: he has ended it, and only the answer is missing
                return;
            }
            _battle = open.Battle;
            _until = Desk.Now.ToUnixTimeMilliseconds() + (_battle?.FinishWithinMs ?? 0);
            _late = _battle?.FinishWithinMs <= 0;
            if (_battle == null) Desk.Close(this); // it is over meanwhile, and the next tap on Battle begins the new one
            else Show();
        }

        public override void Left() => _left = true;

        /// <summary>Its time can run out while the player thinks about it.</summary>
        public override void Tick(float milliseconds)
        {
            if (_battle == null || _late || Desk.Now.ToUnixTimeMilliseconds() < _until) return;
            _late = true;
            Show();
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var late = _late;
            var back = _battle?.CostBack > 0;
            yield return Make.Part("Box", "pop-up", "middle", 60, 800, 960, 640, e =>
            {
                e.Text = words.Text(TextIds.OpenTitle);
                e.Text2 = _battle == null ? words.Text(Menu.TextIds.Wait) : words.Text(late ? back ? TextIds.OpenLateBack : TextIds.OpenLate : back ? TextIds.OpenBodyBack : TextIds.OpenBody, ("stage", Stages.Name(Desk, _battle.Stage)), ("energy", _battle.CostBack));
            });
            if (_battle == null) yield break;
            yield return Make.Part("GiveUp", "second-button", "middle", late ? 330 : 110, 1270, late ? 420 : 410, 130, e => e.Text = words.Text(TextIds.GiveUp));
            if (!late) yield return Make.Part("GoOn", "main-button", "middle", 560, 1270, 410, 130, e => e.Text = words.Text(TextIds.GoOn));
        }

        public override void Tapped(string id)
        {
            if (_battle == null || id != "GiveUp" && (id != "GoOn" || _late)) return;
            Desk.Close(this);
            if (id == "GoOn") QuestFight.Enter(Desk, _battle, _until, true);
            else QuestFight.GiveUp(Desk, _battle);
        }
    }
}
