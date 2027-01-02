using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Element = Game.UiKit.Element;
using Stage = Game.Config.Stage;

namespace Game.Quests
{
    /// <summary>A list of stages, one row each: goals, how it is played, how hard, one sentence, battles, energy, and the magnifier.</summary>
    public abstract class StageListPage : MenuPage
    {
        private const string Row = "Stage/", Look = "Look/";
        private const float RowsAt = 535, Step = 276, Between = 30;

        public override float? RowsFrom => Head().First;

        private bool _free;

        public override string? Title => Desk.Words.Text(TextIds.List);
        public override string? LeadsTo => "Missions";

        /// <summary>The picture of the place, behind the title and the first row. Null: the page has a banner of its own, or it is not known yet.</summary>
        protected virtual string? Picture => null;

        /// <summary>What it lists, from the top. Null: it is not known yet.</summary>
        protected abstract IReadOnlyList<Stage>? Rows();

        /// <summary>Stages that can be fought with others.</summary>
        protected virtual bool IsTogether(Stage stage) => Stages.IsGiant(Desk, stage);

        /// <summary>The picture begins under the top bar, and the rows stand so far below it.</summary>
        private const float PictureTop = 330, Gap = 22;
        private protected float MostPicture => LeadsTo is { } to && MenuFrame.LeadPlace(Desk, to) != null ? 640 : 800; // no banner stands under them: more of the place (T-280)

        /// <summary>Where the first row begins: lower while there are so few that the page would end in nothing. The rest of the room makes the rows higher (MostStretch).</summary>
        private float First
        {
            get
            {
                if (Picture == null || !(Rows() is { } rows)) return RowsAt;
                var at = PictureTop + Gap + Math.Min(MostPicture, Room(PictureTop + Gap) - Needs(rows.Count) * Taller);
                return Math.Max(RowsAt, Hang + (at - Hang) / Letters);
            }
        }

        /// <summary>So large are the words of this player. All of a list gets as much higher, also what lies above its first row; the picture hangs at the top and does not.</summary>
        private protected float Letters => Math.Max(1, Desk.Look.LetterScale);

        /// <summary>A list begins to get higher from here on: the foot of the title plate.</summary>
        private const float Hang = 479;

        /// <summary>Where the first row really lies.</summary>
        private float FirstSeen => Hang + (First - Hang) * Letters;

        /// <summary>How many times as high as drawn a few rows get in all. Larger words come first.</summary>
        private protected float Taller => Math.Max(MostStretch, Letters);

        /// <summary>From there down to Back, on this glass.</summary>
        private protected float Room(float from) => MenuFrame.AboveBack - 2 * Placing.Air - (Placing.DrawnHeight - Placing.DrawnAbove - Placing.DrawnBelow - Desk.GlassHigh) - from;

        /// <summary>What so many rows need, as drawn, with the banner that stands under a few.</summary>
        private protected float Needs(int rows) => rows * Step + (MenuFrame.IsShort(rows * Step - Between, RowsAt) && LeadsTo is { } to && MenuFrame.LeadPlace(Desk, to) != null ? 298 : 0); // the air above it, itself, and the end of the list

        /// <summary>What stands over the rows, at "list" too, and where they begin then.</summary>
        protected virtual (IEnumerable<Element> Parts, float First) Head() => (Array.Empty<Element>(), First);

        protected virtual string Nothing => Desk.Words.Text(TextIds.None);

        public override IEnumerable<Element> Parts()
        {
            if (Picture is { } picture)
            {
                // Its words are on the title plate. The fewer rows there are, the more one sees of it.
                yield return Make.Part("Picture", "art", "top", 0, PictureTop, 1080, FirstSeen - Gap - PictureTop, e => (e.Art, e.Form, e.Wide) = (picture, "cover", true));
                yield return Make.Part("Picture/Edge", "art", "top", 0, FirstSeen - Gap - 3, 1080, 6, e => (e.Art, e.Form, e.Wide, e.Tint) = ("line", "cover", true, "gold"));
            }
            var (head, y) = Head();
            foreach (var e in head) yield return e;
            var rows = Rows();
            if (rows == null)
            {
                for (var i = 0; i < 4; i++) yield return Make.Part("Coming " + i, "stage-row", "list", 20, y + Step * i, 1040, 246, e => e.State = State.Loading);
                yield break;
            }
            if (rows.Count == 0) yield return Make.Text("None", "list", 80, y + 60, 920, 110, Nothing, "number", "center", true);
            foreach (var stage in rows)
            {
                foreach (var e in One(stage, y)) yield return e;
                yield return Make.Part(Look + stage.Id, "icon-button", "list", 916, y + 20, 130, 130, e => (e.Form, e.Icon) = ("round", "search"));
                y += Step;
            }
        }

