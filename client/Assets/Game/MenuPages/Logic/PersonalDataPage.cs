using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.HandOver;
using Game.Menu;
using Game.Net;
using Game.UiKit;

namespace Game.MenuPages
{
    /// <summary>What the server holds about the player, as a file to take along, and the way to delete all of it. Open to everybody.</summary>
    public sealed class PersonalDataPage : MenuPage
    {
        /// <summary>The phone's own window that asks where to put the file. Null: there is none here, and then the page has no row for it. MenuPagesFeature sets it, a test its own.</summary>
        public static Func<FileHandOver?>? HandOver { get; set; }

        private PrivacyInfo? _privacy;
        private WindowSays? _end;
        private int? _loading;
        private long _asked;

        public override string? Title => Desk.Words.Text(TextIds.PersonalData);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            if (!(_privacy is { } now))
            {
                for (var i = 0; i < 2; i++) yield return Make.Part("Coming " + i, "panel", "list", 60, 563 + 480 * i, 960, 460, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            var y = 563f;
            if (now.Deletion.IsRunning)
            {
                // It comes first: this is what the player must not miss.
                yield return Make.Part("Running", "panel", "list", 60, y, 960, 440, e => (e.Text, e.Text2) = (words.Text(TextIds.Running),
                    words.Text(now.Deletion.CanTakeBack ? TextIds.RunningUntil : TextIds.RunningNoWay, ("day", Said.Day(now.Deletion.EndsAtMs)), ("time", Desk.Left(now.Deletion.EndsAtMs)), ("latest", Said.Day(now.Deletion.LatestAtMs)))));
                if (now.Deletion.CanTakeBack) yield return Make.Part("Keep", "main-button", "list", 188, y + 290, 704, 130, e => e.Text = words.Text(TextIds.Keep));
                y += 460;
                if (now.Deletion.LiveLinks.Length > 0 && MenuPlaces.Find(MenuPagesPlaces.EndLinks) != null)
                {
                    yield return Make.Part("EndLinks", "second-button", "list", 188, y, 704, 130, e => e.Text = words.Text(TextIds.EndLinks));
                    y += 150;
                }
            }
            if (HandOver?.Invoke() is { } files)
            {
                foreach (var e in Export(now, files, y)) yield return e;
                y += 540;
            }
            if (now.Deletion.IsRunning)
            {
                if (Asks(y) is { } ask) yield return ask;
                yield break;
            }
            yield return Make.Part("Delete/About", "panel", "list", 60, y, 960, 400, e => (e.Text, e.Text2) = (words.Text(TextIds.Delete), words.Text(TextIds.DeleteAbout)));
            yield return Make.Part("Delete", "danger-button", "list", 188, y + 250, 704, 130, e => e.Text = words.Text(TextIds.DeleteOpen));
            if (Asks(y + 450) is { } question) yield return question;
        }

        /// <summary>Whoever is not sure can ask somebody, before and after.</summary>
        private Element? Asks(float y) => MenuPlaces.FindThere(MenuPagesPlaces.Support) == null ? null
            : Make.Part("Ask", "list-row", "list", 60, y, 960, 240, e => (e.Icon, e.Text, e.Text2) = ("mail", Desk.Words.Text(TextIds.DataAsk), Desk.Words.Text(TextIds.DataAskAbout)));

        private IEnumerable<Element> Export(PrivacyInfo now, FileHandOver files, float y)
        {
            var words = Desk.Words;
            yield return Make.Part("Export/About", "panel", "list", 60, y, 960, 520, e => (e.Text, e.Text2) = (words.Text(TextIds.Export), words.Text(TextIds.ExportAbout)));
            var line = _loading is { } part ? words.Text(TextIds.ExportLoads, ("part", part + 1), ("parts", now.Export?.Parts ?? 1))
                : files.IsOpen ? words.Text(TextIds.ExportWhere)
                : _end == WindowSays.Kept ? words.Text(TextIds.ExportSaved)
                : _end == WindowSays.Cancelled ? words.Text(TextIds.ExportCancelled)
                : now.Export is { } there ? words.Text(TextIds.ExportThere, ("day", Said.Day(there.MadeAtMs)), ("next", Said.Day(there.NextAtMs))) : null;
            yield return Make.Text("Export/State", "list", 92, y + 262, 896, 100, line, "quiet", "left", true);
            yield return Make.Part("Export", "second-button", "list", 92, y + 372, 430, 126, e =>
            {
                e.Text = words.Text(now.ExportRefused == null ? TextIds.ExportMake : TextIds.ExportLoad);
                if (_loading != null || files.IsOpen || now.ExportRefused != null && now.Export == null) e.Tint = "off";
            });
        }

        public override async Task LoadAsync()
        {
            _privacy = await Desk.Server.Service<IPrivacyService>().GetPrivacy();
            Show();
        }

        public override void Tick(float milliseconds)
        {
            // Another file can be made from a moment on, and the page may stand there then.
            if (!(_privacy is { ExportRefused: { }, Export: { } export }) || export.NextAtMs == _asked || Desk.Now.ToUnixTimeMilliseconds() < export.NextAtMs) return;
            _asked = export.NextAtMs;
            Desk.Load(this);
        }

        public override void Tapped(string id)
        {
            if (!(_privacy is { } now)) return;
            if (id == "Delete") Desk.Go(new DeletionPage());
            else if (id == "Ask") Desk.Go(MenuPagesPlaces.Support);
            else if (id == "EndLinks") Desk.Go(MenuPagesPlaces.EndLinks, now.Deletion);
            else if (id == "Keep")
                _ = Desk.ChangeAsync(new KeepAccountRequest { RequestId = Guid.NewGuid() }, (s, r) => s.Service<IPrivacyService>().KeepAccount(r), deletion =>
                {
                    now.Deletion = deletion;
                    Show();
                    Here.Again();
                    Desk.Load(this);
                }, Refused);
            else if (id != "Export" || _loading != null || !(HandOver?.Invoke() is { IsOpen: false } files)) return;
            else if (now.ExportRefused == null)
                _ = Desk.ChangeAsync(new ExportDataRequest { RequestId = Guid.NewGuid() }, (s, r) => s.Service<IPrivacyService>().ExportData(r), export =>
                {
                    (now.Export, now.ExportRefused) = (export, PrivacyErrorCodes.ExportTooSoon);
                    Fetch(export, files);
                }, Refused);
            else if (now.Export != null) Fetch(now.Export, files);
            else Desk.Say(now.ExportRefused);
        }

        private bool Refused(Grpc.Core.RpcException refusal)
        {
            if (PrivacyRefused.Of(refusal) is { } it) _privacy = it.Now;
            Show();
            return false;
        }

        /// <summary>
        /// The parts are only in memory until all are there. Then the phone asks where to put the file, and nothing stays in the app. Its window
        /// must not come up over a fight or another page: the file is not loaded to its end then, and lies nowhere.
        /// </summary>
        private async void Fetch(ExportInfo export, FileHandOver files)
        {
            var whose = files.Player;
            _end = null;
            try
            {
                var server = Desk.Server.Service<IPrivacyService>();
                var all = new List<byte>((int)Math.Min(export.Bytes, 1 << 24));
                for (var part = 0; part < export.Parts && Stands; part++)
                {
                    _loading = part;
                    Show();
                    all.AddRange((await server.GetExportPart(new GetExportPartRequest { Id = export.Id, Part = part })).Content);
                }
                _loading = null;
                if (!Stands) return;
                var end = files.GiveAsync("my-data-" + Said.Day(export.MadeAtMs) + ".json", all.ToArray(), whose);
                Show();
                _end = await end;
                if (_end == WindowSays.NoRoom) Trouble(TextIds.ExportFailed);
                else if (_end == WindowSays.Failed) Trouble(TextIds.ExportNotTaken);
            }
            catch (Exception e)
            {
                // No answer: the file is still on the server, the button loads it again. A no: it is not there any more.
                _loading = null;
                var no = e is Grpc.Core.RpcException fault ? ServerFaults.Of(fault) : ServerFault.Refused;
                Trouble(no == ServerFault.NoAnswer ? Menu.TextIds.OfflineBody
                    : e is Grpc.Core.RpcException gone && ServerFaults.CodeOf(gone) == ErrorCodes.NotFound ? TextIds.ExportGone : Menu.TextIds.TroubleBody);
                if (no != ServerFault.NoAnswer) Desk.Load(this);
            }
            Show();
        }

        private void Trouble(string text)
        {
            if (Stands && !Desk.Server.IsSignedOut) Desk.Open(new MessagePopUp(Desk.Words.Text(Menu.TextIds.TroubleTitle), Desk.Words.Text(text), Desk.Words.Text(Menu.TextIds.Close)));
        }
    }
}
