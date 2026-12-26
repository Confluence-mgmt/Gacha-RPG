using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.MenuPages
{
    /// <summary>What the player has reached, in numbers of the server. The question of the month of birth waits here as long as it has no answer.</summary>
    public sealed class PlayerPage : MenuPage
    {
        private PrivacyInfo? _privacy;

        public override string? Title => Desk.Words.Text(TextIds.Player);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var player = Desk.Player;
            var rank = player.Rank;
            yield return Make.Part("Rank", "panel", "list", 60, 563, 960, 250, e => e.Text = words.Text(Menu.TextIds.Rank, ("rank", rank.Rank)));
            yield return Make.Part("Rank/Way", "progress-bar", "list", 100, 690, 880, 84, e =>
            {
                e.Value = rank.Need > 0 ? rank.Xp / (float)rank.Need : 1;
                (e.Text, e.Text2) = (words.Text(TextIds.ToNextRank), words.Text(TextIds.Of, ("done", Written.Number(rank.Xp)), ("goal", Written.Number(rank.Need))));
            });
            var rows = new[]
            {
                ("Units", "units", TextIds.Units, Of(player.Units.Count, player.Box.UnitPlaces)),
                ("Items", "equip", TextIds.Equipment, Of(player.Items.Count, player.Box.ItemPlaces)),
                ("Energy", "energy", TextIds.EnergyMost, Written.Number(player.Daily.Energy.Cap)),
                ("Crystals", "crystal", TextIds.Crystals, Written.Number(player.Crystals)),
            };
            for (var i = 0; i < rows.Length; i++)
            {
                var (id, icon, word, value) = rows[i];
                yield return Make.Part("Has/" + id, "list-row", "list", 60, 836 + 146 * i, 960, 130, e => (e.Form, e.Icon, e.Text) = ("button", icon, words.Text(word)));
                yield return Make.Text("Has/" + id + "/Count", "list", 640, 871 + 146 * i, 340, 60, player.Loaded ? value : null, "number", "right");
            }
            if (_privacy is { AgeAnswered: false, AgeRefused: null })
                yield return Make.Part("Age", "second-button", "list", 188, 1446, 704, 166, e => (e.Text, e.Mark) = (words.Text(TextIds.AgeOpen), "!"));

            string Of(long done, long most) => words.Text(TextIds.Of, ("done", Written.Number(done)), ("goal", Written.Number(most)));
        }

        public override async Task LoadAsync()
        {
            _privacy = await Desk.Server.Service<IPrivacyService>().GetPrivacy();
            Show();
        }

        public override void Tapped(string id)
        {
            if (id == "Age") Desk.Open(new AgePopUp(_ => Desk.Load(this)));
        }
    }
}
