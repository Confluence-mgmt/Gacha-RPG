using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.MenuPages
{
    /// <summary>The own name and the way to another one, and what the player has reached, in numbers of the server. The question of the month of birth waits here as long as it has no answer.</summary>
    public sealed class PlayerPage : MenuPage
    {
        private PrivacyInfo? _privacy;

        public override string? Title => Desk.Words.Text(TextIds.Player);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var player = Desk.Player;
            var rank = player.Rank;
            // Whoever may have none, as a child, sees how others see him, and nothing about names.
            var names = player.Loaded && player.Name.Refused != PrivacyErrorCodes.NotForThisAccount && MenuPlaces.Find(PlayerNames.Place) != null ? PlayerNames.Rule(Desk) : null;
            var down = names == null ? 176 : 286;
            var none = player.Name.Name == "";
            var called = PlayerNames.Short(words, player.Name.Name, player.Name.Tag);
            yield return Make.Part("Name", "panel", "list", 60, 563, 960, down - 24, e => e.State = player.Loaded ? State.Normal : State.Loading);
            if (player.Loaded)
            {
                yield return Make.Text("Name/Called", "list", 100, none ? 597 : 577, 560, 76, called, PlayerNames.Role(Desk.Look, called, 560, "numberBig", "number"));
                if (!none) yield return Make.Text("Name/Digits", "list", 100, 653, 560, 44, "#" + PlayerNames.Digits(player.Name.Tag), "quiet");
            }
            if (names != null)
            {
                yield return Make.Part(PlayerNames.Place, none ? "main-button" : "second-button", "list", none ? 620 : 700, 583, none ? 380 : 300, 124, e =>
                {
                    e.Text = words.Text(none ? Menu.TextIds.PlayerChoose : Menu.TextIds.PlayerChange);
                    if (!PlayerNames.CanChoose(Desk)) e.Tint = "off"; // a tap says why
                });
                yield return Make.Text("Name/Rule", "list", 100, 713, 880, 84, names, "quiet", "left", true);
            }
            yield return Make.Part("Rank", "panel", "list", 60, 563 + down, 960, 250, e => e.Text = words.Text(Menu.TextIds.Rank, ("rank", rank.Rank)));
            yield return Make.Part("Rank/Way", "progress-bar", "list", 100, 690 + down, 880, 84, e =>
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
            // On a short glass the last row ends above Back, and the question beside it.
            for (var i = 0; i < rows.Length; i++)
            {
                var (id, icon, word, value) = rows[i];
                yield return Make.Part("Has/" + id, "list-row", "list", 60, 832 + down + 132 * i, 960, 120, e => (e.Form, e.Icon, e.Text) = ("button", icon, words.Text(word)));
                yield return Make.Text("Has/" + id + "/Count", "list", 640, 862 + down + 132 * i, 340, 60, player.Loaded ? value : null, "number", "right");
            }
            if (_privacy is { AgeAnswered: false, AgeRefused: null })
                yield return Make.Part("Age", "second-button", "list", 250, 1376 + down, 580, 150, e => (e.Text, e.Mark) = (words.Text(TextIds.AgeOpen), "!"));

            string Of(long done, long most) => words.Text(TextIds.Of, ("done", Written.Number(done)), ("goal", Written.Number(most)));
        }

        public override async Task LoadAsync()
        {
            _privacy = await Desk.Server.Service<IPrivacyService>().GetPrivacy();
            Desk.Player.Take(await Desk.Server.Service<IPlayerNameService>().GetMyName()); // what the answer about the age means for it, too
            Show();
        }

        public override void Tapped(string id)
        {
            if (id == PlayerNames.Place) Desk.Go(id);
            else if (id == "Age") Desk.Open(new AgePopUp(_ => Desk.Load(this)));
        }
    }
}
