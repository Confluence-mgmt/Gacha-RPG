using System.Diagnostics;
using System.Text.RegularExpressions;
using Game.Menu;
using Game.Quests;
using Game.Results;
using Game.UiKit;
using Element = Game.UiKit.Element;

namespace Game.Client.RealServer;

/// <summary>
/// Presses every button of every page that it finds, once, as somebody would who does not read. It goes as deep as it can, and then back. What it writes
/// down: a button that does nothing, a page without anything on it, one that nobody can leave, a fault, and words that are no words.
/// </summary>
public sealed partial class Walker(Phone phone, Action<string> log)
{
    /// <summary>Of a row that is there many times, such as one of ninety heroes, so many are pressed.</summary>
    private const int OfAKind = 2;

    private readonly Dictionary<string, HashSet<string>> _pressed = [];
    private readonly HashSet<string> _seen = [];
    private readonly HashSet<string> _names = [.. Names(phone)];
    private readonly Dictionary<string, Dictionary<string, string>> _ways = [];
    private readonly Dictionary<string, string> _bars = [];
    private readonly Dictionary<string, int> _left = [], _led = [];

    /// <summary>Of each page what changes there while nobody touches it, such as the banners of Home.</summary>
    private readonly Dictionary<string, HashSet<string>> _restless = [];

    /// <summary>Pages that turn into the next one by themselves, as the banners do.</summary>
    private readonly HashSet<string> _turns = [];

    /// <summary>How often a window came up while a page was looked at.</summary>
    private readonly Dictionary<string, int> _cutShort = [];
    private int _faults, _calls;

    public List<string> Finds { get; } = [];

    public IReadOnlyCollection<string> Pages => _seen;

    public int Presses { get; private set; }

    /// <summary>Never pressed: "page button". For what ends the game of this player.</summary>
    public Func<string, string, bool> Leaves { get; init; } = (_, _) => false;

    /// <summary>What happens when a fight begins.</summary>
    public Action<Phone> Fight { get; init; } = phone => phone.Fight();

    public void Walk(int most, TimeSpan time)
    {
        var began = Stopwatch.GetTimestamp();
        while (Presses < most && Stopwatch.GetElapsedTime(began) < time)
        {
            phone.Settle();
            if (phone.HasFight)
            {
                log($"    fight on {phone.Order!.Stage}");
                Fight(phone);
                Look("the fight");
                continue;
            }
            var page = Page();
            if (phone.Desk.PopUp == null) _bars[page] = Bar;
            if (_seen.Add(page))
            {
                if (Careful && phone.Desk.Page is not Game.Home.HomePage | phone.Desk.PopUp != null && !ExitsHere.Any() && !Pass.Contains(page)) _noExit[page] = $"{page}: {phone.Where}";
                LookAt(page);
                Watch(page);
                if (Careful && _seen.Contains(page) && !phone.HasFight && Page() == page && phone.Desk.PopUp is not MessagePopUp) Break(page); // messages wait for each other
                continue;
            }
            if (Next(page) is var (button, bar))
            {
                var chosen = Name(button); // before the wait: the same part may be another by then
                Quiet();
                if (phone.HasFight || Page() != page || !phone.Has(button.Id)) continue; // what turns by itself, such as the banners of Home, has just turned
                Press(page, bar, (bar == page ? phone.Own : phone.Frame).First(e => e.Id == button.Id), chosen);
                continue;
            }
            _left[page] = 0;
            if (!Back(page) && !Lead()) return;
        }
        Finds.Add($"not through after {Presses} presses");
    }

    /// <summary>Pages that only the back gesture of the phone leads out of. It is there on Android, but nobody sees it.</summary>
    public IEnumerable<string> Locked => _locked.Concat(_noExit.Values);

    private readonly List<string> _locked = [];

    /// <summary>Pages on which no button is called as one that leads out, until the walk has found that one does.</summary>
    private readonly Dictionary<string, string> _noExit = [];

