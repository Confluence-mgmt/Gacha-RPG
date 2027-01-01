using System;
using System.Collections.Generic;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.Results
{
    /// <summary>A new rank: one short moment of its own when the numbers of the result stand (T-267). It says what the rank gave: full energy, and room for more of it. A tap anywhere goes on.</summary>
    public sealed class RankUpPopUp : MenuPopUp
    {
        /// <summary>The emblem of the game comes down on its place, and then the gifts come in one after the other.</summary>
        private const float Falls = 260, GiftsFrom = 260, GiftEach = 140;
        private const float Middle = 540, Crest = 360;

        private readonly RankEarned _rank;
        private float _since;

        public RankUpPopUp(RankEarned rank) => _rank = rank;

        /// <summary>The whole glass closes it.</summary>
        public override bool HasClose => false;

        public static bool IsNew(RankEarned? rank) => rank != null && rank.After.Rank > rank.Before.Rank;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part(EndPage.Anywhere, "art", "fill", 0, 0, 1080, 2340, e => (e.Art, e.Tint, e.HitNumbers) = ("line", "scrim", new[] { 0f, 0, 1080, 2340 }));
            yield return Sign();
            yield return Make.Text("Title", "middle", 90, 980, 900, 90, words.Text(TextIds.RankUp), "title", "center");
            yield return Make.Text("New", "middle", 90, 1080, 900, 110, words.Text(TextIds.RankFrom, ("before", _rank.Before.Rank), ("after", _rank.After.Rank)), "numberBig", "center");
            var y = 1230f;
            var n = 0;
            foreach (var (id, text) in Gifts())
            {
                if (_since >= GiftsFrom + GiftEach * n)
                {
                    yield return Make.Part(id + "/Strip", "art", "middle", 150, y, 780, 96, e => (e.Art, e.Tint) = ("band", "shade"));
                    yield return Make.Part(id + "/Sign", "art", "middle", 176, y + 14, 68, 68, e => (e.Art, e.Tint) = ("icon_energy", "sign"));
                    yield return Make.Text(id, "middle", 264, y + 18, 640, 60, text, "section");
                }
                y += 112;
                n++;
            }
            yield return Make.Part("Ok", "main-button", "middle", 370, 1500, 340, 128, e => e.Text = words.Text(TextIds.Ok));
        }

        private IEnumerable<(string Id, string Text)> Gifts()
        {
            if (_rank.Energy is { } energy) yield return ("Full", Desk.Words.Text(TextIds.RankEnergyFull, ("points", Written.Number(energy.Points))));
            // As the server counts it: so much more for each rank, up to the highest there is.
            var rules = Desk.Config.Energy;
            int Cap(int rank) => Math.Min(rules.HighestCap, rules.CapAtRankOne + rules.CapPerRank * (rank - 1));
            if (Cap(_rank.After.Rank) - Cap(_rank.Before.Rank) is var more && more > 0) yield return ("Room", Desk.Words.Text(TextIds.RankEnergyRoom, ("more", more)));
        }

        private Element Sign()
        {
            var share = Math.Min(1, _since / Falls);
            var size = Crest * (1.5f - .5f * Desk.Look.Ease("arrive").At(share));
            return Make.Part("Crest", "art", "middle", Middle - size / 2, 780 - size / 2, size, size, e => (e.Art, e.Tint) = ("icon_arena", "skill"));
        }

        public override void Tick(float milliseconds)
        {
            var end = GiftsFrom + GiftEach * 2;
            if (_since >= end) return;
            _since += milliseconds;
            Show();
        }

        public override void Tapped(string id)
        {
            if (id == "Ok" || id == EndPage.Anywhere) Desk.Close(this);
        }
    }
}
