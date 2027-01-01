using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;

namespace Game.Menu
{
    /// <summary>
    /// A place of the menus that a feature brings along: a page, or something else that a button leads to. Its id is what the buttons
    /// of the frame and of Home are called (README.md has the list). As long as nobody has brought it, there is no button.
    /// </summary>
    public sealed class MenuPlace
    {
        /// <summary>A page. A new one is made each time somebody goes there; on the way back it is still the same one.</summary>
        public MenuPlace(string id, Func<MenuPage> page)
        {
            Id = id;
            Page = page;
        }

        /// <summary>Not a page of the menus, such as a fight in its own scene.</summary>
        public MenuPlace(string id, Action<MenuDesk> go)
        {
            Id = id;
            Go = go;
        }

        public string Id { get; }
        public Func<MenuPage>? Page { get; }
        public Action<MenuDesk>? Go { get; }

        /// <summary>The name of its part of the server, as in GetSwitchesReply.Off, such as "Summon". When it is off, the button says what the server says about it.</summary>
        public string? Feature { get; set; }

        /// <summary>What has to be open for it. Until then the button says what is missing.</summary>
        public Unlock? Needs { get; set; }

        /// <summary>False: this player has no such place, so there is no button and no word about it. Null: always there.</summary>
        public Func<bool>? IsThere { get; set; }

        /// <summary>The same from what the server says about this player: false, and Home has no button for it. Null: always there.</summary>
        public Func<PlayerStore, bool>? For { get; set; }

        /// <summary>The red sign on its button: how much waits there, or "!". Null: nothing.</summary>
        public Func<PlayerStore, string?>? Mark { get; set; }

        /// <summary>The text id of a small flag on its button, such as a sale. Null: none.</summary>
        public Func<PlayerStore, string?>? Flag { get; set; }

        /// <summary>One line below its name, for a button that has room for it, ready to show.</summary>
        public Func<MenuDesk, string?>? Line { get; set; }

        /// <summary>The words of its button when they are not always the same, such as those of an event, ready to show. Null: the usual ones.</summary>
        public Func<MenuDesk, string?>? Name { get; set; }

        /// <summary>The picture of its button when it is a card: that of the event on Home.</summary>
        public string? Art { get; set; }

        /// <summary>The same when it is not always the same one. Null: Art.</summary>
        public Func<MenuDesk, string?>? Picture { get; set; }

        /// <summary>What missions here move on: the first part of their ids, such as "stage_won". GO! leads here for them.</summary>
        public IReadOnlyList<string> Missions { get; set; } = Array.Empty<string>();
    }

    /// <summary>An offer on Home that comes and goes by itself. Words are ready to show.</summary>
    public sealed class MenuBanner
    {
        public MenuBanner(string place, string text)
        {
            Place = place;
            Text = text;
        }

        /// <summary>Where a tap leads.</summary>
        public string Place { get; }
        public object? With { get; set; }
        public string Text { get; }
        public string Art { get; set; } = BannerArt.Sky;

        /// <summary>The time of the server. Null: it has no end.</summary>
        public long? UntilMs { get; set; }
    }

    /// <summary>
    /// Where places make themselves known, so that no file lists them. A feature does this in its own folder, as with Features.Add:
    /// <code>
    /// [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    /// private static void Register() => MenuPlaces.Add(new MenuPlace("Units", () => new UnitsPage()) { Feature = "Growth" });
    /// </code>
    /// </summary>
    public static class MenuPlaces
    {
        private static readonly Dictionary<string, MenuPlace> Known = new Dictionary<string, MenuPlace>(StringComparer.Ordinal);
        private static readonly Dictionary<string, MenuPlace> StandIns = new Dictionary<string, MenuPlace>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Func<MenuDesk, IEnumerable<MenuBanner>>> Offers = new Dictionary<string, Func<MenuDesk, IEnumerable<MenuBanner>>>(StringComparer.Ordinal);