    /// <summary>What went wrong when the line broke on a page and came back.</summary>
    public List<string> Cut { get; } = [];

    /// <summary>So many pages have lost their line and gone on.</summary>
    public int Lines { get; private set; }

    /// <summary>Looks for these too: a way out that one can see, and Retry when the line has broken. Else only the buttons.</summary>
    public bool Careful { get; init; }

    /// <summary>How the app names a button that leads out, the plainest first.</summary>
    private static readonly string[] Exits = [MenuFrame.Close, MenuFrame.Back, "Cancel", "No", "Tabs/Home", "Places/Home"];

    /// <summary>What answers a tap there and leads out: by the name of the button, or because it says "OK".</summary>
    private IEnumerable<string> ExitsHere => Exits.Concat(phone.Desk.PopUp != null ? [] : phone.Desk.Page switch
    {
        EndPage => ["Next", "Anywhere", "Ok", "Stop", "Later"], // after a fight one goes on, and not back
        Equip.ColumnsPage => ["Finish"],
        RoomScreens.StrangerPage => ["Stop"], // "Stop looking"
        _ => Array.Empty<string>(),
    }).Where(phone.Has).Concat(phone.Shown.Where(e => e.Text == "OK" && UiKit.Parts.Answers(e)).Select(e => e.Id)).ToArray();

    /// <summary>These pass by themselves in a moment: the breath after a scene, and both teams before a fight of the Arena.</summary>
    private static readonly string[] Pass = ["BreathPopUp", "EntrancePopUp"];

    /// <summary>By a button that one sees. False: there is none, or it leads nowhere.</summary>
    private bool Out(string page)
    {
        if (phone.Desk.Page is Game.Home.HomePage && phone.Desk.PopUp == null) return true;
        for (var tries = 0; tries < 3; tries++) // the first tap may only end a show
        {
            foreach (var exit in ExitsHere)
            {
                if (!phone.Has(exit)) continue;
                phone.Tap(exit);
                if (phone.HasFight || Page() != page) return true;
            }
            // A drawer lies over the way out, and the button that opened it shuts it.
            if (phone.Own.FirstOrDefault(e => e.State == State.Selected && Row(e.Id) == "Say" && UiKit.Parts.Answers(e)) is { } drawer) phone.Tap(drawer.Id);
            phone.Pass(3); // some pages go on by themselves
            phone.Settle();
            if (phone.HasFight || Page() != page) return true;
        }
        return false;
    }

    /// <summary>The app comes back to the front while there is no line: it asks for everything anew, gets no answer, and says so. Then the line is there again.</summary>
    private void Break(string page)
    {
        // Once with a good line, for what is there only later or the second time.
        phone.Desk.Refresh();
        Quiet();
        if (phone.HasFight || Page() != page) return;
        var was = Says();
        phone.Wire.Lose = _ => Loss.OfTheRequest;
        phone.Desk.Refresh();
        phone.Settle();
        phone.Wire.Lose = null;
        if (!PromiseTests.IsOffline(phone))
        {
            Cut.Add($"{page}: nobody says that the line broke: {phone.Where}");
            return;
        }
        for (var i = 0; i < 5 && PromiseTests.IsOffline(phone); i++) phone.Tap("Yes");
        Quiet();
        if (phone.HasFight) return;
        if (Page() != page) Cut.Add($"{page}: after Retry this is {Page()}");
        else if (!_turns.Contains(page) && !Same(was, Says(), page) && !phone.Shown.Any(e => Clock().IsMatch(e.Text ?? ""))) Cut.Add($"{page}: after Retry it is another one: {string.Join(", ", was.Keys.Union(Says().Keys).Where(id => was.GetValueOrDefault(id) != Says().GetValueOrDefault(id)).Take(5).Select(id => $"{id} was '{was.GetValueOrDefault(id)}' and is '{Says().GetValueOrDefault(id)}'"))}");
        else Lines++;
    }

