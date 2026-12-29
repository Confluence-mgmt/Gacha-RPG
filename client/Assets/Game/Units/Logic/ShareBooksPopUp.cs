using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Grpc.Core;

namespace Game.Units
{
    /// <summary>
    /// All training books for the whole team with one tap. Before it stands who gets which and what level that makes, as the server says it. Then one step for each hero, one after the other,
    /// each with a request of its own: whatever ends it in between, nobody got anything twice, and what is left is shared anew.
    /// </summary>
    public sealed class ShareBooksPopUp : MenuPopUp
    {
        private const float High = 214, FromTop = 150, Below = 190;

        private readonly long[] _team;
        private Dictionary<long, (LevelUpRequest Request, int Level)> _plan = new Dictionary<long, (LevelUpRequest, int)>();

        /// <summary>From which level each one came, as soon as it was done.</summary>
        private readonly Dictionary<long, int> _from = new Dictionary<long, int>();
        private bool _asked, _works;

        public ShareBooksPopUp(IEnumerable<long> team) => _team = team.Where(id => id != 0).ToArray();

        private bool Ready => _asked && !_works && _plan.Count > 0;

        public override async Task LoadAsync()
        {
            if (_works) return;
            var server = Desk.Server.Service<IGrowthService>();
            var plan = new Dictionary<long, (LevelUpRequest, int)>();
            foreach (var (unit, books) in TeamBooks.Share(Desk, _team).Select(s => (s.Key, s.Value)))
            {
                var request = new LevelUpRequest { RequestId = Guid.NewGuid(), UnitId = unit, Items = books };
                var preview = await server.GetLevelUpPreview(request);
                if (!(preview.After is { } after)) continue; // what the server does not want is not proposed
                request.Seen = preview.Seen;
                plan.Add(unit, (request, after.Now.Unit.Level));
            }
            if (_works) return;
            (_plan, _asked) = (plan, true);
            Show();
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var team = _team.Select(Desk.Player.Unit).Where(u => u != null).Select(u => u!).ToArray();
            var high = FromTop + High * team.Length + Below;
            var top = 1160 - high / 2;
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, high, e => e.Text = words.Text(TextIds.ShareTitle));
            for (var i = 0; i < team.Length; i++)
            {
                var (unit, y, id) = (team[i], top + FromTop + High * i, "Hero/" + i);
                var gets = _plan.TryGetValue(unit.Id, out var step) ? step.Request.Items : null;
                var came = _from.TryGetValue(unit.Id, out var before) && before < unit.Level;
                yield return Make.Part(id, "panel", "middle", 96, y, 888, High - 14);
                yield return Make.Part(id + "/Face", "art", "middle", 112, y + 22, 156, 156, e => e.Art = Things.Face(unit.Unit));
                yield return Make.Text(id + "/Name", "middle", 288, y + 12, 376, 50, UnitCards.Name(Desk, unit), "label");
                yield return Make.Text(id + "/Level", "middle", 672, y + 12, 130, 50, words.Text(TextIds.Level, ("level", came ? before : unit.Level)), "number", "right");
                int? then = came ? unit.Level : gets != null && step.Level > unit.Level ? step.Level : (int?)null;
                if (then != null) yield return Make.Part(id + "/Arrow", "art", "middle", 814, y + 22, 32, 32, e => (e.Art, e.Tint) = ("icon_next", "gain"));
                yield return Make.Text(id + "/Then", "middle", 850, y + 12, 96, 50, then == null ? null : Written.Number(then.Value), "gain", "right");
                yield return Make.Text(id + "/Books", "middle", 288, y + 68, 680, 120, came ? words.Text(TextIds.ShareDone) : !_asked ? words.Text(TextIds.Wait) : gets == null ? words.Text(TextIds.ShareNothing) : TeamBooks.Say(Desk, gets, 3), "small", "left", true);
            }
            var foot = top + high - 164;
            var more = _plan.Count > 0 || !_asked || _from.Count == 0;
            yield return Make.Part(MenuFrame.Close, "second-button", "middle", more ? 110 : 375, foot, 330, 124, e => e.Text = words.Text(TextIds.Shut));
            if (more)
                yield return Make.Part("Share", "main-button", "middle", 480, foot, 490, 124, e =>
                {
                    e.Text = words.Text(TextIds.EnhanceDo);
                    if (_works) e.State = State.Loading;
                    else if (!Ready) e.Tint = "off";
                });
        }

        public override void Tapped(string id)
        {
            if (id == MenuFrame.Close) Desk.Close(this);
            else if (id != "Share") return;
            else if (Ready)
            {
                _works = true;
                Show();
                Next();
            }
            else if (_asked && !_works) Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.ShareTitle), Desk.Words.Text(TextIds.NothingHelps), Desk.Words.Text(TextIds.Shut)));
        }

        /// <summary>One hero, and with his answer the next one. Without an answer the player has Retry with the very same request.</summary>
        private void Next()
        {
            if (!Stands) return; // he closed it: whoever has not had his turn keeps what he is
            if (_plan.Count == 0)
            {
                _works = false;
                Show();
                if (Desk.Page != null) Desk.Load(Desk.Page); // the page behind shows one of them
                return;
            }
            var (unit, request) = (_plan.First().Key, _plan.First().Value.Request);
            _ = Desk.ChangeAsync(request, (s, r) => s.Service<IGrowthService>().LevelUp(r), reply =>
            {
                _plan.Remove(unit);
                _from[unit] = Desk.Player.Unit(unit)?.Level ?? reply.Now.Unit.Level;
                Desk.Player.Take(reply.Now.Unit);
                Desk.Player.Take(reply.Received);
                Show();
                Next();
            }, _ => Stop(), () => Stop());
        }

        /// <summary>Something is not as it was seen, or nobody knows whether it happened: how it is now, and the player decides anew.</summary>
        private bool Stop()
        {
            (_works, _asked, _plan) = (false, false, new Dictionary<long, (LevelUpRequest, int)>());
            Show();
            Desk.Refresh();
            return false;
        }
    }
}
