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

        public override async Task LoadAsync()
        {
            var open = await Desk.Server.Service<IBattleService>().GetOpenBattle();
            _battle = open.Battle;
            if (_battle == null) Desk.Close(this); // it is over meanwhile, and the next tap on Battle begins the new one
            else Show();
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var late = _battle != null && _battle.FinishWithinMs <= 0;
            yield return Make.Part("Box", "pop-up", "middle", 60, 800, 960, 640, e =>
            {
                e.Text = words.Text(TextIds.OpenTitle);
                e.Text2 = _battle == null ? words.Text(Menu.TextIds.Wait) : words.Text(late ? TextIds.OpenLate : TextIds.OpenBody, ("stage", Stages.Name(Desk, _battle.Stage)), ("energy", _battle.CostBack));
            });
            if (_battle == null) yield break;
            yield return Make.Part("GiveUp", "second-button", "middle", late ? 330 : 110, 1270, late ? 420 : 410, 130, e => e.Text = words.Text(TextIds.GiveUp));
            if (!late) yield return Make.Part("GoOn", "main-button", "middle", 560, 1270, 410, 130, e => e.Text = words.Text(TextIds.GoOn));
        }

        public override void Tapped(string id)
        {
            if (_battle == null || id != "GoOn" && id != "GiveUp") return;
            Desk.Close(this);
            if (id == "GoOn") QuestFight.Enter(Desk, _battle);
            else QuestFight.GiveUp(Desk, _battle);
        }
    }
}