    /// <summary>False: this is Home, and nothing is left.</summary>
    private bool Back(string page)
    {
        if (Careful && !(phone.Desk.Way.Depth == 1 && phone.Desk.PopUp == null))
        {
            if (Out(page))
            {
                _noExit.Remove(page);
                return true;
            }
            _locked.Add($"{page}: {phone.Where}");
            _noExit.Remove(page);
        }
        var before = Picture();
        if (phone.Desk.BackPressed())
        {
            for (var tries = 0; tries < 5; tries++)
            {
                phone.Settle();
                if (Picture() != before || Page() != page) return true;
                phone.Pass(30); // a show that has to come to its end
                phone.Settle();
                if (Page() != page) return true;
                if (!phone.Desk.BackPressed()) break;
            }
        }
        if (phone.Desk.Way.Depth == 1 && phone.Desk.PopUp == null) return false;
        Find($"nobody gets out of {page}: {phone.Where}");
        // As somebody who closes the app.
        return false;
    }

    /// <summary>A bar at the foot has led away from a page that was not done: back to it by the same buttons.</summary>
    private bool Lead()
    {
        while (_left.Where(left => left.Value > 0 && _led.GetValueOrDefault(left.Key) < 5 && Way(left.Key) != null).Select(left => left.Key).FirstOrDefault() is { } page)
        {
            _led[page] = _led.GetValueOrDefault(page) + 1;
            foreach (var button in Way(page)!)
            {
                if (!phone.Has(button)) break;
                phone.Tap(button);
                if (phone.HasFight) break;
            }
            if (!phone.HasFight && Page() == page) return true;
            if (phone.HasFight) return true;
            phone.GoHome();
        }
        return false;
    }

    /// <summary>The shortest way from Home, by the buttons that led there before.</summary>
    private List<string>? Way(string to)
    {
        Dictionary<string, List<string>> known = new() { ["HomePage@Home"] = [] };
        var next = new Queue<string>(known.Keys);
        while (next.TryDequeue(out var page))
        {
            if (page == to) return known[page];
            foreach (var (button, there) in (_ways.GetValueOrDefault(page) ?? []).Concat(_ways.GetValueOrDefault(_bars.GetValueOrDefault(page, "")) ?? []))
                if (known.TryAdd(there, [.. known[page], button])) next.Enqueue(there);
        }
        return null;
    }

    /// <summary>What nobody has pressed, where it was seen last.</summary>
    public IEnumerable<string> Left => _left.Where(left => left.Value > 0).Select(left => $"{left.Key}: {left.Value}");

    /// <summary>Its own buttons first, then those of the bars, which lead away.</summary>
    /// <returns>With the name under which it is written down: that of the page, or of the bars that many pages share.</returns>
    private (Element Button, string Bar)? Next(string page)
    {
        // What lies under the tab that is open comes before the next tab: nothing leads back to it.
        var open = phone.Own.Where(e => e.State == State.Selected).Select(e => Row(e.Id)).Where(row => row != "").ToHashSet();
        if (phone.Own.Where(e => Buttons(e).Any() && Fresh(page, e) && e.Id != MenuFrame.Back && e.Id != MenuFrame.Close).OrderBy(e => ForGood.Contains(e.Id)).ThenBy(e => e.State != State.Selected && open.Contains(Row(e.Id))).FirstOrDefault() is { } own) return (own, page);
        var bar = Bar;
        return phone.Desk.PopUp == null && phone.Frame.FirstOrDefault(e => Buttons(e).Any() && Fresh(bar, e)) is { } shared ? (shared, bar) : null;
    }

    /// <summary>After these nothing leads back to the result of a fight, so its other buttons come first.</summary>
    private static readonly string[] ForGood = ["Ok", "Again", "Auto", "Anywhere"];

    /// <summary>Pages/giants stands in the row "Pages".</summary>
    private static string Row(string id) => id.LastIndexOf('/') is > 0 and var at ? id[..at] : "";

    private string Bar => "the frame of " + phone.Desk.Page!.Foot;

