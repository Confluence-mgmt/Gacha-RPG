using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.Quests
{
    /// <summary>
    /// Not enough energy: a dark sheet with what brings some. Afterwards the player stands where he stood and goes on. The server
    /// knows one such thing, the refill; another one would be a row more.
    /// </summary>
    public sealed class EnergyPopUp : MenuPopUp
    {
        private const string Use = "Use/refill";

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var energy = Desk.Player.Daily.Energy;
            yield return Make.Part("Dark", "scrim", "fill", 0, 0, 1080, 2340); // darker than other pop-ups: its words stand where the top bar is
            yield return Make.Text("Why", "top", 60, 292, 960, 56, words.Text(TextIds.NoEnergy), "section", "center");
            yield return Make.Text("How", "top", 60, 348, 960, 56, words.Text(TextIds.NoEnergyHow), "section", "center");
            if (energy.RefillPrice.Length > 0)
            {
                yield return Make.Part("Row/refill", "list-row", "top", 70, 430, 955, 236, e => (e.Form, e.Icon, e.Text3) = ("button", "potion", words.Text(TextIds.Held, ("count", Written.Number(Desk.Player.Count(energy.RefillPrice[0].Item))))));
                yield return Make.Text("Name", "top", 310, 442, 420, 54, words.Text(TextIds.Refill));
                yield return Make.Text("About", "top", 310, 504, 460, 150, words.Text(TextIds.RefillAbout, ("points", energy.RefillPoints), ("price", Price(energy)), ("left", energy.RefillsLeft)), "quiet", "left", true);
                yield return Make.Part(Use, "main-button", "top", 790, 520, 210, 124, e =>
                {
                    e.Text = words.Text(TextIds.Use);
                    if (energy.RefillsLeft == 0) (e.Tint, e.State) = ("off", State.Disabled);
                });
            }
            yield return Make.Part("Close", "second-button", "bottom", 405, 1979, 270, 112, e => e.Text = words.Text(TextIds.Cancel));
        }

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
            if (id != Use) return;
            // It costs crystals, so one tap is not enough. The offer goes back as it was shown: another price is refused.
            var energy = Desk.Player.Daily.Energy;
            Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Refill), Desk.Words.Text(TextIds.RefillAsk, ("price", Price(energy)), ("points", energy.RefillPoints)),
                Desk.Words.Text(TextIds.Cancel), Desk.Words.Text(TextIds.Use), () =>
                    _ = Desk.ChangeAsync(new BuyEnergyRequest { RequestId = Guid.NewGuid(), Offer = energy.Offer }, (s, r) => s.Service<IDailyService>().BuyEnergy(r), reply =>
                    {
                        Desk.Player.Take(reply);
                        Desk.Close(this);
                        Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Refill), Desk.Words.Text(TextIds.RefillUsed, ("points", energy.RefillPoints)), Desk.Words.Text(TextIds.Ok)));
                    })));
        }

        private string Price(EnergyInfo energy) => string.Join(", ", energy.RefillPrice.Select(p => Written.Number(p.Count) + " " + Things.Name(Desk.Words, p.Item)));
    }
}