        /// <summary>The free week can end while the page stands there.</summary>
        public override void Tick(float milliseconds)
        {
            QuestFight.TellOfTheOld(Desk, this);
            QuestPlaces.Scenes?.Invoke(Desk, this, null);
            if (Stages.IsFree(Desk) == _free) return;
            _free = !_free;
            Show();
        }

        public override void Tapped(string id)
        {
            if (id.StartsWith(Row, StringComparison.Ordinal))
            {
                var stage = Stages.Row(Desk, id.Substring(Row.Length));
                if (stage != null) QuestPlaces.Choose(Desk, stage.Id, IsTogether(stage));
            }
            else if (id.StartsWith(Look, StringComparison.Ordinal)) Desk.Open(new StagePopUp(id.Substring(Look.Length)));
        }

        /// <summary>
        /// The row, and on it what the kit's row has no place for: number, name, battles, energy. What waits is red, what was won is blue, and what is shut is gray. The plate of the number is blue for a normal one and red for a Hard one.
        /// </summary>
        private IEnumerable<Element> One(Stage stage, float y)
        {
            var words = Desk.Words;
            var known = Stages.Known(Desk, stage.Id);
            var kind = stage.Story?.HardOf != null || stage.Story == null && Stages.IsGiant(Desk, stage) ? "danger" : "button";
            yield return Make.Part(Row + stage.Id, "stage-row", "list", 20, y, 1040, 246, e => Fill(e, stage, known, known?.Won == true ? "button" : "danger"));
            var left = 48f;
            if (Stages.Number(Desk, stage) is { } number)
            {
                yield return Make.Part("Number/" + stage.Id + "/Plate", "art", "list", 40, y + 32, 156, 58, e => (e.Art, e.Tint, e.Form) = ("band_points", kind, "plate"));
                yield return Make.Text("Number/" + stage.Id, "list", 46, y + 24, 144, 70, number, "name_light", "center");
                left = 208;
            }
            yield return Make.Text("Name/" + stage.Id, "list", left, y + 30, 726 - left, 60, Stages.Name(Desk, stage.Id), "number");
            yield return Make.Text("Battles/" + stage.Id, "list", 750, y + 148, 284, 44, words.Text(TextIds.Battles, ("battles", stage.Waves.Count)), "count", "right");
            yield return Make.Part("Energy/" + stage.Id + "/Sign", "art", "list", 926, y + 190, 46, 46, e => e.Art = "icon_energy");
            yield return Make.Text("Energy/" + stage.Id, "list", 974, y + 189, 60, 48, Written.Number(Stages.Cost(Desk, stage)), "number", "right");
        }

        private void Fill(Element e, Stage stage, StageInfo? known, string tint)
        {
            var words = Desk.Words;
            var together = IsTogether(stage) && MenuPlaces.Find(QuestPlaces.Room) != null;
            e.Tint = Stages.WhyNot(Desk, stage) != null ? "off" : tint; // a tap says why
            e.Tag = words.Text(together ? TextIds.Together : TextIds.Alone);
            e.Max = Stages.Stars(stage);
            e.Text2 = Stages.About(Desk, stage);
            if (known != null)
            {
                e.Count = known.Goals.Count(g => g.Done);
                e.Icons = known.Goals.Select(_ => "shield").ToArray();
                if (Stages.Flag(Stages.StandingOf(known)) is { } flag) (e.Flag, e.FlagTint) = (words.Text(flag.Text), flag.Tint);
            }
            else if (stage.Story == null) e.Form = "no-goals";
        }
    }

    /// <summary>One place of a chapter: its Hard stages first, and the newest at the top. What is not open is not here.</summary>
    public sealed class StoryListPage : StageListPage
    {
        private readonly Spot _spot;

        public StoryListPage(Spot spot) => _spot = spot;

        /// <summary>Where one is. Before the first answer nobody knows it.</summary>
        public override string? Title => _spot.Chapter(Desk) is var chapter && chapter > 0 && Stages.PlaceName(Desk, chapter, _spot.Place(Desk)) is { } name ? name : base.Title;

        protected override string? Picture => _spot.Chapter(Desk) is var chapter && chapter > 0 ? BannerArt.OfPlace(chapter, _spot.Place(Desk)) : null;

        protected override IReadOnlyList<Stage>? Rows() => !Desk.Player.Loaded ? null : Stages.Of(Desk, _spot.Chapter(Desk), _spot.Place(Desk))
            .Where(s => Stages.Known(Desk, s.Id) != null)
            .OrderByDescending(s => s.Story!.HardOf != null).ThenByDescending(s => s.Story!.Number).ToArray();
    }