    private static IEnumerable<string> Buttons(Element e)
    {
        if (UiKit.Parts.Answers(e) && !NoButtons.Contains(e.Id) && !e.Id.StartsWith("Picture/") && !(e.Part == "art" && e.Art == "clear")) yield return e.Id;
    }

    /// <summary>What takes a tap and does nothing with it: the dark behind a window, the ground and a figure that a finger turns, a slider, and the next banner while it slides in. And a place where nothing is drawn yet: nobody sees a button there.</summary>
    private static readonly string[] NoButtons = ["Shade", "Night", "Water", "Stage/Ground", "Volume/effects", "Banner/Next"];

    private bool Fresh(string page, Element e)
    {
        if (Leaves(page, e.Id)) return false;
        var done = _pressed.TryGetValue(page, out var there) ? there : _pressed[page] = [];
        var name = Name(e);
        if (done.Contains(name)) return false;
        var kind = Kind(name);
        return kind == name || done.Count(id => Kind(id) == kind) < OfAKind;
    }

    private void Press(string page, string bar, Element e, string chosen)
    {
        _led[page] = 0;
        _pressed[bar].UnionWith([chosen, Name(e)]);
        Presses++;
        var hurries = e.Id.StartsWith("Anywhere");
        var seen = hurries ? "" : page; // a tap on the page itself hurries just what moves by itself
        var (id, text, was, state, dull) = (e.Id, e.Text, Parts(seen), e.State, IsDull(e));
        _ = Calls();
        _left[page] = phone.Own.Count(one => Buttons(one).Any() && Fresh(page, one));
        phone.Tap(id);
        if (page.EndsWith("@Room") && !e.Id.StartsWith("More/")) phone.AnswersLive(() => Page() != page || !Same(was, Parts(page)));
        var to = phone.HasFight ? "a fight" : Page();
        if (to != page && !phone.HasFight) (_ways.TryGetValue(bar, out var ways) ? ways : _ways[bar] = [])[id] = to;
        var calls = Calls();
        var nothing = !phone.HasFight && to == page && calls == "" && Same(was, Parts(seen));
        // One tap can end a show that looks as if it were over. The next one has to do something.
        if (nothing && hurries && phone.Has(id))
        {
            phone.Tap(id);
            nothing = !phone.HasFight && Page() == page && Same(was, Parts(seen));
        }
        // It has turned just now: by the tap, or by itself?
        if (!phone.HasFight && to != page && calls == "" && _turns.Contains(page) && Page().Split(' ')[0] == page.Split(' ')[0]) nothing = true;
        if (nothing && !hurries && state != State.Selected && (_restless.GetValueOrDefault(page)?.Count > 0 || _turns.Contains(page))) nothing = !MovesWhatMoves(page, id);
        log($"{page} [{id} '{text}']{(to != page ? " -> " + to : "")}{(nothing ? " NOTHING" + (state == State.Selected ? " (chosen already)" : "") : "")}{(calls == "" ? "" : " {" + calls + "}")}{Said()}");
        if (nothing && state != State.Selected) Find($"{page}: nothing happens on [{id} '{text}']", dull);
        Look($"{page} [{id} '{text}']");
    }

    /// <summary>What comes late, such as the answer to what the page asked for when it opened, is there before a finger comes: else it would count as what the button did.</summary>
    private void Quiet()
    {
        for (var tries = 0; tries < 20; tries++)
        {
            phone.Settle();
            if (phone.HasFight) return;
            var (page, was) = (Page(), Parts(""));
            phone.Pass(.2f);
            phone.Settle();
            if (phone.HasFight || Page() == page && Same(was, Parts(""), page)) return;
        }
        Find($"{Page()}: it never comes to rest");
    }