        /// <summary>The same place from the same code again takes the place of the first: the editor can start the game twice. Two features with one place are an error.</summary>
        public static void Add(MenuPlace place)
        {
            if (Known.TryGetValue(place.Id, out var there) && Maker(there) != Maker(place))
                throw new ArgumentException("Two features bring the place '" + place.Id + "': " + Maker(there) + " and " + Maker(place));
            Known[place.Id] = place;
        }

        /// <summary>A red sign is another one now, and no answer about the player says so: as when a friend has asked meanwhile.</summary>
        public static event Action? MarksChanged;
        public static void MarksAreNew() => MarksChanged?.Invoke();

        /// <summary>What the player has to see before he goes on, such as the result of his fight. Asked each time the menus come up: the page lies on the way then. Null: nothing.</summary>
        public static Func<MenuDesk, MenuPage?>? First { get; set; }

        /// <summary>Makes what stands in front of everything, for each desk anew. The feature FirstSession brings its way out. Null: nothing does.</summary>
        public static Func<MenuCorner>? Corner { get; set; }

        /// <summary>Until the real one comes. It never matters who is first.</summary>
        public static void StandIn(MenuPlace place) => StandIns[place.Id] = place;

        /// <summary>Offers for Home: called again whenever Home is drawn. id: the name of the feature.</summary>
        public static void AddBanners(string id, Func<MenuDesk, IEnumerable<MenuBanner>> offers) => Offers[id] = offers;

        public static MenuPlace? Find(string id) => Known.TryGetValue(id, out var place) || StandIns.TryGetValue(id, out place) ? place : null;

        /// <summary>The same, unless it is not there for this player.</summary>
        public static MenuPlace? FindThere(string id) => Find(id) is { } place && place.IsThere?.Invoke() != false ? place : null;

        public static IEnumerable<MenuPlace> All => Known.Values.Concat(StandIns.Values.Where(s => !Known.ContainsKey(s.Id))).OrderBy(p => p.Id, StringComparer.Ordinal);

        /// <summary>From the order of their names: Unity does not promise who registers first.</summary>
        public static IEnumerable<MenuBanner> Banners(MenuDesk desk) => Offers.OrderBy(o => o.Key, StringComparer.Ordinal).SelectMany(o => o.Value(desk));

        /// <summary>Where a mission is done. Null: nowhere yet, then it has no GO!</summary>
        public static MenuPlace? ForMission(string mission) => All.FirstOrDefault(p => p.Missions.Any(m => mission == m || mission.StartsWith(m + "_", StringComparison.Ordinal)));

        /// <summary>For tests: they put back what was there before.</summary>
        public static IDisposable Only(params MenuPlace[] places)
        {
            var before = new Before(Known, StandIns, Offers);
            Known.Clear();
            StandIns.Clear();
            Offers.Clear();
            foreach (var place in places) Add(place);
            return before;
        }

        private static string Maker(MenuPlace place)
        {
            var type = ((Delegate?)place.Page ?? place.Go)!.Method.DeclaringType!;
            while (type.DeclaringType != null) type = type.DeclaringType; // a lambda lives in a class inside of ours
            return type.FullName!;
        }

        private sealed class Before : IDisposable
        {
            private readonly KeyValuePair<string, MenuPlace>[] _known, _standIns;
            private readonly KeyValuePair<string, Func<MenuDesk, IEnumerable<MenuBanner>>>[] _offers;

            public Before(IEnumerable<KeyValuePair<string, MenuPlace>> known, IEnumerable<KeyValuePair<string, MenuPlace>> standIns, IEnumerable<KeyValuePair<string, Func<MenuDesk, IEnumerable<MenuBanner>>>> offers) =>
                (_known, _standIns, _offers) = (known.ToArray(), standIns.ToArray(), offers.ToArray());

            public void Dispose()
            {
                Known.Clear();
                StandIns.Clear();
                Offers.Clear();
                foreach (var p in _known) Known.Add(p.Key, p.Value);
                foreach (var p in _standIns) StandIns.Add(p.Key, p.Value);
                foreach (var p in _offers) Offers.Add(p.Key, p.Value);
            }
        }
    }
}
