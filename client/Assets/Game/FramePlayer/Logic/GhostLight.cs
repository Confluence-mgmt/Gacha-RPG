using System;
using System.Collections.Generic;
using Game.BattleView;

namespace Game.FramePlayer
{
    /// <summary>
    /// The after-images and the bolts of everybody in a fight who moves by code, before the last gate of all light (ruling R85). Each asks when he is drawn, and with him all others are
    /// laid down as they are shown. If the gate says no, his stay away, and if that is not enough, those of all.
    /// </summary>
    public sealed class GhostLight
    {
        private readonly List<FighterShow> _all = new List<FighterShow>();

        internal void Add(FighterShow one) => _all.Add(one);

        internal void Ask(Fight fight, FieldLayout layout, FighterShow one)
        {
            if (fight.Gate.IsSaving) foreach (var other in _all) other.Darken(false);
            if (Fits(fight, layout)) return;
            one.Darken();
            if (Fits(fight, layout)) return;
            foreach (var other in _all) other.Darken();
            fight.Gate.Drop(LightSheet.Afterimages); // they are gone in any case
            fight.Gate.Drop(LightSheet.Bolts);
        }

        private bool Fits(Fight fight, FieldLayout layout)
        {
            LightMap ghosts = fight.Gate.Paint(LightSheet.Afterimages), bolts = fight.Gate.Paint(LightSheet.Bolts);
            foreach (var one in _all)
            {
                var place = fight.Place(layout, one.Figure);
                one.Lay(ghosts, one.Ghosts, place);
                one.Lay(bolts, one.Bolts, place);
            }
            return fight.Gate.Shows();
        }
    }
}