    /// <summary>Looks at a new page for some seconds and touches nothing.</summary>
    private void Watch(string page)
    {
        var restless = _restless[page] = [];
        phone.Settle();
        var was = Parts(page);
        for (var second = 0; second < 8; second++)
        {
            phone.Pass(1);
            phone.Settle();
            if (phone.HasFight || Page() != page)
            {
                if (!phone.HasFight && phone.Desk.PopUp == null && Page().Split(' ')[0] == page.Split(' ')[0]) _turns.Add(page);
                // A window has come up in the middle, such as the reward of the day on Home: what moves here is not known yet, so it is looked at anew.
                else if ((_cutShort[page] = _cutShort.GetValueOrDefault(page) + 1) <= 5) _seen.Remove(page);
                return;
            }
            var now = Parts(page);
            foreach (var id in was.Keys.Union(now.Keys).Where(id => was.GetValueOrDefault(id) != now.GetValueOrDefault(id))) restless.Add(id);
            was = now;
        }
        if (restless.Count > 0) log($"    moves by itself on {page}: {string.Join(" ", restless)}");
    }

    /// <summary>Some buttons only change what also moves by itself, such as the words under the hero of Home. So: does it move after a tap, and not in the same time without one?</summary>
    private bool MovesWhatMoves(string page, string id)
    {
        var moved = 0;
        for (var round = 0; round < 3; round++)
        {
            phone.Pass(3);
            // Banners that turn by themselves come round again.
            for (var wait = 0; wait < 60 && (Page() != page || !phone.Has(id)); wait++) phone.Pass(.5f);
            phone.Settle();
            var first = Says();
            phone.Settle();
            var (alone, stands) = (Says(), Page() == page && phone.Has(id));
            if (phone.HasFight || !stands) continue;
            phone.Tap(id);
            if (phone.HasFight) return true;
            var after = Says();
            if (after.Keys.Union(alone.Keys).Any(one => after.GetValueOrDefault(one) != alone.GetValueOrDefault(one) && first.GetValueOrDefault(one) == alone.GetValueOrDefault(one))) moved++;
        }
        return moved >= 2;
    }

    /// <summary>The words, the pictures, and what can be tapped. What only shines or floats is left out.</summary>
    private Dictionary<string, string> Says() => phone.Shown.GroupBy(e => e.Id).ToDictionary(e => e.Key, e => string.Join("|", e.Select(one => $"{one.Text}|{one.Text2}|{one.Text3}|{Breathless(one.Art)}|{one.State}|{(one.Tint == "off" ? "off" : "")}")));

    /// <summary>A hero of the team breathes by himself (T-245), so that is no answer to a tap: whichever of his drawings he shows, he is the same.</summary>
    private static string? Breathless(string? art) =>
        art != null && art.StartsWith("stand_") && Units.TeamStrip.Drawings.LastOrDefault(art.EndsWith) is { Length: > 0 } drawing ? art[..^drawing.Length] : art;

    /// <summary>What went wrong since the last look.</summary>
    private void Look(string after)
    {
        for (; _faults < phone.Faults.Count; _faults++) Find($"{after}: a fault: {phone.Faults[_faults]}");
    }

    private void LookAt(string page)
    {
        var own = phone.Own.Where(e => e.Id is not ("Place" or "Shade" or "Back" or "Title" or "Title/Room" or "Foot" or "List/End")).ToArray();
        log($"== {page}: {string.Join(" | ", own.Select(e => $"{e.Id}{(UiKit.Parts.CanBeTouched(e) ? "*" : "")}={e.Text}{(e.Text2 == null ? "" : "/" + e.Text2)}{(e.Text3 == null ? "" : "/" + e.Text3)}{(e.Mark == null ? "" : " !" + e.Mark)}{(e.State == State.Normal ? "" : " " + e.State)}{(e.Tint == "off" ? " off" : "")}"))}");
        if (own.All(e => string.IsNullOrWhiteSpace(e.Text) && string.IsNullOrWhiteSpace(e.Text2))) Find($"{page}: there is not a word on it: {phone.Where}");
        foreach (var e in phone.Shown)
            foreach (var text in new[] { e.Text, e.Text2, e.Text3, e.Tag, e.Flag })
                if (text != null && (Raw().IsMatch(text) || _names.Contains(text))) Find($"{page}: no words for a player: {e.Id} says '{text}'");
    }

