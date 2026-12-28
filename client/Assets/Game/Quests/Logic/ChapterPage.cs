using System.Collections.Generic;
using System.Linq;
using Game.Menu;
using Game.UiKit;

namespace Game.Quests
{
    /// <summary>One chapter: five wide pictures below each other. The bar at the foot leads back to the map.</summary>
    public sealed class ChapterPage : MenuPage
    {
        private const string Banner = "Place/";

        private readonly Spot _spot;

        public ChapterPage(Spot spot) => _spot = spot;

        public override MenuFoot Foot => MenuFoot.Quests;
        public override Way Way => Way.Fade;
        public override bool HasBack => false;
        public override string? Ground => BannerArt.Quiet;
        public override string? Title => _spot.Chapter(Desk) is var chapter && chapter > 0 ? NameOf(Desk, chapter) : "";

        /// <summary>The first places of a chapter, as many as it has.</summary>
        private int[] Places => Stages.Of(Desk, _spot.Chapter(Desk)).Select(s => Stages.PlaceOf(Desk, s)).Distinct().OrderBy(p => p).ToArray();

        public static string NameOf(MenuDesk desk, int chapter) =>
            desk.Words.HasName("chapter." + chapter) ? desk.Words.Name("chapter." + chapter) : desk.Words.Text(TextIds.Chapter, ("chapter", chapter));

        public override IEnumerable<Element> Parts()
        {
            var chapter = _spot.Chapter(Desk);
            yield return Make.Room("Head", "top", 340);
            if (chapter == 0)
            {
                for (var i = 0; i < Stages.Places; i++) yield return Make.Part("Coming " + i, "banner-card", "list", 57, 395 + 273 * i, 971, 234, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            foreach (var place in Places)
            {
                var stages = Stages.Of(Desk, chapter, place).ToArray();
                yield return Make.Part(Banner + place, "banner-card", "list", 57, 395 + 273 * (place - 1), 971, 234, e =>
                {
                    var name = TextIds.Place + chapter + "." + place;
                    (e.Form, e.Text, e.Art) = ("place", Desk.Words.HasText(name) ? Desk.Words.Text(name) : Stages.Name(Desk, stages[0].Id), BannerArt.OfPlace(chapter, place));
                    e.Role = BannerArt.NameIn(BannerArt.ElementOfChapter(chapter));
                    var standing = Stages.StandingOf(Desk, stages);
                    if (Stages.Flag(standing) is { } flag) (e.Flag, e.FlagTint) = (Desk.Words.Text(flag.Text), flag.Tint);
                    if (standing == Standing.Closed) (e.Tint, e.Tag) = ("off", Desk.Words.Text(TextIds.Closed)); // a tap says why
                });
            }
        }

        public override void Tapped(string id)
        {
            if (!id.StartsWith(Banner, System.StringComparison.Ordinal)) return;
            var (chapter, place) = (_spot.Chapter(Desk), int.Parse(id.Substring(Banner.Length)));
            var stages = Stages.Of(Desk, chapter, place).ToArray();
            if (Stages.StandingOf(Desk, stages) != Standing.Closed) Desk.Go(new StoryListPage(new Spot(chapter, place)));
            else TellClosed(Desk, stages[0].Story!.After);
        }

        /// <summary>What the server wants to be won first. It keeps a stage out of its list until then.</summary>
        internal static void TellClosed(MenuDesk desk, IReadOnlyList<string> after)
        {
            var missing = after.FirstOrDefault(s => !(Stages.Known(desk, s)?.Won ?? false)) ?? after.LastOrDefault();
            desk.Open(new MessagePopUp(desk.Words.Text(Menu.TextIds.LockedTitle),
                missing == null ? desk.Words.Text(Menu.TextIds.Locked) : desk.Words.Text(Menu.TextIds.LockedStage, ("stage", Stages.Name(desk, missing))), desk.Words.Text(Menu.TextIds.Close)));
        }
    }
}
