using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Stage = Game.Config.Stage;

namespace Game.Quests
{
    /// <summary>
    /// Not enough energy: a sheet with the place that waits, and under it what brings some. Afterwards the player stands where he stood and goes on. The server
    /// knows one such thing, the refill; another one would be a row more. Before it offers anything it asks for a fight that is still
    /// open: giving that one up brings its energy back, and nobody shall pay for what he has already.
    /// </summary>
    public sealed class EnergyPopUp : MenuPopUp
    {
        private const string Use = "Use/refill";

        private readonly string _stage;
        private readonly EnergyInfo? _wrong;
        private bool _asked;

        /// <param name="wrong">What the phone believed when the server said that it is too little. Null: the phone knows it by itself.</param>
        public EnergyPopUp(string stage, EnergyInfo? wrong = null) => (_stage, _wrong) = (stage, wrong);

        public override async Task LoadAsync()
        {
            var open = await Desk.Server.Service<IBattleService>().GetOpenBattle();
            if (!Stands) return;
            if (open.Battle != null && !_asked)
            {
                Desk.Close(this);
                Desk.Open(new OpenBattlePopUp());
                return;
            }
            _asked = true;
            Show();
        }

        /// <summary>There is enough by now: the clock brought it, or a refill whose answer was lost.</summary>
        public override void Tick(float milliseconds)
        {
            var player = Desk.Player;
            if (Desk.PopUp != this || Desk.Busy || !player.Loaded || player.Daily.Energy == _wrong || !(Stages.Row(Desk, _stage) is { } stage)) return;
            if (player.EnergyAt(Desk.Now).Points >= Stages.Cost(Desk, stage)) Desk.Close(this);
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var energy = Desk.Player.Daily.Energy;
            yield return Make.Part("Sheet", "art", "fill", 0, 0, 1080, 2340, e => (e.Art, e.Form) = (MenuFrame.GroundOf(Desk.Page ?? this), "cover")); // over all of the page: its words stand where the top bar is
            yield return Make.Text("Why", "top", 60, 292, 960, 56, words.Text(TextIds.NoEnergy), "section", "center");
            yield return Make.Text("How", "top", 60, 348, 960, 56, words.Text(_asked ? TextIds.NoEnergyHow : Menu.TextIds.Wait), "section", "center");
            // What the energy is for: nobody forgets where he wanted to go.
            if (Stages.Row(Desk, _stage) is { } stage)
                yield return Make.Part("Goal", "banner-card", "top", 70, Top, 940, Goal, e =>
                {
                    (e.Form, e.Art, e.Text) = ("place", PictureOf(stage), Stages.Name(Desk, _stage));
                    e.Text3 = words.Text(TextIds.EnergyCost, ("energy", Written.Number(Stages.Cost(Desk, stage))));
                });
            if (_asked && energy.RefillPrice.Length > 0)
            {
                var price = energy.RefillPrice[0].Item;
                yield return Make.Part("Row/refill", "list-row", "top", 70, Row, 940, High, e =>
                    (e.Form, e.Icon, e.Text3) = ("button", "energy", words.Text(TextIds.Held, ("thing", Things.Name(words, price)), ("count", Written.Number(Desk.Player.Count(price))))));
                yield return Make.Text("Name", "top", High + 74, Row + 24, 420, 54, words.Text(TextIds.Refill));
                yield return Make.Text("About", "top", High + 74, Row + 90, 696 - High, High - 100, words.Text(TextIds.RefillAbout, ("points", energy.RefillPoints), ("price", Price(energy)), ("left", energy.RefillsLeft)), "quiet", "left", true);
                yield return Make.Part(Use, "main-button", "top", 776, Row + High - 148, 210, 124, e =>
                {
                    e.Text = words.Text(TextIds.Use);
                    if (energy.RefillsLeft == 0) (e.Tint, e.State) = ("off", State.Disabled);
                });
            }
            yield return Make.Part("Close", "second-button", "bottom", 405, CancelAt, 270, 112, e => e.Text = words.Text(TextIds.Cancel));
        }

        public override void Tapped(string id)
        {
            if (Desk.Busy) return; // it is being paid: what comes of it is said here
            if (id == "Close") Desk.Close(this);
            if (id != Use) return;
            // It costs crystals, so one tap is not enough. The offer goes back as it was shown: another price is refused.
            var energy = Desk.Player.Daily.Energy;
            var offer = energy.Offer;
            Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Refill), Desk.Words.Text(TextIds.RefillAsk, ("price", Price(energy)), ("points", energy.RefillPoints)),
                Desk.Words.Text(TextIds.Cancel), Desk.Words.Text(TextIds.Use), () =>
                    _ = Desk.ChangeAsync(new BuyEnergyRequest { RequestId = Guid.NewGuid(), Offer = offer }, (s, r) => s.Service<IDailyService>().BuyEnergy(r), reply =>
                    {
                        Desk.Player.Take(reply);
                        Desk.Close(this);
                        Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Refill), Desk.Words.Text(TextIds.RefillUsed, ("points", energy.RefillPoints)), Desk.Words.Text(TextIds.Ok)));
                    })));
        }

        private const float Top = 430, High = 280, CancelAt = 1979;

        /// <summary>The picture takes what this glass leaves between the words and Cancel.</summary>
        private float Goal => Math.Max(240, Math.Min(860, CancelAt - (Placing.DrawnHeight - Placing.DrawnAbove - Placing.DrawnBelow - Desk.GlassHigh) - Top - High - 130));
        private float Row => Top + Goal + 30;

        private string PictureOf(Stage stage) => stage.Story is { } story ? BannerArt.OfPlace(story.Chapter, Stages.PlaceOf(Desk, stage))
            : Stages.IsGiant(Desk, stage) ? BannerArt.OfGiant(Stages.ElementOfGiant(Desk, stage)) : stage.Daily != null ? BannerArt.OfDaily(Stages.KindOf(stage.Id)) : BannerArt.Event;

        private string Price(EnergyInfo energy) => string.Join(", ", energy.RefillPrice.Select(p => Written.Number(p.Count) + " " + Things.Name(Desk.Words, p.Item)));
    }
}