    /// <summary>
    /// What takes a tap and says nothing, on purpose: what only shows something; the breath after a scene.
    /// </summary>
    private static readonly string[] OnPurpose =
    [
        "ItemEnhancePage@Equip_enhance: nothing happens on [Place/",
        "ItemBreakPage@Equip_break: nothing happens on [Place/", "ArenaTeamPage@Arena: nothing happens on [Theirs/", "ArenaEndPage@Arena: nothing happens on [Mine/", "ArenaEndPage@Arena: nothing happens on [Theirs/", "MissionsPage@Starter: nothing happens on [Today ", "StoryPage@News: nothing happens on [Story ", "MissionsPage@Missions: nothing happens on [Today ", "BreathPopUp: there is not a word on it", "RoomPage@Room: nothing happens on [More/",
        "RevealPopUp: nothing happens on [Card/", // it shows who came, and the page behind it leads to him
        "EventListPage: nothing happens on [Event ", // the head of the page that one is on
        "SumPage: nothing happens on [Member/", // who has fought
        "DetailsPopUp: nothing happens on [Rows", // a tap there ends the running up of the numbers, and later nothing
    ];

    /// <summary>The same, but only while the button is dull: a live one that does nothing is a find.</summary>
    private static readonly string[] OnPurposeWhenDull =
    [
        "ColumnsPage@Columns: nothing happens on [Tabs/", // the page has its own "Finish"
        "BuyPopUp: nothing happens on [Fewer", "BuyPopUp: nothing happens on [MorePieces", // minus and plus at their end
        "ItemEnhancePage@Equip_enhance: nothing happens on [Less ", "ItemEnhancePage@Equip_enhance: nothing happens on [More ", // the same
        "ItemEnhancePage@Equip_list: nothing happens on [Less ", "ItemEnhancePage@Equip_list: nothing happens on [More ", // and from the page of an item, which the lists lead to
        "ItemEnhancePage@Equip_break: nothing happens on [Less ", "ItemEnhancePage@Equip_break: nothing happens on [More ",
        "BuyPopUp: nothing happens on [Most", // it is never dull itself: IsDull says when there is nothing left for it to do
    ];

    /// <summary>"Most" goes up to what is sold and to what one can pay. There is nothing for it to do when the plus is dull, or when the price of one more is not there.</summary>
    private bool IsDull(Element e)
    {
        if (e.Tint == "off") return true;
        if (e.Id != "Most" || phone.Own.FirstOrDefault(one => one.Id == "MorePieces") is not { } plus) return false;
        if (plus.Tint == "off") return true;
        long First(string id) => Numbers().Match((phone.Own.FirstOrDefault(one => one.Id == id)?.Text ?? "0").Replace(",", "")) is { Success: true } number ? long.Parse(number.Value) : 0;
        var (price, count) = (First("Price/0"), Math.Max(1, First("Count")));
        return First("Held/0") < price + price / count;
    }

    /// <summary>A page that opens from several places stands in the list without them.</summary>
    public static bool IsOnPurpose(string what) =>
        OnPurpose.Any(one => what.StartsWith(one) || what.Split('@') is [var page, var rest] && rest.IndexOf(':') is > 0 and var at && (page + rest[at..]).StartsWith(one));

    private void Find(string what, bool dull = false)
    {
        if (IsOnPurpose(what) || dull && OnPurposeWhenDull.Any(what.StartsWith)) return;
        Finds.Add(what);
        log("!!  " + what);
    }

    private string Calls()
    {
        var all = phone.Wire.Calls.Skip(_calls).ToArray();
        _calls += all.Length;
        return string.Join(", ", all.Where(c => c.OfATap).Select(c => c.Call + (c.Code == "" ? "" : "!" + c.Code)).Distinct());
    }

