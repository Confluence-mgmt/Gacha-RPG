using System.Diagnostics;
using System.Text.RegularExpressions;
using Game.Menu;
using Game.Quests;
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
            if (_seen.Add(page)) LookAt(page);
            if (Next(page) is { } button)
            {
                Press(page, button);
                continue;
            }
            if (!Back(page)) return;
        }
        Finds.Add($"not through after {Presses} presses");
    }

    /// <summary>False: this is Home, and nothing is left.</summary>
    private bool Back(string page)
    {
        var before = Picture();
        if (phone.Desk.BackPressed())
        {
            for (var tries = 0; tries < 5; tries++)
            {
                phone.Settle();
                if (Picture() != before || Page() != page) return true;
                phone.Pass(30); // a show that has to come to its end
                if (!phone.Desk.BackPressed()) break;
            }
        }
        if (phone.Desk.Way.Depth == 1 && phone.Desk.PopUp == null) return false;
        Find($"nobody gets out of {page}: {phone.Where}");
        // As somebody who closes the app.
        return false;
    }

    /// <summary>Its own buttons first, then those of the bars, which lead away.</summary>
    private Element? Next(string page)
    {
        if (phone.Own.FirstOrDefault(e => Buttons(e).Any() && Fresh(page, e) && e.Id != MenuFrame.Back && e.Id != MenuFrame.Close) is { } own) return own;
        return phone.Desk.PopUp == null ? phone.Frame.FirstOrDefault(e => Buttons(e).Any() && Fresh("the frame of " + phone.Desk.Page!.Foot, e)) : null;
    }

    private static IEnumerable<string> Buttons(Element e)
    {
        if (Parts.Answers(e)) yield return e.Id;
    }

    private bool Fresh(string page, Element e)
    {
        if (Leaves(page, e.Id)) return false;
        var done = _pressed.TryGetValue(page, out var there) ? there : _pressed[page] = [];
        if (done.Contains(e.Id)) return false;
        var kind = Kind(e.Id);
        return kind == e.Id || done.Count(id => Kind(id) == kind) < OfAKind;
    }

    private void Press(string page, Element e)
    {
        var isFrame = phone.Frame.Contains(e);
        _pressed[isFrame ? "the frame of " + phone.Desk.Page!.Foot : page].Add(e.Id);
        Presses++;
        var (id, text, was, state) = (e.Id, e.Text, Picture(), e.State);
        phone.Tap(id);
        var to = phone.HasFight ? "a fight" : Page();
        var calls = Calls();
        var nothing = !phone.HasFight && calls == "" && Picture() == was;
        log($"{page} [{id} '{text}']{(to != page ? " -> " + to : "")}{(nothing ? " NOTHING" + (state == State.Selected ? " (chosen already)" : "") : "")}{(calls == "" ? "" : " {" + calls + "}")}{Said()}");
        if (nothing && state != State.Selected) Find($"{page}: nothing happens on [{id} '{text}']");
        Look($"{page} [{id} '{text}']");
    }

    /// <summary>What went wrong since the last look.</summary>
    private void Look(string after)
    {
        for (; _faults < phone.Faults.Count; _faults++) Find($"{after}: a fault: {phone.Faults[_faults]}");
    }

    private void LookAt(string page)
    {
        var own = phone.Own.Where(e => e.Id is not ("Place" or "Shade" or "Back" or "Title" or "Title/Room" or "Foot" or "List/End")).ToArray();
        log($"== {page}: {string.Join(" | ", own.Select(e => $"{e.Id}{(Parts.CanBeTouched(e) ? "*" : "")}={e.Text}{(e.Text2 == null ? "" : "/" + e.Text2)}{(e.Text3 == null ? "" : "/" + e.Text3)}{(e.Mark == null ? "" : " !" + e.Mark)}{(e.State == State.Normal ? "" : " " + e.State)}{(e.Tint == "off" ? " off" : "")}"))}");
        if (own.All(e => string.IsNullOrWhiteSpace(e.Text) && string.IsNullOrWhiteSpace(e.Text2))) Find($"{page}: there is not a word on it: {phone.Where}");
        foreach (var e in phone.Shown)
            foreach (var text in new[] { e.Text, e.Text2, e.Text3, e.Tag, e.Flag })
                if (text != null && (Raw().IsMatch(text) || _names.Contains(text))) Find($"{page}: no words for a player: {e.Id} says '{text}'");
    }

    private void Find(string what)
    {
        Finds.Add(what);
        log("!!  " + what);
    }

    private string Calls()
    {
        var all = phone.Wire.Calls.Skip(_calls).ToArray();
        _calls += all.Length;
        return string.Join(", ", all.Select(c => c.Call + (c.Code == "" ? "" : "!" + c.Code)).Distinct());
    }

    private string Said() => phone.Desk.PopUp is MessagePopUp box && phone.Own.FirstOrDefault(e => e.Id == "Box") is { } said ? $" says '{said.Text}: {said.Text2}'" : "";

    private string Page()
    {
        var page = phone.Desk.Page!;
        var name = page.GetType().Name;
        if (phone.Desk.Way.Place != name) name += "@" + phone.Desk.Way.Place;
        if (phone.Desk.PopUp is not { } box) return name;
        return box is MessagePopUp && phone.Own.FirstOrDefault(e => e.Id == "Box") is { } said ? $"Message '{Numbers().Replace(said.Text + ": " + said.Text2, "#")}'" : box.GetType().Name;
    }

    /// <summary>All that a player sees, without what runs by itself.</summary>
    private string Picture() => string.Join("\n", phone.Shown.Select(e => $"{e.Id}|{e.Text}|{e.Text2}|{e.Text3}|{e.State}|{e.Tint}|{e.Mark}|{e.Count}|{e.On}|{e.Icon}|{e.Art}|{e.Form}|{e.Flag}|{string.Join(",", e.Numbers)}")) + Page() + phone.Clipboard + phone.Opened.Count;

    /// <summary>Unit/17 and Unit/23 are of a kind.</summary>
    private string Kind(string id) => string.Join("/", id.Split('/').Select((part, at) => at > 0 && (_names.Contains(part) || part.Length > 1 && Numbers().Replace(part, "") is "" or "-" || Guid.TryParse(part, out _)) ? "#" : part));

    /// <summary>The ids of /config: no player should ever read one.</summary>
    private static IEnumerable<string> Names(Phone phone)
    {
        var tables = phone.Config.Tables;
        return tables.StageTable.All.Select(x => x.Id).Concat(tables.UnitTable.All.Select(x => x.Id)).Concat(tables.EquipmentTable.All.Select(x => x.Id)).Concat(tables.MaterialTable.All.Select(x => x.Id)).Where(id => id.Any(c => c is '_' or >= '0' and <= '9'));
    }

    [GeneratedRegex(@"\{[a-z_]+[:}]|\b[a-z]+_[a-z0-9_]+\b")]
    private static partial Regex Raw();

    [GeneratedRegex(@"[0-9]+")]
    private static partial Regex Numbers();
}
