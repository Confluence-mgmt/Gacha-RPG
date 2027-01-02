using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.MenuPages;
using Game.Net;
using Game.UiKit;
using Grpc.Core;

namespace Game.ArenaScreens
{
    /// <summary>
    /// After a fight: tells the server how it ended, and shows what he says of it: medals, badge or rating. Until he answers the player
    /// may leave. The fight is still open then, and "Continue" in the Arena leads back here.
    /// </summary>
    public sealed class ArenaEndPage : MenuPage
    {
        /// <summary>A quick answer needs no words about waiting.</summary>
        private const float Quiet = 700;

        private readonly ArenaEnd _end;
        private readonly ArenaInfo? _before = ArenaPlaces.Info;
        private ArenaFightReply? _reply;
        private bool _isOver, _idle, _renewed;
        private float _waited;

        public ArenaEndPage(ArenaEnd end) => _end = end;

        public override MenuFoot Foot => MenuFoot.Nothing;
        public override bool HasBack => false;
        public override string? Main => IsWaiting ? _idle ? Desk.Words.Text(TextIds.Send) : null : Desk.Words.Text(TextIds.Ok);

        private NameReport? Report => ArenaPlaces.ReportOf(Desk, _end.Info.Against, _end.Info.Token);

        private bool IsWaiting => _reply == null && !_isOver;

        public override Task LoadAsync()
        {
            if (IsWaiting && !(Desk.PopUp is MessagePopUp)) Send(); // its Retry sends the same one
            return Task.CompletedTask;
        }

        private void Send() => _ = Desk.ChangeAsync(_end.Request, (s, r) => s.Service<IArenaService>().FinishArena(r), Take, Refused, Unknown, (Desk.Words.Text(TextIds.Later), Leave));

        /// <summary>The phone may not send this request any more, as after its clock went back. That is no answer. Once more with a new id: the server goes by the token.</summary>
        private void Unknown()
        {
            if (!IsWaiting || _renewed || !Stands) return;
            _renewed = true;
            _end.Renew();
            ArenaPlaces.Notes.End = _end;
            Send();
        }

        private void Take(ArenaFightReply reply)
        {
            if (!IsWaiting) return; // it was asked twice, and has the same answer twice
            _reply = reply;
            ArenaPlaces.Take(reply.Now);
            Desk.Player.Take(reply.Received);
            Done();
        }

        private bool Refused(RpcException refusal)
        {
            ArenaPlaces.Refused(refusal);
            var code = ServerFaults.CodeOf(refusal);
            if (code != ArenaErrorCodes.FightOver && code != ErrorCodes.NotFound || !IsWaiting) return false;
            _isOver = true;
            Done();
            return true;
        }

        private void Done()
        {
            ArenaFights.Over(_end.Request.Token);
            Show();
            Desk.Refresh(); // a mission may count it
        }