    /// <summary>The levels of one kind of daily stages, the hardest at the top.</summary>
    public sealed class DailyListPage : StageListPage
    {
        private readonly string _kind;

        public DailyListPage(string kind) => _kind = kind;

        protected override string? Picture => BannerArt.OfDaily(_kind);

        protected override IReadOnlyList<Stage>? Rows() => !Desk.Player.Loaded ? null : Desk.Player.Progress.Daily.Where(d => Stages.KindOf(d.Id) == _kind)
            .Select(d => Stages.Row(Desk, d.Id)).Where(s => s != null).Select(s => s!).OrderByDescending(s => s.Level).ToArray();
    }

    /// <summary>One giant.</summary>
    public sealed class GiantListPage : StageListPage
    {
        private readonly string _stage;

        public GiantListPage(string stage) => _stage = stage;

        protected override string? Picture => Stages.Row(Desk, _stage) is { } stage ? BannerArt.OfGiant(Stages.ElementOfGiant(Desk, stage)) : null;

        protected override IReadOnlyList<Stage>? Rows() => !Desk.Player.Loaded ? null : Stages.Giants(Desk).Where(s => s.Id == _stage).ToArray();
    }

    /// <summary>One event: its picture with the time left, the way to its shop, and its own stages if it has some.</summary>
    public sealed class EventListPage : StageListPage
    {
        private EventInfo _event;

        public EventListPage(EventInfo it) => _event = it;

        private long Now => Desk.Now.ToUnixTimeMilliseconds();

        /// <summary>By the clock too: it may end while the page is open.</summary>
        private bool Earning => _event.Earning && Now < _event.EndsAtMs;
        private bool IsShopOpen => Now < _event.ShopClosesAtMs;

        public override async Task LoadAsync()
        {
            var events = await Desk.Server.Service<IShopsService>().GetEvents();
            var now = events.Events.FirstOrDefault(e => e.Id == _event.Id);
            if (now != null) _event = now;
            else _event.Earning = false;
            Show();
        }

        protected override IReadOnlyList<Stage>? Rows() => !Desk.Player.Loaded ? null : !Earning ? Array.Empty<Stage>()
            : _event.Stages.Select(s => Stages.Row(Desk, s.Stage)).Where(s => s != null).Select(s => s!).OrderByDescending(s => s.Level).ToArray();

        protected override bool IsTogether(Stage stage) => _event.Stages.Any(s => s.Stage == stage.Id && s.CoopBoss);

        protected override string Nothing => !Earning ? Desk.Words.Text(IsShopOpen ? TextIds.ShopOnly : TextIds.TabNone + "events")
            : Desk.Words.Text(TextIds.Earn, ("count", _event.CurrencyPerEnergy), ("thing", Things.Name(Desk.Words, _event.Currency)));

        /// <summary>Its picture takes the room that its few stages leave.</summary>
        private float High => Math.Max(200, Math.Min(MostPicture, (Room(512) - 33 * (Letters - 1)) / Taller - Needs(Rows()?.Count ?? 9) - 40));

        protected override (IEnumerable<Element> Parts, float First) Head() => (new[] { Make.Part("Event", "banner-card", "list", 20, 512, 1040, High, e =>
        {
            (e.Form, e.Text, e.Tag, e.Art) = ("place", ExploringPage.NameOf(Desk, _event), Desk.Words.Text(TextIds.KindEvent), BannerArt.OfEvent(_event.Id));
            var element = string.IsNullOrEmpty(_event.Unit) ? null : Things.ElementOf(Desk.Config, _event.Unit!);
            (e.Role, e.Icon) = (BannerArt.NameIn(element), BannerArt.Hero(_event.Unit));
            e.Runs = Earning || IsShopOpen;
            e.Text2 = !Earning && !IsShopOpen ? Desk.Words.Text(TextIds.Closed) : Desk.Words.Text(TextIds.Left, ("time", Desk.Left(Earning ? _event.EndsAtMs : _event.ShopClosesAtMs)));
        }) }, 552 + High);

        public override IEnumerable<Element> Parts()
        {
            if ((Earning || IsShopOpen) && MenuPlaces.Find(QuestPlaces.Shop) is { } shop)
                yield return Make.Part("Exchange", "second-button", "top", 684, 370, 390, 112, e =>
                {
                    (e.Text, e.Text2, e.Icon) = (Desk.Words.Text(TextIds.Exchange), Written.Number(_event.Held, 100_000), "star");
                    if (Desk.Player.Loaded && Desk.WhyNot(shop) != null) e.Tint = "off";
                });
            foreach (var e in base.Parts()) yield return e;
        }

        public override void Tapped(string id)
        {
            if (id == "Exchange") Desk.Go(QuestPlaces.Shop, _event.Shop);
            else base.Tapped(id);
        }
    }
}
