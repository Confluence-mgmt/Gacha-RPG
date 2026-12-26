using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.MenuPages
{
    /// <summary>What support needs to find this player: the number of the account. It is only here and only the player's own.</summary>
    public sealed class SupportPage : MenuPage
    {
        /// <summary>Puts words where another app can take them. Set in MenuPagesFeature.</summary>
        public static Action<string> Copy { get; set; } = _ => { };

        private Guid? _player;
        private bool _copied;

        public override string? Title => Desk.Words.Text(TextIds.Support);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("About", "panel", "list", 60, 563, 960, 360, e => (e.Text, e.Text2) = (words.Text(TextIds.Support), words.Text(TextIds.SupportAbout)));
            yield return Make.Part("Number", "panel", "list", 60, 943, 960, 230, e => (e.Text, e.State) = (words.Text(TextIds.SupportNumber), _player == null ? State.Loading : State.Normal));
            if (_player == null) yield break;
            // In two lines: it is long, and somebody may read it to somebody.
            yield return Make.Text("Number/Words", "list", 92, 1055, 896, 100, _player.Value.ToString("D"), "label", "left", true);
            yield return Make.Part("Copy", "second-button", "list", 188, 1193, 704, 140, e => e.Text = words.Text(_copied ? TextIds.Copied : TextIds.Copy));
        }

        public override async Task LoadAsync()
        {
            _player = (await Desk.Server.Service<IPlayerService>().GetState()).PlayerId;
            Show();
        }

        public override void Tapped(string id)
        {
            if (id != "Copy" || _player == null) return;
            Copy(_player.Value.ToString("D"));
            _copied = true;
            Show();
        }
    }
}