        public override void Tick(float milliseconds)
        {
            if (!IsWaiting) return;
            _waited += milliseconds;
            var idle = _waited >= Quiet && !Desk.Busy;
            if (idle == _idle) return;
            _idle = idle;
            Show();
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var won = _reply?.Result == ArenaResult.Won;
            var title = _isOver ? TextIds.Changed : _reply?.Result switch
            {
                null => TextIds.Title,
                ArenaResult.Won => TextIds.Won,
                ArenaResult.Lost => TextIds.Lost,
                ArenaResult.Differs => TextIds.Differs,
                ArenaResult.TooLate => TextIds.TooLate,
                _ => TextIds.NotCounted,
            };
            yield return Make.Part("Head", "name-plate", "top", 190, 400, 700, 100, e => (e.Text, e.Role, e.Tint) = (words.Text(title), "title", won ? "title" : null));
            yield return Make.Part("Against/Strip", "art", "top", 150, 536, 780, 60, e => (e.Art, e.Tint) = ("band", "shade"));
            yield return Make.Text("Against", "top", 170, 536, 740, 60, ArenaPlaces.NameOf(Desk, _end.Info.Against) + "   " + words.Text(TextIds.Power, ("power", Written.Number(_end.Info.Against.Power))), "label", "center");
            foreach (var e in ArenaPlaces.Team(Desk, "Mine", _end.Info.Mine.Select(u => u.Unit).ToArray(), 630, still: true)) yield return e;
            if (IsWaiting)
            {
                if (!_idle) yield break;
                var left = _end.UntilMs - Desk.Now.ToUnixTimeMilliseconds();
                yield return Make.Text("Words", "top", 130, 1040, 820, 220, left > 0 ? words.Text(TextIds.WaitingTime, ("time", Desk.Left(_end.UntilMs))) : words.Text(TextIds.Waiting), "number", "center", true);
                yield return Make.Part("Later", "second-button", "bottom", 44, 1909, 230, 112, e => e.Text = words.Text(TextIds.Later));
                yield break;
            }
            var about = _isOver ? TextIds.ChangedAbout : _reply!.Result switch
            {
                ArenaResult.Won => null,
                ArenaResult.Lost => TextIds.LostAbout,
                ArenaResult.Differs => TextIds.DiffersAbout,
                ArenaResult.TooLate => TextIds.TooLateAbout,
                _ => TextIds.NotCountedAbout,
            };
            var y = 1040f;
            if (about != null)
            {
                yield return Make.Text("Words", "top", 130, y, 820, 200, words.Text(about), "number", "center", true);
                y += 220;
            }
            // He may not come up in the list again.
            if (Report != null) yield return Make.Part(NameReport.Button, "second-button", "bottom", 800, 1909, 262, 112, e => e.Text = words.Text(MenuPages.TextIds.ReportPlayer));
            if (_reply == null) yield break;
            foreach (var line in _reply.Received.Lines)
            {
                yield return Make.Part("Got/" + line.Id, "list-row", "top", 150, y, 780, 116, e =>
                {
                    Menu.Things.Show(Desk.Config, e, line.Id);
                    (e.Form, e.Text) = ("button", Quests.Stages.Thing(Desk, line.Id, line.Count));
                });
                y += 128;
            }
            if (Stand(_reply) is { } stand) yield return Make.Part("Stand", "list-row", "top", 150, y, 780, 116, e => (e.Form, e.Icon, e.Text, e.Text2, e.Tint) = ("button", "arena", stand.Text, stand.About, "title"));
        }

        /// <summary>Where he is now: class and badges, or the rating of a Master. What is new about it stands below.</summary>
        private (string Text, string? About)? Stand(ArenaFightReply reply)
        {
            var words = Desk.Words;
            var now = reply.Now;
            var league = ArenaPlaces.League(Desk, now.League, now.Rank);
            var progress = now.League switch
            {
                ArenaLeague.Beginner => words.Text(TextIds.Wins, ("count", now.Wins), ("most", now.WinsNeeded)),
                ArenaLeague.Fighter => words.Text(TextIds.Badges, ("count", now.Badges), ("most", now.BadgesNeeded)),
                _ when reply.RatingMoved != 0 => words.Text(TextIds.RatingMoved, ("rating", Written.Number(now.Rating ?? 0)), ("moved", ArenaPlaces.Signed(reply.RatingMoved))),
                _ => words.Text(TextIds.Rating, ("rating", Written.Number(now.Rating ?? 0))),
            };
            if (_before == null || reply.Result != ArenaResult.Won) return (league, progress);
            if (_before.League != now.League) return (words.Text(TextIds.NewLeague, ("league", league)), progress);
            return _before.Rank != now.Rank ? (words.Text(TextIds.NewRank, ("rank", ArenaPlaces.Rank(now.Rank))), progress) : (league, progress);
        }

        public override void Tapped(string id)
        {
            if (id == MenuFrame.Main && IsWaiting) Send();
            else if (id == MenuFrame.Main || id == "Later") Leave();
            else if (id == NameReport.Button) Report?.Ask();
        }

        public override bool GoesBack()
        {
            Leave();
            return true;
        }

        /// <summary>To the Arena. What led from there to the fight is skipped.</summary>
        private void Leave()
        {
            if (Desk.Busy || !Stands) return;
            _end.IsPutOff = true;
            while (Desk.Way.Now is ArenaEndPage || Desk.Way.Now is ArenaTeamPage)
                if (!Desk.Way.Pop()) break;
            // So that the frame says the right words while this page goes, it lies right in front of the Arena for a moment.
            Desk.Way.Push(Desk.Way.Place, this);
            Desk.Back();
        }
    }
}