    private string Said() => phone.Desk.PopUp is MessagePopUp box && phone.Own.FirstOrDefault(e => e.Id == "Box") is { } said ? $" says '{said.Text}: {said.Text2}'" : "";

    public string Page()
    {
        var page = phone.Desk.Page!;
        var name = page.GetType().Name;
        if (phone.Desk.Way.Place != name) name += "@" + phone.Desk.Way.Place;
        if (page is SummonScreens.BannerView && phone.Shown.FirstOrDefault(e => e.Id == MenuFrame.Title) is { } title) name += " " + title.Text; // each has its own rules
        if (phone.Desk.PopUp is not { } box) return name;
        return box is MessagePopUp && phone.Own.FirstOrDefault(e => e.Id == "Box") is { } said ? $"Message '{Numbers().Replace(said.Text + ": " + said.Text2, "#")}'" : box.GetType().Name + (box is RoomScreens.UnitsPopUp ? " over " + name : ""); // whom one chooses there is for something else each time
    }

    /// <summary>All that a player sees, part by part.</summary>
    private Dictionary<string, string> Parts(string page)
    {
        var parts = new Dictionary<string, string>();
        foreach (var e in phone.Shown) parts[e.Id] = parts.GetValueOrDefault(e.Id) + $"|{e.Text}|{e.Text2}|{e.Text3}|{e.State}|{e.Tint}|{e.Mark}|{e.Count}|{e.On}|{e.Icon}|{Breathless(e.Art)}|{e.Form}|{e.Flag}|{string.Join(",", e.Numbers)}";
        parts["the clipboard"] = phone.Clipboard;
        parts["the web"] = phone.Web.Count.ToString();
        foreach (var id in _restless.GetValueOrDefault(page) ?? []) parts.Remove(id);
        return parts;
    }

    private bool Same(Dictionary<string, string> one, Dictionary<string, string> other, string page = "")
    {
        var restless = _restless.GetValueOrDefault(page);
        return one.Keys.Union(other.Keys).All(id => restless?.Contains(id) == true || one.GetValueOrDefault(id) == other.GetValueOrDefault(id));
    }

    private string Picture() => string.Join("\n", Parts("").Select(part => part.Key + part.Value)) + Page();

    /// <summary>A dull button only says what is missing. It is pressed again when it is ready.</summary>
    private static string Name(Element e) => e.Tint == "off" ? e.Id + "/dull" : e.Id;

    /// <summary>Rows of which there can be any number.</summary>
    private static readonly string[] Rows = ["Card", "Licence", "Member", "Slot", "Recipe", "Line", "Save", "Load"];

    /// <summary>Unit/17 and Unit/23 are of a kind.</summary>
    private string Kind(string id) => string.Join("/", id.Split('/').Select((part, at) => at > 0 && (_names.Contains(part) || (part.Length > 1 || Rows.Contains(id.Split('/')[0])) && Numbers().Replace(part, "") is "" or "-" || Guid.TryParse(part, out _)) ? "#" : part));

    /// <summary>The ids of /config: no player should ever read one.</summary>
    private static IEnumerable<string> Names(Phone phone)
    {
        var tables = phone.Config.Tables;
        return tables.StageTable.All.Select(x => x.Id).Concat(tables.UnitTable.All.Select(x => x.Id)).Concat(tables.EquipmentTable.All.Select(x => x.Id)).Concat(tables.MaterialTable.All.Select(x => x.Id)).Where(id => id.Any(c => c is '_' or >= '0' and <= '9'));
    }

    [GeneratedRegex(@"\{[a-z_]+[:}]|\b[a-z]+_[a-z0-9_]+\b")]
    private static partial Regex Raw();

    /// <summary>Such as "00:07": it goes on in real time.</summary>
    [GeneratedRegex("^[0-9]+:[0-9]{2}$")]
    private static partial Regex Clock();

    [GeneratedRegex(@"[0-9]+")]
    private static partial Regex Numbers();
}
